using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Verse;

namespace HskLocal;

// These translations live in shared Russian folders, while their targets are
// contributed by conditional XML or expansion-specific mod folders.
internal static class DlcLanguage
{
    private static readonly Dictionary<(string type, string file), HashSet<string>> optional = new();

    public static void Install()
    {
        if (ModsConfig.IdeologyActive && ModsConfig.BiotechActive) return;
        if (!ModsConfig.BiotechActive)
        {
            Require("ThingDef", "Buildings_Furniture_SK.xml", "TribalCrib");
            Require("DesignationSubCategoryDef", "SubCategories.xml", "SubCategory_KidsBeds");
        }
        if (!ModsConfig.IdeologyActive)
        {
            RegisterIdeology();
        }
        new Harmony("hsk.custom.dlclanguage").Patch(
            AccessTools.Method(typeof(DefInjectionPackage), nameof(DefInjectionPackage.InjectIntoDefs)),
            prefix: new HarmonyMethod(typeof(DlcLanguage), nameof(SelectRussian)));
    }

    private static void Require(string type, string file, params string[] defNames)
    {
        if (!optional.TryGetValue((type, file), out var group))
            optional[(type, file)] = group = new HashSet<string>(StringComparer.Ordinal);
        group.UnionWith(defNames);
    }

    private static void SelectRussian(DefInjectionPackage __instance, bool errorOnDefNotFound)
    {
        if (LanguageDatabase.activeLanguage?.LegacyFolderName != "Russian") return;
        string type = __instance.defType.Name;
        var entries = __instance.injections;
        // Royalty has fixed TKeys. Resolve those before the first injection,
        // including the keys that would otherwise write to a different letter.
        if (type == "QuestScriptDef" && ModsConfig.RoyaltyActive && !errorOnDefNotFound)
        {
            foreach (var pair in entries.ToArray())
            {
                string key = pair.Key;
                string adjusted = QuestPath(pair.Value.fileSource, key);
                if (adjusted == key) continue;
                if (adjusted != null)
                {
                    if (entries.ContainsKey(adjusted))
                        throw new InvalidOperationException("Duplicate Royalty translation path " + adjusted);
                    pair.Value.path = adjusted;
                    entries.Add(adjusted, pair.Value);
                }
                entries.Remove(key);
            }
        }
        if (type == "HediffDef" && ModsConfig.AnomalyActive && !ModsConfig.IdeologyActive)
        {
            // The sixth report is for the Ideology-only MeditatePray job.
            const string report = "CubeInterest.reportStringOverrides.5.reportString";
            if (entries.TryGetValue(report, out var item) && item.fileSource == "Hediffs_Global_Misc.xml")
                entries.Remove(report);
        }

        // Wait for generated defs. If a separate mod supplies the same target,
        // keep its translation and let Verse check all of its fields normally.
        if (!errorOnDefNotFound) return;
        var unused = new List<string>();
        foreach (var pair in entries)
        {
            var row = pair.Value;
            if (row.injected || !optional.TryGetValue((type, row.fileSource), out var names)) continue;
            string id = row.DefName;
            if (names.Contains(id) && GenDefDatabase.GetDefSilentFail(__instance.defType, id, false) == null)
                unused.Add(pair.Key);
        }
        foreach (string key in unused) entries.Remove(key);
    }

    // In 1.7.5041 TKeySystem uses full-expansion indices even after MayRequire
    // removes a root node. Only the index of the first list changes.
    private static string QuestPath(string file, string key)
    {
        int dot = key.IndexOf('.');
        if (dot < 1) return key;
        string id = key.Substring(0, dot);
        int omitted = (file, id) switch
        {
            ("Script_Intro_Wimp.xml", "Intro_Wimp") when !ModsConfig.BiotechActive => 18,
            ("Script_EndGame_RoyalAscent.xml", "EndGame_RoyalAscent") when !ModsConfig.BiotechActive => 32,
            ("Script_Hospitality_Worker.xml", "Hospitality_Util_Worker") when !ModsConfig.BiotechActive => 32,
            ("Scripts_JoinerThreat.xml", "ThreatReward_Infestation_Joiner" or
                "ThreatReward_SiteThreat_Joiner") when !ModsConfig.IdeologyActive => 3,
            ("Scripts_JoinerThreat.xml", "ThreatReward_Manhunters_Joiner" or
                "ThreatReward_MysteryThreat_Joiner") when !ModsConfig.IdeologyActive => 4,
            ("Scripts_JoinerThreat.xml", "ThreatReward_RaidMultiFaction_Joiner") when !ModsConfig.IdeologyActive => 5,
            _ => -1
        };
        if (omitted < 0) return key;
        if (omitted == 18 || omitted == 32)
        {
            string signal = omitted == 18 ? "askerXenogermAbsorbed" : "lodgersXenogermAbsorbed";
            string letter = id + ".root.nodes." + signal + ".node.nodes.Letter.";
            if (key == letter + "label.slateRef" || key == letter + "text.slateRef") return null;
        }
        if (!TKeySystem.TryGetNormalizedPath(key, out string path)) return key;
        string[] fields = path.Split('.');
        if (fields.Length < 5 || fields[0] != id || fields[1] != "root" || fields[2] != "nodes" ||
            !int.TryParse(fields[3], out int index) || index <= omitted) return key;
        fields[3] = (index - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return string.Join(".", fields);
    }

    private static void RegisterIdeology()
    {
        Require("DesignationSubCategoryDef", "HSK_17.xml", "SubCategory_FloorsIdeology", "SubCategory_Reliquary",
            "SubCategory_SlabsIdeology");
        Require("DesignationSubCategoryDef", "SubCategories.xml", "SubCategory_DarkLamps");
        Require("HistoryEventDef", "Precepts_AlienCannibalism.xml", "HAR_AteAlienMeat", "HAR_AteNonAlienFood",
            "HAR_ButcheredAlien");
        Require("HistoryEventDef", "Precepts_AlienDating.xml", "HAR_AlienDating_BeginRomance",
            "HAR_AlienDating_Dating", "HAR_AlienDating_SharedBed");
        Require("HistoryEventDef", "Precepts_AlienSlavery.xml", "HAR_Alien_EnslavedPrisoner",
            "HAR_Alien_EnslavedPrisonerNotPreviouslyEnslaved", "HAR_Alien_SoldSlave");
        Require("HistoryEventDef", "VR1_Precepts_BoardingVehicles.xml", "VF_BoardAirVehicle",
            "VF_BoardLandVehicle", "VF_BoardSeaVehicle", "VF_BoardUniversalVehicle", "VF_BoardedAirVehicle",
            "VF_BoardedLandVehicle", "VF_BoardedSeaVehicle", "VF_BoardedUniversalVehicle");
        Require("IssueDef", "Precepts_AlienCannibalism.xml", "HAR_EatingAliens");
        Require("IssueDef", "Precepts_AlienDating.xml", "HAR_AlienDating");
        Require("IssueDef", "Precepts_AlienRaces.xml", "HAR_AlienRaces");
        Require("IssueDef", "Precepts_AlienSlavery.xml", "HAR_AlienSlavery");
        Require("IssueDef", "VR2_Precepts_Acceleration.xml", "VVE_Acceleration");
        Require("IssueDef", "VR2_Precepts_Driving.xml", "VVE_Driving");
        Require("IssueDef", "VR2_Precepts_Flying.xml", "VVE_Flying");
        Require("IssueDef", "VR2_Precepts_FuelEfficiency.xml", "VVE_FuelEfficiency");
        Require("IssueDef", "VR2_Precepts_ImpactDamage.xml", "VVE_ImpactDamage");
        Require("IssueDef", "VR2_Precepts_MaxSpeed.xml", "VVE_MaxSpeed");
        Require("IssueDef", "VR2_Precepts_Sailing.xml", "VVE_Sailing");
        Require("IssueDef", "VR2_Precepts_VehicleRepairs.xml", "VVE_VehicleRepairs");
        Require("MemeDef", "Memes_Misc.xml", "HAR_Xenophilia", "HAR_Xenophobia");
        Require("MemeDef", "VR2_Memes_Misc.xml", "VVE_Nauticals", "VVE_Roadragers", "VVE_Skyseekers",
            "VVE_Travelers");
        Require("PreceptDef", "Precepts_AlienCannibalism.xml", "HAR_EatingAliens_Abhorrent",
            "HAR_EatingAliens_Acceptable", "HAR_EatingAliens_Disapproved", "HAR_EatingAliens_Preferred",
            "HAR_EatingAliens_RequiredStrong");
        Require("PreceptDef", "Precepts_AlienDating.xml", "HAR_AlienDating_Acceptable",
            "HAR_AlienDating_Honorable", "HAR_AlienDating_Horrible", "HAR_AlienDating_Preferred",
            "HAR_AlienDating_Prohibited");
        Require("PreceptDef", "Precepts_AlienRaces.xml", "HAR_AlienRaces_Abhorrent", "HAR_AlienRaces_Exalted",
            "HAR_AlienRaces_Horrible", "HAR_AlienRaces_Respected", "HAR_AlienRaces_Standard");
        Require("PreceptDef", "Precepts_AlienSlavery.xml", "HAR_AlienSlavery_Abhorrent",
            "HAR_AlienSlavery_Acceptable", "HAR_AlienSlavery_Disapproved", "HAR_AlienSlavery_Honorable",
            "HAR_AlienSlavery_Horrible");
        Require("PreceptDef", "VR2_Precepts_Acceleration.xml", "VVE_Acceleration_High",
            "VVE_Acceleration_Standard", "VVE_Acceleration_SundayDriver");
        Require("PreceptDef", "VR2_Precepts_Driving.xml", "VVE_Driving_Allowed", "VVE_Driving_Approved",
            "VVE_Driving_Forbidden", "VVE_Driving_Horrible", "VVE_Driving_Required");
        Require("PreceptDef", "VR2_Precepts_Flying.xml", "VVE_Flying_Allowed", "VVE_Flying_Approved",
            "VVE_Flying_Forbidden", "VVE_Flying_Horrible", "VVE_Flying_Required");
        Require("PreceptDef", "VR2_Precepts_FuelEfficiency.xml", "VVE_FuelEfficiency_Efficient",
            "VVE_FuelEfficiency_Inefficient", "VVE_FuelEfficiency_Standard");
        Require("PreceptDef", "VR2_Precepts_ImpactDamage.xml", "VVE_ImpactDamage_High");
        Require("PreceptDef", "VR2_Precepts_MaxSpeed.xml", "VVE_MaxSpeed_Increased");
        Require("PreceptDef", "VR2_Precepts_Sailing.xml", "VVE_Sailing_Allowed", "VVE_Sailing_Approved",
            "VVE_Sailing_Forbidden", "VVE_Sailing_Horrible", "VVE_Sailing_Required");
        Require("PreceptDef", "VR2_Precepts_SmallSpaces.xml", "VVE_SmallSpaces_Horrible");
        Require("PreceptDef", "VR2_Precepts_VehicleRepairs.xml", "VVE_VehicleRepairs_Fast",
            "VVE_VehicleRepairs_Slow", "VVE_VehicleRepairs_Standard");
        Require("RecipeDef", "HSK_Fungoponics.xml", "HSK_MycGrowNutri", "HSK_MycPrepareNutri");
        Require("RecipeDef", "Recipes_Plants_CoreSK.xml", "ExtractSeed_Nutrifungus");
        Require("ResearchProjectDef", "HSK_Research.xml", "PEMC_BioWeapons");
        Require("SeedDef", "Items_Seeds_CoreSK.xml", "Seed_Fibercorn", "Seed_Nutrifungus");
        Require("TerrainDef", "Terrain_Floors_HMC.xml", "HMC_IronWoodTotemicFloor");
        Require("ThingDef", "Buildings_Furniture.xml", "DarklightBrazier");
        Require("ThingDef", "HSK_Cribs.xml", "HSK_Crib_Slab");
        Require("ThingDef", "HSK_Fungoponics.xml", "HSK_SpawnNutri");
        Require("ThingDef", "HSK_Research.xml", "Pew");
        Require("ThoughtDef", "IdeologyDating.xml", "HSK_AlienDating_Partner");
        Require("ThoughtDef", "IdeologyMeatWitness.xml", "HSK_AteHumanMeat_Know_Abhorrent",
            "HSK_AteHumanMeat_Know_Disapproved", "HSK_AteHumanMeat_Know_Horrible");
        Require("ThoughtDef", "Precepts_AlienCannibalism.xml", "HAR_AteAlienMeat_Abhorrent",
            "HAR_AteAlienMeat_Disapproved", "HAR_AteAlienMeat_Know_Abhorrent", "HAR_AteAlienMeat_Know_Disapproved",
            "HAR_AteAlienMeat_Preferred", "HAR_AteAlienMeat_RequiredStrong", "HAR_AteNonAlienFood_Horrible",
            "HAR_AteNonAlienFood_Know_Horrible", "HAR_ButcheredAlien_Abhorrent", "HAR_ButcheredAlien_Disapproved",
            "HAR_ButcheredAlien_Know_Abhorrent", "HAR_ButcheredAlien_Know_Abhorrent_Opinion",
            "HAR_ButcheredAlien_Know_Disapproved", "HAR_ButcheredAlien_Know_Disapproved_Opinion",
            "HAR_NoRecentAlienMeat_Preferred", "HAR_NoRecentAlienMeat_RequiredStrong");
        Require("ThoughtDef", "Precepts_AlienDating.xml", "HAR_AlienDating_Horrible",
            "HAR_AlienDating_Know_Honorable", "HAR_AlienDating_Know_Horrible");
        Require("ThoughtDef", "Precepts_AlienRaces.xml", "HAR_AlienRaces_Abhorrent",
            "HAR_AlienRaces_Abhorrent_Social", "HAR_AlienRaces_Exalted", "HAR_AlienRaces_Exalted_Social",
            "HAR_AlienRaces_Horrible_Social", "HAR_AlienRaces_Respected_Social");
        Require("ThoughtDef", "Precepts_AlienSlavery.xml", "HAR_Alien_EnslavedPrisoner_Disapproved",
            "HAR_Alien_EnslavedPrisoner_Honorable", "HAR_Alien_EnslavedPrisoner_Horrible",
            "HAR_Alien_EnslavedPrisoner_Know_Abhorrent", "HAR_Alien_EnslavedPrisoner_Know_Disapproved",
            "HAR_Alien_EnslavedPrisoner_Know_Disapproved_Mood", "HAR_Alien_EnslavedPrisoner_Know_Honorable",
            "HAR_Alien_EnslavedPrisoner_Know_Honorable_Mood", "HAR_Alien_EnslavedPrisoner_Know_Horrible",
            "HAR_Alien_EnslavedPrisoner_Know_Horrible_Mood", "HAR_Alien_Slavery_Abhorrent_SlavesInColony",
            "HAR_Alien_Slavery_Disapproved_SlavesInColony", "HAR_Alien_Slavery_Honorable_NoSlavesInColony",
            "HAR_Alien_Slavery_Honorable_SlavesInColony", "HAR_Alien_Slavery_Horrible_SlavesInColony",
            "HAR_Alien_SoldSlave_Disapproved", "HAR_Alien_SoldSlave_Honorable", "HAR_Alien_SoldSlave_Horrible",
            "HAR_Alien_SoldSlave_Know_Abhorrent", "HAR_Alien_SoldSlave_Know_Abhorrent_Mood",
            "HAR_Alien_SoldSlave_Know_Disapproved", "HAR_Alien_SoldSlave_Know_Disapproved_Mood",
            "HAR_Alien_SoldSlave_Know_Honorable", "HAR_Alien_SoldSlave_Know_Honorable_Mood",
            "HAR_Alien_SoldSlave_Know_Horrible", "HAR_Alien_SoldSlave_Know_Horrible_Mood");
        Require("ThoughtDef", "VR2_Precepts_Driving.xml", "VVE_Driving_Approved", "VVE_Driving_Horrible",
            "VVE_Driving_Required");
        Require("ThoughtDef", "VR2_Precepts_Flying.xml", "VVE_Flying_Approved", "VVE_Flying_Horrible",
            "VVE_Flying_Required");
        Require("ThoughtDef", "VR2_Precepts_Sailing.xml", "VVE_Sailing_Approved", "VVE_Sailing_Horrible",
            "VVE_Sailing_Required");
        Require("ThoughtDef", "VR2_Thoughts_Situation_Needs.xml", "VVE_NeedRoomSize_Horrible");
    }
}
