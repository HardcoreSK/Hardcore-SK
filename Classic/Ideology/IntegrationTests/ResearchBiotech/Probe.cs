using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchBiotechQA;

// Только для отдельной игры. Для запуска требуется явный маркер в папке данных.
public sealed partial class Probe : GameComponent
{
    readonly string folder = GenFilePaths.SaveDataFolderPath;
    bool started;
    int failures;
    public Probe(Game game) { }

    static Map Map => Find.CurrentMap;
    static ThingDef Thing(string id) => DefDatabase<ThingDef>.GetNamed(id);
    static RecipeDef Recipe(string id) => DefDatabase<RecipeDef>.GetNamed(id);
    static ResearchProjectDef Project(string id) => DefDatabase<ResearchProjectDef>.GetNamed(id);
    static string Ids<T>(IEnumerable<T> defs) where T : Def =>
        defs == null ? "" : string.Join(",", defs.Select(x => x.defName).OrderBy(x => x, StringComparer.Ordinal));
    static IEnumerable<ResearchProjectDef> Gates(RecipeDef r)
    {
        if (r.researchPrerequisite != null) yield return r.researchPrerequisite;
        if (r.researchPrerequisites != null)
            foreach (var p in r.researchPrerequisites) yield return p;
    }

    void Record(string line) => File.AppendAllText(Path.Combine(folder, "proof.txt"), line + "\n");
    void Check(bool ok, string detail)
    {
        if (!ok) failures++;
        Record((ok ? "OK " : "FAIL ") + detail);
    }
    void Run(string section, Action test)
    {
        Record("## " + section);
        try { test(); }
        catch (Exception e) { Check(false, e.ToString()); }
    }
    void Dump()
    {
        var projects = DefDatabase<ResearchProjectDef>.AllDefs;
        File.WriteAllLines(Path.Combine(folder, "projects.tsv"),
            projects.Select(p => string.Join("\t", p.defName, p.baseCost, Ids(p.prerequisites), Ids(p.hiddenPrerequisites),
                p.requiredResearchBuilding?.defName, Ids(p.requiredResearchFacilities), Ids(p.requiredAnalyzed),
                p.requiresMechanitor, p.modContentPack?.PackageId, p.techLevel))
            .Prepend("id\tcost\tprereqs\thidden\tbench\tfacilities\tanalysis\tmechanitor\tpack\ttier"));
        var buildings = DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Building && !d.IsBlueprint && !d.IsFrame).ToArray();
        File.WriteAllLines(Path.Combine(folder, "stations.tsv"),
            buildings.Select(d => string.Join("\t", d.defName, Ids(d.researchPrerequisites), Ids(d.AllRecipes)))
                .Prepend("id\ttech\trecipes"));
        var users = buildings.SelectMany(d => d.AllRecipes.Select(r => (d,r))).ToLookup(x => x.r,x => x.d);
        File.WriteAllLines(Path.Combine(folder, "recipes.tsv"),
            DefDatabase<RecipeDef>.AllDefs.Select(r => string.Join("\t", r.defName, Ids(Gates(r)), Ids(users[r]),
                r.modContentPack?.PackageId,
                string.Join(",", r.products?.Select(x => x.thingDef.defName + "=" + x.count) ?? Array.Empty<string>()),
                string.Join(",", r.skillRequirements?.Select(x => x.skill.defName + "=" + x.minLevel) ?? Array.Empty<string>()),
                string.Join(";", r.ingredients?.Select(x => x.GetBaseCount() + ":" + Ids(x.filter.AllowedThingDefs)) ?? Array.Empty<string>()),
                Ids(r.fixedIngredientFilter?.AllowedThingDefs), r.workAmount, r.mechanitorOnlyRecipe))
                .Prepend("id\ttech\tusers\tpack\tproducts\tskills\tingredients\tfilter\twork\tmechanitor"));
    }

    partial void Test(string mode);
    public override void GameComponentUpdate()
    {
        if (started || Current.ProgramState != ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Map == null) return;
        started = true;
        var marker = Path.Combine(folder, "biotech-qa.txt");
        if (!File.Exists(marker)) return;
        var mode = File.ReadAllText(marker).Trim();
        if (mode != "control" && mode != "candidate" && mode != "without" && mode != "reload") return;
        Find.TickManager.Pause();
        Record("START " + mode);
        Run("Реестр", Dump);
        if (mode != "control") Run("Проверки", () => Test(mode));
        Record("DONE " + failures);
    }
}
