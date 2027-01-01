using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSK.Outfitted;

// Keep the game's ApparelPolicy objects intact. Old saves, caravan references and other
// mods continue to refer to precisely the objects the vanilla loader registered.
internal static class Weights
{
    internal const int Limit = 24;
    private const string SaveKey = "hskOutfittedWeights";
    private static readonly ConditionalWeakTable<ApparelPolicy, Rule[]> rules = new();
    private static Dictionary<string, StatDef> lookup;
    private static StatDef[] available;

    internal static IReadOnlyList<StatDef> Available
    {
        get
        {
            if (available == null)
            {
                var stats = new HashSet<StatDef>();
                foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
                {
                    if (!def.IsApparel || def.equippedStatOffsets == null) continue;
                    foreach (var bonus in def.equippedStatOffsets)
                        if (bonus.stat != null && bonus.value != 0f) stats.Add(bonus.stat);
                }
                foreach (string key in Rule.ItemStats)
                {
                    var stat = DefDatabase<StatDef>.GetNamedSilentFail(key);
                    if (stat != null) stats.Add(stat);
                }
                lookup = stats.ToDictionary(s => s.defName, StringComparer.Ordinal);
                available = stats.OrderBy(s => s.label, StringComparer.CurrentCultureIgnoreCase)
                                 .ThenBy(s => s.defName, StringComparer.Ordinal).ToArray();
            }
            return available;
        }
    }

    internal static readonly AccessTools.FieldRef<Pawn_OutfitTracker, ApparelPolicy> Assigned =
        AccessTools.FieldRefAccess<Pawn_OutfitTracker, ApparelPolicy>("curApparelPolicy");

    internal static Rule[] For(ApparelPolicy policy) =>
        policy != null && rules.TryGetValue(policy, out var result) ? result : Array.Empty<Rule>();

    internal static Dictionary<string, float> Read(ApparelPolicy policy) =>
        For(policy).ToDictionary(rule => rule.Stat.defName, rule => rule.Weight, StringComparer.Ordinal);

    internal static void Write(ApparelPolicy policy, Dictionary<string, float> values)
    {
        Store(policy, values);
        // Same rescan as changing the policy in Assign. Do not interrupt jobs or issue Wear orders.
        if (Current.Game == null || Current.ProgramState != ProgramState.Playing) return;
        foreach (var pawn in PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive)
            if (pawn.outfits != null && Assigned(pawn.outfits) == policy)
                pawn.mindState?.Notify_OutfitChanged();
    }

    internal static void Store(ApparelPolicy policy, Dictionary<string, float> values)
    {
        rules.Remove(policy);
        if (values == null || values.Count == 0) return;
        _ = Available;
        var valid = new List<Rule>();
        foreach (var entry in values)
        {
            if (valid.Count >= Limit) break;
            if (string.IsNullOrEmpty(entry.Key) || !lookup.TryGetValue(entry.Key, out var stat)
                || !float.IsFinite(entry.Value)) continue;
            float weight = MathF.Round(Math.Clamp(entry.Value, -2.5f, 2.5f) * 10f) / 10f;
            if (weight != 0f) valid.Add(new Rule(stat, weight));
        }
        if (valid.Count != 0) rules.Add(policy, valid.ToArray());
    }

    // Only simple data inside the stock XML, so disabling the mod requires no missing types.
    [HarmonyPatch(typeof(ApparelPolicy), nameof(ApparelPolicy.ExposeData))]
    private static class SavePolicy
    {
        private static void Postfix(ApparelPolicy __instance)
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                if (For(__instance).Length == 0) return;
                var values = Read(__instance);
                Scribe_Collections.Look(ref values, SaveKey, LookMode.Value, LookMode.Value);
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                Dictionary<string, float> values = null;
                Scribe_Collections.Look(ref values, SaveKey, LookMode.Value, LookMode.Value);
                Store(__instance, values);
            }
        }
    }

    [HarmonyPatch(typeof(ApparelPolicy), nameof(ApparelPolicy.CopyFrom))]
    private static class DuplicatePolicy
    {
        private static void Postfix(ApparelPolicy __instance, Policy other)
        {
            if (other is ApparelPolicy source && source != __instance) Store(__instance, Read(source));
        }
    }
}
