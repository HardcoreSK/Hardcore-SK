using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskClassic;

public sealed class ClassicCompatibility : Mod
{
    public ClassicCompatibility(ModContentPack content) : base(content)
    {
        // The local pack uses the same Core SK and CE schema with every selected DLC set.
        bool local = ModsConfig.IsActive("hsk.custom.integration17");
        if (((ModsConfig.RoyaltyActive || ModsConfig.BiotechActive || ModsConfig.AnomalyActive) && !local) ||
            ModsConfig.OdysseyActive) return;

        var harmony = new Harmony("hsk.classic.compatibility");
        if (ModsConfig.IdeologyActive && ModsConfig.IsActive("erdelf.humanoidalienraces"))
        {
            SlaveryByRace.Install(harmony);
            CannibalismByRace.Install(harmony);
        }
        if (ModsConfig.IsActive("ceteam.combatextended"))
        {
            CoreRussian.Install(content, harmony);
            BoundsReadback.Install(harmony);
            var ancient = AccessTools.Method(typeof(ThingSetMaker_MapGen_AncientPodContents), "GenerateHalfEatenAncient_NewTemp");
            harmony.Patch(ancient, transpiler: Patch(nameof(GenerateOldBites)));
        }
        if (ModsConfig.IsActive("zacharyfoster.minerals"))
        {
            var rocks = AccessTools.Method("Minerals.Minerals_World_NaturalRockTypesIn_Patch:MakeRocksAccordingToBiome");
            harmony.Patch(rocks, postfix: Patch(nameof(FinishRockSelection)));
        }
        if (ModsConfig.IsActive("skyarkhangel.rimthemeslite"))
        {
            var background = AccessTools.Method("RimThemesLite.UI_BackgroundMain_Patch:Prefix");
            harmony.Patch(background, transpiler: Patch(nameof(UsePosterUntilFirstFrame)));
        }
        if (ModsConfig.IsActive("memegoddess.medicaltab"))
        {
            var medical = AccessTools.TypeByName("Fluffy.CapacityUtility").TypeInitializer;
            harmony.Patch(medical, transpiler: Patch(nameof(IndexCapacityTags)));
        }
    }

    static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(ClassicCompatibility), name);

    // Minerals seeds Rand before the first yield and restores it after the last.
    // Stratum (and any First/Take caller) may stop after the first rock.
    static void FinishRockSelection(ref IEnumerable<ThingDef> __result)
    {
        __result = __result.ToArray();
    }

    // These are pre-existing wounds on a generated ancient. There is no live
    // attacker or weapon from which CE could derive impact penetration.
    static DamageInfo OldWound(DamageInfo damage)
    {
        if (damage.Def == DamageDefOf.Bite)
            damage.SetIgnoreArmor(true);
        return damage;
    }

    static IEnumerable<CodeInstruction> GenerateOldBites(IEnumerable<CodeInstruction> instructions)
    {
        var takeDamage = AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(takeDamage))
                yield return CodeInstruction.Call(typeof(ClassicCompatibility), nameof(OldWound));
            yield return instruction;
        }
    }

    // VideoPlayer.Play can precede the first decoded texture. Reuse the theme's
    // normal poster path until the decoder has provided a usable frame.
    static IEnumerable<CodeInstruction> UsePosterUntilFirstFrame(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        int frame = code.FindIndex(i => i.operand is MethodInfo m && m.Name == "get_texture"
            && m.DeclaringType.Name == "VideoPlayer");
        int poster = frame - 1;
        while (poster >= 0 && code[poster].opcode != OpCodes.Ldc_I4_1) poster--;
        if (poster < 0 || code[poster + 1].opcode != OpCodes.Stloc_1)
            throw new InvalidOperationException("RimThemes poster branch changed");
        var fallback = generator.DefineLabel();
        var ready = generator.DefineLabel();
        code[poster].labels.Add(fallback);
        code[frame + 1].labels.Add(ready);
        code.InsertRange(frame + 1, new[] {
            new CodeInstruction(OpCodes.Dup),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UnityEngine.Object), "op_Implicit")),
            new CodeInstruction(OpCodes.Brtrue_S, ready),
            new CodeInstruction(OpCodes.Pop), // frame
            new CodeInstruction(OpCodes.Pop), // destination rectangle
            new CodeInstruction(OpCodes.Br, fallback)
        });
        return code;
    }

    // Medical Tab infers surgery recommendations from body tags. Damage
    // material and structural vitality tags have no associated capacity worker.
    static List<BodyPartTagDef> CapacityTags()
    {
        return DefDatabase<BodyPartTagDef>.AllDefsListForReading
            .Where(tag => tag.defName != "OutsideSquishy" && tag.defName != "ReactorSource")
            .ToList();
    }

    static IEnumerable<CodeInstruction> IndexCapacityTags(IEnumerable<CodeInstruction> instructions)
    {
        var all = AccessTools.PropertyGetter(typeof(DefDatabase<BodyPartTagDef>), "AllDefsListForReading");
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(all))
                instruction.operand = AccessTools.Method(typeof(ClassicCompatibility), nameof(CapacityTags));
            yield return instruction;
        }
    }
}
