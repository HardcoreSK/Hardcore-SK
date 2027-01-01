using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NewRatkin.CombatExtended;

// Verse.Explosion in 1.7 already serializes the four fields that this CE build
// repeats. Two reads of "damagedThings" under the same Scribe parent corrupt
// reference registration when a game is loaded mid-explosion.
[StaticConstructorOnStartup]
internal static class RatkinExplosionSavePatch
{
    static RatkinExplosionSavePatch()
    {
        if (VersionControl.CurrentMajor != 1 || VersionControl.CurrentMinor != 7)
            return;

        var target = AccessTools.DeclaredMethod(typeof(ExplosionCE), nameof(Explosion.ExposeData));
        if (target == null)
            return;

        var harmony = new Harmony("hsk.ratkin.ce.explosionsave17");
        harmony.Patch(target,
            transpiler: new HarmonyMethod(typeof(RatkinExplosionSavePatch), nameof(Transpile)));

        var detonate = AccessTools.DeclaredMethod(typeof(CompExplosiveCE), nameof(CompExplosiveCE.Explode));
        if (detonate != null)
            harmony.Patch(detonate,
                prefix: new HarmonyMethod(typeof(RatkinExplosionSavePatch), nameof(BeforeCannon)),
                postfix: new HarmonyMethod(typeof(RatkinExplosionSavePatch), nameof(AfterCannon)));
    }

    private static bool IsRatkinSource(ThingDef def) =>
        string.Equals(def?.modContentPack?.PackageIdPlayerFacing, "solaris.ratkinracemod",
            StringComparison.OrdinalIgnoreCase);

    // The HSK catapult and Ratkin cannon share projectiles. CompExplosiveCE passes
    // null for weapon even when the carrier knows the gun. Restore attribution
    // only for a newly created explosion from a confirmed Ratkin cannon shot.
    private static void BeforeCannon(CompExplosiveCE __instance, Map map, out HashSet<ExplosionCE> __state)
    {
        __state = null;
        if (map == null || __instance.parent is not ProjectileCE shell ||
            shell.def.defName is not ("Stone_Ball" or "Explosive_Ball") ||
            !IsRatkinSource(shell.equipmentDef) || shell.equipmentDef.defName != "RK_Building_CannonTurret")
            return;

        __state = new HashSet<ExplosionCE>(map.listerThings.ThingsOfDef(CE_ThingDefOf.ExplosionCE).OfType<ExplosionCE>());
    }

    private static void AfterCannon(CompExplosiveCE __instance, Map map, HashSet<ExplosionCE> __state)
    {
        if (__state == null || __instance.parent is not ProjectileCE shell)
            return;

        foreach (var e in map.listerThings.ThingsOfDef(CE_ThingDefOf.ExplosionCE).OfType<ExplosionCE>())
            if (e.weapon == null && e.projectile == shell.def && !__state.Contains(e))
                e.weapon = shell.equipmentDef;
    }

    // Check after the base serializer. At that point Scribe_Defs has populated
    // both fields even in LoadingVars. A CE melee explosion can lack a projectile.
    private static bool IsRatkinExplosion(ExplosionCE explosion)
    {
        var projectile = explosion.projectile;
        if (IsRatkinSource(projectile) && projectile.defName is
            "RK_StrawberryBeer_Bullet" or "Bullet_BFR_HE" or "Bullet_BFR_AP")
            return true;

        var weapon = explosion.weapon;
        return IsRatkinSource(weapon) && weapon.defName is
            "RK_StrawberryBeer" or "RK_Weapon_BFR" or "RK_Weapon_Gunlance" or "RK_MagicWand" or "RK_Building_CannonTurret";
    }

    private static IEnumerable<CodeInstruction> Transpile(
        IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        var original = AccessTools.DeclaredMethod(typeof(Explosion), nameof(Explosion.ExposeData));
        int start = code.FindIndex(i => i.Calls(original)) + 1;
        if (start == 0)
            return code;

        // Only bypass the exact block of four repeated Look calls. Preserve
        // CE-specific data, post-load cleanup and all unrecognized CE versions.
        string[] fields = { "startTick", "cellsToAffect", "damagedThings", "addedCellsAffectedOnlyByDamage" };
        int end = start;
        foreach (var field in fields)
        {
            int begin = end;
            var owner = field == "startTick" ? typeof(Scribe_Values) : typeof(Scribe_Collections);
            while (end < code.Count && !(code[end].operand is MethodInfo m &&
                m.DeclaringType == owner && m.Name == "Look"))
                end++;
            if (end == code.Count)
                return code;

            var block = code.GetRange(begin, ++end - begin);
            if (block.Count(i => i.opcode == OpCodes.Ldstr) != 1 ||
                !block.Any(i => i.LoadsConstant(field)) ||
                !block.Any(i => i.opcode == OpCodes.Ldflda && i.operand is FieldInfo f &&
                    f.DeclaringType == typeof(Explosion) && f.Name == field) ||
                block.Any(i => i.blocks.Count > 0 || i.labels.Count > 0))
                return code;
        }
        if (end == code.Count)
            return code;

        var done = generator.DefineLabel();
        code[end].labels.Add(done);
        code.InsertRange(start, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            CodeInstruction.Call(typeof(RatkinExplosionSavePatch), nameof(IsRatkinExplosion)),
            new CodeInstruction(OpCodes.Brtrue, done)
        });
        return code;
    }
}
