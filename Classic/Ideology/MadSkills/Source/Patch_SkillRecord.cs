// Mad Skills 2.8.0 by Ratysz. GPL-3.0. HSK adaptation, 2026-12-27.
using HarmonyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace RTMadSkills
{
    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.Interval))]
    [HarmonyAfter("skyarkhangel.HSK")]
    internal static class Patch_SkillRecordInterval
    {
        // Leave SK's recent-practice check, skill curves and other interval work in place.
        // Adjust only the decay calls originating in Interval, never general Learn calls.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var learn = AccessTools.Method(typeof(SkillRecord), nameof(SkillRecord.Learn),
                new[] {typeof(float), typeof(bool), typeof(bool)});
            var apply = AccessTools.Method(typeof(Patch_SkillRecordInterval), nameof(Apply));
            bool found = false;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(learn))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = apply;
                    found = true;
                }
                yield return instruction;
            }
            if (!found) throw new InvalidOperationException("Mad Skills: missing SkillRecord.Interval decay call");
        }

        private static void Apply(SkillRecord skill, float xp, bool direct, bool ignoreLearnRate)
        {
            if (xp < 0f)
            {
                if (ModSettings.multiplier == 0f) return;
                xp *= ModSettings.multiplier;
                // The original method already applied the 0.5 Great Memory modifier.
                if (ModSettings.greatMemoryAltered && skill.Pawn.story.traits.HasTrait(TraitDefOf.GreatMemory))
                    xp *= 2f;
                if (ModSettings.tiered)
                {
                    float remaining = skill.xpSinceLastLevel - 0.1f * skill.XpRequiredForLevelUp;
                    if (remaining <= 0f) return;
                    xp = Math.Max(xp, -remaining);
                }
            }
            skill.Learn(xp, direct, ignoreLearnRate);
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.LearningSaturatedToday), MethodType.Getter)]
    [HarmonyAfter("skyarkhangel.HSK")]
    internal static class Patch_SkillRecordLearningSaturatedToday
    {
        private static void Postfix(SkillRecord __instance, ref bool __result)
        {
            if (!ModSettings.useSkillThresholds)
                __result = __instance.xpSinceMidnight > ModSettings.dailyXPSaturationThreshold;
        }
    }

    [HarmonyPatch(typeof(SkillRecord), nameof(SkillRecord.LearnRateFactor))]
    internal static class Patch_SkillRecordLearnRateFactor
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            bool saturated = false, patched = false;
            var getter = AccessTools.PropertyGetter(typeof(SkillRecord), nameof(SkillRecord.LearningSaturatedToday));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(getter)) saturated = true;
                if (saturated && !patched && instruction.opcode == OpCodes.Ldc_R4 && (float)instruction.operand == 0.2f)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.PropertyGetter(typeof(ModSettings), nameof(ModSettings.saturatedXPMultiplier));
                    patched = true;
                }
                yield return instruction;
            }
            if (!patched) throw new InvalidOperationException("Mad Skills: missing learning saturation factor");
        }
    }
}
