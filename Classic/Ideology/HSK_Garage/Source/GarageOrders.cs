using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.CustomCompatibility;

// Rebuild the pending list from the actual bill stacks. No extra bill IDs or
// references need to be serialized, even when a colony has no garage yet.
[StaticConstructorOnStartup]
public sealed class GarageOrders : MapComponent
{
    private static readonly ThingDef Garage;
    private static readonly HashSet<RecipeDef> Parts = new();
    private readonly List<Bill> pending = new();

    static GarageOrders()
    {
        Garage = DefDatabase<ThingDef>.GetNamedSilentFail("VVE_GarageBench");
        if (Garage == null) return;
        foreach (var r in DefDatabase<RecipeDef>.AllDefsListForReading)
            if (r.defName.StartsWith("HSKV_Make_VVE_", StringComparison.Ordinal) &&
                r.recipeUsers?.Count == 1 && r.recipeUsers[0] == Garage &&
                r.ProducedThingDef?.thingCategories?.Any(c => c.defName == "VVE_CarParts") == true)
                Parts.Add(r);
        if (Parts.Count == 0) return;

        var harmony = new Harmony("hsk.custom.garage");
        harmony.Patch(AccessTools.Method(typeof(Building_WorkTable), nameof(Building_WorkTable.SpawnSetup)),
            postfix: new HarmonyMethod(typeof(GarageOrders), nameof(Installed)));
        // Old bills can still run through WorkGiver_DoBill even if the bench
        // no longer lists their recipe. Do not change the player's pause flag.
        harmony.Patch(AccessTools.Method(typeof(Bill), nameof(Bill.PawnAllowedToStartAnew)),
            postfix: new HarmonyMethod(typeof(GarageOrders), nameof(CheckStation)));
    }

    public GarageOrders(Map map) : base(map) { }

    private static void CheckStation(Bill __instance, ref bool __result)
    {
        if (__result && Parts.Contains(__instance.recipe) &&
            __instance.billStack?.billGiver is Building_WorkTable table && table.def != Garage)
            __result = false;
    }

    public override void FinalizeInit()
    {
        if (Parts.Count == 0) return;
        pending.Clear();
        foreach (var table in map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
                     .OrderBy(t => t.thingIDNumber))
            Collect(table);
        Transfer();
    }

    private static void Installed(Building_WorkTable __instance, bool respawningAfterLoad)
    {
        if (respawningAfterLoad || __instance.Faction != Faction.OfPlayer ||
            (__instance.def != Garage && __instance.BillStack.Count == 0)) return;
        var orders = __instance.Map.GetComponent<GarageOrders>();
        orders.Collect(__instance);
        orders.Transfer();
    }

    private void Collect(Building_WorkTable table)
    {
        if (table.def == Garage) return;
        foreach (var bill in table.BillStack.Bills)
            if (Parts.Contains(bill.recipe) && !pending.Contains(bill))
                pending.Add(bill);
    }

    public override void MapComponentTick()
    {
        if (pending.Count != 0 && Find.TickManager.TicksGame % 250 == 0)
            Transfer();
    }

    private bool InUse(Bill bill)
    {
        foreach (var pawn in map.mapPawns.AllPawnsSpawned)
        {
            if (pawn.CurJob?.bill == bill) return true;
            if (pawn.jobs?.jobQueue is { } queue)
                for (int i = 0; i < queue.Count; i++)
                    if (queue[i].job.bill == bill) return true;
        }
        return false;
    }

    private void Transfer()
    {
        if (pending.Count == 0) return;
        var garages = map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .Where(t => t.def == Garage).ToList();
        pending.RemoveAll(bill =>
        {
            var stack = bill.billStack;
            if (stack?.billGiver is not Building_WorkTable source || source.def == Garage ||
                source.Map != map || source.Faction != Faction.OfPlayer || !stack.Bills.Contains(bill))
                return true;

            var dest = garages.Where(g => g.BillStack.Count < BillStack.MaxCount)
                .OrderBy(g => g.Position.DistanceToSquared(source.Position))
                .ThenBy(g => g.thingIDNumber).FirstOrDefault();
            if (dest == null || InUse(bill)) return false;

            // Delete() invalidates the bill. Reparent it intact to preserve
            // unfinished work, storage bindings, ingredient filters and counts.
            stack.Bills.Remove(bill);
            dest.BillStack.AddBill(bill);
            return true;
        });
    }
}
