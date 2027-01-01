using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskSwarm;

[StaticConstructorOnStartup]
internal static class Hooks
{
    static readonly Type jump=AccessTools.TypeByName("SK.CompPawnJumper");
    static readonly MethodInfo available=AccessTools.Method(jump,"Available");
    static readonly MethodInfo spend=AccessTools.Method(jump,"UsedOnce");
    static readonly MethodInfo charges=AccessTools.Method(jump,"SetRemainingCharges");
    static readonly FieldInfo timer=AccessTools.Field(jump,"jumpCooldownCounter");
    static readonly FieldInfo loaded=AccessTools.Field(jump,"reloaded");
    internal static ThingComp Jumper(Pawn p) => p.AllComps.FirstOrDefault(c=>c.GetType()==jump);
    internal static bool Ready(ThingComp c)=>(bool)available.Invoke(c,null);
    internal static void Spend(ThingComp c)=>spend.Invoke(c,null);
    internal static void Prepare(Pawn p,int remaining)
    {
        var c=Jumper(p);
        if(c==null || p.needs?.rest==null)return;
        // Core SK starts with reloaded=false and does not serialize the timer.
        // Mirror the original 1250 tick cooldown for these two raiders only.
        charges.Invoke(c,null);
        loaded.SetValue(c,remaining<=0);
        timer.SetValue(c,remaining<=0?0:Math.Clamp(1250-remaining,0,1249));
    }

    static Hooks()
    {
        var h=new Harmony("hsk.local.insectoidswarm");
        HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(Hooks),name);
        h.Patch(AccessTools.Method(jump,"CanBeUsed"),postfix:Patch(nameof(Legs)));
        h.Patch(AccessTools.Method(jump,"TryJump"),prefix:Patch(nameof(SaveCharge)));
        h.Patch(AccessTools.Method(jump,"Jump"),prefix:Patch(nameof(Leap)));
        h.Patch(spend,postfix:Patch(nameof(Spent)));
        h.Patch(AccessTools.Method(typeof(Pawn),nameof(Pawn.PostApplyDamage)),postfix:Patch(nameof(Hit)));
        h.Patch(AccessTools.Method(typeof(Pawn),nameof(Pawn.GetGizmos)),postfix:Patch(nameof(Help)));
        h.Patch(AccessTools.Method(typeof(Pawn),nameof(Pawn.GetInspectString)),postfix:Patch(nameof(Inspect)));
    }
    private static void Spent(ThingComp __instance)
    {
        if(__instance.parent is not Pawn p || !Swarm.Assault(p))return;
        timer.SetValue(__instance,0);
        p.Map.GetComponent<Swarm>()?.SpendJump(p);
    }
    private static void Legs(ThingComp __instance,ref bool __result)
    {
        if(__result && __instance.parent is Pawn p && Swarm.Assault(p))__result=Swarm.Able(p,Swarm.Kind(p));
    }
    private static bool SaveCharge(ThingComp __instance) =>
        __instance.parent is not Pawn p || Swarm.Kind(p)!=Caste.Venetis || !Swarm.Assault(p);
    private static void Leap(ThingComp __instance)
    {
        if(__instance.parent is Pawn p && Swarm.Assault(p))p.Map.GetComponent<Swarm>()?.Play("Antis",p.Position);
    }
    private static void Hit(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
    {
        if(__instance.Spawned && (Swarm.Kind(__instance)!=Caste.None || dinfo.Def.defName=="ToxicBite"))
            __instance.Map.GetComponent<Swarm>()?.Hurt(__instance,dinfo,totalDamageDealt);
    }
    private static void Help(Pawn __instance,ref IEnumerable<Gizmo> __result)
    {
        if(__instance.Spawned && __instance.IsFreeColonist && __instance.Map.GetComponent<Swarm>() is Swarm s)
            __result=s.Commands(__instance,__result);
    }
    private static void Inspect(Pawn __instance,ref string __result)
    {
        if(!__instance.Spawned || __instance.Map.GetComponent<Swarm>() is not Swarm s)return;
        var line=s.Info(__instance);
        if(!line.NullOrEmpty())__result=__result.NullOrEmpty()?line:__result+"\n"+line;
    }
}

public sealed partial class Swarm
{
    internal string Info(Pawn p)
    {
        if(p.Faction==Faction.OfPlayer && Trapped(p))return "HSKSwarm.Rescue".Translate();
        if(!Assault(p))return null;
        var k=Kind(p);
        string text=("HSKSwarm.Info"+k).Translate();
        if(!Able(p,k))return text+"\n"+"HSKSwarm.Wounded".Translate();
        if(!active.TryGetValue(p,out var o))return text;
        if(o.phase==Phase.Dragging)return text+"\n"+"HSKSwarm.Drag".Translate();
        if(o.phase==Phase.Windup)return text+"\n"+"HSKSwarm.Countdown".Translate(Math.Max(0,o.due-Now)/60f);
        return text;
    }

    private readonly Dictionary<(string,float),Graphic> images=new();
    private void Paint(string name,IntVec3 c,float size,AltitudeLayer layer=AltitudeLayer.MoteOverhead)
    {
        if(!images.TryGetValue((name,size),out var g)){
            g=GraphicDatabase.Get<Graphic_Single>("Effects/HSKSwarm/"+name,ShaderDatabase.Cutout,new Vector2(size,size),Color.white);
            images.Add((name,size),g);
        }
        g.DrawWorker(c.ToVector3ShiftedWithAltitude(layer),Rot4.North,null,null,0f);
    }
    public override void MapComponentDraw()
    {
        if(map!=Find.CurrentMap || Current.ProgramState!=ProgramState.Playing)return;
        var view=Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
        foreach(var pool in pools)if(view.Contains(pool.cell)){
            Paint("Acid",pool.cell,2.7f,AltitudeLayer.Filth);
            GenDraw.DrawFieldEdges(Zone(pool.cell).ToList(),Color.green);
        }
        foreach(var o in orders){
            if(!o.pawn.Spawned || o.pawn.Map!=map)continue;
            if(o.singingUntil>Now && view.Contains(o.pawn.Position))Paint("Call",o.pawn.Position,0.9f);
            if(!o.cell.IsValid || !view.Contains(o.cell))continue;
            var k=Kind(o.pawn);
            if(o.phase==Phase.Dragging && o.target is Pawn v && v.Map==map){
                GenDraw.DrawLineBetween(o.pawn.DrawPos,v.DrawPos,SimpleColor.Red,0.12f);
                continue;
            }
            if(o.phase!=Phase.Windup)continue;
            if(k==Caste.Herald){Paint("Call",o.cell,1.3f);continue;}
            if(k==Caste.Burrower)Paint("Crack",o.cell,1.65f);
            var cells=k==Caste.Spitter?Zone(o.cell).ToList():new List<IntVec3>{o.cell};
            GenDraw.DrawFieldEdges(cells,Now%30<15?Color.red:Color.yellow);
            GenDraw.DrawLineBetween(o.pawn.DrawPos,o.cell.ToVector3Shifted(),SimpleColor.Red,0.07f);
        }
        foreach(var p in map.mapPawns.FreeColonistsSpawned)
            if(view.Contains(p.Position) && Entangled(p))Paint("Silk",p.Position,1.65f);
    }
}
