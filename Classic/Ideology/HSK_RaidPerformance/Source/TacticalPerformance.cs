using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace HskLocal;

// Optional part of Raid Performance. Never pool a returned list: callers can keep
// one search alive while running another one, including during candidate scoring.
[StaticConstructorOnStartup]
internal static class TacticalPerformance
{
    static TacticalPerformance()
    {
        var finder = AccessTools.TypeByName("HSKTacticalAI.PositionFinder");
        if (finder == null) return;
        var method = finder.GetMethod("Flood", new[] { typeof(Pawn), typeof(float), typeof(int) });
        if (finder.Module.ModuleVersionId != new Guid("37d0f870-8e85-4b25-abf6-ba0746575f34")
            || method?.IsStatic != true || method.ReturnType != typeof(List<>).MakeGenericType(finder.GetNestedType("Cell")))
        {
            Log.Message("[HSK Raid Performance] Unverified Tactical AI build. Keeping the original search buffers.");
            return;
        }
        new Harmony("hsk.custom.raidperformance").Patch(method,
            transpiler: new HarmonyMethod(typeof(TacticalPerformance), nameof(Reserve)));
    }

    private static IEnumerable<CodeInstruction> Reserve(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var code = new List<CodeInstruction>(instructions);
        var list = ((MethodInfo)__originalMethod).ReturnType;
        var empty = list.GetConstructor(Type.EmptyTypes);
        var sized = list.GetConstructor(new[] { typeof(int) });
        int index = -1;
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Newobj || !Equals(code[i].operand, empty)) continue;
            if (index >= 0) return code;
            index = i;
        }
        if (index < 0 || sized == null || code[index].blocks.Count != 0) return code;

        // Only change the initial capacity. Preserve branches targeting the
        // constructor and all original traversal, threat and scoring instructions.
        code[index].opcode = OpCodes.Ldarg_1;
        code[index].operand = null;
        code.InsertRange(index + 1, new[] {
            new CodeInstruction(OpCodes.Ldarg_2),
            CodeInstruction.Call(typeof(TacticalPerformance), nameof(Capacity)),
            new CodeInstruction(OpCodes.Newobj, sized)
        });
        Log.Message("[HSK Raid Performance] Tactical AI search buffer sizing active.");
        return code;
    }

    private static int Capacity(float maxPath, int maxCells)
    {
        if (!(maxPath >= 1f) || maxCells < 1) return 0;
        // A move costs 1 (straight) or 1.41 (diagonal). An open region
        // covers roughly 2.83*r*r tiles. Cap speculative storage for large
        // radii and confined terrain. List.Add can still grow normally.
        int r = (int)Math.Min(19f, maxPath);
        return Math.Min(maxCells, Math.Min(1024, 3 * r * r + 2 * r + 1));
    }
}
