using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskClassic;

// SeedsPlease f893d2618a counts every cell even when Nice Plants Menu
// rejects some of them, and checks already planted cells again in HasProblems.
[StaticConstructorOnStartup]
internal static class SeedWarnings
{
    static readonly Func<IntVec3, Map, ThingDef, bool, bool> Suitable;

    static SeedWarnings()
    {
        if (!ModsConfig.IsActive("andromeda.niceplantsmenu") || !ModsConfig.IsActive("notfood.seedsplease"))
            return;

        var record = AccessTools.TypeByName("NicePlantsMenu.PlantRecord");
        var utility = AccessTools.TypeByName("NicePlantsMenu.GrowUtility");
        if (record == null || utility == null) return;
        var check = AccessTools.Method(record, "CheckProblems");
        var hasProblems = AccessTools.PropertyGetter(record, "HasProblems");
        var valid = AccessTools.Method(utility, "IsCellGoodFor");
        if (check == null || hasProblems == null || valid == null) return;

        // Only replace the two matching integration callbacks. Keep the menu's
        // own growth, light and skill checks and other mods' patches intact.
        var countPatch = Integration(check, "NicePlantsMenu_CheckProblems_Patch");
        var flagPatch = Integration(hasProblems, "PlantRecord_HasProblems_Patch");
        if (countPatch == null || flagPatch == null) return;
        Suitable = AccessTools.MethodDelegate<Func<IntVec3, Map, ThingDef, bool, bool>>(valid);
        var harmony = new Harmony("hsk.classic.seedwarnings");
        harmony.Patch(check, postfix: new HarmonyMethod(typeof(SeedWarnings), nameof(CheckSeeds)));
        harmony.Patch(hasProblems, postfix: new HarmonyMethod(typeof(SeedWarnings), nameof(ShowWarnings)));
        harmony.Unpatch(check, countPatch);
        harmony.Unpatch(hasProblems, flagPatch);
    }

    static MethodInfo Integration(MethodBase original, string nested)
    {
        return Harmony.GetPatchInfo(original)?.Postfixes.Select(p => p.PatchMethod)
            .FirstOrDefault(m => m.DeclaringType?.FullName ==
                "SeedsPlease.Command_CheckProblems_NicePlantMenu+" + nested);
    }

    static void CheckSeeds(Map map, List<IPlantToGrowSettable> zones, ThingDef ___plant,
        int ___totalCells, ref string ___WarningLabel)
    {
        var seed = ___plant?.blueprintDef;
        if (___totalCells <= 0 || seed?.GetType().FullName != "SeedsPlease.SeedDef") return;
        int needed = ___totalCells;
        foreach (var zone in zones)
        {
            var bed = zone as Building_PlantGrower;
            var cells = bed != null ? bed.OccupiedRect().Cells : zone.Cells;
            foreach (var cell in cells)
                if (cell.GetPlant(map)?.def == ___plant && Suitable(cell, map, ___plant, bed != null))
                    needed--;
        }
        if (needed <= 0) return;
        int missing = needed;
        foreach (var stack in map.listerThings.ThingsOfDef(seed))
        {
            if (stack.Destroyed) continue;
            missing -= stack.stackCount;
            if (missing <= 0) return;
        }
        string message = "NicePlantsMenu_MissingSeeds".Translate(missing, needed);
        ___WarningLabel = string.IsNullOrEmpty(___WarningLabel) ? message : ___WarningLabel + "\n" + message;
    }

    static void ShowWarnings(ThingDef ___plant, string ___WarningLabel, ref bool __result)
    {
        if (!__result && ___plant?.blueprintDef?.GetType().FullName == "SeedsPlease.SeedDef")
            __result = !string.IsNullOrEmpty(___WarningLabel);
    }
}
