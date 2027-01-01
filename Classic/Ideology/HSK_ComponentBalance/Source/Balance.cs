using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Hsk.Components;

public sealed class ComponentBalance : Mod
{
    public ComponentBalance(ModContentPack content) : base(content)
    {
        // FieldKit has already resolved inherited XML at this point. Let the game
        // generate the recipes, their filters, blueprints and guest beds normally.
        new Harmony("hsk.local.componentbalance").Patch(
            AccessTools.Method(typeof(DefGenerator), "GenerateImpliedDefs_PreResolve"),
            prefix: new HarmonyMethod(typeof(Costs), nameof(Costs.Apply)));
    }
}

internal static partial class Costs
{
    private const string Simple = "ComponentMedieval";
    private const string Precision = "ComponentIndustrial";

    // Copy only the affected list. Other ingredients and the selected stuff stay intact.
    private static void Set(List<ThingDefCountClass> costs, string id, int count)
    {
        int index = costs.FindIndex(entry => entry.thingDef?.defName == id);
        if (count == 0)
        {
            if (index >= 0) costs.RemoveAt(index);
            return;
        }

        var entry = new ThingDefCountClass(DefDatabase<ThingDef>.GetNamed(id), count);
        if (index >= 0) costs[index] = entry;
        else costs.Add(entry);
    }

    private static void Item(string id, int simple, int precision, int mechanisms,
        params (string resource, int count)[] other)
    {
        var def = DefDatabase<ThingDef>.GetNamedSilentFail(id);
        // Without Biotech the cloth mask uses only costStuffCount. There are
        // no fixed components to rebalance in that version of the recipe.
        if (def?.costList == null) return;

        var costs = new List<ThingDefCountClass>(def.costList);
        Set(costs, Simple, simple);
        Set(costs, Precision, precision);
        Set(costs, "Mechanism", mechanisms);
        foreach (var (resource, count) in other) Set(costs, resource, count);
        def.costList = costs;
    }

    private static void Tile(string id, string material, int count)
    {
        var def = DefDatabase<TerrainDef>.GetNamedSilentFail(id);
        if (def?.costList == null) return;

        var costs = new List<ThingDefCountClass>(def.costList);
        Set(costs, Precision, 0);
        Set(costs, material, count);
        def.costList = costs;
    }

    private static void Salvage(string id)
    {
        var def = DefDatabase<ThingDef>.GetNamedSilentFail(id);
        if (def?.smeltProducts == null) return;
        def.smeltProducts = def.smeltProducts.ConvertAll(entry =>
            entry.thingDef?.defName == Precision
                ? new ThingDefCountClass(DefDatabase<ThingDef>.GetNamed(Simple), entry.count)
                : entry);
    }
}
