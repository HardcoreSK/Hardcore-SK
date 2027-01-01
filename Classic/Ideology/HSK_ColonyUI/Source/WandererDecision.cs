using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class WandererDecision
{
    static WandererDecision()
    {
        var worker = AccessTools.TypeByName("SK.Events.IncidentWorker_WandererJoin");
        // This helper is the reject option only in the inspected SK build.
        if (worker?.Module.ModuleVersionId != new Guid("9ae58e7b-ae7b-4906-a281-d880df2b488a")) return;
        var reject = worker.GetMethod("BreakupRelations", new[] { typeof(Pawn) });
        if (reject?.IsStatic == true && reject.ReturnType == typeof(void))
            new Harmony("hsk.custom.wanderer").Patch(reject,
                postfix: new HarmonyMethod(typeof(WandererDecision), nameof(AfterRefusal)));
    }

    private static void AfterRefusal(Pawn __0)
    {
        // SK creates work settings before the decision. Work Tab and relatives
        // may already reference this pawn. Give it a normal world lifecycle
        // if the reject action left it outside every owner and every map.
        if (__0 == null || __0.Spawned || __0.Destroyed || __0.Dead || __0.Discarded ||
            __0.ParentHolder != null || __0.Faction == Faction.OfPlayer) return;
        var world = Find.WorldPawns;
        if (world != null && !world.Contains(__0)) world.PassToWorld(__0);
    }
}
