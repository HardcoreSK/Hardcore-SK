using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace LocalLab;

internal static class HaulTests
{
    private static ThingDef Wood => ThingDefOf.WoodLog;
    private static IntVec3 full, partial;
    private static Job offer;
    private static int pickups, rejections;
    private static Thing tracked;
    private static bool unwound, released;

    private static Thing Stack(Map map, IntVec3 cell, int count)
    {
        Thing t = ThingMaker.MakeThing(Wood);
        t.stackCount = count;
        GenSpawn.Spawn(t, cell, map);
        t.SetForbidden(false, false);
        return t;
    }

    private static object Profile(Map map, IntVec3 cell) =>
        AccessTools.Method("HSKKebabLimits.StockpileProfileStore:Find", new[] {typeof(IntVec3), typeof(Map)})
            .Invoke(null, new object[] {cell, map});

    private static void Stockpile(Map map, IntVec3 cell, int count)
    {
        var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(zone);
        zone.AddCell(cell);
        var settings = zone.GetStoreSettings();
        settings.filter.SetDisallowAll();
        settings.filter.SetAllow(Wood, true);
        settings.Priority = StoragePriority.Important;
        object profile = Profile(map, cell);
        AccessTools.Method(profile.GetType(), "SetLimitFor").Invoke(profile, new object[] {Wood, 100});
        if (count > 0) Stack(map, cell, count);
    }

    private static Job Haul(Thing source, IntVec3 cell)
    {
        var job = JobMaker.MakeJob(JobDefOf.HaulToCell, source, cell);
        job.count = 5;
        job.haulMode = HaulMode.ToCellStorage;
        return job;
    }

    // Feed the real work giver a stale job without relying on selection order.
    private static bool Stale(JobGiver_Work __instance, ref ThinkResult __result)
    {
        if (offer == null) return true;
        __result = new ThinkResult(offer, __instance);
        return false;
    }

    private static void CountPickup(Pawn pawn, Thing haulThing, bool __result)
    {
        if (!__result || haulThing != tracked) return;
        pickups++;
        unwound = pawn.CurJob == null && !pawn.IsCarrying() && haulThing.stackCount == 147;
        released = pawn.CanReserve(haulThing) && pawn.CanReserve(full);
    }

    private static void StartPickup(Pawn pawn, Job job)
    {
        pawn.jobs.StopAll();
        pawn.pather.StopDead();
        pawn.jobs.StartJob(job);
        int elapsed = 0;
        while (pawn.CurJob == job && !pawn.IsCarrying() && elapsed < 180)
        {
            elapsed++;
            Find.TickManager.DoSingleTick();
        }
        Test.S("haul pickup ticks " + elapsed + " pos=" + pawn.Position +
            " toil=" + pawn.jobs.curDriver?.CurToilString + " job=" + pawn.CurJob);
    }
    private static void CountAbort(bool __result) { if (__result) rejections++; }

    private static int Amount(Map map, IntVec3 cell) =>
        cell.GetThingList(map).Where(t => t.def == Wood).Sum(t => t.stackCount);

    internal static void Run(Map map)
    {
        Pawn pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed);
        Test.S("haul worker " + pawn.Position);
        pawn.jobs.StopAll();
        var clear = CellRect.CenteredOn(pawn.Position, 32).Cells
            .Where(x => x.InBounds(map) && x.Standable(map) && !x.Fogged(map)
                && x.GetSlotGroup(map) == null && !x.GetThingList(map).Any(t =>
                    t.def.category == ThingCategory.Item || t is Building || t is Pawn))
            .ToHashSet();
        IntVec3 center = clear.OrderBy(c => c.DistanceToSquared(pawn.Position))
            .First(c => clear.Contains(c + IntVec3.East) &&
                clear.Contains(c + new IntVec3(4, 0, 0))
                && clear.Contains(c + new IntVec3(0, 0, 4)) && c.GetRegion(map) != null
                && c.GetRegion(map).Room == (c + new IntVec3(0, 0, 4)).GetRegion(map)?.Room);
        Test.S("haul site " + center);
        pawn.Position = center;
        pawn.Notify_Teleported();
        full = center + new IntVec3(4, 0, 0);
        partial = center + new IntVec3(0, 0, 4);
        // Start on the item, as in the recursive PatherArrived stack. A walking
        // tick here lets Pick Up And Haul move the test stack into inventory.
        Thing wood = tracked = Stack(map, center, 147);
        Stockpile(map, full, 100);
        Stockpile(map, partial, 95);
        Job allowed = HaulAIUtility.HaulToCellStorageJob(pawn, wood, partial, false);
        Test.Check(allowed?.count == 5, "limited to remaining five, got " + allowed?.count);
        Test.Check(HaulAIUtility.HaulToCellStorageJob(pawn, wood, full, false) == null, "full cell rejected by factory");
        var h = new Harmony("local.integration.hauls");
        var work = AccessTools.Method(typeof(JobGiver_Work), "TryIssueJobPackage");
        var pickup = AccessTools.Method(typeof(Toils_Haul), "ErrorCheckForCarry");
        var abort = AccessTools.Method("HSKKebabLimits.StockpileCapacityRules:TryAbortHaulToCellWithoutSpace");
        h.Patch(work, prefix: new HarmonyMethod(typeof(HaulTests), nameof(Stale)));
        h.Patch(pickup, postfix: new HarmonyMethod(typeof(HaulTests), nameof(CountPickup)) { priority = Priority.Last });
        h.Patch(abort, postfix: new HarmonyMethod(typeof(HaulTests), nameof(CountAbort)));
        try
        {
            var giver = new JobGiver_Work();
            offer = Haul(wood, full);
            int blocked = 0;
            for (int i = 0; i < 2048; ++i)
                if (!giver.TryIssueJobPackage(pawn, default).IsValid) blocked++;
            Test.Check(blocked == 2048, "blocked stale work offers " + blocked);
            offer = allowed;
            Test.Check(giver.TryIssueJobPackage(pawn, default).Job == allowed, "accepted legal hauling offer");
            offer = null;
            var aside = AccessTools.Method(typeof(HaulAIUtility), "HaulablePlaceValidator");
            Test.Check(!(bool)aside.Invoke(null, new object[] {wood, pawn, full}) &&
                !(bool)aside.Invoke(null, new object[] {wood, pawn, partial}) &&
                (bool)aside.Invoke(null, new object[] {wood, pawn, center + IntVec3.East}), "haul-aside checks whole stack and allows clear ground");
            var stale = Haul(wood, full);
            stale.haulMode = HaulMode.ToCellNonStorage;
            stale.ignoreDesignations = true;
            StartPickup(pawn, stale);
            Test.Check(pickups == 1 && unwound, "expired at pickup, no chained job, pickups=" + pickups);
            Test.Check(released, "released both reservations");
            StartPickup(pawn, Haul(wood, partial));
            Test.Check(pawn.IsCarrying() && pawn.CurJobDef == JobDefOf.HaulToCell,
                "normal pickup, job=" + pawn.CurJob + " carrying=" + pawn.carryTracker.CarriedThing);
            if (pawn.IsCarrying() && pawn.CurJobDef == JobDefOf.HaulToCell)
            {
                pawn.CurJob.targetB = full;
                pawn.pather.StartPath(full, PathEndMode.ClosestTouch);
                Test.Check(rejections == 1 && pawn.CurJob == null && !pawn.IsCarrying() && Amount(map, full) == 100,
                    "rejected on route, no chained job, aborts=" + rejections);
            }
        }
        finally
        {
            offer = null;
            foreach (var target in new[] { work, pickup, abort })
                h.Unpatch(target, HarmonyPatchType.All, h.Id);
        }
        pawn.jobs.StopAll();
        pawn.jobs.StartJob(Haul(wood, partial));
        Runner.Bench(260, "haul");
        Test.Check(Amount(map, partial) == 100 && Amount(map, full) == 100, "delivered five with caps intact");
        Test.Check(pawn.CurJob != null, "pawn resumed work");
    }

    internal static void Reload(Map map)
    {
        object profile = Profile(map, full);
        var cap = AccessTools.Method(profile.GetType(), "LimitFor", new[] {typeof(ThingDef)});
        Test.Check((int)cap.Invoke(profile, new object[] {Wood}) == 100, "wood limit persisted on reload");
        Test.Check(Amount(map, full) == 100 && Amount(map, partial) == 100, "both stockpiles intact on reload");
    }
}
