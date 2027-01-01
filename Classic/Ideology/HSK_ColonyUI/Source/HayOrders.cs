using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class HayOrders
{
    private static readonly Type HayTool = AccessTools.TypeByName("SK.Designator_PlantsHarvestHay");
    private static readonly Type MatureWoodTool = AccessTools.TypeByName("SK.Designator_PlantsChopWood");

    static HayOrders()
    {
        new Harmony("hsk.custom.hayorders").Patch(
            AccessTools.DeclaredPropertyGetter(typeof(Designator), nameof(Designator.RightClickFloatMenuOptions)),
            postfix: new HarmonyMethod(typeof(HayOrders), nameof(FilterMenu)));
    }

    private static void FilterMenu(Designator __instance, ref IEnumerable<FloatMenuOption> __result)
    {
        var tool = __instance.GetType();
        if (tool == HayTool)
            __result = HarvestOptions(__result, plant =>
                plant.harvestTag == "Standard" && plant.harvestedThingDef == ThingDefOf.Hay);
        else if (tool == typeof(Designator_PlantsHarvestWood) || tool == MatureWoodTool)
            // Both axes use IsTree for cancellation. Maturity only limits placing new orders.
            __result = HarvestOptions(__result, plant => plant.IsTree);
    }

    // HSK reuses HarvestPlant. RimWorld 1.7 counts matching targets for the label,
    // but its click handler removes the entire shared list. Replace both together.
    private static IEnumerable<FloatMenuOption> HarvestOptions(
        IEnumerable<FloatMenuOption> options, Func<PlantProperties, bool> matches)
    {
        string prefix = "RemoveAllDesignations".Translate() + " (";
        foreach (var option in options)
        {
            if (option.Label.StartsWith(prefix, StringComparison.Ordinal))
            {
                var map = Find.CurrentMap;
                var orders = new List<Designation>();
                foreach (var order in map.designationManager.SpawnedDesignationsOfDef(DesignationDefOf.HarvestPlant))
                {
                    // CanDesignateThing would reject plants already marked for harvest.
                    var plant = order.target.Thing?.def.plant;
                    if (plant != null && matches(plant))
                        orders.Add(order);
                }
                option.Label = prefix + (orders.Count == 0 ? "NoneLower".Translate().ToString() : orders.Count.ToString()) + ")";
                option.action = orders.Count == 0 ? null : () => Cancel(map, orders);
            }
            yield return option;
        }
    }

    private static void Cancel(Map map, List<Designation> orders)
    {
        if (map != Find.CurrentMap) return;
        var manager = map.designationManager;
        for (int i = orders.Count - 1; i >= 0; --i)
        {
            // A job can finish or be replaced while the menu is open.
            var order = orders[i];
            var target = order.target.Thing;
            if (target?.Map == map && manager.DesignationOn(target, DesignationDefOf.HarvestPlant) == order)
                manager.RemoveDesignation(order);
        }
    }
}
