using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskClassic;

// Local HSK 1.7.1215.5 still needs the old animated building types. Newer
// Core SK / UniversalFermenter builds already include both upstream fixes.
[StaticConstructorOnStartup]
internal static class LegacyCore
{
    static readonly Func<BuildableDef, bool> IsWallAttachment;

    static LegacyCore()
    {
        var patches = AccessTools.TypeByName("SK.VanillaPatches");
        if (patches?.Assembly.GetName().Version != new Version(1, 7, 1215, 5)) return;
        var harmony = new Harmony("hsk.classic.legacycore");
        IsWallAttachment = AccessTools.MethodDelegate<Func<BuildableDef, bool>>(
            AccessTools.Method(patches, "IsWallAttachment"));
        harmony.Patch(AccessTools.Method(patches, "PreventWallMountedBlueprintsFromWipingWalls"),
            prefix: new HarmonyMethod(typeof(LegacyCore), nameof(CheckWallAttachment)));

        var fill = AccessTools.TypeByName("UniversalFermenterSK.JobDriver_FillUF");
        if (fill == null || AccessTools.TypeByName("UniversalFermenterSK.Building_AnimatedWorktableUF") == null)
            return;
        harmony.Patch(AccessTools.Method(fill, nameof(JobDriver.TryMakePreToilReservations)),
            postfix: new HarmonyMethod(typeof(LegacyCore), nameof(CheckReservations)));
        harmony.Patch(AccessTools.Method(fill, "MakeNewToils"),
            postfix: new HarmonyMethod(typeof(LegacyCore), nameof(ReserveIngredients)));
    }

    // 46a3c59122. Bypass only the old SK postfix for ordinary blueprints.
    // The original SpawningWipes decision and real wall attachments survive.
    static bool CheckWallAttachment(BuildableDef newEntDef, BuildableDef oldEntDef)
    {
        return newEntDef is not ThingDef thing || !typeof(Blueprint).IsAssignableFrom(thing.thingClass)
            || IsWallAttachment(newEntDef) || IsWallAttachment(oldEntDef);
    }

    static void CheckReservations(JobDriver __instance, ref bool __result)
    {
        if (!__result || __instance.job.targetQueueB == null) return;
        var pawn = __instance.pawn;
        foreach (var target in __instance.job.targetQueueB)
            if (!pawn.Map.reservationManager.ReservedBy(target, pawn, __instance.job))
            {
                __result = false;
                return;
            }
    }

    // 227b18958b. The old driver carries ingredients by hand. Keep its toil
    // order for saved jobs and use the counts recorded by HaulAIUtility.
    static IEnumerable<Toil> ReserveIngredients(IEnumerable<Toil> __result)
    {
        foreach (var toil in __result)
        {
            if (toil.debugName == "ReservePlacedUFIngredient")
                toil.initAction = () => ReservePlaced(toil.actor);
            yield return toil;
        }
    }

    static void ReservePlaced(Pawn pawn)
    {
        var job = pawn.CurJob;
        if (job.placedThings == null || job.placedThings.Count == 0)
        {
            pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
            return;
        }
        var manager = pawn.Map.reservationManager;
        foreach (var portion in job.placedThings)
        {
            var stack = portion.thing;
            if (stack == null || !stack.Spawned || portion.Count <= 0 || portion.Count > stack.stackCount)
            {
                pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                return;
            }
            // Replace only this job's own reservation after stacks merge.
            if (manager.ReservedBy(stack, pawn, job))
                manager.Release(stack, pawn, job);
            if (!pawn.Reserve(stack, job, 1, portion.Count, null, false))
            {
                pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                return;
            }
        }
    }
}
