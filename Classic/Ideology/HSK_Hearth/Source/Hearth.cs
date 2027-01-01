using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using SK;
using Verse;
using Verse.AI;

namespace HskLocal;

// Only OpenHearth has this comp. Never change CompProperties shared by all hearths.
public sealed class HearthMode : ThingComp
{
    private bool cookingOnly;
    internal bool Enabled => cookingOnly;

    public override void PostExposeData() =>
        Scribe_Values.Look(ref cookingOnly, "hskHearthCookingOnly", false);

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        if (parent.Faction != Faction.OfPlayer) yield break;
        yield return new Command_Toggle
        {
            defaultLabel = "HSK_HearthCookOnly".Translate(),
            defaultDesc = "HSK_HearthCookOnlyDesc".Translate(),
            icon = ThingDef.Named("MeatSoup").uiIcon,
            isActive = () => cookingOnly,
            toggleAction = () => cookingOnly = !cookingOnly
        };
    }

    public override string CompInspectStringExtra()
    {
        if (!cookingOnly) return null;
        return (parent.GetComp<CompFueled>().allowAutoRefuel ? "HSK_HearthCookOnlyStatus" : "HSK_HearthAutoOff").Translate();
    }
}

[StaticConstructorOnStartup]
internal static class Hearth
{
    private const int CookingFuelBatch = 5;
    private static readonly ThingDef OpenHearth = ThingDef.Named("OpenHearth");
    private static readonly JobDef FuelForCooking = DefDatabase<JobDef>.GetNamed("HSK_FuelForCooking");

    static Hearth()
    {
        var h = new Harmony("hsk.custom.hearth");
        HarmonyMethod Patch(string method) => new HarmonyMethod(typeof(Hearth), method);
        // Core SK replaces HasJobOnThing with a prefix. Filter automatic hauling first.
        h.Patch(AccessTools.Method(typeof(WorkGiver_Refuel), "HasJobOnThing"),
            prefix: new HarmonyMethod(typeof(Hearth), nameof(AllowHaul)) { priority = Priority.First });
        h.Patch(AccessTools.Method(typeof(WorkGiver_Refuel), "JobOnThing"), prefix: Patch(nameof(AllowHaul)));
        h.Patch(AccessTools.Method(typeof(WorkGiver_DoBill), "JobOnThing"),
            transpiler: Patch(nameof(CheckBillBeforeFuel)), postfix: Patch(nameof(PrepareFuel)));
        h.Patch(AccessTools.Method(typeof(Building_WorkTable), nameof(Building_WorkTable.CurrentlyUsableForBills)),
            transpiler: Patch(nameof(CountLitFuel)));
        // A single log has left the hopper while its flame is still active.
        h.Patch(AccessTools.Method(typeof(CompFueled), nameof(CompFueled.PostDraw)),
            transpiler: Patch(nameof(CountLitFuel)));
        h.Patch(AccessTools.PropertyGetter(typeof(CompHeatPusherAdvanced), "ShouldBeHeatNow"),
            transpiler: Patch(nameof(CountLitFuel)));
        h.Patch(AccessTools.PropertyGetter(typeof(CompFueled), nameof(CompFueled.IsWorking)),
            postfix: Patch(nameof(BurnWhileCooking)));
    }

    internal static bool Active(Thing t) => t?.def == OpenHearth &&
        t.Faction == Faction.OfPlayer && t.TryGetComp<HearthMode>()?.Enabled == true;

    private static bool AllowHaul(Thing t, bool forced) => forced || !Active(t);

    // The vanilla check precedes worker eligibility, ingredients and unfinished
    // products. Defer only that check, never bypass any bill or reservation checks.
    private static IEnumerable<CodeInstruction> CheckBillBeforeFuel(IEnumerable<CodeInstruction> instructions) =>
        ReplaceFuelCheck(instructions, nameof(SearchBills));

    private static IEnumerable<CodeInstruction> CountLitFuel(IEnumerable<CodeInstruction> instructions) =>
        ReplaceFuelCheck(instructions, nameof(CanStillCook));

    private static IEnumerable<CodeInstruction> ReplaceFuelCheck(IEnumerable<CodeInstruction> instructions, string replacement)
    {
        var getter = AccessTools.PropertyGetter(typeof(CompRefuelable), nameof(CompRefuelable.HasFuel));
        int matches = 0;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getter))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = AccessTools.Method(typeof(Hearth), replacement);
                matches++;
            }
            yield return instruction;
        }
        if (matches != 1) throw new InvalidOperationException($"HSK hearth: expected one fuel check in {replacement}, found {matches}");
    }

    private static bool SearchBills(CompRefuelable fuel) => fuel.HasFuel || Active(fuel.parent);

    // SK deducts one unit when it starts burning, not at the end of the burn.
    // Do not change HasFuel globally or grant unlimited cooking on residual heat.
    internal static bool CanStillCook(CompRefuelable fuel) => fuel.HasFuel ||
        (fuel is CompFueled burner && burner.currentFuelBurnDuration > 0 && Active(fuel.parent));

    private static void PrepareFuel(Pawn pawn, Thing thing, bool forced, ref Job __result)
    {
        if (__result?.def != JobDefOf.DoBill || !Active(thing)) return;
        var fuel = thing.TryGetComp<CompFueled>();
        if (CanStillCook(fuel)) return;
        // This is a proposed job only. No materials have yet been reserved.
        Job proposed = __result;
        __result = null;
        try
        {
            if (proposed.bill == null || !fuel.allowAutoRefuel || fuel.TargetFuelLevel <= 0 ||
                !RefuelWorkGiverUtility.CanRefuel(pawn, thing, forced)) return;
            var item = FueledBuildingUtility.FindBestFuel(pawn, fuel);
            if (item == null) return;
            var delivery = JobMaker.MakeJob(FuelForCooking, item, thing);
            // SK's hauling driver can bring a partial batch when supplies run low.
            delivery.count = Math.Min(CookingFuelBatch, fuel.GetFuelCountToRefuel());
            delivery.bill = proposed.bill;
            delivery.targetQueueB = proposed.targetQueueB;
            delivery.countQueue = proposed.countQueue;
            __result = delivery;
        }
        finally { JobMaker.ReturnToPool(proposed); }
    }

    private static void BurnWhileCooking(CompFueled __instance, ref bool __result)
    {
        var t = __instance.parent;
        if (!Active(t) || (!__result && __instance.currentFuelBurnDuration <= 0)) return;
        var cook = t.Spawned ? t.Map.thingGrid.ThingAt<Pawn>(t.InteractionCell) : null;
        __result = cook?.CurJob?.def == JobDefOf.DoBill && cook.CurJob.targetA.Thing == t &&
            !cook.pather.Moving && __instance.compFlickable?.SwitchIsOn != false;
    }
}

// Keep SK's reservation, carrying, 300-tick stoking and fuel conversion code.
// The job and its bill reference use vanilla serialization, including mid-trip saves.
public sealed class JobDriver_FuelForCooking : JobDriver_RefuelBurner
{
    private Building_WorkTable Table => job.targetB.Thing as Building_WorkTable;
    public override string GetReport() => job.def.reportString;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        if (!base.TryMakePreToilReservations(errorOnFailed)) return false;
        // Use the same ingredient reservations as JobDriver_DoBill. The normal
        // job cleanup will release these even on interruption, death or recall.
        pawn.ReserveAsManyAsPossible(job.GetTargetQueue(TargetIndex.B), job);
        return true;
    }

    private bool Cancelled()
    {
        var table = Table;
        if (table == null || !table.Spawned || !Hearth.Active(table) || job.targetA.Thing == null ||
            job.bill?.billStack != table.BillStack || job.bill.DeletedOrDereferenced || job.bill.suspended ||
            !table.UsableForBillsAfterFueling()) return true;
        var fuel = table.GetComp<CompFueled>();
        return !fuel.allowAutoRefuel || fuel.TargetFuelLevel <= 0 ||
            !fuel.filterFuelCurrent.Allows(job.targetA.Thing.def);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOn(Cancelled);
        SetFinalizerJob(ContinueCooking);
        // Check the order again immediately before SK's final deposit toil.
        // Checking target-count bills every tick would scan all colony stocks.
        Toil last = null;
        foreach (var toil in base.MakeNewToils())
        {
            if (last != null) yield return last;
            last = toil;
        }
        yield return last.FailOn(() => !OrderStillValid());
    }

    private bool OrderStillValid()
    {
        if (!job.bill.ShouldDoNow() || !job.bill.PawnAllowedToStartAnew(pawn) ||
            Hearth.CanStillCook(Table.GetComp<CompFueled>())) return false;
        var targets = job.targetQueueB;
        if (targets == null) return false;
        for (int i = 0; i < targets.Count; i++)
        {
            var ingredient = targets[i].Thing;
            if (ingredient == null || !ingredient.Spawned || ingredient.IsForbidden(pawn) ||
                ingredient.stackCount < job.countQueue[i]) return false;
        }
        return true;
    }

    private Job ContinueCooking(JobCondition end)
    {
        if (end != JobCondition.Succeeded || Table == null || !Hearth.Active(Table) ||
            !Table.CurrentlyUsableForBills() || job.bill == null || job.bill.DeletedOrDereferenced ||
            !job.bill.ShouldDoNow()) return null;
        var giver = DefDatabase<WorkGiverDef>.GetNamed("DoBillsCook");
        // Re-select using the current ingredients, bill restrictions and reservations.
        var next = ((WorkGiver_DoBill)giver.Worker).JobOnThing(pawn, Table, job.playerForced);
        if (next == null) return null;
        if (next.def != JobDefOf.DoBill)
        {
            JobMaker.ReturnToPool(next);
            return null;
        }
        next.workGiverDef = giver;
        return next;
    }
}
