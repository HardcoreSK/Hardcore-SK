using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.Outfitted;

internal readonly struct Rule
{
    internal static readonly string[] ItemStats =
    {
        "ArmorRating_Sharp", "ArmorRating_Blunt", "ArmorRating_Heat",
        "Insulation_Cold", "Insulation_Heat", "Mass", "WornBulk"
    };

    internal readonly StatDef Stat;
    internal readonly float Weight;
    private readonly float multiplier;
    private static readonly StatDef bulk = DefDatabase<StatDef>.GetNamedSilentFail("WornBulk");

    internal Rule(StatDef stat, float weight)
    {
        Stat = stat;
        Weight = weight;
        // Scale absolute units (CE mm, MPa, kg, bulk, degrees and cells/s) separately from fractions.
        float unit = stat.defName switch
        {
            "ArmorRating_Sharp" => 20f,
            "ArmorRating_Blunt" => 40f,
            "Insulation_Cold" or "Insulation_Heat" => 30f,
            "MechBandwidth" => 12f,
            "SurvivalToolCarryCapacity" => 2f,
            "CarryingCapacity" or "CarryWeight" or "Mass" => 35f,
            "CarryBulk" or "WornBulk" => 20f,
            "MoveSpeed" => 4f,
            _ => 1f
        };
        multiplier = 3f * weight * weight * weight / unit;
    }

    private float Offset(Apparel item)
    {
        float bonus = item.def.equippedStatOffsets.GetStatOffsetFromList(Stat);
        if (bonus == 0f || Stat.parts == null) return bonus;
        // Same offset transformations as StatWorker.StatOffsetFromGear, including HSK quality.
        // A shelf's lighting does not predict the wearer's working conditions.
        var request = StatRequest.For(item);
        foreach (var part in Stat.parts)
            if (part is not StatPart_Glow) part.TransformValue(request, ref bonus);
        return bonus;
    }

    internal float Contribution(Apparel item)
    {
        float value = Stat.defName switch
        {
            "ArmorRating_Sharp" or "ArmorRating_Blunt" or "ArmorRating_Heat"
                or "Mass" or "WornBulk" => item.GetStatValue(Stat),
            "Insulation_Cold" or "Insulation_Heat" => item.GetStatValue(Stat) + Offset(item),
            "CarryWeight" => Offset(item) - item.GetStatValue(StatDefOf.Mass),
            "CarryBulk" => Offset(item) - (bulk == null ? 0f : item.GetStatValue(bulk)),
            "ToxicEnvironmentResistance" => Math.Clamp(Offset(item), -1f, 1f),
            _ => Offset(item)
        };
        return value * multiplier;
    }
}

[HarmonyPatch(typeof(JobGiver_OptimizeApparel), nameof(JobGiver_OptimizeApparel.ApparelScoreRaw))]
internal static class Scoring
{
    // Add to the base score just after armor. Leave all early exits and later adjustments
    // (damage, taint, temperature, ideology, titles) in RimWorld's own method.
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var hitPoints = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.useHitPoints));
        int anchor = -1;
        for (int i = 3; i + 3 < code.Count; i++)
        {
            if (code[i - 3].opcode != OpCodes.Ldloc_0 || code[i - 2].opcode != OpCodes.Ldloc_1
                || code[i - 1].opcode != OpCodes.Add || code[i].opcode != OpCodes.Stloc_0
                || !code[i + 3].LoadsField(hitPoints)) continue;
            if (anchor >= 0) { anchor = -1; break; }
            anchor = i;
        }
        if (anchor < 0)
        {
            Log.Error("[HSK Outfitted] Unexpected ApparelScoreRaw code. Retaining stock scoring.");
            return code;
        }
        code.InsertRange(anchor, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_1),
            CodeInstruction.Call(typeof(Scoring), nameof(Adjust))
        });
        return code;
    }

    internal static float Adjust(float score, Pawn pawn, Apparel item)
    {
        if (score <= 0f || pawn?.outfits == null) return score;
        var rules = Weights.For(Weights.Assigned(pawn.outfits));
        if (rules.Length == 0) return score;
        float delta = 0f;
        foreach (var rule in rules)
        {
            try
            {
                float change = rule.Contribution(item);
                if (float.IsFinite(change)) delta += change;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[HSK Outfitted] Skipping {rule.Stat.defName} on {item.def.defName}: {ex}",
                              17632840 + rule.Stat.index);
            }
        }
        // Never invert vanilla multipliers or let a negative preference beat a hard exclusion.
        return Math.Max(score * 0.1f, score + Math.Clamp(delta, -8f, 8f));
    }
}
