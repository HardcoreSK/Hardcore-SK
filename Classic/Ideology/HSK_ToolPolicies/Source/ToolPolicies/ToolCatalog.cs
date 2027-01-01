using System;
using System.Collections.Generic;
using RimWorld;
using SurvivalToolsLite;
using Verse;

namespace HskToolPolicies;

internal static class ToolCatalog
{
    private sealed class Role
    {
        internal StatDef Primary;
        internal StatDef Secondary;
        internal readonly List<ThingDef> Tools = new();
    }

    private static readonly Dictionary<string, Role> ByName = new(StringComparer.Ordinal);
    private static readonly Dictionary<StatDef, StatPart_SurvivalTool> Parts = new();
    internal static readonly string[] Roles;

    static ToolCatalog()
    {
        var tools = new List<ThingDef>();
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            if (def.thingClass == typeof(SurvivalTool) &&
                def.GetModExtension<SurvivalToolProperties>()?.baseWorkStatFactors != null)
                tools.Add(def);

        var names = new List<string>();
        void Register(string name, string primary, string secondary = null)
        {
            var role = new Role { Primary = FindStat(primary), Secondary = FindStat(secondary) };
            if (role.Primary == null && role.Secondary == null) return;

            // Equipped offsets (e.g. SmithingSpeed on hammers) do not work in a backpack.
            foreach (var def in tools)
            {
                foreach (var factor in def.GetModExtension<SurvivalToolProperties>().baseWorkStatFactors)
                {
                    if (factor?.stat == null || factor.value <= 0 ||
                        (factor.stat != role.Primary && factor.stat != role.Secondary)) continue;
                    role.Tools.Add(def);
                    break;
                }
            }

            if (role.Tools.Count == 0) return;
            names.Add(name);
            ByName.Add(name, role);
        }

        Register("Mining", "MiningSpeed", "MiningYieldDigging");
        Register("Drilling", "DeepDrillingSpeed");
        Register("Construction", "ConstructionSpeed", "ConstructSuccessChance");
        Register("Smoothing", "SmoothingSpeed");
        Register("Woodcutting", "TreeFellingSpeed");
        Register("Growing", "PlantWorkSpeed");
        Register("Harvesting", "PlantHarvestingSpeed");
        Register("Pruning", "PruningSpeed");
        Register("Cooking", "CookSpeed");
        Register("Butchery", "ButcheryFleshSpeed", "ButcheryFleshEfficiency");
        Register("Cleaning", "CleaningSpeed");
        Register("Tending", "MedicalTendQuality", "MedicalTendSpeed");
        Register("Surgery", "MedicalSurgerySuccessChance", "MedicalOperationSpeed");
        Register("Research", "ResearchSpeed");
        Register("Smithing", "SmithingSpeed");
        Register("Smelting", "SmeltingSpeed");
        Register("Stonecutting", "StonecuttingSpeed");
        Register("Electronics", "ElectronicCraftingSpeed");
        Register("GeneralLabor", "GeneralLaborSpeed");
        Register("MechanoidDisassembly", "ButcheryMechanoidSpeed");
        Register("Arrest", "ArrestSuccessChance");
        Roles = names.ToArray();
    }

    private static StatDef FindStat(string name)
    {
        if (name == null) return null;
        var stat = DefDatabase<StatDef>.GetNamedSilentFail(name);
        if (stat?.parts == null) return null;
        foreach (var part in stat.parts)
            if (part is StatPart_SurvivalTool toolPart)
            {
                Parts[stat] = toolPart;
                return stat;
            }
        return null;
    }

    internal static string Label(string role) =>
        role != null && ByName.ContainsKey(role) ? ("HSK_ToolRole_" + role).Translate().ToString() : role ?? "";

    internal static IEnumerable<ThingDef> Candidates(string role) =>
        role != null && ByName.TryGetValue(role, out var entry) ? entry.Tools : Array.Empty<ThingDef>();

    internal static float Score(Pawn pawn, Thing thing, string role)
    {
        if (role == null || !ByName.TryGetValue(role, out var entry) ||
            thing is not SurvivalTool tool || tool.Destroyed || !entry.Tools.Contains(tool.def) ||
            pawn?.inventory == null || !SurvivalToolUtility.CanUseSurvivalTools(pawn)) return 0f;

        // STL calculates these per instance, including quality, material and ToolEffectivenessFactor.
        // Match its strict comparison against the live normal/hardcore no-tool multiplier.
        float primary = 0f, secondary = 0f;
        foreach (var factor in tool.WorkStatFactors)
        {
            var stat = factor.stat;
            if (stat == null || (stat != entry.Primary && stat != entry.Secondary) ||
                !(factor.value > Parts[stat].NoToolStatFactor) || stat.Worker.IsDisabledFor(pawn)) continue;

            if (stat == entry.Primary) primary = factor.value;
            else secondary = factor.value;
        }

        // Speed decides mining. Yield only separates otherwise comparable picks.
        return primary + secondary * 0.00001f;
    }
}
