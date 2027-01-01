using System;
using System.Linq;
using System.Xml;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskWorkshop;
internal static class Profile {
    // Limit the new bucket to these three owners. Do not remap any saved keys.
    static void Place(Def __0,ref int __result){
        if(__0 is ThingDef && __0.modContentPack?.PackageId is "ancot.kiirorace" or "ancot.ancotlibrary" or "hsk.local.fieldkit")__result=7;
    }
    const string ReloadNode="AncotLibrary.JobGiver_Reload_ApparelReloadable";
    static ThinkNode_JobGiver auxiliary;
    internal static void Init(Harmony h){
        var group=AccessTools.Method("HskLocal.Integration:Group",new[]{typeof(Def)});
        if(group==null)throw new InvalidOperationException("Requires HSK 1.7 profile support");
        h.Patch(group,postfix:new HarmonyMethod(typeof(Profile),nameof(Place)){after=new[]{"hsk.local.harraces","hsk.local.ratkinbridge"}});
        var type=AccessTools.TypeByName(ReloadNode);
        if(type!=null&&typeof(ThinkNode_JobGiver).IsAssignableFrom(type)){
            auxiliary=(ThinkNode_JobGiver)Activator.CreateInstance(type);
            h.Patch(AccessTools.Method(typeof(JobGiver_Reload),"TryGiveJob"),postfix:new HarmonyMethod(typeof(Profile),nameof(AlsoReload)));
        }
    }
    // HSK already has a reload slot. Ask Ancot for any remaining wearable jobs
    // in the same slot instead of inserting another node into all vanilla trees.
    static void AlsoReload(Pawn __0,ref Job __result){
        if(__result!=null||__0?.apparel==null||!__0.Spawned||auxiliary==null)return;
        foreach(var a in __0.apparel.WornApparel){
            if(a.def.modContentPack?.PackageId!="ancot.kiirorace"||(a.TryGetComp<CompApparelVerbOwner_Charged>() as RimWorld.Utility.IReloadableComp)?.AmmoDef==null)continue;
            __result=auxiliary.TryIssueJobPackage(__0,default).Job;
            return;
        }
    }
    internal static void Configure(XmlDocument doc){
        if(auxiliary==null)return;
        foreach(XmlNode n in doc.SelectNodes("/Defs/ThinkTreeDef[defName='MainColonistBehaviorCore']/thinkRoot/subNodes/li[@Class='ThinkNode_PrioritySorter']/subNodes/li[@Class='"+ReloadNode+"']").Cast<XmlNode>().ToList())n.ParentNode.RemoveChild(n);
    }
}
