using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskWorkshop;
internal static class ResearchCarry {
    // Measured final project costs in the 1.7 profile before production revision 2.
    static readonly Dictionary<string,int> Previous=new(){
        {"Apparel_I",275},{"Apparel_II",650},{"Apparel_III",800},{"Apparel_Maid",550},
        {"Apparel_CosSuit",350},{"Food",175},{"Smithing",275},{"BaseMedievalWeapon",300},
        {"ImprovedMedievalWeapon",325},{"ConcealedWeapon",280},{"EnvenomTech",450},
        {"Amamech",650},{"AutoLauncher",800},{"Machining",350},{"Grenades",450},
        {"TRGun",500},{"PrototypeGun",1050},{"Process",450},{"Apparel_IV",1000},
        {"SchizonepetaPlanting",450},{"NepetalactoneExtract",300},{"MixedMedicineHerbal",350},
        {"PaperMaking",175},{"PaperFolding",450},{"BookWriting",300}
    };
    static readonly ConditionalWeakTable<ResearchManager,object> pending=new();
    internal static void Init(Harmony h){
        h.Patch(AccessTools.Method(typeof(ResearchManager),nameof(ResearchManager.ExposeData)),postfix:new HarmonyMethod(typeof(ResearchCarry),nameof(Read)));
        h.Patch(AccessTools.Method(typeof(Game),nameof(Game.FinalizeInit)),prefix:new HarmonyMethod(typeof(ResearchCarry),nameof(FinalizeLoad)));
    }
    static void Read(ResearchManager __instance){
        if(Scribe.mode==LoadSaveMode.Saving || Scribe.mode==LoadSaveMode.LoadingVars){
            int schema=2;
            Scribe_Values.Look(ref schema,"HSKF_KiiroCostRevision",0);
            if(schema==0 && Scribe.mode==LoadSaveMode.LoadingVars)pending.GetOrCreateValue(__instance);
        }
        if(Scribe.mode==LoadSaveMode.PostLoadInit)ConvertProgress(__instance);
    }
    static void FinalizeLoad(Game __instance)=>ConvertProgress(__instance.researchManager);
    static void ConvertProgress(ResearchManager manager){
        if(manager==null||!pending.Remove(manager))return;
        var points=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(manager);
        int n=0;
        foreach(var pair in Previous){
            var project=DefDatabase<ResearchProjectDef>.GetNamedSilentFail("Kiiro_"+pair.Key);
            if(project==null||!points.TryGetValue(project,out float amount)||amount<=0)continue;
            points[project]=amount>=pair.Value?project.Cost:amount/pair.Value*project.Cost;
            n++;
        }
        Log.Message("[HSK FieldKit] Kiiro research revision 2, carried "+n+" projects");
    }
}

