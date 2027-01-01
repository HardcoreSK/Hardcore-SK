using System;
using System.Linq;
using System.Runtime.CompilerServices;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskWorkshop;
// Only six Kiiro hand weapons used a projectile with a poison carrier.
// Keep the CE projectile, armour and damage worker. A missed shot still costs a dose.
internal static class Coating {
    sealed class Dose { internal int kind; }
    static readonly ConditionalWeakTable<ProjectileCE,Dose> armed=new();
    static readonly string[] effects={"","Kiiro_ParalyticPoison","Kiiro_DeadlyPoison"};
    static System.Reflection.FieldInfo toggle;
    internal static void Init(Harmony h){
        toggle=AccessTools.Field("Kiiro.Apparel_PoisonBottle:Switch");
        if(toggle==null)throw new InvalidOperationException("Missing Kiiro 1.7 poison control");
        foreach(var method in AccessTools.GetDeclaredMethods(typeof(ProjectileCE)).Where(m=>m.Name=="Launch"))
            h.Patch(method,postfix:new HarmonyMethod(typeof(Coating),nameof(Launch)));
        h.Patch(AccessTools.Method(typeof(ProjectileCE),nameof(ProjectileCE.ExposeData)),postfix:new HarmonyMethod(typeof(Coating),nameof(Expose)));
        h.Patch(AccessTools.Method(typeof(BulletCE),"Impact"),prefix:new HarmonyMethod(typeof(Coating),nameof(Before)),postfix:new HarmonyMethod(typeof(Coating),nameof(After)));
    }
    static void Launch(ProjectileCE __instance,object equipment,Thing launcher){
        if(launcher is not Pawn pawn || pawn.apparel==null)return;
        var source=(equipment as Thing)?.def??equipment as ThingDef;
        if(source?.defName is not ("Kiiro_HunterBow" or "Kiiro_RecurveBow" or "Kiiro_LongBow" or "Kiiro_CrossBow" or "Kiiro_RepeatingCrossbow" or "Kiiro_BlowGun"))return;
        if(armed.TryGetValue(__instance,out _))return;
        foreach(var worn in pawn.apparel.WornApparel){
            int kind=worn.def.defName switch {"Kiiro_Apparel_PoisonBottleParalytic"=>1,"Kiiro_Apparel_PoisonBottleDeadly"=>2,_=>0};
            if(kind==0||toggle.GetValue(worn) is not true)continue;
            var reload=worn.TryGetComp<CompApparelVerbOwner_Charged>();
            if(reload==null||reload.RemainingCharges<=0)continue;
            armed.Add(__instance,new Dose{kind=kind});reload.UsedOnce();break;
        }
    }
    static void Expose(ProjectileCE __instance){
        if(Scribe.mode==LoadSaveMode.Saving&&!armed.TryGetValue(__instance,out _))return;
        int kind=armed.TryGetValue(__instance,out var current)?current.kind:0;
        Scribe_Values.Look(ref kind,"HSKF_catmintDose",0);
        if(Scribe.mode==LoadSaveMode.LoadingVars && kind>0 && kind<effects.Length)armed.GetOrCreateValue(__instance).kind=kind;
    }
    static float Injury(Pawn p)=>p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(i=>i.Severity);
    static void Before(BulletCE __instance,Thing __0,out float __state){
        __state=-1;
        if(__0 is Pawn p && armed.TryGetValue(__instance,out _) && p.RaceProps.IsFlesh && !p.Dead)__state=Injury(p);
    }
    static void After(BulletCE __instance,Thing __0,float __state){
        if(__state<0||__0 is not Pawn p||p.Dead||!armed.TryGetValue(__instance,out var dose))return;
        armed.Remove(__instance);
        float change=Math.Min(.07f,Math.Max(0,Injury(p)-__state)*.003f)*Math.Clamp(1-p.GetStatValue(StatDefOf.ToxicResistance),0,1)/Math.Max(.5f,p.BodySize);
        if(change>0)HealthUtility.AdjustSeverity(p,DefDatabase<HediffDef>.GetNamed(effects[dose.kind]),change);
    }
}

