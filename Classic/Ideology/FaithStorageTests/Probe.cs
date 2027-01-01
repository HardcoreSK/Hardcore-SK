using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FaithStorageLab;

[StaticConstructorOnStartup]
public static class Start
{
    internal static readonly string Root=GenFilePaths.SaveDataFolderPath;
    internal static string Mode;
    static int frames;
    static bool boot;
    public static void S(string line)=>File.AppendAllText(Path.Combine(Root,"proof.txt"),line+"\n");
    static Start()
    {
        if(!File.Exists(Path.Combine(Root,"probe.txt")))return;
        Mode=File.ReadAllText(Path.Combine(Root,"probe.txt")).Trim();
        S("boot "+Mode);
        new Harmony("local.faithstorage.lab").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Start),nameof(Menu)));
    }
    static void Menu()
    {
        if(boot||LongEventHandler.ShouldWaitForEvent||++frames<8)return;
        boot=true;
        GameDataSaveLoader.LoadGame("Benchmark");
    }
}
public partial class Runner:GameComponent
{
    int frames;
    bool done;
    public Runner(Game g){}
    static void S(string s)=>Start.S(s);
    static void Check(bool success,string x){S((success?"OK ":"FAIL ")+x);}
    public override void GameComponentUpdate()
    {
        if(Start.Mode==null||Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||Find.CurrentMap==null)return;
        if(done) {Advance();return;}
        Find.TickManager.Pause();
        if(++frames<8)return;
        done=true;
        try {
            var map=Find.CurrentMap;
            foreach(var d in DefDatabase<MemeDef>.AllDefs)
            {
                var ext=d.modExtensions?.FirstOrDefault(e=>e.GetType().Name=="MemeEffectExtension");
                S($"MEME {d.defName} {d.label} {d.category} {ext?.GetType().Name} {d.modContentPack?.PackageId}");
            }
            foreach(var sg in map.haulDestinationManager.AllGroupsListInPriorityOrder)
                S($"STORAGE {(sg.parent as Thing)?.def.defName} {sg.parent.GetType()} {sg.parent is IRenameable} {sg.StorageGroup?.RenamableLabel} {SlotGroup.GetGroupLabel(sg)} {sg.CellsList.FirstOrDefault()}");
            foreach(var m in Harmony.GetAllPatchedMethods().Where(m=>m.DeclaringType==typeof(Dialog_BillConfig)||m.DeclaringType==typeof(RecipeWorkerCounter)||m.DeclaringType==typeof(Bill_Production)).ToList())
                S($"PATCH {m.DeclaringType.Name}.{m.Name} {string.Join(",",Harmony.GetPatchInfo(m).Owners)}");
            foreach(var b in map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>())
                foreach(var bill in b.BillStack.Bills.OfType<Bill_Production>())S($"BILL {b.def.defName} {bill.recipe.defName} {bill.recipe.ProducedThingDef?.defName} {bill.recipe.WorkerCounter.GetType()}");
            RunChecks(map);
        }catch(Exception e){S("FAIL "+e);}
        if(step==0) S("DONE "+Start.Mode);
    }
    partial void RunChecks(Map map);
}
