using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class RaidPerformance
{
    private static readonly Type Levels = AccessTools.TypeByName("AncientMarket_Libraray.MapComponent_Submap");
    private static readonly FieldInfo Children = Levels?.GetField("submaps", BindingFlags.NonPublic | BindingFlags.Instance);

    static RaidPerformance()
    {
        var h = new Harmony("hsk.custom.raidperformance");
        var node = AccessTools.TypeByName("AncientMarketAI_Libraray.JobGier_EnterSubMap");
        // The addon publishes different implementations with the same version
        // number. Any change to its AI or destination storage needs a review.
        if (node?.Module.ModuleVersionId == new Guid("ab3538ee-5387-4b8d-a4bd-3c077e9957ba")
            && Levels?.Module.ModuleVersionId == new Guid("3fdd0fea-19f0-45c7-ac97-4b92b4090d9f")
            && Children != null && typeof(IList).IsAssignableFrom(Children.FieldType))
        {
            var method = node.GetMethod("TryGiveJob", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, new[] {typeof(Pawn)}, null);
            if (method?.ReturnType == typeof(Job))
            {
                h.Patch(method, prefix: new HarmonyMethod(typeof(RaidPerformance), nameof(CheckLevels)));
                Log.Message("[HSK Raid Performance] Empty submap check active.");
            }
        }
        else if (node != null)
            Log.Message("[HSK Raid Performance] Unverified Ancient Urban Ruins build. Leaving its AI unchanged.");
        h.Patch(AccessTools.Method(typeof(GenTypes), nameof(GenTypes.IsSealedWithCache)),
            prefix: new HarmonyMethod(typeof(RaidPerformance), nameof(Sealed)));
        h.Patch(AccessTools.Method(typeof(TickManager), nameof(TickManager.TickManagerUpdate)),
            transpiler: new HarmonyMethod(typeof(RaidPerformance), nameof(Pacing)));
        Log.Message("[HSK Raid Performance] Loaded.");
    }

    // Only on crowded maps at 1x. The normal tick loop still advances whole
    // ticks, checks pause and updates its own moving averages and backlog.
    private static System.Collections.Generic.IEnumerable<CodeInstruction> Pacing(System.Collections.Generic.IEnumerable<CodeInstruction> instructions)
    {
        var code = new System.Collections.Generic.List<CodeInstruction>(instructions);
        int index = -1;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode != System.Reflection.Emit.OpCodes.Ldc_R4 || (float)code[i].operand != 45.454544f) continue;
            if (index >= 0) return code;
            index = i;
        }
        if (index > 0 && code[index-1].opcode == System.Reflection.Emit.OpCodes.Conv_R4)
        {
            code.Insert(index + 1, CodeInstruction.Call(typeof(RaidPerformance), nameof(FrameBudget)));
            Log.Message("[HSK Raid Performance] Heavy frame budget active.");
        }
        return code;
    }

    private static float FrameBudget(float original)
    {
        return Find.TickManager.CurTimeSpeed == TimeSpeed.Normal && Find.CurrentMap?.mapPawns.AllPawnsSpawnedCount >= 350 ? 15.5f : original;
    }

    // The original checks PawnsInFaction (including every item holder) BEFORE
    // testing whether a destination exists. Read the backing list on each call.
    // Leave the Steal branch alone as it can invoke other job selection logic.
    private static bool CheckLevels(Pawn __0, ref Job __result)
    {
        if (__0?.Faction == null || __0.Faction.IsPlayer || __0.mindState?.duty?.def == DutyDefOf.Steal) return true;
        var component = __0.Map?.GetComponent(Levels);
        if (component == null || Children.GetValue(component) is not IList list || list.Count != 0) return true;
        __result = null;
        return false;
    }

    // Runtime type flags are already available on .NET 10 without a shared lock.
    private static bool Sealed(Type __0, ref bool __result)
    {
        if (__0 == null) return true;
        __result = __0.IsSealed;
        return false;
    }
}
