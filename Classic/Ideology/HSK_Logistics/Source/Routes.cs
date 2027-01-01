using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using HSKKebabLimits;
using RimWorld;
using Verse;
using Verse.AI;

namespace HSK.Logistics;

public sealed class Supply : IExposable
{
    // Building and zone IDs are stable even if renamed or resized. Do not bind a
    // replacement building at the original location to a stale delivery rule.
    public int From, To, Low, Goal;
    public string Item;
    public bool Paused, Filling;
    internal int CellCursor, SourceCursor, RetryAt;
    public ThingDef Def => DefDatabase<ThingDef>.GetNamedSilentFail(Item);
    public void ExposeData()
    {
        Scribe_Values.Look(ref From, "source");
        Scribe_Values.Look(ref To, "destination");
        Scribe_Values.Look(ref Item, "item");
        Scribe_Values.Look(ref Low, "low");
        Scribe_Values.Look(ref Goal, "goal");
        Scribe_Values.Look(ref Paused, "paused");
        Scribe_Values.Look(ref Filling, "filling");
    }
}

public sealed class LogisticsMap : MapComponent
{
    const string Tag = "HSK.Logistics.Supply";
    List<Supply> routes = new();
    public IReadOnlyList<Supply> Routes => routes;
    readonly Dictionary<int,ISlotGroupParent> places = new();
    readonly Dictionary<(int,string),Supply> targets = new();
    readonly HashSet<(int,string)> links = new();
    // IsGoodStoreCell can run for every candidate on a map. Index only maps
    // with actual link rules instead of walking the component list per cell.
    static readonly ConditionalWeakTable<Map,LogisticsMap> managed = new();
    internal static LogisticsMap Active(Map m) =>
        m != null && managed.TryGetValue(m,out var component) ? component : null;
    int nextRefresh, cursor;
    [ThreadStatic] static bool checking;
    public LogisticsMap(Map map) : base(map) {}
    // Components are deserialized before all storage buildings and zones
    // have registered. Never carry a partially populated index into play.
    public override void FinalizeInit() => Reindex();
    static readonly Func<StockpileLimitBundle,ThingDef,int> MinLimit =
        AccessTools.DeclaredMethod(typeof(StockpileCapacityRules), "MinSliderLimit")
        .CreateDelegate<Func<StockpileLimitBundle,ThingDef,int>>();

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref routes, "routes", LookMode.Deep);
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        routes ??= new List<Supply>();
        routes.RemoveAll(r => r == null || string.IsNullOrEmpty(r.Item) || r.From == r.To ||
            r.Low < 0 || r.Goal <= r.Low || r.Goal > 99999);
        Reindex();
    }

    void Reindex()
    {
        managed.Remove(map);
        if (routes.Count > 0) managed.Add(map,this);
        targets.Clear();
        links.Clear();
        places.Clear();
        nextRefresh = 0;
        foreach (var r in routes)
        {
            targets[(r.To,r.Item)] = r;
            links.Add((r.From,r.Item));
            links.Add((r.To,r.Item));
        }
    }

    public static int Id(ISlotGroupParent store) => store switch
    {
        Building b => b.thingIDNumber, Zone z => -1-z.ID, _ => 0
    };

    public static bool Usable(ISlotGroupParent s) => s != null && s.HaulDestinationEnabled &&
        (s is Zone_Stockpile z && z.CellCount > 0 ||
         s is Building_Storage b && b.Spawned && b.Faction == Faction.OfPlayer && !(b.storageGroup?.MemberCount > 1));

    public ISlotGroupParent FindStore(int id)
    {
        int now = Find.TickManager.TicksGame;
        if (now >= nextRefresh)
        {
            nextRefresh = now + 120;
            places.Clear();
            foreach (var g in map.haulDestinationManager.AllGroupsListForReading)
                if (g.parent is Building_Storage || g.parent is Zone_Stockpile) places[Id(g.parent)] = g.parent;
        }
        if (!places.TryGetValue(id, out var s) || !Usable(s) || s.Map != map) return null;
        var cells = s.AllSlotCellsList();
        return cells.Count > 0 && map.haulDestinationManager.SlotGroupParentAt(cells[0]) == s ? s : null;
    }

    public static bool Allows(ISlotGroupParent s, ThingDef d) =>
        d != null && Usable(s) && s.GetStoreSettings().AllowedToAccept(d);
    public static int Stock(ISlotGroupParent s, ThingDef d)
    {
        int n = 0;
        if (s != null)
            foreach (Thing t in s.GetSlotGroup().HeldThings)
                if (t.def == d) n += t.stackCount;
        return n;
    }

    public bool CanLink(int from, int to, string item, Supply old = null) =>
        from != to && !routes.Any(r => r != old && r.Item == item &&
            (r.To == to || r.From == to || r.To == from));

    // One source may feed many buffers. Per commodity a buffer is a leaf,
    // including paused links, so resuming can't create loops or a second writer.
    public bool Set(ISlotGroupParent src, ISlotGroupParent dst, ThingDef item, int low, int goal, Supply old = null)
    {
        if (low < 0 || low >= goal || goal > 99999 || !Allows(src,item) || !Allows(dst,item) ||
            src.Map != map || dst.Map != map || !CanLink(Id(src),Id(dst),item.defName,old) ||
            old != null && !routes.Contains(old)) return false;
        var r = old ?? new Supply();
        r.From = Id(src);
        r.To = Id(dst);
        r.Item = item.defName;
        r.Low = low;
        r.Goal = goal;
        r.Filling = false;
        r.CellCursor = r.SourceCursor = r.RetryAt = 0;
        if (old == null) routes.Add(r);
        Reindex();
        return true;
    }
    public void Remove(Supply r) { routes.Remove(r); Reindex(); }
    public static bool Linked(ISlotGroupParent parent, ThingDef def)
    {
        var m = Active(parent?.Map);
        if (m == null || def == null || !m.links.Contains((Id(parent),def.defName))) return false;
        foreach (var r in m.routes)
            if (!r.Paused && r.Item == def.defName && (r.From == Id(parent) || r.To == Id(parent)) &&
                Allows(m.FindStore(r.From),def) && Allows(m.FindStore(r.To),def)) return true;
        return false;
    }
    public static bool Protected(Thing t) => t?.Map == null || Linked(t.GetSlotGroup()?.parent,t.def) ||
        RecipeReserve.Available(t) < t.stackCount;

    Supply Buffer(ISlotGroupParent s, ThingDef d)
    {
        if (s == null || d == null || !targets.TryGetValue((Id(s),d.defName), out var r) || r.Paused) return null;
        return Allows(s,d) && Allows(FindStore(r.From),d) ? r : null;
    }

    // Treat only the requested resource in a valid buffer as managed. The
    // player's real priorities, filters, manual placement and bill inputs stay intact.
    internal static bool Block(Map map, IntVec3 cell, Thing t)
    {
        if (checking || t?.def == null || Active(map) is not LogisticsMap m ||
            m.targets.Count == 0 || !cell.InBounds(map)) return false;
        return m.Buffer(map.haulDestinationManager.SlotGroupParentAt(cell),t.def) != null;
    }
    internal static bool Retain(Thing t, Map map) =>
        t != null && t.Spawned && t.Map == map && Block(map,t.Position,t) && t.GetSlotGroup().parent.Accepts(t);

    public static bool IsDelivery(Job j) => j?.def == JobDefOf.HaulToCell && j.dutyTag == Tag;
    internal void Deposited(Job job)
    {
        var dst = job.targetB.Cell.GetSlotGroup(map)?.parent;
        var r = Buffer(dst,job.targetA.Thing?.def);
        if (r != null && Stock(dst,r.Def) >= r.Goal) r.Filling = false;
    }
    bool InTransit(Supply r)
    {
        foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
        {
            var j = pawn.CurJob;
            if (IsDelivery(j) && Id(j.targetB.Cell.GetSlotGroup(map)?.parent) == r.To &&
                (pawn.carryTracker.CarriedThing ?? j.targetA.Thing)?.def?.defName == r.Item) return true;
        }
        return false;
    }

    static int Available(Thing t, ISlotGroupParent src)
    {
        int n = RecipeReserve.Available(t);
        var limits = StockpileProfileStore.GetOrNull(src.GetStoreSettings());
        if (n > 0 && limits?.EnforcesLowerBound() == true)
        {
            int held = StockpileCapacityRules.SumMatchingStacksAtCell(t.Position,t.Map,t.def,out _,out _);
            n = Math.Min(n, held - MinLimit(limits,t.def));
        }
        return Math.Max(0,n);
    }

    public Job Offer(Pawn pawn)
    {
        if (routes.Count == 0 || pawn?.Map != map || !pawn.IsFreeColonist || pawn.Drafted ||
            pawn.Faction != Faction.OfPlayer || pawn.InMentalState || pawn.carryTracker.CarriedThing != null)
            return null;
        int n = Math.Min(12,routes.Count);
        int now = Find.TickManager.TicksGame;
        for (int i=0; i<n; i++)
        {
            if (cursor >= n) cursor = 0;
            var r = routes[cursor++];
            if (r.Paused || now < r.RetryAt) continue;
            var src = FindStore(r.From);
            var dst = FindStore(r.To);
            var d = r.Def;
            if (!Allows(src,d) || !Allows(dst,d)) continue;
            int have = Stock(dst,d);
            if (have >= r.Goal) r.Filling = false;
            else if (have <= r.Low) r.Filling = true;
            if (!r.Filling || InTransit(r)) continue;
            int needed = r.Goal - have;
            // Keep each job to one real stack. The engine may split it again
            // for carrying capacity. Re-read stock before scheduling the next trip.
            var cells = dst.AllSlotCellsList();
            int seen = 0, pairs = 0;
            foreach (Thing t in src.GetSlotGroup().HeldThings)
            {
                if (seen++ < r.SourceCursor) continue;
                if (seen > r.SourceCursor + 128 || pairs >= 64)
                {
                    r.SourceCursor = seen-1;
                    r.RetryAt = now + 60;
                    break;
                }
                if (t.def != d || !t.Spawned || t.IsForbidden(pawn) || !t.Position.InAllowedArea(pawn) ||
                    !src.Accepts(t) || !dst.Accepts(t) || !HaulAIUtility.PawnCanAutomaticallyHaulFast(pawn,t,false))
                    continue;
                int take = Math.Min(needed,Available(t,src));
                if (take <= 0) continue;
                int best = int.MaxValue, amount = 0;
                IntVec3 drop = IntVec3.Invalid;
                // Rotate through large zones. Do not query thousands of
                // blocked destinations for every eligible hauler on every scan.
                int span = Math.Min(cells.Count,64-pairs);
                for (int k=0;k<span;k++)
                {
                    var c = cells[(r.CellCursor+k)%cells.Count];
                    pairs++;
                    int distance = t.Position.DistanceToSquared(c);
                    if (distance >= best || !c.InAllowedArea(pawn)) continue;
                    int space = StockpileCapacityRules.GetAllocatableUnitsAt(c,map,t,take);
                    if (space <= 0) continue;
                    try
                    {
                        checking = true;
                        if (!StoreUtility.IsGoodStoreCell(c,map,t,pawn,pawn.Faction)) continue;
                    }
                    finally { checking = false; }
                    if (!pawn.CanReach(c,PathEndMode.ClosestTouch,pawn.NormalMaxDanger())) continue;
                    drop=c; amount=Math.Min(space,take); best=distance;
                }
                if (!drop.IsValid)
                {
                    if (span < cells.Count)
                    {
                        r.CellCursor = (r.CellCursor+span)%cells.Count;
                        if (r.CellCursor < span) r.SourceCursor = seen;
                        else r.SourceCursor = seen-1;
                        r.RetryAt = now+60;
                        break;
                    }
                    r.CellCursor = 0;
                    continue;
                }
                r.CellCursor = r.SourceCursor = 0;
                var job = JobMaker.MakeJob(JobDefOf.HaulToCell,t,drop,t.Position);
                job.count = amount;
                job.haulMode = HaulMode.ToCellStorage;
                job.haulOpportunisticDuplicates = false;
                job.dutyTag = Tag;
                return job;
            }
            if (r.RetryAt <= now) r.SourceCursor = 0;
        }
        return null;
    }

    internal int Check(Job j, Thing t)
    {
        if (!t.Spawned || t.Map != map || t.Position != j.targetC.Cell) return 0;
        var src = t.GetSlotGroup()?.parent;
        var dst = j.targetB.Cell.GetSlotGroup(map)?.parent;
        var r = Buffer(dst,t.def);
        if (r == null || r.From != Id(src) || !src.Accepts(t) || !dst.Accepts(t)) return 0;
        int count = Math.Min(j.count,Math.Min(Available(t,src),r.Goal - Stock(dst,t.def)));
        return count <= 0 ? 0 : Math.Min(count,StockpileCapacityRules.GetAllocatableUnitsAt(j.targetB.Cell,map,t,count));
    }
}

// Reset the hysteresis on the actual delivery, even without analytics.
// A cook can use part of the stock before any hauler asks for a new job.
[HarmonyPatch]
static class CompleteSupply
{
    static System.Reflection.MethodBase TargetMethod() => AccessTools.DeclaredMethod(typeof(Pawn_CarryTracker),
        nameof(Pawn_CarryTracker.TryDropCarriedThing),new[]{typeof(IntVec3),typeof(ThingPlaceMode),
            typeof(Thing).MakeByRefType(),typeof(Action<Thing,int>)});
    static void Postfix(Pawn_CarryTracker __instance,IntVec3 dropLoc)
    {
        var p = __instance.pawn;
        if (LogisticsMap.IsDelivery(p.CurJob) && p.CurJob.targetB.Cell == dropLoc)
            LogisticsMap.Active(p.Map)?.Deposited(p.CurJob);
    }
}

[HarmonyPatch(typeof(WorkGiver_Haul),nameof(WorkGiver_Haul.ShouldSkip))]
static class CheckSupply
{
    static void Postfix(WorkGiver_Haul __instance, Pawn pawn, bool forced, ref bool __result)
    {
        if (__result && !forced && __instance is WorkGiver_HaulGeneral &&
            LogisticsMap.Active(pawn.Map) != null) __result = false;
    }
}

[HarmonyPatch(typeof(WorkGiver),nameof(WorkGiver.NonScanJob))]
static class OfferSupply
{
    static void Postfix(WorkGiver __instance, Pawn pawn, ref Job __result)
    {
        if (__result != null || __instance is not WorkGiver_HaulGeneral || pawn.Map == null) return;
        __result = LogisticsMap.Active(pawn.Map)?.Offer(pawn);
        if (__result != null) __result.workGiverDef = __instance.def;
    }
}

[HarmonyPatch(typeof(Toils_Haul),nameof(Toils_Haul.ErrorCheckForCarry))]
static class VerifySupply
{
    [HarmonyAfter("hsk.custom.haul")]
    static void Postfix(Pawn pawn, Thing haulThing, ref bool __result)
    {
        var job = pawn.CurJob;
        if (__result || !LogisticsMap.IsDelivery(job)) return;
        job.count = pawn.Map.GetComponent<LogisticsMap>().Check(job,haulThing);
        if (job.count > 0) return;
        __result = true;
        pawn.jobs.EndCurrentJob(JobCondition.Incompletable,startNewJob:false);
    }
}

[HarmonyPatch(typeof(StoreUtility),nameof(StoreUtility.IsGoodStoreCell))]
static class ReserveBuffer
{
    static void Postfix(Map map, IntVec3 c, Thing t, ref bool __result)
    {
        if (__result && LogisticsMap.Block(map,c,t)) __result = false;
    }
}

// Vanilla can add a second stack in a radius of eight without searching
// for better storage. Preserve third-party predicates and actual recipe use.
[HarmonyPatch(typeof(Toils_Haul),nameof(Toils_Haul.CheckForGetOpportunityDuplicate))]
static class KeepBufferOutOfBulkHauls
{
    static void Prefix(Toil getHaulTargetToil,ref Predicate<Thing> extraValidator)
    {
        var pawn = getHaulTargetToil?.actor;
        if (pawn?.CurJob?.def != JobDefOf.HaulToCell || LogisticsMap.Active(pawn.Map)==null) return;
        var original=extraValidator;
        extraValidator=t => !LogisticsMap.Retain(t,t.Map) && (original==null || original(t));
    }
}

[HarmonyPatch]
static class RetainBuffer
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(StoreUtility), nameof(StoreUtility.TryFindBestBetterStorageFor));
        yield return AccessTools.Method(typeof(StoreUtility), nameof(StoreUtility.TryFindBestBetterStoreCellFor));
        yield return AccessTools.Method(typeof(StoreUtility), nameof(StoreUtility.TryFindBestBetterNonSlotGroupStorageFor));
    }
    static void Prefix(Thing t, Map map, ref StoragePriority currentPriority)
    {
        if (currentPriority < StoragePriority.Critical && LogisticsMap.Retain(t,map))
            currentPriority = StoragePriority.Critical;
    }
}
