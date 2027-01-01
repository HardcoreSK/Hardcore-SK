using BackupPower;
using HarmonyLib;
using RimWorld;
using SK;
using Verse;

namespace HskLocal;

// The HSK steam plant has TWO CompRefuelables. The last one is a water
// buffer. BackupPower's generic lookup reads it instead of the SK burner.
// Only correct the light and inspection text. Leave the grid broker intact.
[StaticConstructorOnStartup]
internal static class BackupStatus
{
    static BackupStatus()
    {
        new Harmony("hsk.custom.backupstatus").Patch(
            AccessTools.PropertyGetter(typeof(Building_BackupPowerAttachment), nameof(Building_BackupPowerAttachment.Status)),
            postfix: new HarmonyMethod(typeof(BackupStatus), nameof(Report)));
    }

    private static void Report(Building_BackupPowerAttachment __instance, ref BackupPowerStatus __result)
    {
        var gen = __instance.Parent;
        if (gen == null || gen.GetComp<CompPowerPlantFueled>() is not { } plant ||
            gen.GetComp<CompFueled>() is not { } burner) return;

        if (gen.GetComp<CompBreakdownable>()?.BrokenDown == true || !burner.ReadyForWork)
        {
            __result = BackupPowerStatus.Error;
            return;
        }
        // PowerOn can be true during SpawnSetup even with the switch open.
        __result = plant.PowerOn && plant.PowerOutput > 0f && __instance.Flickable?.SwitchIsOn == true
            ? BackupPowerStatus.Running : BackupPowerStatus.Standby;
    }
}
