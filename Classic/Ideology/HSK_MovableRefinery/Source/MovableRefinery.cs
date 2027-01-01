using HarmonyLib;
using RimWorld;
using UniversalFermenterSK;
using Verse;

namespace HSK.CustomCompatibility;

[StaticConstructorOnStartup]
internal static class MovableRefinery
{
    static MovableRefinery()
    {
        new Harmony("hsk.custom.refinery").Patch(
            AccessTools.Method(typeof(Building_UF), nameof(Building_UF.DoTicks)),
            prefix: new HarmonyMethod(typeof(MovableRefinery), nameof(CanProcess)));
    }

    // RimWorld ticks the inner worktable while it is packed. Pause only the
    // refinery's batches, including power spoilage and automatic output.
    private static bool CanProcess(Building_UF __instance) =>
        __instance.Spawned || __instance.def.defName != "BiofuelRefinery" ||
        !(__instance.ParentHolder is MinifiedThing);
}
