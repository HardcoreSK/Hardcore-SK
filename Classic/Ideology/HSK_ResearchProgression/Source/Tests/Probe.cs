using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HSK.ResearchTests;

[StaticConstructorOnStartup]
public static partial class Probe
{
    internal static readonly string Root = GenFilePaths.SaveDataFolderPath;
    internal static string Mode;
    static bool started;
    static int frames;
    static void Write(string line) => File.AppendAllText(Path.Combine(Root, "proof.log"), line + "\n");
    static void Check(bool ok, string name) => Write((ok ? "OK " : "FAIL ") + name);
    static ResearchProjectDef P(string name) => DefDatabase<ResearchProjectDef>.GetNamed(name);
    static List<ResearchProjectDef> Projects => DefDatabase<ResearchProjectDef>.AllDefsListForReading;
    static ResearchManager Manager => Find.ResearchManager;
    static Dictionary<ResearchProjectDef,float> Points =>
        (Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager), "progress").GetValue(Manager);
    static List<ResearchProjectDef> Queue => (List<ResearchProjectDef>)AccessTools.Property(
        AccessTools.TypeByName("ResearchTreeSK.ResearchQueue"), "Queued").GetValue(null);
    static Map Map => Find.CurrentMap;
    static Probe()
    {
        string marker = Path.Combine(Root, "systems.probe");
        if (!File.Exists(marker)) return;
        Mode = File.ReadAllText(marker).Trim();
        Write("BOOT " + Mode); Fixture();
        var h = new Harmony("hsk.research.tests");
        if (Mode is "control" or "optional")
            h.Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"),
                postfix: new HarmonyMethod(typeof(Probe), nameof(SmallMap)));
        else
            h.Patch(AccessTools.Method(typeof(Root_Entry), "Update"),
                postfix: new HarmonyMethod(typeof(Probe), nameof(Menu)));
    }

    static void SmallMap() => Find.GameInitData.mapSize = 175;
    static void Menu()
    {
        if (started || LongEventHandler.ShouldWaitForEvent || ++frames < 8) return;
        started = true;
        GameDataSaveLoader.LoadGame("Input");
    }

    static void Dump()
    {
        string Names(List<ResearchProjectDef> defs) => string.Join(",", (defs ?? new()).Select(p => p.defName));
        var level = Faction.OfPlayer.def.techLevel;
        Write($"PROJECTS {Projects.Count} level={level} mods={LoadedModManager.RunningModsListForReading.Count}");
        File.WriteAllLines(Path.Combine(Root, "projects.tsv"), Projects.Select(p =>
            FormattableString.Invariant($"{p.defName}\t{p.Cost:R}\t{p.techLevel}\t{p.CostFactor(level):R}\t{p.ProgressReal:R}\t{p.techprintCount}\t{Names(p.prerequisites)}\t{Names(p.hiddenPrerequisites)}\t{p.tab?.defName}\t{p.modContentPack?.PackageId}")));
        File.WriteAllLines(Path.Combine(Root, "recipes.tsv"), DefDatabase<RecipeDef>.AllDefs.Select(r =>
            $"{r.defName}\t{r.researchPrerequisite?.defName}\t{Names(r.researchPrerequisites)}\t{r.unfinishedThingDef?.defName}\t{string.Join(",",(r.recipeUsers ?? new()).Select(t => t.defName))}"));
    }

    static Building_WorkTable Spawn(ThingDef def)
    {
        var t = (Building_WorkTable)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        var cell = GenRadial.RadialCellsAround(Map.Center, 32, true).First(c =>
            CellRect.CenteredOn(c, 3).Cells.All(a => a.Standable(Map) && a.GetEdifice(Map) == null && !a.GetTerrain(Map).IsWater));
        t.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(t, cell, Map, Rot4.North);
        return t;
    }

    static void Seed()
    {
        Write("SEED");
        Points.Clear();
        foreach (var id in new[] { "Electricity", "Mechs_E2" }) Points[P(id)] = P(id).Cost;
        foreach (var id in new[] { "Neurosurgery", "MicroelectronicsBasics" }) Points[P(id)] = P(id).Cost * .375f;
        Queue.Clear();
        Queue.AddRange(new[] { "MicroelectronicsBasics", "GeneProcessor" }.Select(P));
        Manager.SetCurrentProject(P("MicroelectronicsBasics"));
        var recipe = DefDatabase<RecipeDef>.GetNamed("Make_CE_Apparel_ExoFrame");
        var table = Spawn(ThingDef.Named("HyperTailoringBench"));
        var pawn = Map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
        if (pawn == null)
        {
            pawn = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            GenSpawn.Spawn(pawn, table.InteractionCell, Map);
        }
        Write("WORKER " + pawn.ThingID);
        var bill = new Bill_ProductionWithUft(recipe);
        table.BillStack.AddBill(bill);
        bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
        bill.repeatCount = 7;
        bill.ingredientSearchRadius = 13;
        bill.SetPawnRestriction(pawn);
        bill.ingredientFilter.SetAllow(ThingDefOf.WoodLog, false);
        var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, Map.zoneManager);
        Map.zoneManager.RegisterZone(zone);
        zone.label = "Проверка";
        zone.AddCell(GenRadial.RadialCellsAround(Map.Center, 32, true).First(c => c.Standable(Map) && c.GetZone(Map) == null));
        bill.SetStoreMode(BillStoreModeDefOf.SpecificStockpile, zone.GetSlotGroup());
        if (recipe.UsesUnfinishedThing)
        {
            var def = recipe.unfinishedThingDef;
            var uft = (UnfinishedThing)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            uft.Creator = pawn;
            uft.BoundBill = bill;
            uft.workLeft = 100;
            var part = ThingMaker.MakeThing(ThingDefOf.Steel);
            part.stackCount = 3;
            uft.ingredients.Add(part);
            GenSpawn.Spawn(uft, table.Position, Map);
        }
        Write("BILL " + bill.GetUniqueLoadID() + " " + bill.BoundUft?.ThingID + " " + bill.PawnRestriction.ThingID);
    }

    static partial void Verify();
    internal static void Run()
    {
        try
        {
            if (Mode == "control") { Dump(); Seed(); }
            Dump();
            Verify();
            if (Mode == "optional") { Write("DONE"); return; }
            var name = Mode == "verify" ? "Pass" + pass : "Output";
            GameDataSaveLoader.SaveGame(name);
            if (Mode == "verify" && pass++ < 2)
            {
                Write("RELOAD " + name);
                GameDataSaveLoader.LoadGame(name);
                return;
            }
            Write("DONE");
        }
        catch (Exception ex) { Write("FAIL " + ex); Write("DONE failed"); }
    }
}

public sealed class Runner : GameComponent
{
    public Runner(Game game) { }
    int frames;
    bool done;
    public override void GameComponentUpdate()
    {
        if (Probe.Mode == null || done || Current.ProgramState != ProgramState.Playing ||
            LongEventHandler.ShouldWaitForEvent || Find.CurrentMap == null) return;
        Find.TickManager.Pause();
        if (++frames < 5) return;
        done = true;
        Probe.Run();
    }
}
