// Mad Skills 2.8.0 by Ratysz. GPL-3.0. HSK adaptation, 2026-12-27.
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace RTMadSkills
{
    [HarmonyPatch(typeof(SkillUI), "GetSkillDescription")]
    [HarmonyAfter("skyarkhangel.HSK")]
    internal static class Patch_LearningSaturationUI
    {
        private static int Threshold(int original) => ModSettings.useSkillThresholds
            ? original : Convert.ToInt32(ModSettings.dailyXPSaturationThreshold);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int state = 0;
            foreach (var instruction in instructions)
            {
                // SK replaces vanilla's literal with GetThreshold(SkillRecord).
                if (state == 0 && (instruction.LoadsConstant(4000) ||
                    (instruction.operand is MethodInfo m && m.Name == "GetThreshold" &&
                     m.DeclaringType?.FullName == "SK.SkillDecayPatch")))
                {
                    state++;
                    yield return instruction;
                    yield return new CodeInstruction(OpCodes.Call,
                        AccessTools.Method(typeof(Patch_LearningSaturationUI), nameof(Threshold)));
                    continue;
                }
                if (state == 1 && instruction.opcode == OpCodes.Ldc_R4 && (float)instruction.operand == 0.2f)
                {
                    state++;
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.PropertyGetter(typeof(ModSettings), nameof(ModSettings.saturatedXPMultiplier));
                }
                yield return instruction;
            }
            if (state != 2) throw new InvalidOperationException("Mad Skills: missing skill tooltip threshold or factor");
        }
    }
}
