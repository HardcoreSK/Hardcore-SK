using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;
using HarmonyLib;

namespace ResearchJoint;
public static partial class Probe
{
    // Только текущая несохранённая колония. Проверяем каждое прямое требование отдельно.
    static void CheckWorkshops()
    {
        var field = AccessTools.Field(typeof(ResearchManager), "progress");
        var manager = Find.ResearchManager;
        var original = field.GetValue(manager);
        var progress = Projects.ToDictionary(p => p, p => p.Cost);
        var extra = AccessTools.Field(typeof(ResearchManager), "anomalyKnowledge");
        var knowledge = extra.GetValue(manager);
        var strange = Projects.ToDictionary(p => p, p => p.Cost);
        var tables = DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Building && d.AllRecipes != null && d.AllRecipes.Count != 0).ToArray();
        bool guarded = LoadedModManager.RunningModsListForReading.Any(m => m.PackageId.Equals("hsk.local.researchprogression", StringComparison.OrdinalIgnoreCase));
        var outcomes = new List<string>();
        var unknown = new List<string>();
        try
        {
            field.SetValue(manager, progress);
            extra.SetValue(manager, strange);
            foreach (var table in tables)
            {
                foreach (var recipe in table.AllRecipes.Distinct())
                {
                    var recipeProjects = new List<ResearchProjectDef>();
                    if (recipe.defName is "Make_Sling" or "MakeAmmo_SlingBall_Stone" or "MakeAmmo_Arrow_Stone" or "Make_MeleeWeapon_Club" or "Make_Bow_Short")
                        recipeProjects.Add(Project("HSK_BasicWeapons"));
                    else if (recipe.researchPrerequisite != null)
                        recipeProjects.Add(recipe.researchPrerequisite);
                    if (recipe.researchPrerequisites != null)
                        recipeProjects.AddRange(recipe.researchPrerequisites);
                    if (recipeProjects.Count == 0 || recipe.products.NullOrEmpty())
                        continue;
                    var benchProjects = table.researchPrerequisites ?? new List<ResearchProjectDef>();
                    Bill_Production order = guarded ? new Bill_Production(recipe)
                    {
                        repeatMode = BillRepeatModeDefOf.Forever
                    }

                    : null;
                    var criteria = recipeProjects.Concat(benchProjects).Distinct().ToList();
                    var failed = new List<string>();
                    foreach (var p in criteria)
                    {
                        var pool = p.baseCost > 0 ? progress : strange;
                        var backup = pool[p];
                        pool[p] = 0;
                        try
                        {
                            if (recipeProjects.Contains(p) && recipe.AvailableNow)
                                failed.Add("рецепт:" + p.defName);
                            if (guarded && recipeProjects.Contains(p) && order.ShouldDoNow())
                                failed.Add("заказ:" + p.defName);
                            if (benchProjects.Contains(p) && table.IsResearchFinished)
                                failed.Add("станок:" + p.defName);
                        }
                        finally
                        {
                            pool[p] = backup;
                        }
                    }

                    if (guarded && recipe.AvailableNow && !order.ShouldDoNow())
                        failed.Add("запрет готового заказа");
                    var result = Row(recipe.defName, table.defName, Join(recipeProjects), Join(benchProjects), recipe.AvailableNow, table.IsResearchFinished, string.Join(",", failed), recipe.Worker.GetType().Name, Join(recipe.memePrerequisitesAny));
                    outcomes.Add(result);
                    if (!recipe.AvailableNow || !table.IsResearchFinished || failed.Count != 0)
                        unknown.Add(result);
                }
            }

            CheckProducts();
        }
        finally
        {
            field.SetValue(manager, original);
            extra.SetValue(manager, knowledge);
        }

        Lines("workshops", outcomes);
        Lines("exceptions", unknown);
        S("Проверено пар рецепт/станок " + outcomes.Count + " отдельных условий или исключений " + unknown.Count);
    }
}
