using System;
using HarmonyLib;
using Verse;

namespace NewRatkin.CombatExtended;

// The HSK save compressor reserves old IDs in groups 0 through 4.
// Extend its order only for this race, including generated blueprints.
public sealed class RatkinBridge : Mod
{
    public RatkinBridge(ModContentPack content) : base(content)
    {
        var harmony = new Harmony("hsk.local.ratkinbridge");
        var group = AccessTools.Method("HskLocal.Integration:Group", new[] { typeof(Def) });
        if (group == null)
            throw new InvalidOperationException("Ratkin requires HSK 1.7 with hsk.custom.integration17");
        harmony.Patch(group, postfix: new HarmonyMethod(typeof(RatkinBridge), nameof(ReserveLast)));
    }

    private static void ReserveLast(Def __0, ref int __result)
    {
        if (__0 is ThingDef && string.Equals(__0.modContentPack?.PackageId,
            "solaris.ratkinracemod", StringComparison.OrdinalIgnoreCase))
            __result = 5;
    }
}
