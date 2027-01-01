using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace GridRuins;
[StaticConstructorOnStartup]
public static class Probe
{
    static int frames;
    static bool boot;
    internal static readonly string root = GenFilePaths.SaveDataFolderPath;
    internal static bool lab;
    internal static void S(string line) => File.AppendAllText(Path.Combine(root,"proof.txt"),line+"\n");
    static Probe()
    {
        if(!root.Contains(@"\HSK-Integration17\GridRuins17\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab = true;
        new Harmony("local.grid.audit").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        S("BOOT");
    }
    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames < 10) return;
        boot=true;
        try
        {
            if(!ModsConfig.IsActive("carbineaction.ancienturbanruins.hsk") || !ModsConfig.IdeologyActive || ModsConfig.BiotechActive) throw new Exception("Profile");
            S($"OK AUR on. Ideology. {VersionControl.CurrentVersionString}");
            GameDataSaveLoader.LoadGame("Benchmark");
        }
        catch(Exception ex){S("FAIL "+ex);S("DONE menu");}
    }
}
public class Audit:GameComponent
{
    bool done;
    int frames;
    public Audit(Game g){}
    static void Need(bool b, string s) { if(!b)throw new Exception(s); }
    static void Test()
    {
        var map=Find.CurrentMap;
        var controller=map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("BackupPower_Attachment")).Single();
        var gen=(Building)map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("WoodFiredGenerator")).Single();
        var plant=gen.GetComp<CompPowerPlant>();
        var sw=gen.GetComp<CompFlickable>();
        var net=plant.PowerNet;
        var cell=AccessTools.Field(typeof(CompPowerBattery),"storedEnergy");
        var tm=Find.TickManager;
        var burner=gen.GetComp<SK.CompFueled>();
        string State()=>AccessTools.Property(controller.GetType(),"Status").GetValue(controller)?.ToString();
        void Note(string tag) => Probe.S($"OK {tag} t={tm.TicksGame} {State()} ready={burner.ReadyForWork} SKfuel={burner.Fuel:0.00} on={sw.SwitchIsOn}/{plant.PowerOn} W={plant.PowerOutput} net={net.powerComps.Where(p=>p.PowerOn).Sum(p=>p.PowerOutput):0.0} fuel={gen.GetComp<CompRefuelable>()?.Fuel} status={controller.GetInspectString().Replace('\n',' ')}");
        void Step(int ticks){for(int i=0;i<ticks;i++)tm.DoSingleTick();}
        void Charge(float f){foreach(var b in net.batteryComps)cell.SetValue(b, f*b.Props.storedEnergyMax);}
        Step(62);
        Probe.S($"OK net batteries={net.batteryComps.Count} control={controller.Position} gen={gen.Position} {plant.GetType().FullName}");
        Note("before"); Need(State()=="Standby","initial");
        Charge(0.35f);Step(85);Note("35%");
        Charge(0.24f);Step(95);Note("24%");
        Charge(0.56f);Step(125);Note("56%");
        Charge(0.78f);Step(120);Note("78% delay");
        Step(520);Note("78% after"); Need(State()=="Standby","high stop");
        Charge(0.10f);Step(120);Note("10%");
        Need(sw.SwitchIsOn && plant.PowerOn && plant.PowerOutput>0 && State()=="Running","restart");
        var broken=gen.GetComp<CompBreakdownable>();
        var isBroken=AccessTools.Field(typeof(CompBreakdownable),"brokenDownInt");
        isBroken.SetValue(broken,true);Note("broken");Need(State()=="Error","broken");isBroken.SetValue(broken,false);
        AccessTools.Field(typeof(CompRefuelable),"fuel").SetValue(burner,0f);
        AccessTools.Field(typeof(SK.CompFueled),"internalTemp").SetValue(burner,0f);
        Note("empty");Need(State()=="Error","empty");
        Probe.S("OK real defects stay red");
    }
    public override void GameComponentUpdate()
    {
        if(!Probe.lab || done || Find.CurrentMap==null || LongEventHandler.ShouldWaitForEvent) return;
        Find.TickManager.Pause();
        if(++frames<15)return;
        done=true;
        try{Test();}
        catch(Exception ex){Probe.S("FAIL "+ex);}
        Probe.S("DONE load");
    }
}
