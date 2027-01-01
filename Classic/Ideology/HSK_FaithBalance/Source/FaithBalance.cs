using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HSKFaithTracker;
using RimWorld;
using Verse;
using Tracker = HSKFaithTracker.GameComponent_FaithTracker;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class FaithBalance
{
    // One score per belief, independent of how many other beliefs were selected.
    // These are the counters used by Tracker.TickSeasonCheck in this pack.
    private static readonly HashSet<string> Tracked = new(
        ("Supremacist MaleSupremacy FemaleSupremacy TreeConnection AnimalPersonhood HAR_Xenophilia HAR_Xenophobia " +
         "HumanPrimacy HighLife Guilty Cannibal Blindsight PainIsVirtue FleshPurity Transhumanist Proselytizer " +
         "Rancher Tunneler Darkness Raider Nudism NaturePrimacy Bloodfeeding Ritualist Inhuman ReviaRaceSkarniteMeme").Split(' '));
    private static readonly HashSet<string> Passive = new() { "Collectivist", "Individualist", "Loyalist" };
    private static readonly Dictionary<MemeEffectExtension, Rule> Rules = new();
    private static readonly ConditionalWeakTable<Tracker,object> Pending = new();
    private const int Year = 3600000;

    private sealed class Rule
    {
        public MemeDef Meme;
        public bool Active;
        public int Base, Filled, Empty;
    }

    static FaithBalance()
    {
        if (!ModsConfig.IdeologyActive) return;
        foreach (var meme in DefDatabase<MemeDef>.AllDefs)
        {
            var ext = meme.GetModExtension<MemeEffectExtension>();
            bool active = Tracked.Contains(meme.defName);
            if (ext == null || (!active && !Passive.Contains(meme.defName))) continue;
            Rules[ext] = new Rule { Meme=meme, Active=active, Base=ext.seasonalFaithChange,
                Filled=ext.faithPerSection, Empty=ext.penaltyPerSection };
            ext.seasonalFaithChange = 0;
            ext.faithPerSection = active ? 1 : 0;
            ext.penaltyPerSection = active ? -1 : 0;
        }
        var h = new Harmony("hsk.custom.faithbalance");
        void Hook(Type type, string method, string prefix=null, string postfix=null)
        {
            h.Patch(AccessTools.Method(type, method),
                prefix: prefix == null ? null : new HarmonyMethod(typeof(FaithBalance), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(FaithBalance), postfix) { priority=Priority.Last });
        }
        Hook(typeof(MemeEffectExtension), "ComputeSeasonTotal", nameof(Season));
        Hook(typeof(Patch_ChooseMemes), "ComputeMemeFaith", nameof(Range));
        Hook(typeof(IdeoUIUtility), "GetMemeTip", postfix:nameof(MemeTip));
        Hook(typeof(Need_Faith), "GetTipString", postfix:nameof(NeedTip));
        h.Patch(AccessTools.Method(typeof(Dialog_FaithInfo),"DrawHistoryTab"),
            transpiler:new HarmonyMethod(typeof(FaithBalance),nameof(HistoryTip)));
        Hook(typeof(Patch_RitualCompleted), "GetRitualWeight", postfix:nameof(Ritual));
        Hook(typeof(Tracker), "CalcYearlyPenalty", nameof(NoTax));
        Hook(typeof(Tracker), "RecordRitual", nameof(Nonzero));
        // Retain individual entries for exactly one rolling year. The original compressor
        // folds expired penalties back into a permanent yearly total.
        Hook(typeof(Tracker), "CompressYearlyRecords", nameof(KeepDetails));
        Hook(typeof(Tracker), "CleanupRecords", nameof(ExpireRecords));
        Hook(typeof(Tracker), "ExposeData", postfix:nameof(SaveVersion));
        Hook(typeof(Game), "FinalizeInit", postfix:nameof(AfterLoad));
        Log.Message($"[HSK Faith Balance] {Rules.Values.Count(r=>r.Active)} measured memes, {Rules.Values.Count(r=>!r.Active)} passive. Other memes are neutral.");
    }

    private static int Points(int filled, int empty)
    {
        if (filled <= 0) return empty > 0 ? -1 : 0;
        return empty > 0 ? 0 : 1;
    }

    private static bool Season(MemeEffectExtension __instance, int __0, int __1, ref int __result)
    {
        if (!Rules.TryGetValue(__instance, out var rule)) return true;
        __result = rule.Active ? Points(__0, __1) : 0;
        return false;
    }

    private static bool Range(MemeEffectExtension __0, ref (int min,int max) __result)
    {
        if (__0 == null || !Rules.TryGetValue(__0, out var rule)) return true;
        __result = rule.Active ? (-1,1) : (0,0);
        return false;
    }

    private static void MemeTip(MemeDef __0, ref string __result)
    {
        if (__0 == null || __0.category == MemeCategory.Structure || __result == null) return;
        var ext = __0.GetModExtension<MemeEffectExtension>();
        if (ext != null && !Rules.TryGetValue(ext, out _)) return;
        bool active = ext != null && Rules[ext].Active;
        string hint = (active ? "HSKFB_Measured" : "HSKFB_Neutral").Translate();
        // HSKFaith's tooltip independently multiplies the per-section range by four.
        string old = "FT_FaithGeneration".Translate("-4 .. +4");
        if (active && __result.Contains(old)) __result = __result.Replace(old,hint);
        else __result += "\n\n" + hint;
    }

    private static void NeedTip(Need_Faith __instance, ref string __result)
    {
        var comp = Current.Game?.GetComponent<Tracker>();
        if (comp != null)
            __result = __instance.def.LabelCap + "\n\n" + "HSKFB_Rules".Translate(comp.Score,comp.SeasonForecast);
    }

    // The tracker uses the old annual tax formula as a tooltip on every negative
    // journal entry, including meme penalties and manual faith purchases.
    private static IEnumerable<CodeInstruction> HistoryTip(IEnumerable<CodeInstruction> source)
    {
        foreach (var instruction in source)
        {
            if (instruction.LoadsConstant("FT_FaithDecayTooltip")) instruction.operand="HSKFB_History";
            if (instruction.LoadsConstant("FT_FaithDecayFormula")) instruction.operand="HSKFB_Measured";
            yield return instruction;
        }
    }

    private static void Ritual(ref int __result)
    {
        if (__result == 1) __result = 4;
        else if (__result == 3) __result = 6;
    }
    private static bool NoTax(ref int __result) { __result=0; return false; }
    private static bool Nonzero(RitualRecordType __1, int __3) => __1 != RitualRecordType.FaithDecay || __3 != 0;
    private static bool KeepDetails() => false;
    private static void ExpireRecords(Tracker __instance)
    {
        int cutoff = Find.TickManager.TicksGame - Year;
        // Keep surviving legacy totals for their remaining year but never roll
        // expired events into them. Leave corpse cleanup to the original method.
        __instance.Records.RemoveAll(r => r.tick < cutoff);
    }

    private static void SaveVersion(Tracker __instance)
    {
        if (Scribe.mode!=LoadSaveMode.LoadingVars && Scribe.mode!=LoadSaveMode.Saving) return;
        bool balanced = Scribe.mode == LoadSaveMode.Saving;
        Scribe_Values.Look(ref balanced, "hskFaithBalancedV1", false);
        if (Scribe.mode == LoadSaveMode.LoadingVars && !balanced)
            Pending.GetOrCreateValue(__instance);
    }

    private static void AfterLoad(Game __instance)
    {
        var comp = __instance.GetComponent<Tracker>();
        if (comp == null || !Pending.Remove(comp)) return;
        var ideo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
        if (ideo?.memes == null) return;
        var rituals = new HashSet<string>(ideo.PreceptsListForReading.OfType<Precept_Ritual>()
            .Where(x=>!Patch_RitualCompleted.IsRoleChange(x)).Select(x=>x.LabelCap.ToString()));
        int before = comp.Score, count = comp.MemeCount;
        var list = comp.Records;
        for (int i=list.Count-1; i>=0; i--)
        {
            var r = list[i];
            if (r.tick < Find.TickManager.TicksGame-Year) { list.RemoveAt(i); continue; }
            if (Tracker.IsYearlySummary(r) || r.type == RitualRecordType.CorpsePenalty || r.type == RitualRecordType.Missed) continue;
            // Do not infer the meaning of arbitrary translated journal entries.
            if (r.type == RitualRecordType.FaithDecay && r.ritualName == "FT_FaithDecay".Translate().ToString())
            { list.RemoveAt(i); continue; }
            var rule = Rules.Values.FirstOrDefault(x => ideo.memes.Contains(x.Meme) && x.Meme.LabelCap.ToString() == r.ritualName);
            if (rule != null)
            {
                if (!rule.Active && r.Points == rule.Base) { list.RemoveAt(i); continue; }
                if (!rule.Active || count<=0 || rule.Filled==rule.Empty) continue;
                int delta = r.Points - rule.Base - rule.Empty*count;
                int filled = delta/(rule.Filled-rule.Empty);
                if (filled<0 || filled>count || delta != filled*(rule.Filled-rule.Empty)) continue;
                r.customWeight = Points(filled,count-filled);
                if (r.customWeight==0) { list.RemoveAt(i); continue; }
                r.type = r.customWeight>0 ? RitualRecordType.Fulfilled : RitualRecordType.FaithDecay;
            }
            else if (r.type == RitualRecordType.Fulfilled && rituals.Contains(r.ritualName))
            {
                int weight=r.Points;
                Ritual(ref weight);
                r.customWeight=weight;
            }
            list[i]=r;
        }
        // A save can open paused. Refresh the need immediately instead of showing the
        // previous, unrelated debuff until the first need interval.
        foreach (var pawn in PawnsFinder.AllMaps_FreeColonists)
            pawn.needs?.TryGetNeed<Need_Faith>()?.NeedInterval();
        Log.Message($"[HSK Faith Balance] Converted old faith journal once. {before} -> {comp.Score}");
    }
}
