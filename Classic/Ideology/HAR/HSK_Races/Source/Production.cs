using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskRaces;

internal static partial class Production
{
    private static readonly ConditionalWeakTable<ResearchManager, object> Pending = new();

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(ResearchManager), nameof(ResearchManager.ExposeData)),
            postfix: new HarmonyMethod(typeof(Production), nameof(Expose)));
        harmony.Patch(AccessTools.Method(typeof(Game), nameof(Game.FinalizeInit)),
            prefix: new HarmonyMethod(typeof(Production), nameof(FinalizeLoad)));
        harmony.Patch(AccessTools.Method(typeof(Bill_Production), nameof(Bill_Production.ShouldDoNow)),
            postfix: new HarmonyMethod(typeof(Production), nameof(CheckOrder)));
    }

    private static void Expose(ResearchManager __instance)
    {
        if (Scribe.mode is LoadSaveMode.Saving or LoadSaveMode.LoadingVars)
        {
            int revision = 1;
            Scribe_Values.Look(ref revision, "HSKRaces_ProductionRevision", 0);
            if (Scribe.mode == LoadSaveMode.LoadingVars && revision == 0)
                Pending.GetOrCreateValue(__instance);
        }
        if (Scribe.mode == LoadSaveMode.PostLoadInit) Carry(__instance);
    }

    private static void FinalizeLoad(Game __instance) => Carry(__instance.researchManager);

    private static void Carry(ResearchManager manager)
    {
        if (manager == null || !Pending.Remove(manager)) return;
        var points = (Dictionary<ResearchProjectDef, float>)AccessTools
            .Field(typeof(ResearchManager), "progress").GetValue(manager);
        int count = 0;
        foreach (var pair in PreviousCosts)
        {
            var project = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(pair.Key);
            if (project == null || !points.TryGetValue(project, out float value) || value <= 0) continue;
            points[project] = value >= pair.Value ? project.Cost : value / pair.Value * project.Cost;
            count++;
        }
        Log.Message($"[HSK Races] Production revision 1, carried {count} projects");
    }

    // Saved queues can outlive a recipe's research gate and its list of workbenches.
    private static void CheckOrder(Bill_Production __instance, ref bool __result)
    {
        var recipe = __instance.recipe;
        if (!__result || recipe == null || !Orders.Contains(recipe.defName)) return;
        __result = recipe.AvailableNow &&
            (__instance.billStack?.billGiver is not Building bench || bench.def.AllRecipes.Contains(recipe));
    }
}
