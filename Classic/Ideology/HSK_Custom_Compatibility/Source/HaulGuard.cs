using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLocal;

// RimWorld 1.7.5041 + HSK kebab limits 1.33. Only the limits mod knows
// whether a stack is admissible (per-item, shared and per-stack caps).
internal static class HaulGuard
{
    private static Func<IntVec3, Map, Thing, int, int> space;
    private static FieldInfo unloadCount;

    internal static void Install()
    {
        var rules = AccessTools.TypeByName("HSKKebabLimits.StockpileCapacityRules");
        var check = rules?.GetMethod("GetAllocatableUnitsAt",
            new[] { typeof(IntVec3), typeof(Map), typeof(Thing), typeof(int) });
        var abort = rules == null ? null : AccessTools.DeclaredMethod(rules,
            "TryAbortHaulToCellWithoutSpace", new[] { typeof(Pawn), typeof(Thing), typeof(string) });
        if (check?.ReturnType != typeof(int) || !check.IsStatic || abort == null)
        {
            Log.Warning("[HSK Custom] Kebab Limits haul API changed. Check haul compatibility.");
            return;
        }

        space = (Func<IntVec3, Map, Thing, int, int>)check.CreateDelegate(typeof(Func<IntVec3, Map, Thing, int, int>));
        var harmony = new Harmony("hsk.custom.haul");
        harmony.Patch(AccessTools.Method(typeof(HaulAIUtility), "HaulablePlaceValidator"),
            postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckAside)));
        harmony.Patch(AccessTools.Method(typeof(JobGiver_Work), nameof(JobGiver_Work.TryIssueJobPackage)),
            postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckOffer)) { priority = Priority.Last });
        harmony.Patch(AccessTools.Method(typeof(Toils_Haul), nameof(Toils_Haul.ErrorCheckForCarry)),
            postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckPickup)));
        harmony.Patch(AccessTools.Method(typeof(Toils_Haul), nameof(Toils_Haul.CarryHauledThingToCell)),
            postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckInHand)));
        harmony.Patch(abort, transpiler: new HarmonyMethod(typeof(HaulGuard), nameof(DeferRetry)));

        if (!ModsConfig.IsActive("mehni.pickupandhaul")) return;
        var worker = AccessTools.TypeByName("PickUpAndHaul.WorkGiver_HaulToInventory");
        var driver = AccessTools.TypeByName("PickUpAndHaul.JobDriver_UnloadYourHauledInventory");
        var offer = worker == null ? null : AccessTools.DeclaredMethod(worker, "JobOnThing",
            new[] {typeof(Pawn), typeof(Thing), typeof(bool)});
        var pull = driver == null ? null : AccessTools.DeclaredMethod(driver, "PullItemFromInventory",
            new[] {typeof(HashSet<Thing>), typeof(Toil)});
        unloadCount = driver == null ? null : AccessTools.DeclaredField(driver, "_countToDrop");
        if (offer?.ReturnType != typeof(Job) || pull?.ReturnType != typeof(Toil) ||
            unloadCount?.FieldType != typeof(int))
        {
            Log.Warning("[HSK Custom] Pick Up And Haul API changed. Check stockpile limits.");
            return;
        }
        harmony.Patch(offer, postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckBatch))
            { priority = Priority.Last });
        harmony.Patch(pull, postfix: new HarmonyMethod(typeof(HaulGuard), nameof(CheckUnload)));
    }

    private static bool Full(Pawn pawn, Job job, Thing item)
    {
        return job?.def == JobDefOf.HaulToCell && item?.def != null && pawn.Map != null &&
            job.targetB.IsValid && space(job.targetB.Cell, pawn.Map, item, job.count > 0 ? job.count : item.stackCount) <= 0;
    }

    // HaulAsideJobFor also uses HaulToCell, but skips storage validation.
    // Let its search continue to a different cell instead of failing the task.
    private static void CheckAside(Thing haulable, Pawn worker, IntVec3 c, ref bool __result)
    {
        if (__result && haulable?.def != null && worker.Map != null && c.GetSlotGroup(worker.Map) != null)
            __result = space(c, worker.Map, haulable, haulable.stackCount) >= haulable.stackCount;
    }

    // Work scanners can return a cached job or bypass HaulToCellStorageJob.
    private static void CheckOffer(Pawn pawn, ref ThinkResult __result)
    {
        Job job = __result.Job;
        if (job?.def == JobDefOf.HaulToCell && Full(pawn, job, job.targetA.Thing))
            __result = ThinkResult.NoJob;
    }

    // The destination may fill after assignment. Return from the pickup toil
    // BEFORE TryStartCarry: a zero return would make vanilla end the job again.
    private static void CheckPickup(Pawn pawn, Thing haulThing, ref bool __result)
    {
        if (__result) return;
        Job job = pawn.CurJob;
        if (job?.def != JobDefOf.HaulToCell || haulThing?.def == null || pawn.Map == null ||
            !job.targetB.IsValid) return;
        var carried = pawn.carryTracker.CarriedThing;
        int held = carried?.def == haulThing.def ? carried.stackCount : 0;
        int requested = (int)Math.Min(int.MaxValue, (long)job.count + held);
        int remaining = space(job.targetB.Cell, pawn.Map, haulThing, requested) - held;
        if (remaining > 0)
        {
            if (job.haulMode == HaulMode.ToCellStorage && job.count > remaining)
                job.count = remaining;
            return;
        }
        __result = true;
        pawn.jobs.EndCurrentJob(JobCondition.Incompletable, startNewJob: false);
    }

    // PUAH's CE pickup can replace the planned count with the entire stack.
    // A small destination also cannot be reserved twice for separate batches.
    // Use the ordinary, quantity-aware hauler just for this limited delivery.
    private static void CheckBatch(Pawn pawn, Thing thing, bool forced, ref Job __result)
    {
        Job plan = __result;
        if (plan?.def?.defName != "HaulToInventory" || thing?.def == null ||
            pawn?.Map == null || !plan.targetB.IsValid) return;
        IntVec3 cell = plan.targetB.Cell;
        int batch = Math.Max(thing.stackCount, thing.def.stackLimit);
        if (!plan.targetB.HasThing && space(cell, pawn.Map, thing, batch) < batch &&
            cell.GetSlotGroup(pawn.Map) != null)
            __result = HaulAIUtility.HaulToCellStorageJob(pawn, thing, cell, false);
        else if (HasLimitedExtra(plan, pawn.Map))
            __result = HaulAIUtility.HaulToStorageJob(pawn, thing, forced);
        else return;
        JobMaker.ReturnToPool(plan);
    }

    // Queue A and countQueue describe pickups. Queue B lists additional
    // destinations, not one cell per pickup. Keep unrelated CE weight limits.
    private static bool HasLimitedExtra(Job job, Map map)
    {
        if (job.targetQueueA == null || job.countQueue == null || job.targetQueueB == null) return false;
        int n = Math.Min(job.targetQueueA.Count, job.countQueue.Count);
        for (int i = 1; i < n; ++i)
        {
            Thing extra = job.targetQueueA[i].Thing;
            if (extra?.def == null || job.countQueue[i] >= extra.stackCount) continue;
            foreach (var target in job.targetQueueB)
            {
                if (!target.IsValid || target.HasThing) continue;
                var group = target.Cell.GetSlotGroup(map);
                if (group != null && group.Settings.AllowedToAccept(extra) &&
                    space(target.Cell, map, extra, extra.stackCount) < extra.stackCount) return true;
            }
        }
        return false;
    }

    // FindTargetOrDrop chooses a destination afresh for cargo already in a
    // backpack. Split before transfer. The original stack stays registered
    // with PUAH and its normal unload loop finds another destination for it.
    private static void CheckUnload(JobDriver __instance, Toil __result)
    {
        var transfer = __result.initAction;
        __result.initAction = () =>
        {
            var pawn = __result.actor;
            Job job = pawn.CurJob;
            Thing item = job.targetA.Thing;
            if (job.targetB.IsValid && !job.targetB.HasThing && item?.def != null &&
                pawn.Map != null && pawn.inventory.innerContainer.Contains(item))
            {
                int count = (int)unloadCount.GetValue(__instance);
                int allowed = space(job.targetB.Cell, pawn.Map, item, Math.Min(item.stackCount, count));
                if (allowed <= 0)
                {
                    pawn.jobs.EndCurrentJob(JobCondition.Incompletable, startNewJob: false);
                    return;
                }
                if (allowed < count) unloadCount.SetValue(__instance, allowed);
            }
            transfer();
        };
    }

    // A recipe can start HaulToCell with the entire output already in hand,
    // skipping the pickup toil. Leave extra product near its workbench.
    private static void CheckInHand(Toil __result)
    {
        __result.AddPreInitAction(() =>
        {
            var pawn = __result.actor;
            Job job = pawn.CurJob;
            if (job?.def != JobDefOf.HaulToCell || job.haulMode != HaulMode.ToCellStorage ||
                !job.targetB.IsValid || pawn.Map == null) return;
            var item = pawn.carryTracker.CarriedThing;
            if (item?.def == null) return;
            int allowed = space(job.targetB.Cell, pawn.Map, item, item.stackCount);
            if (allowed > 0 && allowed < item.stackCount)
                pawn.carryTracker.innerContainer.TryDrop(item, pawn.Position, pawn.Map, ThingPlaceMode.Near,
                    item.stackCount - allowed, out _, nearPlaceValidator: c => c.GetSlotGroup(pawn.Map) == null);
        });
    }

    // Also cover the limits mod's path-to-storage check with cargo in hand.
    // Only its own rejection should unwind before the pawn looks for work.
    private static IEnumerable<CodeInstruction> DeferRetry(IEnumerable<CodeInstruction> original)
    {
        var end = AccessTools.Method(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.EndCurrentJob));
        int calls = 0;
        foreach (var instruction in original)
        {
            if (!instruction.Calls(end)) { yield return instruction; continue; }
            calls++;
            yield return CodeInstruction.Call(typeof(HaulGuard), nameof(EndRejected))
                .MoveLabelsFrom(instruction).MoveBlocksFrom(instruction);
        }
        if (calls != 1)
            Log.Warning("[HSK Custom] Unexpected Kebab Limits cancellation code. Check haul compatibility.");
    }

    private static void EndRejected(Pawn_JobTracker tracker, JobCondition condition,
        bool startNewJob, bool canReturnToPool)
    {
        tracker.EndCurrentJob(condition, startNewJob && tracker.curJob?.def != JobDefOf.HaulToCell,
            canReturnToPool);
    }
}
