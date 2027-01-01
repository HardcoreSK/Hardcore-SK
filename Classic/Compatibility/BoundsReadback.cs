using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace HskClassic;

internal static class BoundsReadback
{
    static Func<NativeArray<Color32>, Color[]> convert;

    public static void Install(Harmony harmony)
    {
        // Find the GPU callback by its signature, independent of closure numbering.
        var injector = AccessTools.TypeByName("CombatExtended.BoundsInjector");
        var callback = injector.GetNestedTypes(BindingFlags.NonPublic)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
            .Single(m => m.Name.StartsWith("<Inject>") &&
                m.GetParameters() is [{ ParameterType: var type }] && type == typeof(AsyncGPUReadbackRequest));
        harmony.Patch(callback, transpiler: new HarmonyMethod(typeof(BoundsReadback), nameof(ConvertAndRelease)));
    }

    static IEnumerable<CodeInstruction> ConvertAndRelease(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        int i = code.FindIndex(ins => ins.operand is MethodInfo m &&
            m.DeclaringType?.FullName == "CombatExtended.CE_Utility" && m.Name == "ConvertToColors");
        if (i < 1 || code[i - 1].operand is not MethodInfo read ||
            read.DeclaringType != typeof(AsyncGPUReadbackRequest) || read.Name != "GetData")
            throw new InvalidOperationException("CE texture readback changed");
        convert = ((MethodInfo)code[i].operand).CreateDelegate<Func<NativeArray<Color32>, Color[]>>();
        code[i].operand = AccessTools.Method(typeof(BoundsReadback), nameof(CopyColors));
        return code;
    }

    // On RimWorld 1.7 GetData creates an owned persistent copy. CE's cache
    // retains only the converted managed colors, so release the input here.
    static Color[] CopyColors(NativeArray<Color32> pixels)
    {
        try { return convert(pixels); }
        finally { pixels.Dispose(); }
    }
}
