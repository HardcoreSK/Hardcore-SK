using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HskSwarm;

public sealed partial class Swarm
{
    private bool Visible(IntVec3 a, IntVec3 b) =>
        a.InBounds(map) && b.InBounds(map) && GenSight.LineOfSight(a,b,map,true);
    private bool Open(IntVec3 c) => c.InBounds(map,2) && c.Standable(map) && c.GetFirstPawn(map)==null &&
        !c.ContainsStaticFire(map) && !pools.Any(x=>x.cell.DistanceToSquared(c)<=2);
    private bool Outside(IntVec3 c) => c.InBounds(map) && !c.Roofed(map) && c.GetRoom(map)?.TouchesMapEdge==true;
    private static bool Obstacle(Building b) => b?.Spawned==true && b.Faction==Faction.OfPlayer &&
        b.def.useHitPoints && (b is Building_Door door ? !door.Open : b.def.IsWall && !b.def.building.isNaturalRock);

    private Building Barrier(Pawn p, bool burrow)
    {
        if(burrow&&!Outside(p.Position))return null;
        foreach(var c in GenRadial.RadialCellsAround(p.Position,burrow?4.1f:1.45f,false)){
            if(!c.InBounds(map))continue;
            var b=c.GetEdifice(map);
            if(!Obstacle(b)||!Visible(p.Position,c))continue;
            if(orders.Any(s=>s.target==b && s.phase==Phase.Windup))continue;
            return b;
        }
        return null;
    }

    private Pawn Enemy(Pawn p,int dist,bool rear=false,bool fallen=false)
    {
        Pawn best=null;
        float score=float.MinValue;
        foreach(var other in map.mapPawns.FreeColonistsSpawned){
            if(other.Dead||other.Downed!=fallen||!p.HostileTo(other))continue;
            var d=p.Position.DistanceToSquared(other.Position);
            if(d>dist*dist || !Visible(p.Position,other.Position))continue;
            if(fallen&&(other.InBed()||orders.Any(o=>o.target==other)))continue;
            if(rear && (d<16 || other.Position.Roofed(map)))continue;
            float value=rear?(other.equipment?.Primary?.def.IsRangedWeapon==true?200:0)+d:-d;
            if(value>score){best=other;score=value;}
        }
        return best;
    }
    private static void Go(Pawn p,IntVec3 c,int ticks)
    {
        var job=JobMaker.MakeJob(JobDefOf.Goto,c,ticks);
        job.locomotionUrgency=LocomotionUrgency.Sprint;
        p.jobs.StartJob(job,JobCondition.InterruptForced);
    }
    private void Choose(Order o,Caste k)
    {
        Pawn p=o.pawn;
        if(!Able(p,k)||p.stances.FullBodyBusy || p.CurJobDef==Hold)return;
        switch(k){
        case Caste.Venetis:
            if(Now<o.nextFlank)break;
            o.nextFlank=Now+360;
            var prey=Enemy(p,10);
            if(prey==null || p.Position.DistanceToSquared(prey.Position)<12)break;
            var d=prey.Position-p.Position;
            var side=new IntVec3(-Math.Sign(d.z),0,Math.Sign(d.x));
            if((p.thingIDNumber&1)!=0)side=-side;
            foreach(var sign in new[]{1,-1}){
                var c=prey.Position+side*(sign*3);
                if(!Open(c)||!Visible(p.Position,c)||!Visible(c,prey.Position)||
                    !p.CanReach(c,PathEndMode.OnCell,Danger.Deadly))continue;
                Go(p,c,150);
                break;
            }
            break;
        case Caste.Gnawler:
        case Caste.Burrower:
            var wall=Barrier(p,k==Caste.Burrower);
            if(wall!=null)Aim(o,wall,wall.Position,k==Caste.Burrower?180:100);
            break;
        case Caste.Spitter:
        case Caste.Weaver:
            var enemy=Enemy(p,k==Caste.Spitter?10:7);
            if(enemy==null||p.Position.DistanceToSquared(enemy.Position)<8)break;
            if(k==Caste.Weaver && Entangled(enemy))break;
            if(k==Caste.Spitter && pools.Any(x=>x.cell.DistanceToSquared(enemy.Position)<=5))break;
            Aim(o,enemy,enemy.Position,k==Caste.Spitter?120:75);
            break;
        case Caste.Herald:
            if(Enemy(p,18)!=null && orders.Any(s=>s!=o && s.pawn.Spawned && s.pawn.Position.DistanceToSquared(p.Position)<=100))
                Aim(o,null,p.Position,65);
            break;
        case Caste.Bat:
            if(!Outside(p.Position))break;
            var archer=Enemy(p,10,true);
            if(archer==null)break;
            foreach(var c in GenRadial.RadialCellsAround(archer.Position,1.45f,false)){
                if(!Open(c)||!Outside(c)||!Visible(p.Position,c)||!Visible(c,archer.Position)||p.Position.DistanceToSquared(c)>100)continue;
                Aim(o,archer,c,95); break;
            }
            break;
        case Caste.Reaper:
            var fallen=Enemy(p,5,false,true);
            if(fallen==null||!Outside(fallen.Position))break;
            if(!fallen.Position.AdjacentTo8WayOrInside(p.Position)){
                if(p.CanReach(fallen,PathEndMode.Touch,Danger.Deadly)){
                    var job=JobMaker.MakeJob(JobDefOf.Goto,fallen.Position,115);
                    p.jobs.StartJob(job,JobCondition.InterruptForced);
                    o.next=Now+100;
                }
            }else Aim(o,fallen,fallen.Position,110);
            break;
        }
    }

    private void Advance(Order o,Caste k)
    {
        var p=o.pawn;
        if(o.phase==Phase.Recovering){
            if(Now>=o.due || p.CurJobDef!=Hold)Cancel(o,Math.Max(0,o.next-Now));
            return;
        }
        if(o.interrupted || p.stances.stunner.Stunned || p.IsBurning() || !Able(p,k)){
            Cancel(o,320);return;
        }
        if(o.phase==Phase.Retreat){
            if(Now>=o.due)Retreat(o);
            return;
        }
        if(o.phase==Phase.Dragging){Drag(o);return;}
        if(p.CurJobDef!=Hold||!o.cell.InBounds(map)||
          (k!=Caste.Herald && (o.target?.Map!=map || !Visible(p.Position,o.cell)))){
            Cancel(o,240);return;
        }
        if(Now<o.due)return;
        switch(k){
        case Caste.Gnawler:
        case Caste.Burrower:
            bool dig=k==Caste.Burrower;
            if(o.target is Building b && Obstacle(b) && b.Position==o.cell &&
                (dig?Outside(p.Position)&&p.Position.DistanceToSquared(o.cell)<=17:p.Position.AdjacentTo8WayOrInside(o.cell))){
                // Only the marked obstacle takes damage. No pawn is teleported across it.
                b.TakeDamage(new DamageInfo(DamageDefOf.Blunt,dig?170:105,5f,instigator:p));
                FleckMaker.ThrowDustPuff(o.cell.ToVector3Shifted(),map,1.5f);
            }
            Recover(o,dig?90:80,dig?920:550);break;
        case Caste.Spitter:
            if(o.cell.Walkable(map) && !pools.Any(x=>x.cell.DistanceToSquared(o.cell)<=5))
                pools.Add(new Pool{cell=o.cell,until=Now+300});
            Recover(o,40,940);break;
        case Caste.Weaver:
            if(o.target is Pawn q && !q.Dead && !q.Downed && q.Position==o.cell && q.HostileTo(p) && !Entangled(q))
                Temporary(q,Silk,360);
            Recover(o,30,820);break;
        case Caste.Herald:
            Recover(o,60,780);
            o.cell=p.Position;
            o.singingUntil=Now+300;
            Focus(p);
            break;
        case Caste.Bat:
            var landing=o.cell;
            bool valid=Open(landing)&&Outside(landing)&&Outside(p.Position)&&p.Position.DistanceToSquared(landing)<=100;
            Cancel(o,1000);
            if(valid)Fly(p,landing,false);
            break;
        case Caste.Reaper:
            if(o.target is not Pawn victim||!SafeGrip(p,victim)){Cancel(o,300);break;}
            BeginDrag(o,victim);break;
        default: Cancel(o,240);break;
        }
    }

    private void Retreat(Order o)
    {
        var p=o.pawn;
        var jumper=Hooks.Jumper(p);
        if(jumper!=null && Hooks.Ready(jumper)){
            foreach(var c in GenRadial.RadialCellsAround(p.Position,2.1f,4f)
                     .OrderByDescending(c=>c.DistanceToSquared(o.cell))){
                if(!Open(c)||!Visible(p.Position,c)||c.DistanceToSquared(o.cell)<9)continue;
                Cancel(o,600);
                Play("Venetis",p.Position);
                Hooks.Spend(jumper);
                Fly(p,c,true);
                return;
            }
        }
        Cancel(o,120);
    }

    private void Fly(Pawn p,IntVec3 dest,bool jump)
    {
        // Use the pack's flyer, keeping normal pathing, drawing and load behavior.
        var flyer=PawnFlyer.MakeFlyer(ThingDef.Named("AnimalJumper"),p,dest,
            jump?DefDatabase<EffecterDef>.GetNamed("Insectoid_Jumping"):null,SoundDefOf.Corpse_Drop);
        if(flyer!=null)GenSpawn.Spawn(flyer,dest,map);
    }

    private static void Temporary(Pawn p,HediffDef def,int duration)
    {
        var h=p.health.hediffSet.GetFirstHediffOfDef(def)??p.health.AddHediff(def);
        var timed=h?.TryGetComp<HediffComp_Disappears>();
        if(timed!=null)timed.ticksToDisappear=duration;
    }
    // Signal one visible target to up to two unengaged front-liners once per call.
    // The usual SkyAI lord still owns the attack and can call it off.
    private void Focus(Pawn singer)
    {
        var target=Enemy(singer,12);
        if(target==null)return;
        int left=2;
        foreach(var o in orders){
            var p=o.pawn;
            if(Kind(p)!=Caste.Antis || !Assault(p) || p.stances.FullBodyBusy || p.stances.stunner.Stunned ||
               p.IsBurning() || p.CurJobDef==JobDefOf.AttackMelee || p.Position.DistanceToSquared(singer.Position)>100 ||
               !Visible(singer.Position,p.Position) || !Visible(p.Position,target.Position) ||
               !p.CanReach(target,PathEndMode.Touch,Danger.Deadly))continue;
            p.mindState.enemyTarget=target;
            if(--left==0)break;
        }
    }
    private void Rally()
    {
        foreach(var o in orders){
            if(Kind(o.pawn)!=Caste.Herald || !Assault(o.pawn) || o.singingUntil<=Now ||
                !Able(o.pawn,Caste.Herald) || o.pawn.stances.stunner.Stunned)continue;
            foreach(var ally in orders){
                var p=ally.pawn;
                if(p!=o.pawn && Assault(p) && p.Position.DistanceToSquared(o.pawn.Position)<=100 &&
                    Visible(o.pawn.Position,p.Position))Temporary(p,Chorus,35);
            }
        }
    }

    private IEnumerable<IntVec3> Zone(IntVec3 c)
    {
        foreach(var x in GenRadial.RadialCellsAround(c,1.45f,true))
            if(x.InBounds(map) && x.Walkable(map) && (x==c||Visible(c,x)))yield return x;
    }
    private void UpdateAcid()
    {
        pools.RemoveAll(x=>x.until<=Now);
        if(pools.Count==0 || Now%60!=0)return;
        var hit=new HashSet<Pawn>();
        foreach(var pool in pools)
            foreach(var c in Zone(pool.cell))
                foreach(var thing in c.GetThingList(map))
                    if(thing is Pawn occupant)hit.Add(occupant);
        foreach(var p in hit)
            if(p.Map==map && !p.Dead && !p.Downed && p.Faction?.def.defName!="Insectoid")
                p.TakeDamage(new DamageInfo(DefDatabase<DamageDef>.GetNamed("AcidBurn"),2f,0.2f));
    }
}
