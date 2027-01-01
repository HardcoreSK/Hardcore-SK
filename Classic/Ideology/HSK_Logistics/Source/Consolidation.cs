using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HSKKebabLimits;
using RimWorld;
using Verse;
using Verse.AI;

namespace HSK.Logistics;

// RimWorld already offers every unfilled stored stack to HaulMerge. Extend the
// search only after its own slot group had no work. Keep both reservations,
// carrying limits, hauling speed, interruptions and placement in vanilla.
[HarmonyPatch(typeof(WorkGiver_Merge), nameof(WorkGiver_Merge.JobOnThing))]
public static class Consolidation
{
    private const string Tag = "HSK.Logistics.Consolidate";
    // Rename Everything and the bill picker can now expose exactly the same
    // string. Equality of those labels no longer means the box is unnamed.
    private static readonly Func<Building_Storage,string> PersonalName =
        AccessTools.Method("HskLocal.BillStorage:Alias")?.CreateDelegate<Func<Building_Storage,string>>();
    private static readonly ConditionalWeakTable<Map, Index> Maps = new();

    public static void Reset(Map map) => Maps.Remove(map);

    [HarmonyPostfix, HarmonyPriority(Priority.Last)]
    private static void Postfix(Pawn pawn, Thing t, bool forced, bool __runOriginal, ref Job __result)
    {
        if (!__runOriginal || __result != null || forced || !LogisticsSettings.Merge ||
            LogisticsSettings.MergeRadius <= 0 || pawn?.Faction != Faction.OfPlayer ||
            t?.Spawned != true || t.Map != pawn.Map || t.stackCount <= 0 ||
            t.stackCount > t.def.stackLimit / 2 || pawn.carryTracker?.CarriedThing != null)
            return;

        var source = t.GetSlotGroup();
        if (source == null || source.StorageGroup != null) return;
        var index = Maps.GetOrCreateValue(t.Map);
        var target = index.FindTarget(pawn, t, source, LogisticsSettings.MergeRadius);
        if (target == null) return;

        __result = JobMaker.MakeJob(JobDefOf.HaulToCell, t, target.Position, t.Position);
        __result.count = t.stackCount;
        __result.haulMode = HaulMode.ToCellStorage;
        __result.haulOpportunisticDuplicates = false;
        __result.dutyTag = Tag;
    }

    [HarmonyPatch(typeof(Toils_Haul), nameof(Toils_Haul.ErrorCheckForCarry))]
    private static class VerifyMerge
    {
        [HarmonyAfter("hsk.custom.haul")]
        private static void Postfix(Pawn pawn, Thing haulThing, ref bool __result)
        {
            var job = pawn.CurJob;
            if (__result || job?.def != JobDefOf.HaulToCell || job.dutyTag != Tag) return;
            if (StillValid(pawn, haulThing, job)) return;
            __result = true;
            pawn.jobs.EndCurrentJob(JobCondition.Incompletable, startNewJob: false);
        }
    }

    // The target may have been consumed, the source reserved for a bill or
    // either store reassigned while the worker was on the way. Check before
    // picking up goods, when an interrupted job still leaves them in place.
    private static bool StillValid(Pawn pawn, Thing t, Job job)
    {
        var cell = job.targetB.Cell;
        int radius = LogisticsSettings.MergeRadius;
        if (!LogisticsSettings.Merge || t?.Spawned != true || t.Map != pawn.Map ||
            t.Position != job.targetC.Cell || !cell.InBounds(t.Map) || t.Position.y != cell.y ||
            t.Position.DistanceToSquared(cell) > radius * radius || t.stackCount != job.count ||
            pawn.carryTracker.AvailableStackSpace(t.def) < t.stackCount ||
            !cell.IsValidStorageFor(t.Map, t) || cell.ContainsStaticFire(t.Map)) return false;
        var source = t.GetSlotGroup();
        var dest = cell.GetSlotGroup(t.Map);
        if (source == null || dest == null || source == dest || source.StorageGroup != null ||
            dest.StorageGroup != null || source.Settings.Priority != dest.Settings.Priority ||
            !Peers(source.parent, dest.parent) || !Eligible(source, t) ||
            !SameFilter(source.Settings.filter, dest.Settings.filter)) return false;
        var other = FirstPartial(t, cell);
        return other != null && Fits(t, other) && CanReceive(pawn, t, dest, other);
    }

    // HaulToCell reserves a cell, not a particular stack. If ASF stores several
    // compatible stacks on it, do not plan for a later one then fail on pickup.
    private static Thing FirstPartial(Thing t, IntVec3 cell)
    {
        foreach (var other in cell.GetThingList(t.Map))
            if (other.def == t.def && other.stackCount < t.def.stackLimit && other.CanStackWith(t))
                return other;
        return null;
    }

    private static bool Fits(Thing t, Thing other) =>
        other.stackCount >= t.stackCount && other.stackCount <= t.def.stackLimit - t.stackCount &&
        (other.stackCount != t.stackCount || other.thingIDNumber < t.thingIDNumber);

    private static bool CanReceive(Pawn pawn, Thing t, SlotGroup dest, Thing other)
    {
        return !other.IsForbidden(pawn) && other.Position.InAllowedArea(pawn) &&
            pawn.CanReserve(other) && dest.parent.Accepts(t) && Eligible(dest, other) &&
            (t.TryGetComp<CompRottable>() == null ||
              GenTemperature.RotRateAtTemperature(other.AmbientTemperature) <=
              GenTemperature.RotRateAtTemperature(t.AmbientTemperature)) &&
            StockpileCapacityRules.GetAllocatableUnitsAt(other.Position, t.Map, t, t.stackCount) >= t.stackCount;
    }

    // The index contains hints only, never cached jobs or permissions. Spend
    // one pass over the existing merge list per map per 120 ticks on demand.
    private sealed class Index
    {
        private readonly Dictionary<(ThingDef, int, int), List<Thing>> cells = new();
        private int indexedAt = -1;
        private int width;

        private void Refresh(Map map, int radius)
        {
            int now = Find.TickManager.TicksGame;
            if (width == radius && now >= indexedAt && now - indexedAt < 120) return;
            indexedAt = now;
            width = radius;
            cells.Clear();
            foreach (var t in map.listerMergeables.ThingsPotentiallyNeedingMerging())
            {
                if (!t.Spawned || t.Map != map || t.stackCount >= t.def.stackLimit) continue;
                var key = (t.def, t.Position.x / width, t.Position.z / width);
                if (!cells.TryGetValue(key, out var list)) cells[key] = list = new List<Thing>();
                list.Add(t);
            }
        }

        internal Thing FindTarget(Pawn pawn, Thing t, SlotGroup source, int radius)
        {
            Refresh(t.Map, radius);
            var origin = t.Position;
            int x = origin.x / width, z = origin.z / width;
            Thing best = null;
            int distance = radius * radius;
            bool checkedSource = false;
            for (int i = x - 1; i <= x + 1; ++i)
            for (int j = z - 1; j <= z + 1; ++j)
            {
                if (!cells.TryGetValue((t.def, i, j), out var list)) continue;
                // Bound dense piles of identical goods. Rotate through large
                // buckets across refreshes so a blocked pile cannot starve them.
                const int budget = 64;
                int start = list.Count <= budget ? 0 : (indexedAt / 120 * budget) % list.Count;
                for (int n = 0; n < list.Count && n < budget; n++)
                {
                    var other = list[(start + n) % list.Count];
                    // A trip has to free one slot. Equal stacks flow in one
                    // direction only, regardless of which worker looks first.
                    if (other == t || !other.Spawned || other.Map != t.Map || other.def != t.def ||
                        !Fits(t, other) || other.Position.y != origin.y) continue;
                    int d = origin.DistanceToSquared(other.Position);
                    if (d > distance || (d == distance && best != null && other.thingIDNumber >= best.thingIDNumber)) continue;
                    var dest = other.GetSlotGroup();
                    if (dest == null || dest == source || dest.StorageGroup != null ||
                        dest.Settings.Priority != source.Settings.Priority || !Peers(source.parent, dest.parent) ||
                        FirstPartial(t, other.Position) != other) continue;
                    if (!checkedSource)
                    {
                        if (!Eligible(source, t) || !pawn.CanReserve(origin) || origin.ContainsStaticFire(t.Map) ||
                            !HaulAIUtility.PawnCanAutomaticallyHaul(pawn, t, false) ||
                            pawn.carryTracker.AvailableStackSpace(t.def) < t.stackCount) return null;
                        checkedSource = true;
                    }
                    if (!CanReceive(pawn, t, dest, other) ||
                        !SameFilter(source.Settings.filter, dest.Settings.filter) ||
                        !StoreUtility.IsGoodStoreCell(other.Position, t.Map, t, pawn, pawn.Faction)) continue;
                    best = other;
                    distance = d;
                }
            }
            return best;
        }
    }

    private static bool Peers(ISlotGroupParent from, ISlotGroupParent to)
    {
        if (from is Zone_Stockpile) return to is Zone_Stockpile;
        if (from is not Building_Storage a || to is not Building_Storage b) return false;
        if (a.def == b.def) return true;
        // Different graphics of the same role may consolidate with one another.
        foreach (var family in DefDatabase<FamilyDef>.AllDefsListForReading)
            if (family.members.Contains(a.def.defName) && family.members.Contains(b.def.defName)) return true;
        return false;
    }

    private static bool Eligible(SlotGroup slot, Thing t)
    {
        var parent = slot.parent;
        if (!parent.HaulDestinationEnabled || t.IsForbidden(Faction.OfPlayer) || !parent.Accepts(t)) return false;
        if (parent is Building_Storage b)
        {
            // HSK Bill Storage aliases are applied through GetGroupLabel.
            if (b.Faction != Faction.OfPlayer || !string.IsNullOrEmpty(b.label) || PersonalName?.Invoke(b)!=null ||
                SlotGroup.GetGroupLabel(slot) != b.SlotYielderLabel()) return false;
        }
        else if (parent is Zone_Stockpile z)
        {
            // ZoneManager.NewZoneName appends a space and a number to BaseLabel.
            if (string.IsNullOrEmpty(z.BaseLabel) || string.IsNullOrEmpty(z.label) ||
                !z.label.StartsWith(z.BaseLabel + " ", StringComparison.Ordinal) ||
                !int.TryParse(z.label.AsSpan(z.BaseLabel.Length + 1), out _)) return false;
        }
        else return false;
        var limits = StockpileProfileStore.GetOrNull(slot.Settings);
        if (limits != null && (limits.EnforcesLowerBound() || limits.EnforcesUpperBound() ||
                               limits.EnforcesSimilarStackCap())) return false;
        if (LogisticsMap.Protected(t)) return false;
        // Even a suspended bill may own a deliberately separate stock of goods.
        foreach (var thing in t.Map.listerThings.ThingsInGroup(ThingRequestGroup.PotentialBillGiver))
            if (thing is Building && thing is IBillGiver giver && giver.BillStack != null)
                foreach (var bill in giver.BillStack.Bills)
                    if (bill is Bill_Production production &&
                        (production.GetIncludeSlotGroup() == slot || production.GetSlotGroup() == slot)) return false;
        return true;
    }

    private static bool SameFilter(ThingFilter a, ThingFilter b)
    {
        if (a == b) return true;
        if (a.OnlySpecialFilters != b.OnlySpecialFilters || a.AllowedDefCount != b.AllowedDefCount ||
            !a.AllowedQualityLevels.Equals(b.AllowedQualityLevels) ||
            !a.AllowedHitPointsPercents.Equals(b.AllowedHitPointsPercents) ||
            !a.AllowedMentalBreakChance.Equals(b.AllowedMentalBreakChance)) return false;
        foreach (var filter in DefDatabase<SpecialThingFilterDef>.AllDefsListForReading)
            if (a.Allows(filter) != b.Allows(filter)) return false;
        foreach (var def in a.AllowedThingDefs)
            if (!b.Allows(def)) return false;
        return true;
    }
}
