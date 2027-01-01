using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace HskSwarm;

public enum Caste { None, Antis, Venetis, Gnawler, Spitter, Weaver, Herald, Burrower, Bat, Reaper }
public enum Phase { Ready, Windup, Dragging, Recovering, Retreat }

public sealed class Order : IExposable
{
    public Pawn pawn;
    public Thing target;
    public IntVec3 cell = IntVec3.Invalid;
    public Phase phase;
    public int due, next, nextFlank;
    public int dragJob=-1, singingUntil, jumpUntil;
    internal bool jumpInitialized;
    public bool interrupted;
    public void ExposeData()
    {
        Scribe_References.Look(ref pawn, "insect");
        Scribe_References.Look(ref target, "victim");
        Scribe_Values.Look(ref cell, "point", IntVec3.Invalid);
        Scribe_Values.Look(ref phase, "action");
        Scribe_Values.Look(ref due, "due");
        Scribe_Values.Look(ref next, "next");
        Scribe_Values.Look(ref nextFlank, "flank");
        Scribe_Values.Look(ref dragJob, "dragJob", -1);
        Scribe_Values.Look(ref singingUntil, "chorusUntil");
        Scribe_Values.Look(ref jumpUntil, "recharge");
        Scribe_Values.Look(ref interrupted, "broken");
    }
}

public sealed class Pool : IExposable
{
    public IntVec3 cell;
    public int until;
    public void ExposeData()
    {
        Scribe_Values.Look(ref cell, "cell");
        Scribe_Values.Look(ref until, "until");
    }
}

public sealed class JobDriver_Telegraph : JobDriver
{
    public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
    protected override IEnumerable<Toil> MakeNewToils()
    {
        // A bounded job even if its owner has left the assault or a save is loaded without a target.
        yield return Toils_General.Wait(320);
    }
}

public sealed partial class Swarm : MapComponent
{
    private List<Order> orders = new();
    private List<Pool> pools = new();
    private readonly Dictionary<Pawn,Order> active = new();
    private readonly Dictionary<string,int> sounds = new();
    private int nextScan, nextFootstep;
    public Swarm(Map map) : base(map) { }
    static int Now => Find.TickManager.TicksGame;
    static JobDef Hold => DefDatabase<JobDef>.GetNamed("HSKSwarm_Telegraph");
    static HediffDef Silk => DefDatabase<HediffDef>.GetNamed("HSKSwarm_Silk");
    static HediffDef Chorus => DefDatabase<HediffDef>.GetNamed("HSKSwarm_Chorus");
    public IReadOnlyList<Order> Orders => orders;
    public IReadOnlyList<Pool> Pools => pools;

    internal static Caste Kind(Pawn p) => p?.def?.defName switch {
        "Antis" => Caste.Antis, "Venetis" => Caste.Venetis, "Gnawler" => Caste.Gnawler,
        "HSKSwarm_Spitter" => Caste.Spitter, "HSKSwarm_Weaver" => Caste.Weaver,
        "HSKSwarm_Herald" => Caste.Herald, "HSKSwarm_Burrower" => Caste.Burrower,
        "HSKSwarm_Bat" => Caste.Bat, "HSKSwarm_Reaper" => Caste.Reaper, _ => Caste.None
    };
    public static bool Assault(Pawn p) => p?.Spawned == true && !p.Dead && !p.Downed &&
        p.Faction?.def.defName == "Insectoid" && p.mindState?.duty?.def?.defName == "InsectoidSwarmAssault"
        && p.HostileTo(Faction.OfPlayer) && !p.InMentalState && Kind(p)!=Caste.None;

    public override void ExposeData()
    {
        if(Scribe.mode==LoadSaveMode.Saving){
            // A travelling/destroyed pawn must not leave a dangling map reference between two polls.
            var present=orders.Where(x=>x.pawn.MapHeld==map && !x.pawn.Dead &&
                (x.pawn.Spawned || x.pawn.ParentHolder is PawnFlyer)).ToList();
            Scribe_Collections.Look(ref present,"swarmActions",LookMode.Deep);
        }else Scribe_Collections.Look(ref orders,"swarmActions",LookMode.Deep);
        Scribe_Collections.Look(ref pools,"swarmAcid",LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit) {
            orders ??= new();
            pools ??= new();
            active.Clear();
            orders.RemoveAll(o => o?.pawn == null || !active.TryAdd(o.pawn,o));
            pools.RemoveAll(x => x == null || !x.cell.InBounds(map));
        }
    }

    private Order Track(Pawn p)
    {
        if (active.TryGetValue(p,out Order o)) return o;
        active[p] = o = new Order { pawn=p };
        orders.Add(o);
        InitJumper(o);
        return o;
    }
    private static void InitJumper(Order o)
    {
        if(o.jumpInitialized)return;
        if(Kind(o.pawn) is Caste.Antis or Caste.Venetis)
            Hooks.Prepare(o.pawn,o.jumpUntil-Now);
        o.jumpInitialized=true;
    }
    internal void SpendJump(Pawn p) => Track(p).jumpUntil=Now+1250;
    private void Scan()
    {
        nextScan = Now+60;
        foreach (var p in map.mapPawns.AllPawnsSpawned)
            if (p.Faction?.def.defName=="Insectoid" && Assault(p)) Track(p);
    }

    internal static int Working(Pawn p, string name)
    {
        int n=0;
        var set=p.health.hediffSet;
        foreach(var part in p.RaceProps.body.AllParts)
            if(part.def.defName==name && !set.PartIsMissing(part) &&
                set.GetPartHealth(part)>part.def.GetMaxHealth(p)*0.25f) n++;
        return n;
    }
    internal static bool Able(Pawn p, Caste kind) => kind switch {
        Caste.Antis or Caste.Venetis => Working(p,"InsectLeg")>=3 &&
            p.health.capacities.GetLevel(PawnCapacityDefOf.Moving)>=0.55f,
        Caste.Bat => Working(p,"Elytra")==2,
        Caste.Burrower or Caste.Reaper => Working(p,"AntisForeleg")==2,
        Caste.Herald => Working(p,"Antenna")>0,
        _ => Working(p,"InsectMouth")>0
    };

    internal void Play(string id,IntVec3 at,int gap=18)
    {
        if(!at.InBounds(map) || (sounds.TryGetValue(id,out var t) && Now<t))return;
        sounds[id]=Now+gap;
        DefDatabase<SoundDef>.GetNamed("HSKSwarm_"+id).PlayOneShot(new TargetInfo(at,map));
    }

    public override void MapComponentTick()
    {
        if(Now%10!=0)return;
        if(Now>=nextScan)Scan();
        UpdateAcid();
        for(int i=orders.Count-1;i>=0;i--){
            var o=orders[i];
            var p=o.pawn;
            // Keep the remaining cooldown while a flyer temporarily owns the pawn.
            if(!p.Spawned && !p.Dead && p.ParentHolder is PawnFlyer)continue;
            if(!Assault(p)||p.Map!=map){
                Cancel(o,0);
                active.Remove(p); orders.RemoveAt(i); continue;
            }
            if(Now>=nextFootstep && p.pather.Moving && Find.CurrentMap==map &&
                Find.CameraDriver.CurrentViewRect.Contains(p.Position)){
                nextFootstep=Now+50;
                Play("Scuttle",p.Position,50);
            }
            var k=Kind(p);
            InitJumper(o);
            if(o.singingUntil>Now && (p.stances.stunner.Stunned || p.IsBurning() || !Able(p,k)))
                o.singingUntil=0;
            if(o.phase!=Phase.Ready){
                Advance(o,k);
                continue;
            }
            if(o.next>Now || p.stances.stunner.Stunned || p.IsBurning() || k==Caste.Antis)continue;
            // Stagger searches and keep ordinary SkyAI jobs while looking for an opening.
            if((Now/10+p.thingIDNumber)%5==0) Choose(o,k);
        }
        if(Now%30==0)Rally();
    }

    private static void StopHold(Pawn p)
    {
        if(p.Spawned && !p.Dead && p.CurJobDef==Hold)
            p.jobs.EndCurrentJob(JobCondition.InterruptForced);
    }

    private void Cancel(Order o,int delay)
    {
        var p=o.pawn;
        bool stopDrag=o.phase==Phase.Dragging && p.Spawned && !p.Dead && p.CurJobDef==JobDefOf.Goto &&
            p.CurJob.loadID==o.dragJob;
        if(o.phase==Phase.Dragging) Play("Release",o.cell);
        o.dragJob=-1;
        o.target=null; o.phase=Phase.Ready; o.next=Now+delay;
        o.cell=IntVec3.Invalid; o.interrupted=false;
        if(stopDrag)p.jobs.EndCurrentJob(JobCondition.InterruptForced);
        else StopHold(o.pawn);
    }
    private void Aim(Order o,Thing t,IntVec3 cell,int ticks)
    {
        var p=o.pawn;
        o.phase=Phase.Windup; o.due=Now+ticks;
        o.target=t; o.cell=cell; o.interrupted=false;
        p.jobs.StartJob(JobMaker.MakeJob(Hold,cell),JobCondition.InterruptForced);
        p.rotationTracker.FaceCell(cell);
        Play(Kind(p).ToString(),p.Position);
        if(Kind(p) is Caste.Burrower or Caste.Reaper or Caste.Spitter or Caste.Bat or Caste.Weaver)
            MoteMaker.ThrowText(cell.ToVector3Shifted(),map,("HSKSwarm.Warn"+Kind(p)).Translate(),Color.yellow);
    }
    private void Recover(Order o,int ticks,int cooldown)
    {
        o.phase=Phase.Recovering;
        o.due=Now+ticks; o.next=Now+cooldown; o.target=null; o.interrupted=false;
    }

    internal void Hurt(Pawn p,DamageInfo hit,float amount)
    {
        if(amount<=0)return;
        if(active.TryGetValue(p,out var o)){
            if(o.phase==Phase.Dragging || (o.phase==Phase.Windup &&
                (amount>=5f || hit.Instigator is Pawn a && a.Position.AdjacentTo8WayOrInside(p.Position))))
                o.interrupted=true;
        }
        if(hit.Def.defName=="ToxicBite" && hit.Instigator is Pawn v && Kind(v)==Caste.Venetis &&
            v.Map==map && Assault(v) && p.HostileTo(v)){
            var r=Track(v);
            if(r.phase==Phase.Ready && Now>=r.next && Able(v,Caste.Venetis)){
                r.phase=Phase.Retreat; r.target=p; r.cell=p.Position; r.due=Now+10;
            }
        }
    }
}
