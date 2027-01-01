using AllowTool;
using HarmonyLib;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class PartyHuntSafety
{
    static PartyHuntSafety()
    {
        new Harmony("hsk.custom.partyhunt").Patch(
            AccessTools.Method(typeof(PartyHuntHandler), nameof(PartyHuntHandler.DoBehaviorForPawn)),
            prefix: new HarmonyMethod(typeof(PartyHuntSafety), nameof(WorldSettingsReady)));
    }

    // Resuming a pawn's path can start Wait during Map.FinalizeInit, before
    // AllowToolController.WorldLoaded binds this world's saved hunting party.
    // A previous game may still own the cached settings during a reload.
    private static bool WorldSettingsReady()
    {
        var world = AllowToolController.Instance?.WorldSettings?.world;
        return world != null && ReferenceEquals(world, Current.Game?.World);
    }
}
