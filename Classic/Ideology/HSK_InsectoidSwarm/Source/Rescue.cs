using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskSwarm;

public sealed partial class Swarm
{
    private static bool Entangled(Pawn p) => p?.health?.hediffSet.HasHediff(Silk)==true;
    private bool SafeGrip(Pawn p,Pawn v) => v?.Spawned==true && v.Map==map && !v.Dead && v.Downed &&
        v.Faction==Faction.OfPlayer && v.HostileTo(p) && !v.InBed() && Outside(v.Position) &&
        v.Position.AdjacentTo8WayOrInside(p.Position) && Visible(p.Position,v.Position);

    private void BeginDrag(Order o,Pawn v)
    {
        var p=o.pawn;
        // A short, visible pull away from the colony. The victim never enters a holder.
        var away=p.Position-map.Center;
        var direction=new IntVec3(Math.Sign(away.x),0,Math.Sign(away.z));
        if(direction==IntVec3.Zero)direction=IntVec3.North;
        var c=GenRadial.RadialCellsAround(p.Position,4f,8f)
            .Where(x=>x.InBounds(map,5) && Outside(x) && Open(x) && Visible(p.Position,x))
            .OrderBy(x=>x.DistanceToSquared(p.Position+direction*8))
            .FirstOrDefault(x=>p.CanReach(x,PathEndMode.OnCell,Danger.Some));
        if(c==IntVec3.Zero){Cancel(o,350);return;}
        o.phase=Phase.Dragging; o.cell=p.Position; o.due=Now+330;
        var job=JobMaker.MakeJob(JobDefOf.Goto,c,330);
        job.locomotionUrgency=LocomotionUrgency.Walk;
        o.dragJob=job.loadID;
        p.jobs.StartJob(job,JobCondition.InterruptForced);
    }
    private void Drag(Order o)
    {
        var p=o.pawn;
        if(o.target is not Pawn v || v.Map!=map || v.Dead || !v.Downed || v.InBed() ||
            v.Faction!=Faction.OfPlayer || !v.HostileTo(p) || p.CurJobDef!=JobDefOf.Goto || p.CurJob.loadID!=o.dragJob ||
            !p.Position.AdjacentTo8WayOrInside(o.cell) || !v.Position.AdjacentTo8WayOrInside(o.cell) ||
            !Outside(p.Position)||!Outside(o.cell)||!o.cell.InBounds(map,4) || Now>=o.due ||
            !o.cell.Standable(map)||o.cell.ContainsStaticFire(map)||
            !Visible(v.Position,o.cell) || !Visible(o.cell,p.Position) ||
            pools.Any(x=>x.cell.DistanceToSquared(o.cell)<=2)){
            Cancel(o,900); return;
        }
        if(p.Position==o.cell)return;
        if(o.cell.GetFirstPawn(map) is Pawn block && block!=v){Cancel(o,900);return;}
        // Follow the last valid adjacent cell only. Rescue, caravans and interrupted jobs take precedence.
        v.Position=o.cell;
        v.Notify_Teleported(false);
        o.cell=p.Position;
    }

    private Order Captor(Pawn v) => orders.FirstOrDefault(x=>x.phase==Phase.Dragging && x.target==v);
    private bool Trapped(Pawn v) => Entangled(v) || Captor(v)!=null;
    private bool CanHelp(Pawn helper,Pawn v) => helper!=v && helper.Map==map && v.Map==map &&
        helper.Faction==Faction.OfPlayer && v.Faction==Faction.OfPlayer && !helper.Dead && !helper.Downed &&
        !helper.InMentalState && !helper.stances.stunner.Stunned && !Entangled(helper) &&
        helper.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
        helper.Position.AdjacentTo8WayOrInside(v.Position) && Visible(helper.Position,v.Position);

    internal bool Release(Pawn helper,Pawn v)
    {
        if(!CanHelp(helper,v))return false;
        var h=v.health.hediffSet.GetFirstHediffOfDef(Silk);
        var captor=Captor(v);
        if(h==null && captor==null)return false;
        if(h!=null)v.health.RemoveHediff(h);
        if(captor!=null)Cancel(captor,900);
        Play("Release",v.Position);
        return true;
    }

    internal IEnumerable<Gizmo> Commands(Pawn selected,IEnumerable<Gizmo> ordinary)
    {
        foreach(var g in ordinary)yield return g;
        foreach(var v in map.mapPawns.FreeColonistsSpawned){
            if(!Trapped(v))continue;
            var helper=selected==v?map.mapPawns.FreeColonistsSpawned.FirstOrDefault(x=>CanHelp(x,v)):selected;
            if(selected!=v&&!CanHelp(selected,v))continue;
            var cmd=new Command_Action {
                defaultLabel="HSKSwarm.Free".Translate(v.LabelShortCap),
                defaultDesc="HSKSwarm.Rescue".Translate(),
                icon=ContentFinder<UnityEngine.Texture2D>.Get("Effects/HSKSwarm/Silk"),
                action=()=>{if(helper!=null)Release(helper,v);}
            };
            if(helper==null)cmd.Disable("HSKSwarm.Near".Translate());
            yield return cmd;
        }
    }
}
