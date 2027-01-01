using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

using RimWorld.Planet;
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
    static ThingDef Thing(string id)=>DefDatabase<ThingDef>.GetNamed(id);
    static int Active()=>Find.QuestManager.ActiveQuestsListForReading.Count(q=>q?.root!=null&&(q.root.defName.StartsWith("AM_Quest_")||q.root.defName=="ACM_AncientRandomSite")&&!q.Historical);
    static void Bench(string label)
    {
        var tm=Find.TickManager;
        for(int i=0;i<100;i++)tm.DoSingleTick();
        for(int r=0;r<3;r++) {
            var start=tm.TicksGame;
            var sw=System.Diagnostics.Stopwatch.StartNew();
            for(int i=0;i<180;i++)tm.DoSingleTick();
            sw.Stop();
            Probe.S($"OK bench {label} {start} n={tm.TicksGame-start} ms={sw.ElapsedMilliseconds} tps={(int)(180/sw.Elapsed.TotalSeconds)} maps={Find.Maps.Count} managed={GC.GetTotalMemory(false)/1048576}");
        }
    }
    static void Test()
    {
        var map=Find.CurrentMap;
        var mode=File.ReadAllText(Path.Combine(Probe.root,"probe.txt")).Trim();
        var modified=AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name=="HSKUrban");
        Probe.S($"OK colony={map.mapPawns.FreeColonistsSpawned.Count} active={Active()} mod={modified}");
        string[] ids={"AM_Quest_Street","ACM_AncientRandomSite","AM_Quest_Reserve","AM_Quest_Mall_S","AM_Quest_Mall_L"};
        foreach(string n in ids){
            var q=DefDatabase<QuestScriptDef>.GetNamed(n);
            float weight=NaturalRandomQuestChooser.GetNaturalRandomSelectionWeight(q,10000f,map.StoryState);
            Probe.S("WEIGHT "+n+" "+weight);
            if(modified && Active()>=3)Need(weight==0,n);
        }
        var def=Thing("AM_Entrance_LargeElevator");
        if(mode=="reload"){            var home=Find.Maps.First(m=>m.listerThings.ThingsOfDef(def).Count>0);
            var e=(MapPortal)home.listerThings.ThingsOfDef(def).First();
            int maps=Find.Maps.Count;
            Need(maps>=4 && e.GetOtherMap().Size.x==100 && maps==Find.Maps.Count,"loaded elevator");
            Need(Active()==23,"quests reload");
            Probe.S("OK restored colony, shaft, street, basement and 23 quests");
                        var pathType=AccessTools.TypeByName("AncientMarketAI_Libraray.JobGiver_EnterAllowedLevel");
            var pathMethod=AccessTools.Method(pathType,"FindBestExit");
            var pathNode=Activator.CreateInstance(pathType);
            var team=home.mapPawns.FreeColonistsSpawned.ToList();
            var sched=AccessTools.Property(AccessTools.TypeByName("AncientMarket_Libraray.GameComponent_AncientMarket"),"GetComp").GetValue(null);
            var getSchedule=AccessTools.Method(sched.GetType(),"GetSchedule");
            var arguments=team.Select(p=>new object[]{p,getSchedule.Invoke(sched,new object[]{p}),home}).ToArray();
            Rand.PushState(19437);
            try{
                foreach(var argv in arguments)pathMethod.Invoke(pathNode,argv);
                var timerPath=System.Diagnostics.Stopwatch.StartNew();
                int reachable=0;
                for(int n=0;n<100;n++)foreach(var argv in arguments)if(pathMethod.Invoke(pathNode,argv)!=null)reachable++;
                timerPath.Stop();
                Probe.S($"OK FIND {reachable}/{arguments.Length*100} {timerPath.Elapsed.TotalMilliseconds}ms");
            }finally{Rand.PopState();}
            Bench("reload"); Bench("warm"); Bench("repeat");
 return;}
        Bench("home");
        var cell = map.Center;
        bool clear=false;
        foreach(var loc in GenRadial.RadialCellsAround(map.Center,85,true)){
            if(!CellRect.CenteredOn(loc,4).All(p=>p.InBounds(map)&&!p.Fogged(map)&&p.Standable(map)&&!p.Roofed(map)&&p.GetThingList(map).All(t=>t is Plant)))continue;
            cell=loc;clear=true;break;
        }
        Need(clear,"free space");
        var entrance=(MapPortal)ThingMaker.MakeThing(def);
        entrance.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(entrance,cell,map,Rot4.North);
        Probe.S("OK elevator "+cell);
        if(modified){int before=Find.Maps.Count; string initial=(string)AccessTools.Method(AccessTools.TypeByName("HskLocal.UrbanLift"),"Report").Invoke(null,new object[]{entrance});Need(before==Find.Maps.Count && initial.Contains("не открыт"),"unopened report");Probe.S("OK unopened");}
        var timer=System.Diagnostics.Stopwatch.StartNew();
        var sub=entrance.GetOtherMap();
        timer.Stop();
        Need(sub!=null&&sub.Size.x==100&&sub.Size.z==100,"floor");
        var back=sub.listerThings.AllThings.OfType<MapPortal>().First(a=>a.GetType().Name=="MapExit");
        Probe.S($"OK underground {sub.Size} {timer.ElapsedMilliseconds}ms to={entrance.GetDestinationLocation()} back={back.GetDestinationLocation()}");
        Bench("floor");
                var compute=AccessTools.Method(AccessTools.TypeByName("HskLocal.UrbanLift"),"Report");
        string Report(Thing t)=>(string)compute.Invoke(null,new object[]{t});
        var report=Report(entrance);
        Probe.S("OK REPORT "+report.Replace('\n',' '));
        Need(report.Contains("лифт",StringComparison.OrdinalIgnoreCase) && !report.Contains("HSK_Urban"),"report translations");
        Need(entrance.GetGizmos().OfType<Command_Action>().Any(g=>g.defaultLabel=="Сводка по этажу"),"lift command");
        var evac=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
        GenSpawn.Spawn(evac,entrance.GetDestinationLocation(),sub);
        entrance.OnEntered(evac);
        var blocked=entrance.DeconstructibleBy(Faction.OfPlayer);
        Probe.S($"OK deconstruct occupied {blocked.Accepted} {blocked.Reason}");
        Need(!blocked.Accepted,"deconstruct guard");
        var fill=entrance.AllComps.First(c=>c.GetType().Name=="CompFillPortal");
        var plan=AccessTools.Field(fill.GetType(),"planFill");
        plan.SetValue(fill,true);
        AccessTools.Method(fill.GetType(),"Fill").Invoke(fill,null);
        Need(entrance.Spawned && !sub.Disposed && !(bool)plan.GetValue(fill),"fill guard");
        Probe.S("OK fill guard");
        evac.DeSpawn();
        GenSpawn.Spawn(evac,back.GetDestinationLocation(),map);
        back.OnEntered(evac);
        Need(evac.Map==map && !sub.Disposed,"return");
        Probe.S("OK evacuated can deconstruct "+entrance.DeconstructibleBy(Faction.OfPlayer).Accepted);
                var recipes=DefDatabase<RecipeDef>.AllDefs.Where(r=>r.defName.StartsWith("Make_LEGO_")).ToList();
        var users=DefDatabase<ThingDef>.AllDefs.Where(b=>b.IsWorkTable && b.AllRecipes.Any(t=>recipes.Contains(t))).ToList();
        Probe.S($"OK old recipes {recipes.Count} worktables={users.Count} "+string.Join(",",users));
        Need(recipes.Count==6 && users.Count==0,"toys");
        foreach(var name in new[]{"AM_Entrance_LargeElevator","AM_MaterialElevatorA","AM_MaterialElevatorB","AM_MaterialElevatorC","AM_MaterialElevatorD","AM_ElectricalBox"}){
            var b=Thing(name);
            Probe.S($"COST {name} visible={b.IsResearchFinished} {string.Join(",",b.costList.Select(c=>c.thingDef.defName+"*"+c.count))}");
            Need(!b.IsResearchFinished && (name=="AM_ElectricalBox"||b.costList.Any(c=>c.thingDef.defName=="ReinforcedConcrete")),"new construction");
        }
        foreach(string name in new[]{"AM_OrdinaryWeapons","AM_VanillaWeapons","AM_AdvancedWeapons","AM_FlakApparel","AM_FlakMaterial","AM_MedicalSupplies","AM_MISC","AM_LEGO"}){
            var maker=DefDatabase<ThingSetMakerDef>.GetNamed(name);
            int empty=0;var hits=new Dictionary<string,int>();
            Rand.PushState(736173);
            try{
                for(int i=0;i<200;i++){
                    var things=maker.root.Generate();
                    if(things.Count==0)empty++;
                    foreach(var thing in things){
                        var t=thing.def.defName;
                        hits[t]=hits.TryGetValue(t,out var count)?count+1:1;
                    }
                }
            }finally{Rand.PopState();}
            Probe.S("LOOT "+name+" empty="+empty+" "+string.Join(" ",hits.Select(k=>k.Key+"="+k.Value)));
        }
        var active=Active();
        var intel=(ThingWithComps)ThingMaker.MakeThing(Thing("AM_IntelMap"));
        intel.GetComp<CompUseEffect_GiveQuest>().DoEffect(map.mapPawns.FreeColonistsSpawned.First());
        Probe.S($"OK manual map {active}->{Active()}");
        Need(Active()>active,"map");
        var site=Find.WorldObjects.AllWorldObjects.OfType<Site>().First(s=>s.parts.Any(p=>p.def.defName=="AM_StreetSite"));
        var m=GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,new IntVec3(122,1,122),null);
        Need(m!=null,"street map");
        Probe.S("OK street "+m.Size+" pawns="+m.mapPawns.AllPawnsSpawned.Count+" entries="+m.listerThings.AllThings.OfType<MapPortal>().Count());
        var en=m.listerThings.AllThings.OfType<MapPortal>().First(a=>a.GetType().Name=="MapEntrance");
        var basement=en.GetOtherMap();
        Probe.S("OK lower floor "+basement.Size+" "+en.GetDestinationLocation());
        Need(basement!=null,"basement");
        Bench("expedition");

        GameDataSaveLoader.SaveGame("After");Probe.S("OK SAVED maps="+Find.Maps.Count);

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
