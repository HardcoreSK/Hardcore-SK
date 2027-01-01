using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using RimWorld;
using Verse;

namespace HSK.RussianResearch;

[StaticConstructorOnStartup]
internal static class ResearchLabels
{
    // Размер записан отдельным суффиксом. Цифры в калибре, например 7,62×51,
    // и обозначения вариантов не участвуют в замене.
    private static readonly Regex Units = new(@"(?<![\d.,])\d+(?=\s*шт\.)", RegexOptions.IgnoreCase);
    private static readonly Regex Suffix = new(@"(?<=[\s(][хx×])\d+(?=\)?\.?\s*$)", RegexOptions.IgnoreCase);
    private static readonly Regex Quantity = new(@"\s*\(\d+\s*шт\.\)|\s+\(?[хx×]\d+\)?(?=\.?\s*$)", RegexOptions.IgnoreCase);

    static ResearchLabels()
    {
        if (LanguageDatabase.activeLanguage?.folderName?.StartsWith("Russian", StringComparison.OrdinalIgnoreCase) != true) return;
        LongEventHandler.ExecuteWhenFinished(Apply);
    }

    private static ResearchProjectDef Project(string id) => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id);
    private static ThingDef Thing(string id) => DefDatabase<ThingDef>.GetNamedSilentFail(id);

    private static void Append(ResearchProjectDef project, string line)
    {
        if (project == null || string.IsNullOrEmpty(project.description) || project.description.Contains(line)) return;
        int pos = project.description.IndexOf("\n\n<i>", StringComparison.Ordinal);
        project.description = project.description.Insert(pos < 0 ? project.description.Length : pos, " " + line);
    }

    internal static void Apply()
    {
        foreach (var r in DefDatabase<RecipeDef>.AllDefsListForReading)
        {
            if (r.products?.Count != 1 || r.products[0].thingDef?.GetType().FullName != "CombatExtended.AmmoDef") continue;
            bool variable = r.efficiencyStat != null || r.specialProducts?.Count > 0
                || (r.workTableEfficiencyStat != null && (r.workTableEfficiencyStat != StatDefOf.WorkTableEfficiencyFactor
                    || r.AllRecipeUsers.Any(t => t.category == ThingCategory.Building
                        && t.GetStatValueAbstract(r.workTableEfficiencyStat) != 1f)));
            string value = r.products[0].count.ToString();
            string Fix(string text)
            {
                if (string.IsNullOrEmpty(text)) return text;
                if (variable) return Quantity.Replace(text, "");
                return Suffix.Replace(Units.Replace(text, value), value);
            }
            string label = Fix(r.label);
            if (!variable && r.defName == "MakeAmmo_40x46mmGrenade_Tox" && !Units.IsMatch(label)) label += " (" + value + " шт.)";
            if (r.label != label) { r.label = label; r.ClearCachedData(); }
            r.description = Fix(r.description);
            r.jobString = Fix(r.jobString);
        }

        if (ModsConfig.IsActive("dubwise.dubsbadhygiene") && Thing("WoodFiredGenerator")?.researchPrerequisites?.Contains(Project("Electricity")) == true)
            Append(Project("Electricity"), "Паровой генератор требует подачи воды.");
        var food = Project("Food_C2");
        if (food != null && Thing("NutrientPasteDispenser")?.researchPrerequisites?.Contains(food) == true
            && Thing("Hopper")?.researchPrerequisites?.Contains(food) == true)
            Append(food, "Теперь можно установить дозатор питательной пасты и загрузочную воронку.");
        var exo = DefDatabase<RecipeDef>.GetNamedSilentFail("Make_CE_Apparel_ExoFrame");
        var bench = Thing("HyperTailoringBench");
        if (exo != null && bench?.AllRecipes.Contains(exo) == true && bench.researchPrerequisites?.Contains(Project("Apparel_D1")) == true)
            Append(Project("Apparel_D1"), "Для приводного экзокаркаса также нужны знания электроники.");
        if (!ModsConfig.BiotechActive) return;
        var field = typeof(ResearchProjectDef).GetField("researchMods", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
        foreach (var id in new[] { "Mechs_E1", "Mechs_E2" })
        {
            var p = Project(id);
            if (p == null || field?.GetValue(p) is not List<ResearchMod> effects) continue;
            foreach (var change in effects.OfType<SK.ResearchMod_IncreaseMechSkill>())
            {
                string roles = string.Join(", ", change.mechRaces.Select(t => t.label));
                Append(p, $"Рабочий навык до уровня {change.setLevelTo} получают следующие механоиды — {roles}.");
            }
        }
    }
}
