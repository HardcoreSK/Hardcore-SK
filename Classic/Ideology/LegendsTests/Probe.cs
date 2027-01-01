using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LegendsLab;
[StaticConstructorOnStartup]
public static class Start
{
    internal static readonly string Root = GenFilePaths.SaveDataFolderPath;
    internal static string Mode;
    static int frames;
    static bool boot;
    public static void S(string line) => File.AppendAllText(Path.Combine(Root, "proof.txt"), line + "\n");
    static Start()
    {
        if (!File.Exists(Path.Combine(Root, "probe.txt")))
            return;
        Mode = File.ReadAllText(Path.Combine(Root, "probe.txt")).Trim();
        S("boot " + Mode);
        if (Mode == "new")
        {
            new Harmony("hsk.legends.lab").Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"), prefix: new HarmonyMethod(typeof(Start), nameof(Seed)), postfix: new HarmonyMethod(typeof(Start), nameof(Size)));
            return;
        }

        new Harmony("hsk.legends.lab").Patch(AccessTools.Method(typeof(Root_Entry), "Update"), postfix: new HarmonyMethod(typeof(Start), nameof(Menu)));
    }

    static void Seed()
    {
        Rand.PushState(865433);
    }

    static void Size()
    {
        Find.GameInitData.mapSize = 175;
        Rand.PopState();
        S("world " + Find.World.info.seedString + " tile " + Find.GameInitData.startingTile);
    }

    static void Menu()
    {
        if (boot || LongEventHandler.ShouldWaitForEvent || ++frames < 8)
            return;
        boot = true;
        Summary();
        if (Mode == "menu")
        {
            S("DONE menu");
            return;
        }

        GameDataSaveLoader.LoadGame(Mode == "reload" ? "Legends" : "Original");
    }

    public static void Summary()
    {
        S("MENU biotech=" + ModsConfig.BiotechActive + " ideology=" + ModsConfig.IdeologyActive + " count=" + LoadedModManager.RunningModsListForReading.Count + " language=" + LanguageDatabase.activeLanguage.folderName);
        S("MODS " + string.Join("|", LoadedModManager.RunningModsListForReading.Select(m => m.PackageId)));
        File.WriteAllLines(Path.Combine(Root, "hashes.txt"), DefDatabase<ThingDef>.AllDefs.Cast<Def>().Concat(DefDatabase<TerrainDef>.AllDefs).Select(a => (a is TerrainDef ? "R" : "T") + " " + a.shortHash + " " + a.defName + " " + a.modContentPack?.PackageId));
        File.WriteAllLines(Path.Combine(Root, "trees.txt"), DefDatabase<ThinkTreeDef>.AllDefs.SelectMany(d => d.thinkRoot.ThisAndChildrenRecursive.Select(n => d.defName + " " + n.UniqueSaveKey + " " + n.GetType().FullName)));
        File.WriteAllLines(Path.Combine(Root, "bodies.txt"), DefDatabase<BodyDef>.AllDefs.SelectMany(d => d.AllParts.Select((n, i) => d.defName + " " + i + " " + n.def.defName + " " + n.untranslatedCustomLabel + " " + n.parent?.def.defName)));
        var lang = LanguageDatabase.activeLanguage;
        var errs = lang.loadErrors.Concat(lang.defInjections.SelectMany(p => p.loadErrors)).ToList();
        S("lang " + lang.folderName + " " + errs.Count);
        foreach (var e in errs)
            S("TRANS " + e);
    }
}

public partial class Runner : GameComponent
{
    int frames;
    bool done;
    public Runner(Game g)
    {
    }

    static void S(string s) => Start.S(s);
    static void Check(bool success, string x)
    {
        S((success ? "OK " : "FAIL ") + x);
    }

    public override void GameComponentUpdate()
    {
        if (Start.Mode == null || Current.ProgramState != ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap == null)
            return;
        if (done)
            return;
        Find.TickManager.Pause();
        if (++frames < 8)
            return;
        done = true;
        try
        {
            var map = Find.CurrentMap;
            RunChecks(map);
        }
        catch (Exception e)
        {
            S("FAIL " + e);
        }

        S("DONE " + Start.Mode);
    }

    partial void RunChecks(Map map);
}
