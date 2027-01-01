using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.ApparelDecay;

[StaticConstructorOnStartup]
internal static class Startup
{
    static Startup()
    {
        new Harmony("hsk.local.appareldecay").PatchAll(typeof(Startup).Assembly);
    }
}

// Notify_WearerDied and all other death effects must run once, at death.
// Leave an existing mark intact. Do not clear the flag after the notification.
[HarmonyPatch(typeof(Apparel), "Notify_PawnKilled")]
internal static class DeferTaint
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var field = AccessTools.Field(typeof(Apparel), "wornByCorpseInt");
        var stores = code.Where(i => i.opcode == OpCodes.Stfld && Equals(i.operand, field)).ToList();
        if (field == null || stores.Count != 1)
        {
            Log.Error("[HSK ApparelDecay] Unexpected Apparel.Notify_PawnKilled. Keeping the original taint rule.");
            return code;
        }

        // Consume the same two stack arguments without overwriting the flag.
        stores[0].opcode = OpCodes.Call;
        stores[0].operand = AccessTools.Method(typeof(DeferTaint), nameof(KeepExistingMark));
        return code;
    }

    private static void KeepExistingMark(Apparel apparel, bool value) { }
}

[HarmonyPatch(typeof(Corpse), "RotStageChanged")]
internal static class OnDecomposition
{
    private static void Postfix(Corpse __instance)
    {
        var rot = __instance.TryGetComp<CompRottable>();
        if (rot == null || rot.Stage == RotStage.Fresh) return;
        var worn = __instance.InnerPawn?.apparel?.WornApparel;
        if (worn == null) return;
        foreach (var item in worn)
            if (item.def.apparel?.careIfWornByCorpse == true && !item.WornByCorpse)
                item.WornByCorpse = true;
    }
}
