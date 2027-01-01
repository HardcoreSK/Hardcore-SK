using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLegends;

[StaticConstructorOnStartup]
public static class Hooks
{
    static HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(Hooks),name);
    [ThreadStatic] static Map uiMap;
    static Hooks()
    {
        var h = new Harmony("hsk.custom.legendaryanimals");
        h.Patch(AccessTools.Method("SK.ProjectSettings:DoMainTab"),transpiler:Patch(nameof(NoCheckbox)));
        h.Patch(AccessTools.Method("SK.Events.FeralPawn:Tick"),transpiler:Patch(nameof(NoRepeat)));
        h.Patch(AccessTools.Method(typeof(StatWorker_MinimumHandlingSkill),"ValueFromReq"),postfix:Patch(nameof(Handling)));
        h.Patch(AccessTools.Method(typeof(InteractionWorker_RecruitAttempt),"Interacted"),transpiler:Patch(nameof(Taming)));
        var numbers = AccessTools.TypeByName("Numbers.PawnColumnWorker_TameChance");
        if (numbers!=null) h.Patch(AccessTools.Method(numbers,"GetValue"),postfix:Patch(nameof(TameColumn)));
        var pemc = AccessTools.TypeByName("PEMC.Workers.SummonWorker");
        if(pemc!=null)
        {
            h.Patch(AccessTools.Method(pemc,"Apply"),prefix:Patch(nameof(EnterRitual)),finalizer:Patch(nameof(LeaveRitual)));
            foreach(var name in new[]{"SummonKirin","SummonFeenix"})
            {
                var reward=DefDatabase<RitualAttachableOutcomeEffectDef>.GetNamedSilentFail(name);
                if(reward==null) continue;
                reward.effectDesc=("HSKLegend_"+name).Translate();
                reward.letterInfoText=("HSKLegend_"+name+"_Result").Translate();
            }
        }
        h.Patch(AccessTools.Method(typeof(Pawn_PlayerSettings),"GetGizmos"),postfix:Patch(nameof(Commands)));
        h.Patch(AccessTools.Method(typeof(GameCondition),"CanApplyOnMap"),postfix:Patch(nameof(ApplyToMap)));
        h.Patch(AccessTools.Method(typeof(GameConditionManager),"GetActiveCondition",new[]{typeof(GameConditionDef)}),
            postfix:Patch(nameof(MapQuery)));
        h.Patch(AccessTools.Method(typeof(GlobalControls),"GlobalControlsOnGUI"),prefix:Patch(nameof(EnterMapUI)),finalizer:Patch(nameof(LeaveMapUI)));
        foreach(string name in new[]{"TotalHeightAt","DoConditionsUI"})
            h.Patch(AccessTools.Method(typeof(GameConditionManager),name),transpiler:Patch(nameof(ConditionUI)));
        Log.Message("[HSK Legends] Legendary arrivals and animal commands ready.");
    }
    // IncidentWorker caches CanFireNowSub for one tick. Keep a check by the
    // storyteller in the same tick from leaking into a ritual or vice versa.
    private static readonly FieldInfo lastCheck=AccessTools.Field(typeof(IncidentWorker),"lastCheckCanRunTick");
    private static void EnterRitual(RitualAttachableOutcomeEffectWorker __instance,out Arrival __state)
    {
        __state=Arrival.ritual;
        var key=__instance.def.defName switch {
            "SummonKirin" => "IcicatPasses", "SummonFeenix" => "FeenixPasses", _ => null
        };
        Arrival.ritual=key==null ? null : DefDatabase<IncidentDef>.GetNamedSilentFail(key)?.Worker as Arrival;
        if(Arrival.ritual!=null) lastCheck.SetValue(Arrival.ritual,-1);
    }
    private static void LeaveRitual(Arrival __state)
    {
        if(Arrival.ritual!=null) lastCheck.SetValue(Arrival.ritual,-1);
        Arrival.ritual=__state;
    }

    // Leave the stored value alone. Keep Pawn.Tick and the HSK TickRare call.
    private static IEnumerable<CodeInstruction> NoRepeat(IEnumerable<CodeInstruction> code)
    {
        var list=code.ToList();
        var i=list.FindIndex(c=>c.operand is FieldInfo f && f.Name=="disableBarghestEclipse");
        if(i<1 || list[i-1].opcode!=OpCodes.Ldsfld || list[i+1].opcode.FlowControl!=FlowControl.Cond_Branch)
            throw new InvalidOperationException("FeralPawn layout changed");
        list[i-1].opcode=OpCodes.Ldc_I4_1;
        list[i-1].operand=null;
        list[i].opcode=OpCodes.Nop;
        list[i].operand=null;
        return list;
    }
    private static IEnumerable<CodeInstruction> NoCheckbox(IEnumerable<CodeInstruction> code)
    {
        var list=code.ToList();
        int i=list.FindIndex(c=>c.opcode==OpCodes.Ldstr && (string)c.operand=="disableBarghestEclipseLabel");
        if(i<1 || !(list[i+10].operand is MethodInfo m && m.Name=="CheckboxLabeled") ||
           !list.Skip(i).Take(10).Any(c=>c.operand is FieldInfo f && f.Name=="disableBarghestEclipse"))
            throw new InvalidOperationException("ProjectSettings layout changed");
        for(int j=i-1;j<=i+10;j++){ list[j].opcode=OpCodes.Nop; list[j].operand=null; }
        return list;
    }

    private static bool Legendary(Def def) => def?.defName is "Feenix" or "Kirin" or "Barghest";
    private static void Handling(StatRequest req,ref float __result)
    {
        if(req.Def is ThingDef && Legendary(req.Def)) __result=Balance.Handling;
    }
    public static float TameChance(float chance,Pawn animal) =>
        Legendary(animal?.def) ? chance * Balance.TamingMultiplier : chance;
    private static void TameColumn(Pawn __0,ref float __result) => __result=TameChance(__result,__0);
    private static IEnumerable<CodeInstruction> Taming(IEnumerable<CodeInstruction> code)
    {
        var list=code.ToList();
        int i=list.FindIndex(c=>c.operand is FieldInfo f && f.Name=="TameChanceFactorCurve_Wildness");
        if(i<0 || list[i+3].opcode!=OpCodes.Mul) throw new InvalidOperationException("Tame calculation changed");
        list.InsertRange(i+4,new[]{new CodeInstruction(OpCodes.Ldarg_2),CodeInstruction.Call(typeof(Hooks),nameof(TameChance))});
        return list;
    }

    private static IEnumerable<Gizmo> Commands(IEnumerable<Gizmo> __result,Pawn ___pawn)
    {
        foreach(var g in __result) yield return g;
        if(___pawn?.IsColonistPlayerControlled != true || !___pawn.Spawned) yield break;
        foreach(var animal in PawnUtility.SpawnedMasteredPawns(___pawn))
        {
            var power=animal.TryGetComp<Bond>();
            if(power!=null) yield return power.Button(___pawn);
        }
    }

    // World conditions remain intact for other maps. Mask just the selected
    // flare when checking local power, querying this map or drawing its UI.
    private static void ApplyToMap(GameCondition __instance,Map map,ref bool __result)
    {
        if(__result && Shelter.Covers(map,__instance)) __result=false;
    }
    private static void MapQuery(GameConditionManager __instance,Map ___ownerMap,ref GameCondition __result)
    {
        if(!Shelter.Covers(___ownerMap,__result)) return;
        var def=__result.def;
        __result=null;
        for(var manager=__instance; manager!=null;manager=manager.Parent)
            foreach(var other in manager.ActiveConditions)
                if(other.def==def && !Shelter.Covers(___ownerMap,other))
                {
                    __result=other;
                    return;
                }
    }
    private static void EnterMapUI(out Map __state){__state=uiMap;uiMap=Find.CurrentMap;}
    private static void LeaveMapUI(Map __state) => uiMap=__state;
    private static bool Display(GameCondition c) => c.def.displayOnUI && !Shelter.Covers(uiMap,c);
    private static IEnumerable<CodeInstruction> ConditionUI(IEnumerable<CodeInstruction> code)
    {
        var list=code.ToList();
        int i=list.FindIndex(c=>c.LoadsField(AccessTools.Field(typeof(GameConditionDef),"displayOnUI")));
        if(i<1 || !list[i-1].LoadsField(AccessTools.Field(typeof(GameCondition),"def")))
            throw new InvalidOperationException("Condition UI changed");
        list[i-1].opcode=OpCodes.Nop;
        list[i-1].operand=null;
        list[i].opcode=OpCodes.Call;
        list[i].operand=AccessTools.Method(typeof(Hooks),nameof(Display));
        return list;
    }
}
