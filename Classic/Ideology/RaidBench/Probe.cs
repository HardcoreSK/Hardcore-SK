using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

// Compiled only as the last mod of a disposable test instance.
namespace RaidBench;

[StaticConstructorOnStartup]
public static class Test
{
    internal static readonly string Folder = GenFilePaths.SaveDataFolderPath;
    internal static readonly string Mode;
    static bool boot;
    static int frames;
    static Test()
    {
        var flag = Path.Combine(Folder, "probe.txt");
        if (!File.Exists(flag)) return;
        Mode = File.ReadAllText(flag).Trim();
        S("boot " + Mode);
        new Harmony("local.raid.bench").Patch(AccessTools.Method(typeof(Root_Entry), "Update"),
            postfix: new HarmonyMethod(typeof(Test), nameof(Menu)));
    }
    internal static void S(string line) => File.AppendAllText(Path.Combine(Folder,"proof.txt"),line+"\n");
    static void Menu()
    {
        if (boot || LongEventHandler.ShouldWaitForEvent || ++frames < 8) return;
        boot = true;
        GameDataSaveLoader.LoadGame("Benchmark");
    }
}
public class Bench : GameComponent
{
    bool finished;
    int frames;
    static int run;
    static long tickStart;
    static double tickCost;
    static int measured;
    static void BeginTick() => tickStart=Stopwatch.GetTimestamp();
    static void EndTick()
    {
        tickCost+=(Stopwatch.GetTimestamp()-tickStart)*1000.0/Stopwatch.Frequency;
        measured++;
    }
    readonly List<string> csv=new();
    void Series()
    {
        var ticks=Find.TickManager;
        if(lastFrame==0)
        {
            if(run==0)
                new Harmony("local.raid.frames").Patch(AccessTools.Method(typeof(TickManager),"DoSingleTick"),
                    prefix:new HarmonyMethod(typeof(Bench),nameof(BeginTick)),
                    postfix:new HarmonyMethod(typeof(Bench),nameof(EndTick)));
            run++;
            startTick=ticks.TicksGame;
            S("init pass="+run);
            Status(Find.CurrentMap);
            if(Test.Mode=="framesample"){S("PROFILE");System.Threading.Thread.Sleep(2500);}
            csv.Add("elapsed_ticks,frame_ms,tick_ms,tick_count");
        }
        else
        {
            double ms=(Stopwatch.GetTimestamp()-lastFrame)*1000.0/Stopwatch.Frequency;
            csv.Add(FormattableString.Invariant($"{ticks.TicksGame-startTick},{ms:F4},{tickCost:F4},{measured}"));
            if(ticks.TicksGame-startTick>=1800 || csv.Count>=4000)
            {
                finished=true;
                ticks.Pause();
                File.WriteAllLines(Path.Combine(Test.Folder,"pass"+run+".csv"),csv);
                Status(Find.CurrentMap);
                if(Test.Mode=="series" && run<3) GameDataSaveLoader.LoadGame("Benchmark");
                else S("DONE "+Test.Mode);
                return;
            }
        }
        if(ticks.Paused) ticks.CurTimeSpeed=TimeSpeed.Normal;
        measured=0;
        tickCost=0;
        lastFrame=Stopwatch.GetTimestamp();
    }
    int startTick;
    long lastFrame;
    readonly List<double> frameTimes=new();
    void MeasureFrame()
    {
        var ticks=Find.TickManager;
        if(ticks.Paused) ticks.CurTimeSpeed=TimeSpeed.Normal;
        long now=Stopwatch.GetTimestamp();
        if(lastFrame>0) frameTimes.Add((now-lastFrame)*1000.0/Stopwatch.Frequency);
        else startTick=ticks.TicksGame;
        lastFrame=now;
        if(frameTimes.Count<180) return;
        frameTimes.Sort();
        double sec=frameTimes.Sum()/1000;
        S(FormattableString.Invariant($"BENCH frames={frameTimes.Count} seconds={sec:F3} ticks={ticks.TicksGame-startTick} fps={frameTimes.Count/sec:F2} tps={(ticks.TicksGame-startTick)/sec:F2} p50={frameTimes[90]:F2} p95={frameTimes[171]:F2} max={frameTimes.Last():F2}"));
        ticks.Pause();
        Status(Find.CurrentMap);
        finished=true;
        S("DONE "+Test.Mode);
    }
    public Bench(Game game) {}
    static void S(string s) => Test.S(s);
    static void Status(Map m)
    {
        var attackers = m.mapPawns.SpawnedPawnsInFaction(Faction.OfPirates);
        S($"map {m.Size} tick={Find.TickManager.TicksGame} player={m.mapPawns.FreeColonistsSpawnedCount} raiders={attackers.Count} armed={attackers.Count(p=>p.equipment?.Primary!=null)} down={attackers.Count(p=>p.Downed)} attacking={attackers.Count(p=>p.GetLord()?.LordJob is LordJob_AssaultColony)}");
        S("jobs " + string.Join(" ",attackers.GroupBy(p=>p.CurJobDef?.defName).OrderByDescending(g=>g.Count()).Select(g=>g.Key+"="+g.Count())));
    }
    static void CheckGuards(Map map)
    {
        var type=AccessTools.TypeByName("HskLocal.RaidPerformance");
        if(type==null) return;
        var guard=AccessTools.Method(type,"CheckLevels");
        var node=AccessTools.Method(AccessTools.TypeByName("AncientMarketAI_Libraray.JobGier_EnterSubMap"),"TryGiveJob");
        if(Harmony.GetPatchInfo(node)?.Owners.Contains("hsk.custom.raidperformance")!=true) throw new Exception("Missing city guard");
        var enemy=map.mapPawns.SpawnedPawnsInFaction(Faction.OfPirates).First(p=>p.mindState.duty?.def!=DutyDefOf.Steal);
        var levels=AccessTools.TypeByName("AncientMarket_Libraray.MapComponent_Submap");
        var children=(System.Collections.IList)AccessTools.Field(levels,"submaps").GetValue(map.GetComponent(levels));
        bool Original(Pawn p)=>(bool)guard.Invoke(null,new object[]{p,null});
        if(children.Count!=0 || Original(enemy) || !Original(map.mapPawns.FreeColonistsSpawned.First())) throw new Exception("Empty map guard failed");
        // A nonempty backing list must always reach the original. Do not run
        // a game tick while the sentinel or temporary duty is in place.
        int index=children.Add(null);
        try { if(!Original(enemy)) throw new Exception("Level fallback failed"); }
        finally { children.RemoveAt(index); }
        var duty=enemy.mindState.duty;
        try
        {
            enemy.mindState.duty=new PawnDuty(DutyDefOf.Steal);
            if(!Original(enemy)) throw new Exception("Theft fallback failed");
        }
        finally {enemy.mindState.duty=duty;}
        if(Original(enemy)) throw new Exception("Stale level state");
        int count=0;
        foreach(var t in typeof(Pawn).Assembly.GetTypes())
        {
            if(t.IsSealedWithCache()!=t.IsSealed) throw new Exception("Bad sealed flag for "+t);
            count++;
        }
        S("OK guard empty, nonempty, empty again, player, stealing, type flags="+count);
    }
    static void Create(Map m)
    {
        var player=m.mapPawns.FreeColonistsSpawned.ToList();
        if (player.Count<1 || player.Count>40 || !m.IsPlayerHome || Faction.OfPirates==null || !Faction.OfPirates.HostileTo(Faction.OfPlayer)) throw new Exception("Invalid map or faction");
        var home = new IntVec3((int)player.Average(p=>p.Position.x),0,(int)player.Average(p=>p.Position.z));
        var cells=m.AllCells.Where(c=>c.Standable(m) && c.GetFirstPawn(m)==null && c.GetEdifice(m)==null && !c.OnEdge(m)).ToList();
        var near=cells.Where(c=>!c.Fogged(m)).OrderBy(c=>!m.areaManager.Home[c]).ThenBy(c=>c.DistanceToSquared(home)).Take(40).ToList();
        var outside=cells.Where(c=>!near.Contains(c) && c.DistanceToSquared(home)>30*30 && m.reachability.CanReachColony(c)).ToList();
        S($"init open={cells.Count} connected={outside.Count} visible={outside.Count(c=>!c.Fogged(m))} outsideHome={outside.Count(c=>!m.areaManager.Home[c])}");
        var line=Enumerable.Range(0,8).Select(i=>home+new IntVec3((int)(49*Math.Cos(i*Math.PI/4)),0,(int)(49*Math.Sin(i*Math.PI/4))))
            .Select(start=>outside.OrderBy(c=>c.DistanceToSquared(start)+(c.Roofed(m)?1000:0)+(m.areaManager.Home[c]?1500:0)+(c.Fogged(m)?2500:0)).Take(500).ToList())
            .Where(l=>l.Count==500).OrderBy(l=>l.Last().DistanceToSquared(l.First())).First();
        S("init center="+home+" entry="+line.First()+" homeCells="+near.Count);
        Rand.PushState(865433);
        try
        {
            for(int i=player.Count;i<40;i++)
                GenSpawn.Spawn(PawnGenerator.GeneratePawn(player[0].kindDef,Faction.OfPlayer),near[i-player.Count],m);
            var team=new List<Pawn>();
            var clock=Stopwatch.StartNew();
            for(int i=0;i<500;i++)
            {
                var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Pirate,Faction.OfPirates);
                GenSpawn.Spawn(p,line[i],m);
                team.Add(p);
                if(team.Count%100==0) S("init generated="+team.Count+" ms="+clock.ElapsedMilliseconds);
            }
            LordMaker.MakeNewLord(Faction.OfPirates,new LordJob_AssaultColony(Faction.OfPirates),m,team);
            Find.CameraDriver.SetRootPosAndSize(((home+line.First())/2).ToVector3Shifted(),40f);
        }
        finally { Rand.PopState(); }
        Status(m);
        if(m.mapPawns.FreeColonistsSpawnedCount!=40 || m.mapPawns.SpawnedPawnsInFaction(Faction.OfPirates).Count!=500) throw new Exception("Wrong counts");
        GameDataSaveLoader.SaveGame("Benchmark");
    }
    static void Window(int n)
    {
        var times=new double[n];
        long alloc=GC.GetTotalAllocatedBytes(false);
        int gen=GC.CollectionCount(0),start=Find.TickManager.TicksGame;
        long last=Stopwatch.GetTimestamp();
        for(int i=0;i<n;i++)
        {
            Find.TickManager.DoSingleTick();
            long now=Stopwatch.GetTimestamp();
            times[i]=(now-last)*1000.0/Stopwatch.Frequency;
            last=now;
        }
        long bytes=GC.GetTotalAllocatedBytes(false)-alloc;
        Array.Sort(times);
        S(FormattableString.Invariant($"BENCH start={start} n={n} ms={times.Average():F3} tps={1000/times.Average():F2} p50={times[n/2]:F3} p95={times[(int)(n*.95)]:F3} max={times[n-1]:F3} kb={bytes/1024/n} gc0={GC.CollectionCount(0)-gen}"));
        if(Test.Mode=="timers") Timers.Dump(times.Sum());
    }
    public override void GameComponentUpdate()
    {
        if(finished || Test.Mode==null || Current.ProgramState!=ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap==null) return;
        if(Test.Mode=="series" || Test.Mode=="framesample")
        {
            if(++frames<12){Find.TickManager.Pause();return;}
            try {Series();}
            catch(Exception e) {finished=true;S("FAIL "+e);S("DONE failed");}
            return;
        }
        if(lastFrame>0) {MeasureFrame();return;}
        Find.TickManager.Pause();
        if(++frames<12) return;
        finished=true;
        try
        {
            var m=Find.CurrentMap;
            Status(m);
            if(Test.Mode=="seed") Create(m);
            else if(Test.Mode=="timers" && run==2)
            {
                if(m.mapPawns.SpawnedPawnsInFaction(Faction.OfPirates).Count>=500) throw new Exception("Original copy expected");
                Window(180);
                Status(m);
                S("OK original copy");
            }
            else if(Test.Mode=="timers" && run==1)
            {
                CheckGuards(m);
                Window(60);
                Status(m);
                S("OK reload After");
                if(File.Exists(Path.Combine(Test.Folder,"Saves","Original.rws")))
                {
                    run++;
                    GameDataSaveLoader.LoadGame("Original");
                    return;
                }
            }
            else
            {
                if(Test.Mode=="sample"){S("PROFILE");System.Threading.Thread.Sleep(3000);}
                if(Test.Mode=="timers") Timers.Install();
                Rand.PushState(246801);
                try { foreach(int n in new[]{30,90,120,240,240}) {Window(n);Status(m);} }
                finally { Rand.PopState(); }
                if(Test.Mode=="timers" && AccessTools.TypeByName("HskLocal.RaidPerformance")!=null)
                {
                    CheckGuards(m);
                    GameDataSaveLoader.SaveGame("After");
                    if(!File.Exists(Path.Combine(Test.Folder,"Saves","After.rws"))) throw new Exception("Save failed");
                    run++;
                    GameDataSaveLoader.LoadGame("After");
                    return;
                }
                if(Test.Mode=="sample") System.Threading.Thread.Sleep(12000);
                else if(Test.Mode=="roundtrip") GameDataSaveLoader.SaveGame("After");
                else {
                    if(Test.Mode=="frame"){S("PROFILE");System.Threading.Thread.Sleep(2500);}
                    finished=false; MeasureFrame(); return;
                }
            }
        }
        catch(Exception e) {S("FAIL "+e);}
        S("DONE "+Test.Mode);
    }
}

internal static class Timers
{
    sealed class Counter { public int Calls; public long Ticks; }
    static int thread;
    static readonly Dictionary<MethodBase,Counter> counters=new();
    public static void Install()
    {
        thread=Environment.CurrentManagedThreadId;
        var h=new Harmony("local.raid.timers");
        void Watch(Type type,params string[] methods)
        {
            if(type==null) return;
            foreach(var m in AccessTools.GetDeclaredMethods(type).Where(x=>methods.Contains(x.Name)))
            {
                counters[m]=new Counter();
                Test.S("timer "+type.Name+"."+m.Name+" "+string.Join(",",Harmony.GetPatchInfo(m)?.Owners.AsEnumerable()??Array.Empty<string>()));
                h.Patch(m, prefix:new HarmonyMethod(typeof(Timers),nameof(Start)){priority=Priority.First},
                    postfix:new HarmonyMethod(typeof(Timers),nameof(Stop)){priority=Priority.Last});
            }
        }
        Watch(typeof(Pawn),"Tick","TickInterval","CheckForDisturbedSleep","HearClamor","NotifyLordOfClamor","TickRare");
        Watch(typeof(Pawn_HealthTracker),"HealthTick","HealthTickInterval");
        Watch(typeof(Pawn_JobTracker),"JobTrackerTick","JobTrackerTickInterval","DetermineNextJob");
        Watch(typeof(Pawn_PathFollower),"PatherTick","TryEnterNextPathCell");
        Watch(typeof(Pawn_MindState),"MindStateTickInterval");
        Watch(typeof(Pawn_NeedsTracker),"NeedsTrackerTickInterval");
        Watch(typeof(Pawn_EquipmentTracker),"EquipmentTrackerTick");
        Watch(typeof(AttackTargetFinder),"BestAttackTarget");
        Watch(typeof(Map),"MapPreTick","MapPostTick");
        Watch(typeof(MapPawns),"get_AllPawnsUnspawned");
        Watch(typeof(GenClamor),"DoClamor");
        Watch(typeof(JobGiver_Work),"TryIssueJobPackage");
        Watch(typeof(RimWorld.Planet.World),"WorldTick");
        Watch(AccessTools.TypeByName("AncientMarketAI_Libraray.JobGier_EnterSubMap"),"TryGiveJob");
        Watch(AccessTools.TypeByName("CombatExtended.Verb_ShootCE"),"VerbTickCE");
        Watch(AccessTools.TypeByName("HSKTacticalAI.PositionFinder"),"Flood");
    }
    static void Start(out long __state) => __state=Stopwatch.GetTimestamp();
    static void Stop(MethodBase __originalMethod,long __state)
    {
        long end=Stopwatch.GetTimestamp();
        if(thread!=Environment.CurrentManagedThreadId || __state==0) return;
        var count=counters[__originalMethod];
        count.Calls++;
        count.Ticks+=end-__state;
    }
    internal static void Dump(double elapsed)
    {
        foreach(var pair in counters.OrderByDescending(c=>c.Value.Ticks))
        {
            var m=pair.Key;
            var c=pair.Value;
            double ms=c.Ticks*1000.0/Stopwatch.Frequency;
            Test.S(FormattableString.Invariant($"TIME {m.DeclaringType.Name}.{m.Name} {c.Calls} {ms:F1} {ms/elapsed*100:F2}"));
            c.Calls=0; c.Ticks=0;
        }
    }
}
