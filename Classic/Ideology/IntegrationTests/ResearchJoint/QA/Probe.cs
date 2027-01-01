using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using RimWorld;
using Verse;
using CombatExtended;

namespace ResearchJoint;
[StaticConstructorOnStartup]
public static partial class Probe
{
    static readonly string Root = GenFilePaths.SaveDataFolderPath;
    internal static string Mode, Output;
    internal static int Phase;
    static int frames;
    static bool boot;
    internal static void S(string msg) => File.AppendAllText(Path.Combine(Output, "proof.txt"), msg + "\n");
    internal static void Lines(string name, IEnumerable<string> lines) => File.WriteAllLines(Path.Combine(Output, name + ".tsv"), lines.OrderBy(s => s, StringComparer.Ordinal));
    static string Join<T>(IEnumerable<T> defs)
        where T : Def => defs == null ? "" : string.Join(",", defs.Select(d => d?.defName ?? "!null"));
    static string Row(params object[] xs) => string.Join("\t", xs.Select(x => (Convert.ToString(x, CultureInfo.InvariantCulture) ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')));
    static Probe()
    {
        string file = Path.Combine(Root, "JointTest.txt");
        if (!File.Exists(file) || !Path.GetFullPath(Root).StartsWith(@"G:\MyPrograms\Hardcore-SK\.vs\Research01\Coordinator\Runs\", StringComparison.OrdinalIgnoreCase))
            return;
        Mode = File.ReadAllText(file).Trim();
        Output = Directory.GetParent(Root.TrimEnd('/', '\\')).FullName;
        S("boot " + Mode);
        var h = new Harmony("local.research.joint.qa");
        h.Patch(AccessTools.Method(typeof(ScenPart_GameStartDialog), "PostGameStart"), prefix: new HarmonyMethod(typeof(Probe), nameof(DialogStart)), postfix: new HarmonyMethod(typeof(Probe), nameof(DialogEnd)));
        var silence = new HarmonyMethod(typeof(Probe), nameof(Off));
        h.Patch(AccessTools.Method(typeof(MusicManagerPlay), "MusicUpdate"), prefix: silence);
        h.Patch(AccessTools.Method(typeof(MusicManagerEntry), "MusicManagerEntryUpdate"), prefix: silence);
        if (Mode is "Early" or "Industrial" or "Menu")
            h.Patch(AccessTools.Method(typeof(Root_Entry), "Update"), postfix: new HarmonyMethod(typeof(Probe), nameof(Menu)));
        else
            h.Patch(AccessTools.Method(typeof(Root_Play), "SetupForQuickTestPlay"), prefix: new HarmonyMethod(typeof(Probe), nameof(Seed)), postfix: new HarmonyMethod(typeof(Probe), nameof(Size)), transpiler: Mode == "Ordinary" ? null : new HarmonyMethod(typeof(Probe), nameof(Choose)));
    }

    static bool Off() => false;
    static void DialogStart(out bool __state)
    {
        __state = Find.GameInitData.startedFromEntry;
        Find.GameInitData.startedFromEntry = true;
    }

    static void DialogEnd(bool __state)
    {
        Find.GameInitData.startedFromEntry = __state;
    }

    static ScenarioDef Bowl() => DefDatabase<ScenarioDef>.GetNamed("HSKLS_SeventhBowl");
    static void Seed()
    {
        Rand.PushState(865438);
    }

    static void Size()
    {
        Find.GameInitData.mapSize = 175;
        Rand.PopState();
        S("world " + Find.World.info.seedString + " tile " + Find.GameInitData.startingTile);
    }

    static IEnumerable<CodeInstruction> Choose(IEnumerable<CodeInstruction> original)
    {
        var standard = AccessTools.Field(typeof(ScenarioDefOf), "Crashlanded");
        foreach (var instruction in original)
            yield return instruction.LoadsField(standard) ? CodeInstruction.Call(typeof(Probe), nameof(Bowl)).MoveLabelsFrom(instruction).MoveBlocksFrom(instruction) : instruction;
    }

    static void Menu()
    {
        if (boot || LongEventHandler.ShouldWaitForEvent || ++frames < 8)
            return;
        boot = true;
        try
        {
            Summary();
            if (Mode == "Menu")
            {
                S("DONE menu");
                return;
            }

            GameDataSaveLoader.LoadGame(Mode);
        }
        catch (Exception e)
        {
            S("FAIL " + e);
            S("DONE failed");
        }
    }

    static List<ResearchProjectDef> Projects => DefDatabase<ResearchProjectDef>.AllDefsListForReading;

    static ResearchProjectDef Project(string k) => DefDatabase<ResearchProjectDef>.GetNamedSilentFail(k);
    static void Summary()
    {
        var mods = LoadedModManager.RunningModsListForReading;
        S("mods " + mods.Count + " projects " + Projects.Count);
        File.WriteAllLines(Path.Combine(Output, "mods.txt"), mods.Select(m => m.PackageId.ToLowerInvariant()));
        var lang = LanguageDatabase.activeLanguage;
        var errs = lang.loadErrors.Concat(lang.defInjections.SelectMany(p => p.loadErrors)).ToList();
        S("lang " + lang.folderName + " " + errs.Count);
        foreach (var e in errs)
            S("TRANS " + e);
        foreach (var p in Projects.Where(p => p.defName.StartsWith("Droids_", StringComparison.Ordinal)))
            S(Row("Робототехника", p.defName, p.modContentPack?.PackageId, Join(p.tags)));
        Lines("graph", Projects.Select(d => Row(d.defName, d.techLevel, d.baseCost, Join(d.prerequisites), Join(d.hiddenPrerequisites), d.requiredResearchBuilding?.defName, Join(d.requiredResearchFacilities), d.modContentPack?.PackageId, d.label, d.knowledgeCost, Join(d.tags))));
        Lines("equipment", DefDatabase<ThingDef>.AllDefs.Where(d => d.researchPrerequisites?.Count > 0).Select(d => Row(d.defName, Join(d.researchPrerequisites), d.label)));
    }

    internal static void Snapshot()
    {
        if (Phase == 0 && Mode != "Early" && Mode != "Industrial")
            Summary();
        var m = Find.CurrentMap;
        var pawns = m.mapPawns.FreeColonistsSpawned;
        S(Row("map", Phase, m.uniqueID, pawns.Count, Find.TickManager.TicksGame, Faction.OfPlayer.def.techLevel, Find.Storyteller.difficultyDef?.defName, Projects.Count(p => p.IsFinished)));
        Lines("progress" + Phase, Projects.Select(d => Row(d.defName, d.ProgressReal, d.CostApparent, d.ProgressPercent, d.IsFinished, Find.ResearchManager.IsCurrentProject(d))));
        Lines("skills" + Phase, pawns.SelectMany(p => p.skills.skills.Select(k => Row(p.ThingID, k.def.defName, k.Level, k.passion))));
        Lines("bills" + Phase, m.listerThings.AllThings.OfType<IBillGiver>().Where(x => x.BillStack != null).SelectMany(x => x.BillStack.Bills.OfType<Bill_Production>().Select(b => Row((x as Thing)?.ThingID, b.GetUniqueLoadID(), b.recipe.defName, b.suspended, b.repeatCount, b.targetCount, b.ingredientSearchRadius, b.GetStoreMode()?.defName, b.PawnRestriction?.ThingID, Join(b.ingredientFilter.AllowedThingDefs.OrderBy(t => t.defName))))));
        Lines("storage" + Phase, m.haulDestinationManager.AllGroupsListForReading.Select(s => Row((s.parent as ILoadReferenceable)?.GetUniqueLoadID(), s.Settings.Priority, Join(s.Settings.filter.AllowedThingDefs.OrderBy(t => t.defName)))));
        var gear = pawns.Where(p => p.equipment != null).SelectMany(p => p.equipment.AllEquipmentListForReading);
        Lines("ammo" + Phase, m.listerThings.AllThings.Concat(gear).Where(t => t is AmmoThing || t.TryGetComp<CompAmmoUser>() != null).Select(t => Row(t.ThingID, t.def.defName, t.stackCount, t.TryGetComp<CompAmmoUser>()?.CurMagCount, t.TryGetComp<CompAmmoUser>()?.CurrentAmmo?.defName)));
        if (Phase == 0)
        {
            S("finished " + Join(Projects.Where(p => p.IsFinished)));
            var df = Find.Storyteller.difficulty;
            bool a = df.allowTraps, b = df.allowTurrets, c = df.allowMortars;
            try
            {
                var flags = new List<string>();
                for (int i = 0; i < 8; i++)
                {
                    df.allowTraps = (i & 1) == 0;
                    df.allowTurrets = (i & 2) == 0;
                    df.allowMortars = (i & 4) == 0;
                    flags.Add(Row(i, Join(Projects.Where(p => !df.AllowedBy(p.hideWhen)))));
                }

                Lines("restrictions", flags);
            }
            finally
            {
                df.allowTraps = a;
                df.allowTurrets = b;
                df.allowMortars = c;
            }
        }
    }

    internal static void Trials()
    {
        RunTrials();
    }

    internal static void OrdinaryOrders()
    {
        Check(!Project("HSK_BasicWeapons").IsFinished, "обычная колония без специального знания");
        foreach (var id in new[] { "Make_MeleeWeapon_Club", "Make_Bow_Short" })
        {
            var recipe = DefDatabase<RecipeDef>.GetNamed(id);
            var order = new Bill_Production(recipe) { repeatMode = BillRepeatModeDefOf.Forever };
            Check(recipe.AvailableNow && order.ShouldDoNow(), "свободный доступ " + id);
        }
    }

    static partial void RunTrials();
}

public sealed class Runner : GameComponent
{
    public Runner(Game g)
    {
    }

    int frames;
    bool done;
    public override void GameComponentUpdate()
    {
        if (done || Probe.Mode == null || Current.ProgramState != ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap == null)
            return;
        Find.TickManager.Pause();
        if (++frames < 8)
            return;
        done = true;
        try
        {
            if (Probe.Mode == "Ordinary")
            {
                // Crashlanded starts with the colonists still inside the drop pods.
                Probe.S("before landing " + Find.TickManager.TicksGame + " " +
                    Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count);
                for (int tick = 0; tick < 600 && Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count == 0; tick++)
                    Find.TickManager.DoSingleTick();
                if (Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count == 0)
                    throw new InvalidOperationException("Высадка не завершилась");
                Probe.OrdinaryOrders();
            }
            Probe.Snapshot();
            if (Probe.Phase < 2 && Probe.Mode is "Early" or "Industrial" or "Bowl")
            {
                var target = "Round" + (++Probe.Phase);
                GameDataSaveLoader.SaveGame(target);
                Probe.S("saved " + target);
                GameDataSaveLoader.LoadGame(target);
                return;
            }

            if (Probe.Mode == "Trial")
                Probe.Trials();
            Probe.S("DONE " + Probe.Mode);
        }
        catch (Exception e)
        {
            Probe.S("FAIL " + e);
            Probe.S("DONE failed");
        }
    }
}
