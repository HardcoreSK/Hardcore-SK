using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskToolPolicies;

// Read the assignments only on request. Tool roles describe work, not the
// colonist's skill or the contents of the current stockpile.
internal static class AssignedWork
{
    private static readonly Func<Pawn, WorkGiverDef, int[]> DailyPriorities = FindWorkTab();

    private static Func<Pawn, WorkGiverDef, int[]> FindWorkTab()
    {
        if (!ModsConfig.IsActive("fluffy.worktab")) return null;
        var type = AccessTools.TypeByName("WorkTab.Pawn_Extensions");
        var method = type == null ? null : AccessTools.Method(type, "GetPriorities",
            new[] { typeof(Pawn), typeof(WorkGiverDef) });
        return method?.CreateDelegate<Func<Pawn, WorkGiverDef, int[]>>();
    }

    // Work Tab splits parent work types. Check individual givers even when the
    // parent is enabled (e.g. sowing vs harvest, mining vs deep drilling).
    // Only the intended work of mixed stations is mapped, not incidental bills.
    private static readonly Dictionary<string, string[]> Givers = new()
    {
        ["Mining"] = new[] { "Mine", "QRY_MineQuarry", "DoBillsUseSaltMine", "SuperviseDrilling" },
        ["Drilling"] = new[] { "Drill" },
        ["Construction"] = new[] {
            "ConstructFinishFrames", "Repair", "FixBrokenDownBuilding", "Deconstruct",
            "DeconstructForBlueprint", "Uninstall", "BuildRoofs", "RemoveRoofs", "FillIn",
            "ConstructRemoveFloors", "ConstructRemoveFoundations", "WorkOnUpgrade",
            "RepairVehicle", "DisassembleVehicle", "RimatomicsConstruction", "UpgradeBuilding",
            "SolarWeb-Stratum-BuildCustomRoof", "SolarWeb-Stratum-RepairCustomRoof",
            "VVE_RestoreWreck", "VEF_Art_ConstructFinishFrames"
        },
        ["Smoothing"] = new[] { "ConstructSmoothFloors", "ConstructSmoothWalls", "SolarWeb-Stratum-SmoothRoof" },
        ["Woodcutting"] = new[] { "FellTrees" },
        ["Growing"] = new[] { "GrowerSow", "PlantSeed", "DoBillsRaiseNewQueen" },
        ["Harvesting"] = new[] { "GrowerHarvest", "PlantsCut", "GrowerClearZone" },
        ["Pruning"] = new[] { "PruneGauranlenTree" },
        ["Cooking"] = new[] { "DoBillsCook", "DoBillsCookCampfire", "DoBillsKitchenTable", "DoBillsBake",
            "DoBillsTableSeeds", "DoBillsGrindStone" },
        ["Butchery"] = new[] { "DoBillsButcherFlesh" },
        ["Cleaning"] = new[] { "CleanFilth", "CleanFilthIndoors",
            "SolarWeb-Stratum-CleanSkylights", "CleanOil" },
        ["Tending"] = new[] { "DoctorTendEmergency", "DoctorTendToHumanlikes", "DoctorTendToSelf",
            "DoctorTendToSelfEmergency", "DoctorTendToAnimals" },
        ["Surgery"] = new[] { "DoBillsMedicalHumanOperation", "DoBillsMedicalAnimalOperation" },
        ["Research"] = new[] { "Research", "LongRangeScan", "GroundPenetratingScan", "RimatomicsResearch",
            "RimatomicsSuperviseResearch", "StudyArchotechStructures", "StudyMechanoidTerraformer",
            "StudyAncientStargate", "CreateXenogerm" },
        ["Smithing"] = new[] { "DoBillsMakeWeapons", "DoBillsFabricationBench", "DoBillsAmmoBench",
            "DoBillsUseCraftingSpot", "DoBillsMetalCasting", "DoBillsWeaponCraftingWorkTable", "HSK_DoBillsBowyerTable", "DoBillsMakeWoodPlanks" },
        ["Smelting"] = new[] { "DoBillsSmelter", "DoBillsSmeltMetal_Hand", "DoBillsMetalCasting", "DoBillsKiln",
            "DoBillsMatterfab", "DoBillsMixconcrete", "DoBillsMakeGlass", "AM_DoBillsMachiningTable" },
        ["Stonecutting"] = new[] { "DoBillsStonecut", "DoBillsMachiningTable", "DoBillsMixconcrete" },
        ["Electronics"] = new[] { "DoBillsTableElectronics", "DoBillsTableSurrogates", "DoBillsConvert", "DoBillsFabricationBench" },
        ["GeneralLabor"] = new[] { "DoBillsMachiningTable", "DoBillsTableNuclear", "VVE_DoBillsGarageBench",
            "DoBillsSculpt", "DoBillsPaint", "CleanClearSnow", "CleanClearPollution" },
        ["MechanoidDisassembly"] = new[] { "AM_DoBillsMachiningTable" },
        ["Arrest"] = new[] { "ImprisonSlave" }
    };

    internal static bool CanRead(Pawn pawn) =>
        pawn != null && !pawn.Dead && pawn.RaceProps.Humanlike && pawn.IsColonist && pawn.workSettings?.EverWork == true;

    private static bool Enabled(Pawn pawn, WorkGiverDef giver)
    {
        if (giver?.workType == null || pawn.WorkTypeIsDisabled(giver.workType) ||
            pawn.WorkTagIsDisabled(giver.workTags)) return false;
        // A disabled subtask must stay disabled even when another task in the
        // group is active. The vanilla fallback has no per-giver scheduling.
        bool assigned = DailyPriorities != null
            ? DailyPriorities(pawn, giver).Any(value => value > 0)
            : pawn.workSettings.WorkIsActive(giver.workType);
        // ShouldSkip tests today's map targets, not whether this pawn can work.
        return assigned && giver.Worker.MissingRequiredCapacity(pawn) == null;
    }

    internal static HashSet<string> Read(Pawn pawn)
    {
        var result = new HashSet<string>();
        if (!CanRead(pawn)) return result;
        foreach (var role in ToolCatalog.Roles)
        {
            if (!Givers.TryGetValue(role, out var names)) continue;
            foreach (var name in names)
            {
                if (!Enabled(pawn, DefDatabase<WorkGiverDef>.GetNamedSilentFail(name))) continue;
                result.Add(role);
                break;
            }
        }
        return result;
    }
}
