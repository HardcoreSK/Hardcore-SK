using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

[assembly: AssemblyVersion("1.0.1.0")]
namespace HSK.Logistics;

public sealed class LogisticsMod : Mod
{
    public LogisticsMod(ModContentPack content) : base(content)
    {
        GetSettings<LogisticsSettings>();
    }

    public override string SettingsCategory() => "HSK Logistics";
    public override void DoSettingsWindowContents(Rect rect)
    {
        var list = new Listing_Standard();
        list.Begin(rect);
        list.Label("HSKL_Assist".Translate());
        list.GapLine();
        list.CheckboxLabeled("HSKL_Merge".Translate(), ref LogisticsSettings.Merge);
        list.Label("HSKL_Radius".Translate(LogisticsSettings.MergeRadius));
        LogisticsSettings.MergeRadius = Mathf.RoundToInt(list.Slider(LogisticsSettings.MergeRadius, 2, 32));
        list.CheckboxLabeled("HSKL_Handling".Translate(), ref LogisticsSettings.Handling);
        list.CheckboxLabeled("HSKL_Track".Translate(), ref LogisticsSettings.Track);
        list.CheckboxLabeled("HSKL_Compact".Translate(), ref LogisticsSettings.Compact);
        list.GapLine();
        list.Label("HSKL_Explain".Translate());
        list.End();
    }
}

public sealed class LogisticsSettings : ModSettings
{
    public static bool Track = true, Compact = true, Merge = true, Handling = true;
    public static int MergeRadius = 16;
    public override void ExposeData()
    {
        Scribe_Values.Look(ref Track, "track", true);
        Scribe_Values.Look(ref Compact, "compact", true);
        Scribe_Values.Look(ref Merge, "merge", true);
        Scribe_Values.Look(ref Handling, "handling", true);
        Scribe_Values.Look(ref MergeRadius, "radius", 16);
        MergeRadius = Math.Clamp(MergeRadius, 2, 32);
    }
}

[StaticConstructorOnStartup]
internal static class Startup
{
    static Startup()
    {
        RecipeReserve.Connect();
        var h = new Harmony("hsk.logistics");
        h.PatchAll(typeof(Startup).Assembly);
        if (ModsConfig.IsActive("mehni.pickupandhaul"))
        {
            var driver = AccessTools.TypeByName("PickUpAndHaul.JobDriver_UnloadYourHauledInventory");
            var sequence = driver == null ? null : AccessTools.DeclaredMethod(driver, "MakeNewToils");
            if (sequence != null)
                h.Patch(sequence, postfix: new HarmonyMethod(typeof(Handling), nameof(Handling.Unload)));
        }
        var sower = AccessTools.TypeByName("SeedsPlease.JobDriver_PlantSowWithSeeds");
        var reserve = sower == null ? null : AccessTools.DeclaredMethod(sower, "ReserveSeedsIfWillPlantWholeStack");
        if (reserve?.ReturnType == typeof(Toil))
            h.Patch(reserve, postfix:new HarmonyMethod(typeof(Startup),nameof(CheckSeedClaim)));
        else Log.Warning("[HSK Logistics] Check SeedsPlease reservation API after update.");
        Log.Message("[HSK Logistics] 1.0.1 loaded");
    }

    // SeedsPlease queues the sowing cell well before claiming a whole stack.
    // A competing planter can reserve the stack in between. Recheck at toil
    // start, so the stale job yields before the original, exclusive Reserve.
    static void CheckSeedClaim(JobDriver __instance, Toil __result)
    {
        __result.AddFailCondition(() =>
        {
            var pawn=__instance.pawn;
            var job=__instance.job;
            var seed=job.targetB.Thing;
            return pawn?.Faction == Faction.OfPlayer && seed?.Spawned == true &&
                seed.Map==pawn.Map && job.count>=seed.stackCount && !pawn.CanReserve(seed);
        });
    }
}

// Read the authoritative, per-stack allocation in the existing recipe mod.
// No duplicate ledger, no saved references to orders or maps.
internal static class RecipeReserve
{
    private static Func<Thing, int> free;
    public static int Available(Thing t) => free == null ? 0 : free(t);
    public static void Connect()
    {
        var type = AccessTools.TypeByName("HskLocal.ReserveLedger");
        var plan = type == null ? null : AccessTools.DeclaredMethod(type, "For", new[]{typeof(Map), typeof(bool)});
        var remaining = plan == null ? null : AccessTools.DeclaredMethod(plan.ReturnType, "Free",
            new[]{typeof(Thing), typeof(Bill), typeof(bool)});
        if (remaining?.ReturnType != typeof(int))
        {
            Log.Error("[HSK Logistics] No ingredient reserve API. Automatic transfers disabled for safety.");
            return;
        }
        var t = Expression.Parameter(typeof(Thing));
        var index = Expression.Call(plan, Expression.Property(t, nameof(Thing.Map)), Expression.Constant(false));
        free = Expression.Lambda<Func<Thing,int>>(Expression.Call(index, remaining, t,
            Expression.Constant(null, typeof(Bill)), Expression.Constant(false)), t).Compile();
    }
}

[HarmonyPatch(typeof(JobDriver_HaulToCell), "PossiblyDelay")]
internal static class Handling
{
    static readonly AccessTools.FieldRef<JobDriver,int> Started = AccessTools.FieldRefAccess<JobDriver,int>("startTick");
    public static bool Profile(Map map, IntVec3 cell, ThingDef cargo) =>
        map != null && cell.InBounds(map) && cargo != null &&
        cell.GetSlotGroup(map)?.parent is Building b && StorageProfiles.IsSpecialized(b.def, cargo);

    // Keep the original Toil indices for in-flight jobs. The vanilla minimum
    // duration includes walking. Never speed up pathing or add waiting time.
    static void Postfix(JobDriver_HaulToCell __instance, Toil __result)
    {
        var d = __instance;
        var job = d.job;
        if (!LogisticsSettings.Handling || job?.haulMode != HaulMode.ToCellStorage ||
            job.targetA.Thing is not Thing cargo || d.pawn?.Map is not Map map) return;
        bool pickup = cargo.Spawned && cargo.Map == map && Profile(map,cargo.Position,cargo.def);
        bool deposit = Profile(map,job.targetB.Cell,cargo.def);
        if (!pickup && !deposit) return;
        int minimum = 30 - (pickup ? 10 : 0) - (deposit ? 10 : 0);
        var original = __result.tickIntervalAction;
        __result.tickIntervalAction = delta =>
        {
            if (LogisticsSettings.Handling && Find.TickManager.TicksGame >= Started(d) + minimum)
                d.ReadyForNextToil();
            else original(delta);
        };
    }

    // PUAH repeats the same Wait toil after each deposit. Only discount the
    // repeat after a matching destination, never the first unknown pickup.
    public static IEnumerable<Toil> Unload(IEnumerable<Toil> __result, JobDriver __instance)
    {
        bool first = true;
        foreach (var step in __result)
        {
            if (first)
            {
                first = false;
                if (step.defaultCompleteMode == ToilCompleteMode.Delay)
                {
                    bool started = false;
                    step.AddPreInitAction(() =>
                    {
                        var job = __instance.job;
                        if (started && LogisticsSettings.Handling && job != null && !job.targetB.HasThing &&
                            Profile(__instance.pawn.Map,job.targetB.Cell,job.targetA.Thing?.def))
                            __instance.ticksLeftThisToil = Math.Max(1, __instance.ticksLeftThisToil * 2 / 3);
                        started = true;
                    });
                }
            }
            yield return step;
        }
    }
}
