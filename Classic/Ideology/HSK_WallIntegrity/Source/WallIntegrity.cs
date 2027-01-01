using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace HSK.WallIntegrity
{
    [StaticConstructorOnStartup]
    internal static class Startup
    {
        static Startup()
        {
            new Harmony("hsk.local.wallintegrity").PatchAll(typeof(Startup).Assembly);
        }
    }

    // Only the incoming hit on a finished building. Never edit shared DamageDefs,
    // projectile verbs, CE's penetration calculations or damage to living targets.
    [HarmonyPatch(typeof(Building), nameof(Building.PreApplyDamage))]
    public static class WallHit
    {
        // Explicit ordinary combat blades. Several HSK knives ALSO use the
        // SurvivalTool class. Conversely the morningstar deals Stab damage.
        // Unknown weapons, utility knives, axes and breach tools fail open.
        private static readonly HashSet<string> Blades = new HashSet<string>(StringComparer.Ordinal)
        {
            "MeleeWeapon_Knife", "MeleeWeapon_Dagger", "MeleeWeapon_Schiv",
            "MeleeWeapon_Tanto", "MeleeWeapon_LongSeax", "MeleeWeapon_Machete",
            "MeleeWeapon_Gladius", "MeleeWeapon_LongSword", "MeleeWeapon_GreatSword",
            "MeleeWeapon_Katana", "MeleeWeapon_Scimitar", "MeleeWeapon_RuneSword",
            "MeleeWeapon_Ikwa", "MeleeWeapon_Spear", "MeleeWeapon_Glaive",
            "MeleeWeapon_Partisan", "MeleeWeapon_Halberd", "Vile_RimascusScimitar"
        };

        // Include HSK's ordinary walls/doors and Anty. Explicit IDs avoid
        // treating embrasures, garage gates, toilet partitions or furniture
        // as solid walls/doors merely because of their class or defName.
        private static readonly HashSet<string> Walls = new HashSet<string>(StringComparer.Ordinal)
        {
            "Wall", "ClutterSilverWall", "UtilityWall", "ClutterUWallLight",
            "AT_Wall", "AT_WallB"
        };

        private static readonly HashSet<string> Doors = new HashSet<string>(StringComparer.Ordinal)
        {
            "Door", "Autodoor", "OrnateDoor", "PrimitiveDoor", "MDoor",
            "CellDoor", "Blastdoor", "DoorGlass", "AutoDoorGlass",
            "AntyAutodoor", "AntyAutodoor_Medium", "AntyAutodoor_Large"
        };

        public static float Factor(ThingDef target, in DamageInfo hit)
        {
            // In both CE 1.7 and the stock melee verb, only the primary
            // DamageInfo carries the actual tool via SetTool. Secondary
            // effects, stray projectiles and scripted damage do not qualify.
            if (hit.Tool == null || hit.Weapon == null || hit.WeaponLinkedHediff != null ||
                !(hit.Instigator is Pawn pawn) || target == null || hit.Def == null)
                return 1f;

            bool door = Doors.Contains(target.defName);
            if (!door && !Walls.Contains(target.defName)) return 1f;

            RaceProperties race = pawn.def?.race;
            if (race == null || race.Insect || race.IsMechanoid ||
                (!race.Humanlike && !race.Animal)) return 1f;

            bool natural = hit.Weapon == pawn.def;
            string damage = hit.Def.defName;
            if (natural)
            {
                if (damage == "Blunt" && race.Humanlike)
                {
                    string group = hit.WeaponBodyPartGroup?.defName;
                    if (group == "LeftHand" || group == "RightHand")
                        return door ? 0.50f : 0.30f;
                    return 1f;
                }
                if (damage != "Bite" && damage != "Stab" && damage != "Cut" &&
                    damage != "Scratch") return 1f;
            }
            else
            {
                if ((damage != "Cut" && damage != "Stab") ||
                    !Blades.Contains(hit.Weapon.defName) || hit.Weapon.IsRangedWeapon)
                    return 1f;
            }
            return door ? 0.40f : 0.10f;
        }

        [HarmonyPrefix]
        private static void BeforeDamage(Building __instance, ref DamageInfo __0)
        {
            if (__0.Amount <= 0f || __0.Tool == null) return;
            float factor = Factor(__instance.def, in __0);
            if (factor != 1f) __0.SetAmount(__0.Amount * factor);
        }
    }
}
