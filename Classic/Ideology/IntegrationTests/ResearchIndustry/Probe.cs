using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchIndustry;

// Только для -quicktest в отдельной копии игры, не включать в поставку.
[StaticConstructorOnStartup]
public static class Start
{
    internal static readonly string Dir = GenFilePaths.SaveDataFolderPath;
    internal static readonly string Mode;

    static Start()
    {
        string flag = Path.Combine(Dir, "IndustryLab.txt");
        if (!GenCommandLine.CommandLineArgPassed("quicktest") || !File.Exists(flag)) return;
        Mode = File.ReadAllText(flag).Trim();
        if (Mode != "control" && Mode != "candidate") return;
        Probe.Log("BOOT " + Mode);
        new Harmony("hsk.tests.researchindustry").Patch(
            AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"),
            prefix: new HarmonyMethod(typeof(Start), nameof(Seed)),
            postfix: new HarmonyMethod(typeof(Start), nameof(Size)),
            transpiler: new HarmonyMethod(typeof(Start), nameof(SelectTribe)));
    }

    static void Seed() => Rand.PushState(865433);
    static void Size() { Find.GameInitData.mapSize = 175; Rand.PopState(); }
    static ScenarioDef Tribe() => DefDatabase<ScenarioDef>.GetNamed("LostTribe");
    static IEnumerable<CodeInstruction> SelectTribe(IEnumerable<CodeInstruction> code)
    {
        var standard = AccessTools.Field(typeof(ScenarioDefOf), "Crashlanded");
        foreach (var instruction in code)
            yield return instruction.LoadsField(standard)
                ? CodeInstruction.Call(typeof(Start), nameof(Tribe)).MoveLabelsFrom(instruction)
                : instruction;
    }
}

public partial class Probe : GameComponent
{
    public Probe(Game game) { }
    static int stage;
    int frames;
    bool retired;
    static Map Map => Find.CurrentMap;
    internal static void Log(string value) => File.AppendAllText(Path.Combine(Start.Dir, "proof.txt"), value + "\n");
    static void Check(bool ok, string message) => Log((ok ? "PASS " : "FAIL ") + message);
    static ThingDef T(string id) => ThingDef.Named(id);
    static RecipeDef R(string id) => DefDatabase<RecipeDef>.GetNamed(id);
    static ResearchProjectDef P(string id) => DefDatabase<ResearchProjectDef>.GetNamed(id);
    static string Ids(IEnumerable<Def> defs) => defs == null ? "" : string.Join(",", defs.Select(d => d.defName).Distinct());
    static string Counts(IEnumerable<ThingDefCountClass> defs) => defs == null ? "" :
        string.Join(",", defs.Select(d => d.thingDef.defName + "=" + d.count));
    static string Req(RecipeDef rec) => Ids((rec.researchPrerequisites ?? new List<ResearchProjectDef>())
        .Concat(new[]{rec.researchPrerequisite}).Where(x => x != null));

    static void Dump()
    {
        var buildings = DefDatabase<ThingDef>.AllDefs.Where(d => d.category == ThingCategory.Building).ToList();
        var reverse = buildings.SelectMany(b => (b.AllRecipes ?? new List<RecipeDef>()).Select(r => (b,r))).ToLookup(e => e.r, e => e.b);
        void Write(string file, string header, IEnumerable<string> lines) =>
            File.WriteAllLines(Path.Combine(Start.Dir, file + ".tsv"), lines.Prepend(header));
        Write("research", "id\tprereqs\thidden\tbench\tfacilities\tcost\tpack", DefDatabase<ResearchProjectDef>.AllDefs.Select(
            p => string.Join("\t", p.defName, Ids(p.prerequisites), Ids(p.hiddenPrerequisites), p.requiredResearchBuilding?.defName,
                Ids(p.requiredResearchFacilities), p.baseCost, p.modContentPack?.PackageId)));
        Write("things", "id\ttech\tcost\tstuff\tpack\tcategory\ttype", DefDatabase<ThingDef>.AllDefs.Select(
            b => string.Join("\t", b.defName, Ids(b.researchPrerequisites), Counts(b.costList), b.costStuffCount, b.modContentPack?.PackageId, b.category, b.thingClass)));
        Write("recipes", "id\tproducts\ttech\tusers\tdeclared\tpack\tskills\tinputs", DefDatabase<RecipeDef>.AllDefs.Where(r => reverse.Contains(r)).Select(
            r => string.Join("\t", r.defName, Counts(r.products), Req(r), Ids(reverse[r]), Ids(r.recipeUsers), r.modContentPack?.PackageId,
                string.Join(",", r.skillRequirements?.Select(x => x.skill.defName + "=" + x.minLevel) ?? Array.Empty<string>()),
                string.Join(";",r.ingredients.Select(i => i.GetBaseCount() + ":" + Ids(i.filter.AllowedThingDefs.OrderBy(d => d.defName)))))));
        Log("MODS " + LoadedModManager.RunningModsListForReading.Count + " MAP " + Map.Tile + " " + Find.World.info.seedString);
        Log("EXO " + Req(R("Make_CE_Apparel_ExoFrame")) + " BULK " + Req(R("MakeCheeseGrilledBulk")));
    }

    public override void GameComponentUpdate()
    {
        if (retired || (Start.Mode != "control" && Start.Mode != "candidate") || Current.ProgramState != ProgramState.Playing ||
            LongEventHandler.ShouldWaitForEvent || Map == null || ++frames < 12) return;
        retired = true;
        Find.TickManager.Pause();
        try
        {
            DebugSettings.godMode = false;
            if (stage == 0)
            {
                Dump();
                Run();
                stage = 1;
                GameDataSaveLoader.SaveGame("IndustryRoundTrip");
                GameDataSaveLoader.LoadGame("IndustryRoundTrip");
                return;
            }
            Reload();
            Log("DONE " + Start.Mode);
        }
        catch (Exception ex) { Log("FAIL " + ex + "\nDONE failed"); }
    }

    static partial void Run();
    static partial void Reload();
}
