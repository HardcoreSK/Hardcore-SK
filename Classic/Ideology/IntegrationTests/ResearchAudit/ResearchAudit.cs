using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskResearchAudit;

// Диагностика только в одноразовой копии. Ни сохранений, ни новых Def.
[StaticConstructorOnStartup]
public static class Probe
{
    static readonly string Root = GenFilePaths.SaveDataFolderPath;
    static readonly string Mode = Environment.GetEnvironmentVariable("HSK_RESEARCH_AUDIT");
    static bool finished;
    static int frames;

    static Probe()
    {
        if ((Mode != "Bowl" && Mode != "Ordinary") || !File.Exists(Path.Combine(Root, "audit.request"))) return;
        var h = new Harmony("hsk.tests.research.audit");
        HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Probe), name);
        h.Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"), prefix: Hook(nameof(Seed)),
            postfix: Hook(nameof(Size)), transpiler: Mode == "Bowl" ? Hook(nameof(Choose)) : null);
        h.Patch(AccessTools.Method(typeof(Root_Play), "Update"), postfix: Hook(nameof(Update)));
    }

    static void Seed() { Rand.PushState(865433); }
    static void Size() { Find.GameInitData.mapSize = 175; Rand.PopState(); }
    static ScenarioDef Bowl() => DefDatabase<ScenarioDef>.GetNamed("HSKLS_SeventhBowl");

    static IEnumerable<CodeInstruction> Choose(IEnumerable<CodeInstruction> code)
    {
        var standard = AccessTools.Field(typeof(ScenarioDefOf), "Crashlanded");
        foreach (var i in code)
            yield return i.LoadsField(standard)
                ? CodeInstruction.Call(typeof(Probe), nameof(Bowl)).MoveLabelsFrom(i).MoveBlocksFrom(i) : i;
    }

    static void Update()
    {
        if (finished || Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null ||
            LongEventHandler.ShouldWaitForEvent || ++frames < 30) return;
        finished = true;
        Find.TickManager.Pause();
        try
        {
            Export();
            File.WriteAllText(Path.Combine(Root, "result.txt"), "DONE");
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(Root, "result.txt"), e.ToString()); }
    }

    static IEnumerable<T> List<T>(IEnumerable<T> src) => src ?? Enumerable.Empty<T>();
    static IEnumerable<object> Items(object src) => (src as IEnumerable)?.Cast<object>() ?? Enumerable.Empty<object>();
    static object Field(object obj, string name) => obj?.GetType().GetField(name,
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(obj);
    static string Clean(object obj) => (obj is Def d ? d.defName : Convert.ToString(obj, CultureInfo.InvariantCulture) ?? "")
        .Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
    static string Ids(IEnumerable src) => string.Join(",", Items(src).Where(x => x != null).Select(Clean).Distinct().OrderBy(x => x, StringComparer.Ordinal));
    static string Counts(IEnumerable<ThingDefCountClass> src) =>
        string.Join(",", List(src).Where(x => x?.thingDef != null).Select(x => x.thingDef.defName + "=" + x.count));
    static string Describe(object o) => o == null ? "" : o.GetType().FullName + "(" +
        string.Join(",", o.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(f => f.GetValue(o) != null).Select(f => f.Name + "=" +
                (f.GetValue(o) is IEnumerable seq && !(seq is string) ? Ids(seq) : Clean(f.GetValue(o))))) + ")";
    static StreamWriter Open(string name, string header)
    {
        var sw = new StreamWriter(Path.Combine(Root, name + ".tsv"));
        sw.WriteLine(header.Replace(' ', '\t'));
        return sw;
    }
    static void Row(StreamWriter sw, params object[] cells) => sw.WriteLine(string.Join("\t", cells.Select(Clean)));
    static string Pack(Def d) => d.modContentPack?.PackageId ?? "";
    static void Export()
    {
        var mods = LoadedModManager.RunningModsListForReading;
        File.WriteAllLines(Path.Combine(Root, "mods.txt"), mods.Select(m => m.PackageId));
        Type Optional(string name) => mods.SelectMany(m => m.assemblies.loadedAssemblies)
            .Select(a => a.GetType(name)).FirstOrDefault(t => t != null);
        var research = DefDatabase<ResearchProjectDef>.AllDefsListForReading;
        var before = research.ToDictionary(x => x, x => x.techLevel);
        var graph = Optional("ResearchTreeSK.ResearchGraph");
        if (graph != null) RuntimeHelpers.RunClassConstructor(graph.TypeHandle);
        var ce = Optional("CombatExtended.Controller");
        var settings = ce == null ? null : AccessTools.Field(ce, "settings")?.GetValue(null);
        using (var sw = Open("run", "mode scenario tick faction tech difficulty tree ammo generic"))
            Row(sw, Mode, Find.Scenario.name, Find.TickManager.TicksGame, Faction.OfPlayer.def,
                Faction.OfPlayer.def.techLevel, Find.Storyteller.difficultyDef, graph != null,
                Field(settings,"enableAmmoSystem"), Field(settings,"genericAmmo"));
        using (var sw = Open("research", "id label tier cost prereqs hidden bench facilities pack alternatives tags mods items analyzed techprints mechanitor knowledge points hideWhen isHidden finished effective preTree tab extensions apparent factor"))
        {
            foreach (var p in research)
            {
                var extensions = List(p.modExtensions);
                var alt = extensions.SelectMany(e => Items(Field(e, "requiredResearchBuildings")));
                var items = extensions.SelectMany(e => Items(Field(e,"requirements")))
                    .Where(i => Field(i,"researchItem") != null).Select(i => Clean(Field(i,"researchItem")) + "=" + Clean(Field(i,"count")));
                Row(sw, p, p.label, p.techLevel, p.baseCost, Ids(p.prerequisites), Ids(p.hiddenPrerequisites),
                    p.requiredResearchBuilding, Ids(p.requiredResearchFacilities), Pack(p), Ids(alt), Ids(p.tags),
                    string.Join("|", Items(Field(p,"researchMods")).Select(Describe)), Ids(items), Ids(p.requiredAnalyzed),
                    p.techprintCount, p.requiresMechanitor, p.knowledgeCategory, p.knowledgeCost, Describe(p.hideWhen),
                    p.IsHidden, p.IsFinished, p.Cost, before[p], p.tab, string.Join("|", extensions.Select(Describe)), p.CostApparent, p.CostFactor(Faction.OfPlayer.def.techLevel));
            }
        }
        using (var sw = Open("starts", "kind id tags projects techprints"))
        {
            foreach (var f in DefDatabase<FactionDef>.AllDefsListForReading)
                Row(sw, "FactionDef", f, Ids(f.startingResearchTags), Ids(research.Where(p =>
                    List(p.tags).Intersect(List(f.startingResearchTags)).Any())), Ids(f.startingTechprintsResearchTags));
            foreach (var m in DefDatabase<MemeDef>.AllDefsListForReading)
                Row(sw, "MemeDef", m, "", Ids(List(m.startingResearchProjects).Cast<object>().Concat(
                    List(m.modExtensions).SelectMany(e => Items(Field(e, "startingResearchProjects"))))), "");
        }
        var ammo = Optional("CombatExtended.AmmoSetDef");
        using (var sw = Open("ammo", "id pack similar mortar perShot ammo projectile"))
        {
            if (ammo != null)
                foreach (Def set in GenDefDatabase.GetAllDefsInDatabaseForDef(ammo))
                    foreach (var link in Items(Field(set,"ammoTypes")).DefaultIfEmpty())
                        Row(sw, set, Pack(set), Field(set,"similarTo"), Field(set,"isMortarAmmoSet"),
                            Field(set,"ammoConsumedPerShot"), Field(link,"ammo"), Field(link,"projectile"));
        }
        var turret = Optional("Vehicles.VehicleTurretDef");
        using (var sw = Open("turrets", "id pack sets resolved filter projectile"))
        {
            if (turret != null)
                foreach (Def t in GenDefDatabase.GetAllDefsInDatabaseForDef(turret))
                    Row(sw, t, Pack(t), Ids(List(t.modExtensions).Select(e => Field(e,"ammoSet"))),
                        Ids(List(t.modExtensions).Select(e => Field(e,"_ammoSet"))),
                        Ids((Field(t,"ammunition") as ThingFilter)?.AllowedThingDefs), Field(t,"projectile"));
        }
        using (var sw = Open("wild", "biome kind id corpse leather meat"))
        {
            foreach (var biome in DefDatabase<BiomeDef>.AllDefsListForReading)
            {
                foreach (var plant in biome.AllWildPlants)
                    Row(sw, biome, "plant", plant, "", "", "");
                foreach (var pawn in biome.AllWildAnimals)
                    Row(sw, biome, "animal", pawn.race, pawn.race?.race?.corpseDef,
                        pawn.race?.race?.leatherDef, pawn.race?.race?.meatDef);
            }
        }
        ExportProduction();
    }

    static void ExportProduction()
    {
        var things = DefDatabase<ThingDef>.AllDefsListForReading;
        var recipes = DefDatabase<RecipeDef>.AllDefsListForReading;
        var users = recipes.ToDictionary(x => x, x => new List<ThingDef>());
        using var builds = Open("things", "id label type category menu default blueprint isBlueprint tech cost stuff stuffCats pack tier skill buildingPrereqs links buildsAs sourceCats mineable yield scatter turret ammoSet components makerTech makerUsers actualCost actualStuff trade vehicleTurrets power butcher smelt");
        using var stations = Open("stations", "id declared all processes");
        using var plants = Open("plants", "id harvest yield sowable tags tech skill wild");
        foreach (BuildableDef d in things.Cast<BuildableDef>().Concat(DefDatabase<TerrainDef>.AllDefsListForReading))
        {
            var b = d as ThingDef;
            var m = b?.recipeMaker;
            var comps = List(b?.comps);
            Row(builds, d, d.label, d.GetType().Name, b?.category, d.designationCategory,
                d.canGenerateDefaultDesignator, d.blueprintDef, b?.IsBlueprint, Ids(d.researchPrerequisites), Counts(d.costList),
                d.costStuffCount, Ids(d.stuffCategories), Pack(d), b?.techLevel, d.constructionSkillPrerequisite,
                Ids(d.buildingPrerequisites), Ids(comps.OfType<CompProperties_AffectedByFacilities>().SelectMany(c => List(c.linkableFacilities))),
                b?.entityDefToBuild, Ids(b?.stuffProps?.categories), b?.building?.mineableThing, b?.building?.mineableYield,
                b?.building?.mineableScatterCommonality, b?.building?.turretGunDef, Ids(comps.Select(c => Field(c,"ammoSet"))),
                Ids(comps.Select(c => c.compClass?.FullName)), Ids(List(m?.researchPrerequisites).Append(m?.researchPrerequisite)),
                Ids(m?.recipeUsers), Counts(d.CostList), d.CostStuffCount, b?.tradeability,
                Ids(comps.SelectMany(c => Items(Field(c,"turrets"))).Select(t => Field(t,"def"))),
                Ids(comps.OfType<CompProperties_Power>().Select(c => c.PowerConsumption)),
                Counts(b?.butcherProducts), Counts(b?.smeltProducts));
            if (b?.plant != null)
                Row(plants, b, b.plant.harvestedThingDef, b.plant.harvestYield, b.plant.Sowable, Ids(b.plant.sowTags),
                    Ids(b.plant.sowResearchPrerequisites), b.plant.sowMinSkill, List(b.plant.wildBiomes).Any());
            if (b == null) continue;
            var all = b.AllRecipes;
            var processes = Items(Field(b, "Processes")).OfType<RecipeDef>().ToArray();
            if (all.Count > 0 || b.recipes?.Count > 0 || processes.Length > 0)
                Row(stations, b, Ids(b.recipes), Ids(all), Ids(processes));
            foreach (var recipe in all.Where(x => x != null)) users[recipe].Add(b);
        }
        using var rw = Open("recipes", "id label products tech users declared pack work skills single multiple allUsers type worker surgery adds removes body special processDays mech memes factions mixing valueGetter fixedFilter defaultFilter");
        using var iw = Open("ingredients", "id index count fixed possible defaults raw");
        foreach (var r in recipes)
        {
            Row(rw, r, r.label, Counts(r.products), Ids(List(r.researchPrerequisites).Append(r.researchPrerequisite)),
                Ids(users[r]), Ids(r.recipeUsers), Pack(r), r.workAmount,
                Ids(List(r.skillRequirements).Select(x => x.skill?.defName + "=" + x.minLevel)), r.researchPrerequisite,
                Ids(r.researchPrerequisites), Ids(r.AllRecipeUsers), r.GetType().FullName, r.workerClass, r.IsSurgery,
                r.addsHediff, r.removesHediff, Ids(r.appliedOnFixedBodyParts), Ids(r.specialProducts), Field(r, "processDays"),
                r.mechanitorOnlyRecipe, Ids(r.memePrerequisitesAny), Ids(r.factionPrerequisiteTags), r.allowMixingIngredients,
                Field(r,"ingredientValueGetterClass"), Ids(r.fixedIngredientFilter?.AllowedThingDefs), Ids(r.defaultIngredientFilter?.AllowedThingDefs));
            var bill = new Bill_Production { recipe = r, ingredientFilter = r.defaultIngredientFilter ?? r.fixedIngredientFilter };
            var fixedDefs = List(r.ingredients).Where(i => i.IsFixedIngredient).Select(i => i.FixedIngredient).ToHashSet();
            int idx = 0;
            foreach (var i in List(r.ingredients))
            {
                var raw = i.filter.AllowedThingDefs.Where(t => t != null).ToArray();
                var possible = raw.Where(t => fixedDefs.Contains(t) || r.fixedIngredientFilter.Allows(t));
                var defaults = possible.Where(t => bill.IsFixedOrAllowedIngredient(t));
                Row(iw, r, idx++, i.GetBaseCount(), i.IsFixedIngredient, Ids(possible), Ids(defaults), Ids(raw));
            }
        }
    }
}
