// Local test mod. Only load an isolated copy under LogisticsLab and never save back.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLogisticsLab;

[StaticConstructorOnStartup]
public static class Probe
{
    internal static readonly string root = GenFilePaths.SaveDataFolderPath;
    internal static string mode;
    static int frames;
    static bool boot;
    internal static bool replay;
    internal static void S(string msg) => File.AppendAllText(Path.Combine(root,"proof.txt"),msg+"\n");

    static Probe()
    {
        if(!root.Contains(@"\HSK-Integration17\LogisticsLab\") || !File.Exists(Path.Combine(root,"probe.txt")))return;
        mode=File.ReadAllText(Path.Combine(root,"probe.txt")).Trim();
        if(ModsConfig.BiotechActive || !ModsConfig.IdeologyActive) throw new Exception("Wrong profile.");
        S("boot "+mode);
        if(mode=="daily" || File.Exists(Path.Combine(root,"days.txt")))
            new Harmony("local.logistics.trace").Patch(AccessTools.Method(typeof(Toils_Haul),"ErrorCheckForCarry"),
                prefix:new HarmonyMethod(typeof(Probe),nameof(TraceCarry)));
        new Harmony("local.storage.lab").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),
            postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
    }

    static void TraceCarry(Pawn pawn,Thing haulThing,bool canTakeFromInventory)
    {
        if(!haulThing.SpawnedOrAnyParentSpawned || (!canTakeFromInventory && !haulThing.Spawned))
            S($"CARRY_UNAVAILABLE tick={Find.TickManager.TicksGame} pawn={pawn.thingIDNumber} job={pawn.CurJob?.def} tag={pawn.CurJob?.dutyTag} thing={haulThing} target={pawn.CurJob?.targetB} inInventory={canTakeFromInventory}");
    }

    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames < 12)return;
        boot=true;
        foreach(var m in Harmony.GetAllPatchedMethods())
        {
            var owners=Harmony.GetPatchInfo(m).Owners;
            if(owners.Any(x=>x.ToLowerInvariant().Contains("extensions.storage")) || m.DeclaringType==typeof(JobDriver_HaulToCell))
                S("PATCH "+m.DeclaringType+"."+m.Name+" "+string.Join(",",owners));
        }
        replay=File.Exists(Path.Combine(root,"replay.txt"));
        GameDataSaveLoader.LoadGame(replay?"Replay":"Benchmark");
    }
}

public partial class Trial : GameComponent
{
    bool done;
    int frames;
    Map map;
    static void S(string line)=>Probe.S(line);
    static int Tick => Find.TickManager.TicksGame;
    static string Item(Thing t)=>t?.def?.defName??"-";
    static string Place(Map map,IntVec3 pos) => pos.InBounds(map)
        ? (pos.GetThingList(map).FirstOrDefault(t=>t is Building_Storage)?.def.defName ??
          (map.zoneManager.ZoneAt(pos) is Zone_Stockpile ? "Floor" : "-")) : "-";

    public Trial(Game game) {}
    static string savedCargo;
    string Cargo()
    {
        if (Probe.mode=="logistics") return DeliveryState();
        var boxes=map.listerBuildings.allBuildingsColonist.OfType<Building_Storage>()
            .Where(s=>s.def.defName=="HSKLab_SeedBox").ToList();
        if(boxes.Count!=2 || boxes[0].storageGroup==null || boxes[0].storageGroup!=boxes[1].storageGroup)
            throw new Exception("Missing box or group");
        return string.Join("|",boxes.OrderBy(b=>b.thingIDNumber).Select(b=>
            b.ThingID+"@"+b.Position+" "+b.GetStoreSettings().Priority+" "+b.storageGroup.GetUniqueLoadID()+" "+
            string.Join(",",b.Position.GetThingList(map).Where(t=>t.def.category==ThingCategory.Item)
                 .OrderBy(t=>t.thingIDNumber).Select(t=>t.ThingID+"*"+t.stackCount))));
    }
    public override void GameComponentUpdate()
    {
        if(Probe.mode==null || done || Current.ProgramState!=ProgramState.Playing ||
           LongEventHandler.ShouldWaitForEvent || Find.CurrentMap==null)return;
        Find.TickManager.Pause();
        if(++frames<12)return;
        done=true;
        map=Find.CurrentMap;
        try
        {
            S($"START {map.Size} pawns={map.mapPawns.FreeColonistsSpawned.Count} tick={Tick}");
            if(Probe.replay)
            {
                Probe.replay=false;
                var previous=File.ReadAllText(Path.Combine(Probe.root,"replay.txt")).Trim();
                var observed=Cargo();
                S("REPLAY expected "+previous+" actual "+observed);
                ReportPhysical();
                S((previous==observed?"OK":"FAIL")+" replay");
                GameDataSaveLoader.LoadGame("Benchmark");
                return;
            }
            bool roundTrip=Probe.mode=="logistics" || Probe.mode=="seedroute" || Probe.mode=="roundtrip";
            if(roundTrip && savedCargo!=null)
            {
                S("RELOADED "+Cargo());
                if (Probe.mode=="logistics") ReportPhysical();
                if(Cargo()!=savedCargo)throw new Exception("State changed on reload. Expected "+savedCargo+" got "+Cargo());
                S("OK reloaded "+savedCargo);if(Probe.mode=="logistics"){BeginDrawing();return;}
            }
            else if(Probe.mode=="daily") ObserveWork();
            else if(Probe.mode=="natural") Observe();
            else RunControlled();
            if (roundTrip && savedCargo==null)
            {
                using(var f=new StreamWriter(Path.Combine(Probe.root,"ids.tsv")))
                {
                    f.WriteLine("type\tid\thash");
                    foreach(var td in DefDatabase<ThingDef>.AllDefs)f.WriteLine($"ThingDef\t{td.defName}\t{td.shortHash}");
                    foreach(var td in DefDatabase<TerrainDef>.AllDefs)f.WriteLine($"TerrainDef\t{td.defName}\t{td.shortHash}");
                }
                savedCargo=Cargo();
                S("CARGO "+savedCargo);
                GameDataSaveLoader.SaveGame("After");
                GameDataSaveLoader.LoadGame("After");
                return;
            }
            S("DONE "+Probe.mode);
        }
        catch(Exception e){S("FAIL "+e);S("DONE failure");}
        finally{Find.TickManager.Pause();}
    }

    partial void RunControlled();
    sealed class State
    {
        public int id,start,steps,ticks,carried,hauling;
        public string kind,subject,at,source;
        public IntVec3 from,last;
        public int max;
    }
    Action<int> LogSeeds;
    void Observe()
    {
        const int length=120000;
        using var ledger=new StreamWriter(Path.Combine(Probe.root,"jobs.tsv"));
        ledger.WriteLine("pawn\tstart\tticks\tjob\titem\tsteps\tmovingTicks\tcarriedTicks\tmaxInHands\tfromX\tfromZ\ttoX\ttoZ\tsource\ttarget\tend");
        var states=new Dictionary<Pawn,State>();
        var members=map.mapPawns.FreeColonistsSpawned.ToList();
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var baseline=Tick;
        void Record(Pawn pawn,State s,string end)
        {
            ledger.WriteLine(string.Join("\t",pawn.thingIDNumber,s.start,s.ticks,s.kind,s.subject,s.steps,s.hauling,s.carried,s.max,
                s.from.x,s.from.z,s.last.x,s.last.z,s.source,s.at,end));
        }
        for(int i=0;i<length;i++)
        {
            foreach(var pawn in members)
            {
                if(!pawn.Spawned || pawn.Map!=map)continue;
                Job job=pawn.CurJob;
                int id=job?.loadID??-1;
                states.TryGetValue(pawn,out var s);
                if(s==null || s.id!=id || s.kind!=(job?.def?.defName??"idle"))
                {
                    if(s!=null)Record(pawn,s,"changed");
                    var a=job?.targetA??LocalTargetInfo.Invalid;
                    var b=job?.targetB??LocalTargetInfo.Invalid;
                    s=states[pawn]=new State{id=id,start=i,kind=job?.def?.defName??"idle",from=pawn.Position,last=pawn.Position,
                        subject=Item(a.Thing),source=Place(map,a.Cell),at=Place(map,b.Cell)};
                }
                s.ticks++;
                if(s.last!=pawn.Position){s.steps++;s.last=pawn.Position;}
                if(pawn.pather.Moving)s.hauling++;
                if(pawn.carryTracker.CarriedThing is Thing held)
                {
                    s.carried++;
                    s.max=Math.Max(s.max,held.stackCount);
                    if(s.subject=="-")s.subject=Item(held);
                    if(job!=null && s.at=="-")s.at=Place(map,s.kind=="UnloadYourHauledInventory" ? job.targetC.Cell : job.targetB.Cell);
                }
            }
            Find.TickManager.DoSingleTick();
            if(i%10000==9999){ledger.Flush();LogSeeds?.Invoke(i+1);S($"SERIES {i+1} {clock.ElapsedMilliseconds}ms");}
        }
        foreach(var pair in states)Record(pair.Key,pair.Value,"window");
        S($"LOG ticks={Tick-baseline} start={members.Count} end={map.mapPawns.FreeColonistsSpawned.Count}");
    }
}
