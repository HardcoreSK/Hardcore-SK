using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskClassic;

[StaticConstructorOnStartup]
internal static class DroidStyle
{
    static DroidStyle()
    {
        if (ModsConfig.IdeologyActive || !ModsConfig.IsActive("ChJees.Androids")) return;
        var template = AccessTools.Method("Androids.DroidUtility:MakeDroidTemplate");
        if (template != null)
            new Harmony("hsk.classic.droidstyle").Patch(template,
                transpiler: new HarmonyMethod(typeof(DroidStyle), nameof(SkipTattoos)));
    }

    // Only the droid template sets these Ideology-only properties without a DLC check.
    static IEnumerable<CodeInstruction> SkipTattoos(IEnumerable<CodeInstruction> instructions)
    {
        var body = AccessTools.PropertySetter(typeof(Pawn_StyleTracker), "BodyTattoo");
        var face = AccessTools.PropertySetter(typeof(Pawn_StyleTracker), "FaceTattoo");
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(body) || instruction.Calls(face))
            {
                // Discard the tattoo value and the tracker built by the original code.
                instruction.opcode = OpCodes.Pop;
                instruction.operand = null;
                yield return instruction;
                yield return new CodeInstruction(OpCodes.Pop);
            }
            else
                yield return instruction;
        }
    }
}
