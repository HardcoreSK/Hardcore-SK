using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSKRaces;

// The 1.7 Ratkin bridge already skips the repeated CE save fields after
// Verse.Explosion.ExposeData. Extend its selector only for confirmed Rabbie
// shots. The same ammunition fired by other weapons must not opt in.
[StaticConstructorOnStartup]
internal static class RabbieExplosionSavePatch
{
    static RabbieExplosionSavePatch()
    {
        if (VersionControl.CurrentMajor != 1 || VersionControl.CurrentMinor != 7 ||
            !ModsConfig.IsActive("runnelatki.rabbieracemod") ||
            !ModsConfig.IsActive("hsk.local.ratkinbridge"))
            return;

        var bridge = AccessTools.TypeByName("NewRatkin.CombatExtended.RatkinExplosionSavePatch");
        var selector = bridge == null ? null : AccessTools.DeclaredMethod(bridge,
            "IsRatkinExplosion", new[] { typeof(ExplosionCE) });
        var detonate = AccessTools.DeclaredMethod(typeof(CompExplosiveCE), nameof(CompExplosiveCE.Explode));
        if (selector == null || !selector.IsStatic || selector.ReturnType != typeof(bool) || detonate == null)
        {
            Log.Warning("[HSK Races] Missing 1.7 Ratkin/CE explosion hooks. Rabbie explosion save support is disabled.");
            return;
        }

        var harmony = new Harmony("hsk.races.rabbie.explosionsave17");
        harmony.Patch(selector,
            postfix: new HarmonyMethod(typeof(RabbieExplosionSavePatch), nameof(AlsoRabbie)));
        harmony.Patch(detonate,
            prefix: new HarmonyMethod(typeof(RabbieExplosionSavePatch), nameof(BeforeImpact)),
            postfix: new HarmonyMethod(typeof(RabbieExplosionSavePatch), nameof(AfterImpact)));
    }

    private static bool Is(ThingDef def, string package, string name) =>
        def?.defName == name && string.Equals(def.modContentPack?.PackageIdPlayerFacing, package,
            StringComparison.OrdinalIgnoreCase);

    private static bool Launcher(ThingDef gun, ThingDef projectile) =>
        Is(gun, "runnelatki.rabbieracemod", "RB_F_AT") &&
        Is(projectile, "ceteam.combatextended", "Bullet_RPG7Grenade_HEAT");

    private static void AlsoRabbie(ExplosionCE __0, ref bool __result)
    {
        if (__result || __0 == null)
            return;
        __result = Launcher(__0.weapon, __0.projectile) ||
            (Is(__0.weapon, "runnelatki.rabbieracemod", "RB_F_AREC") &&
             Is(__0.projectile, "ceteam.combatextended", "Bullet_40x46mmGrenade_HE"));
    }

    // CE passes null for weapon on this projectile's secondary explosion.
    // Read equipmentDef while the projectile is alive, not from its instigator
    // reference, which is deliberately dropped after the projectile is destroyed.
    private static void BeforeImpact(CompExplosiveCE __instance, Map map, out HashSet<ExplosionCE> __state)
    {
        __state = null;
        if (map == null || __instance.parent is not ProjectileCE shell || !Launcher(shell.equipmentDef, shell.def))
            return;

        __state = new HashSet<ExplosionCE>(map.listerThings.ThingsOfDef(CE_ThingDefOf.ExplosionCE).OfType<ExplosionCE>());
    }

    private static void AfterImpact(CompExplosiveCE __instance, Map map, HashSet<ExplosionCE> __state)
    {
        if (__state == null || __instance.parent is not ProjectileCE shell)
            return;

        foreach (var e in map.listerThings.ThingsOfDef(CE_ThingDefOf.ExplosionCE).OfType<ExplosionCE>())
            if (e.weapon == null && e.projectile == shell.def && !__state.Contains(e))
                e.weapon = shell.equipmentDef;
    }
}
