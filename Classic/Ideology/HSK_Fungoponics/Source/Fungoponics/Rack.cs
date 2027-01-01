using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UniversalFermenterSK;
using Verse;

namespace HskLocal;

// The standard UF work givers, inventory, progress and save format are unchanged.
public sealed class FungoponicRack : Building_UF
{
    public override string GetInspectString()
    {
        if (!Spawned) return base.GetInspectString();
        var recipe = Empty ? DefUF.Processes.FirstOrDefault() : progresses[0].Process;
        if (recipe == null) return base.GetInspectString();
        var temp = AmbientTemperature;
        var state = Empty ? (BillStack.Bills.Count == 0 ? "HSKFR_Empty" : "HSKFR_Idle").Translate().ToString()
            : progresses[0].Finished ? "HSKFR_Ready".Translate(progresses[0].ProductLabel).ToString()
            : "HSKFR_Batch".Translate(progresses[0].ProductLabel, progresses[0].ProgressPercentFlooredString.Value).ToString();
        if (!Empty && progresses[0].Finished) return state;
        var status = temp <= recipe.temperatureSafe.min ? "HSKFR_Cold"
            : temp >= recipe.temperatureSafe.max ? "HSKFR_Hot"
            : !recipe.temperatureIdeal.Includes(temp) ? "HSKFR_Slow" : "HSKFR_Normal";
        return state + "\n" + status.Translate(temp.ToStringTemperature("F1"),
            recipe.temperatureIdeal.min.ToStringTemperature("F0"),recipe.temperatureIdeal.max.ToStringTemperature("F0"));
    }
}

[StaticConstructorOnStartup]
internal static class FungoponicOrders
{
    static FungoponicOrders()
    {
        new Harmony("hsk.custom.fungoponics").Patch(
            AccessTools.Method(typeof(Bill_Production),nameof(Bill_Production.ShouldDoNow)),
            postfix:new HarmonyMethod(typeof(FungoponicOrders),nameof(Research)));
    }

    // The UF scanner checks ShouldDoNow, but does not check the menu's AvailableNow
    // when an order is restored from a clipboard or an existing save.
    private static void Research(Bill_Production __instance,ref bool __result)
    {
        if (__result && __instance.recipe is RecipeDef_UF r &&
            r.defName.StartsWith("HSK_Myc",StringComparison.Ordinal) && !r.AvailableNow) __result=false;
    }
}
