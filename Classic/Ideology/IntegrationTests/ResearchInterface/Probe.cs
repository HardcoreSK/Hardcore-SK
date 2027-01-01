using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace InterfaceLab;

[StaticConstructorOnStartup]
public sealed partial class Probe : GameComponent
{
    static readonly string Dir = GenFilePaths.SaveDataFolderPath;
    static readonly string Mode;
    static readonly Type Tree;
    static readonly string[] Simple = { "Make_MeleeWeapon_Club", "Make_Sling", "Make_Bow_Short", "MakeAmmo_Arrow_Stone", "MakeAmmo_SlingBall_Stone" };
    static int stage;
    int frames;
    bool retired;
    static MainButtonDef Button => DefDatabase<MainButtonDef>.AllDefs.First(x => x.tabWindowClass?.Name == "MainTabWindow_ResearchTree");
    static ResearchProjectDef Project(string name) => DefDatabase<ResearchProjectDef>.GetNamed(name);
    static RecipeDef Recipe(string name) => DefDatabase<RecipeDef>.GetNamed(name);
    static ThingDef ThingType(string name) => DefDatabase<ThingDef>.GetNamed(name);
    static void Note(string line) => File.AppendAllText(Path.Combine(Dir, "proof.txt"), line + "\n");
    static void Verify(bool pass, string line) => Note((pass ? "OK " : "FAIL ") + line);
    static string Join<T>(IEnumerable<T> defs) where T : Def => string.Join(",", defs?.Select(d => d?.defName) ?? Array.Empty<string>());
    static string Tsv(params object[] values) => string.Join("\t", values.Select(v => v?.ToString()?.Replace('\n',' ').Replace('\t',' ')));
    public Probe(Game game) {}
    static Probe()
    {
        var path = Path.Combine(Dir,"Interface.txt");
        if (!File.Exists(path)) return;
        Mode = File.ReadAllText(path).Trim();
        if (Mode != "LostTribe" && Mode != "HSKLS_SeventhBowl") throw new Exception(Mode);
        if (ModsConfig.IsActive("qwerty19106.researchtreesk")) Tree = AccessTools.TypeByName("ResearchTreeSK.ResearchUnlocks");
        Note($"Старт {Mode} tree={Tree != null}");
        new Harmony("local.interface.probe").Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"),
            prefix: new HarmonyMethod(typeof(Probe), nameof(Seed)), postfix: new HarmonyMethod(typeof(Probe), nameof(Size)),
            transpiler: new HarmonyMethod(typeof(Probe), nameof(Scenario)));
    }
    static void Seed() => Rand.PushState(865433);
    static void Size() { Find.GameInitData.mapSize = 175; Rand.PopState(); }
    static ScenarioDef Template() => DefDatabase<ScenarioDef>.GetNamed(Mode);
    static IEnumerable<CodeInstruction> Scenario(IEnumerable<CodeInstruction> code)
    {
        var basic = AccessTools.Field(typeof(ScenarioDefOf), "Crashlanded");
        foreach (var instruction in code)
            yield return instruction.LoadsField(basic) ? CodeInstruction.Call(typeof(Probe), nameof(Template)).MoveLabelsFrom(instruction) : instruction;
    }
    static IEnumerable<Def> Unlocks(ResearchProjectDef p)
    {
        var list = (IEnumerable)Tree.GetMethod("For").Invoke(null, new object[]{p});
        foreach (object entry in list) yield return (Def)entry.GetType().GetProperty("Def").GetValue(entry);
    }
    static void Dump()
    {
        var lang = LanguageDatabase.activeLanguage;
        var errors = lang.loadErrors.Concat(lang.defInjections.SelectMany(p => p.loadErrors)).ToList();
        Note($"Язык {lang.folderName}, ошибок {errors.Count}");
        foreach (var error in errors) Note("TRANS " + error);
        File.WriteAllLines(Path.Combine(Dir, "projects.tsv"), DefDatabase<ResearchProjectDef>.AllDefs.Select(p =>
            Tsv(p.defName,p.label,p.description,Join(p.prerequisites),Join(p.hiddenPrerequisites),p.requiredResearchBuilding?.defName,Join(p.requiredResearchFacilities),
            Tree == null ? "" : Join(Unlocks(p)),p.modContentPack?.PackageId)));
        File.WriteAllLines(Path.Combine(Dir, "recipes.tsv"), DefDatabase<RecipeDef>.AllDefs.Select(r =>
            Tsv(r.defName,r.label,r.description,r.jobString,r.researchPrerequisite?.defName,Join(r.researchPrerequisites),Join(r.AllRecipeUsers.Where(t => t.category == ThingCategory.Building)),
            string.Join(",", r.products?.Select(p => p.thingDef.defName + "=" + p.count) ?? Array.Empty<string>()),r.ProducedThingDef?.GetType().Name,r.modContentPack?.PackageId)));
    }
    static void StartChecks(bool bowl)
    {
        var finished = DefDatabase<ResearchProjectDef>.AllDefs.Where(d => d.IsFinished).ToList();
        Note("Знания " + Join(finished));
        var weapons = Project("HSK_BasicWeapons");
        Verify(weapons.IsHidden != bowl && (!bowl || finished.Select(d => d.defName).ToHashSet().SetEquals(new[]{"Food_00","Food_0","Craft_0","HSK_BasicWeapons"})), "Исследования " + (bowl ? "Раскол" : "обычный старт"));
        if (Tree == null) return;
        foreach (var id in Simple)
        {
            int w = Unlocks(weapons).Count(d => d.defName == id);
            int c = Unlocks(Project("Craft_0")).Count(d => d.defName == id);
            Verify(w == (bowl ? 1 : 0) && c + w == 1, $"{id} оружие={w} ремесло={c}");
        }
    }
    static Stopwatch Timer;
    static long Bytes;
    static void Open()
    {
        Bytes = GC.GetTotalAllocatedBytes();
        Timer = Stopwatch.StartNew();
        Find.MainTabsRoot.SetCurrentTab(Button, false);
    }
    static void Close()
    {
        Timer.Stop();
        Note($"Дерево этап {stage} мс={Timer.ElapsedMilliseconds} байт={GC.GetTotalAllocatedBytes()-Bytes}");
        Find.MainTabsRoot.EscapeCurrentTab(false);
    }
    static void Knife()
    {
        var r = Recipe("Make_MeleeWeapon_Knife");
        var bill = new Bill_Production(r){ingredientSearchRadius = 11, repeatCount = 3};
        Find.ResearchManager.ResetAllProgress();
        Verify(!r.AvailableNow && !bill.ShouldDoNow(), "Нож ждёт");
        if (r.researchPrerequisite != null) Find.ResearchManager.FinishProject(r.researchPrerequisite,false,null,false);
        if (r.researchPrerequisites != null) foreach (var p in r.researchPrerequisites) Find.ResearchManager.FinishProject(p,false,null,false);
        Verify(r.AvailableNow && bill.ShouldDoNow() && bill.ingredientSearchRadius == 11 && bill.repeatCount == 3, "Нож доступен, заказ сохранён");
    }
    static partial void Details();
    public override void GameComponentUpdate()
    {
        if (retired || Mode == null || Current.ProgramState != ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap == null || ++frames < 12) return;
        try
        {
            Find.TickManager.Pause();
            if (frames == 12)
            {
                StartChecks(stage == 2 ? Mode != "HSKLS_SeventhBowl" : Mode == "HSKLS_SeventhBowl");
                if (stage == 0) GameDataSaveLoader.SaveGame("Start");
                if (Tree != null) Open();
                return;
            }
            if (frames < 17) return;
            if (frames == 17 && Tree != null) Close();
            if (stage == 0) Dump();
            if (frames == 17) Knife();
            if (stage == 1 && frames == 17) Details();
            if (Capture()) return;
            if (stage == 1 && Tree != null) Find.MainTabsRoot.EscapeCurrentTab(false);
            retired = true;
            if (stage == 0) { stage = 1; GameDataSaveLoader.LoadGame("Start"); }
            else if (stage == 1 && File.Exists(Path.Combine(Dir,"Saves","Other.rws"))) { stage = 2; GameDataSaveLoader.LoadGame("Other"); }
            else Note("DONE");
        }
        catch (Exception ex) { retired = true; Note("FAIL " + ex + "\nDONE"); }
    }
}
