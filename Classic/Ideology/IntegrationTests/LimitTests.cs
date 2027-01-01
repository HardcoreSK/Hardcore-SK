using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace LocalLab;

// Run only on an isolated quicktest map with no pre-existing fuel.
internal static class LimitTests
{
    private static ThingDef Fuel => ThingDef.Named("Kindling");
    private static IntVec3 hearth, depot, origin;

    private static object Profile(Map map) =>
        AccessTools.Method("HSKKebabLimits.StockpileProfileStore:Find", new[] {typeof(IntVec3), typeof(Map)})
            .Invoke(null, new object[] {hearth, map});

    private static StorageSettings Zone(Map map, IntVec3 cell, StoragePriority priority)
    {
        var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(zone);
        zone.AddCell(cell);
        var settings = zone.GetStoreSettings();
        settings.filter.SetDisallowAll();
        settings.filter.SetAllow(Fuel, true);
        settings.Priority = priority;
        return settings;
    }

    private static Thing Stack(int count)
    {
        var thing = ThingMaker.MakeThing(Fuel);
        thing.stackCount = count;
        return thing;
    }

    private static int At(Map map, IntVec3 cell) =>
        cell.GetThingList(map).Where(t => t.def == Fuel).Sum(t => t.stackCount);

    private static int Ground(Map map) => map.listerThings.ThingsOfDef(Fuel).Sum(t => t.stackCount);

    private static void Execute(Pawn pawn, Job job, bool inHand = false)
    {
        Test.S("start " + job + " queues=" + (job.countQueue == null ? "-" : string.Join(",",job.countQueue)));
        pawn.jobs.StartJob(job, keepCarryingThingOverride: inHand);
        int ticks = 0;
        while ((pawn.CurJob == job || pawn.CurJobDef?.driverClass?.Name == "JobDriver_UnloadYourHauledInventory")
            && ++ticks < 2400) Find.TickManager.DoSingleTick();
        Test.Check(ticks < 2400, "job finished in " + ticks + " ticks, next=" + pawn.CurJobDef);
        Test.Check(!pawn.inventory.innerContainer.Any(t => t.def == Fuel) && !pawn.IsCarrying(),
            "no stranded cargo in inventory or hands");
        pawn.jobs.StopAll();
        pawn.pather.StopDead();
    }

    internal static void Run(Map map)
    {
        if (Ground(map) != 0) throw new InvalidOperationException("Expected an empty fuel fixture");
        Pawn pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.WorkTagIsDisabled(WorkTags.Hauling));
        foreach (var other in map.mapPawns.FreeColonistsSpawned.ToList())
        {
            other.jobs.StopAll();
            if (other != pawn) other.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 8000));
        }
        var open = CellRect.CenteredOn(pawn.Position, 30).Cells
            .Where(x => x.InBounds(map) && x.Standable(map) && !x.Fogged(map)
                && x.GetSlotGroup(map) == null && !x.GetThingList(map).Any(t =>
                    t.def.category == ThingCategory.Item || t is Building || t is Pawn))
            .ToHashSet();
        hearth = open.OrderBy(c => c.DistanceToSquared(pawn.Position)).First(c =>
            open.Contains(c + IntVec3.East) && open.Contains(c + IntVec3.North)
            && open.Contains(c + new IntVec3(10,0,0)) && open.Contains(c + new IntVec3(0,0,10))
            && open.Contains(c + new IntVec3(1,0,10))
            && c.GetRegion(map) != null && c.GetRegion(map).Room == (c + new IntVec3(10,0,0)).GetRegion(map)?.Room
            && c.GetRegion(map).Room == (c + new IntVec3(0,0,10)).GetRegion(map)?.Room);
        depot = hearth + new IntVec3(10,0,0);
        origin = hearth + new IntVec3(0,0,10);
        Zone(map, hearth, StoragePriority.Critical);
        var second = Zone(map, depot, StoragePriority.Important);
        object profile = Profile(map);
        AccessTools.Method(profile.GetType(), "SetLimitFor").Invoke(profile, new object[] {Fuel, 50});
        pawn.Position = hearth;
        pawn.Notify_Teleported();
        GenSpawn.Spawn(Stack(4), hearth, map);
        var comp = pawn.AllComps.First(c => c.GetType().Name == "CompHauledToInventory");
        var cargo = Stack(260);
        Test.Check(pawn.inventory.innerContainer.TryAdd(cargo, false), "loaded test cargo");
        AccessTools.Method(comp.GetType(), "RegisterHauledItem").Invoke(comp, new object[]{cargo});
        var unload = DefDatabase<JobDef>.AllDefs.Single(j => j.driverClass?.Name == "JobDriver_UnloadYourHauledInventory");
        Execute(pawn, JobMaker.MakeJob(unload, hearth));
        int loose = Ground(map) - At(map, hearth) - At(map, depot);
        Test.Check(At(map, hearth) == 50 && At(map, depot) == 214 && loose == 0,
            $"unload 260 onto 4/50: hearth={At(map, hearth)} depot={At(map, depot)} loose={loose}");
        Test.Check(Ground(map) == 264, "all 264 units accounted for");

        // Reset the synthetic stacks. Only the capped cell can receive the next delivery.
        second.filter.SetDisallowAll();
        AccessTools.Method(profile.GetType(), "SetLimitFor").Invoke(profile, new object[] {Fuel, 20});
        void Reset()
        {
            foreach (var item in map.listerThings.ThingsOfDef(Fuel).ToList()) item.Destroy();
            pawn.Position = origin;
            pawn.Notify_Teleported();
            GenSpawn.Spawn(Stack(4), hearth, map);
        }
        Thing Source(int count, IntVec3 cell)
        {
            var stack = GenSpawn.Spawn(Stack(count), cell, map);
            stack.SetForbidden(false, false);
            return stack;
        }
        Reset();
        var source = Source(300, origin);
        var worker = (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.AllDefs
            .First(w => w.giverClass?.FullName == "PickUpAndHaul.WorkGiver_HaulToInventory").Worker;
        var job = worker.JobOnThing(pawn, source, true);
        Test.Check(job != null, "available job from Pick Up And Haul");
        if (job != null) Execute(pawn, job);
        Test.Check(At(map, hearth) == 20 && At(map, origin) == 284 && Ground(map) == 304,
            $"only capped zone 4/20: hearth={At(map, hearth)} origin={At(map, origin)} total={Ground(map)}");

        Reset();
        source = Source(7, origin);
        Source(40, origin + IntVec3.East);
        Execute(pawn, worker.JobOnThing(pawn, source, false));
        Test.Check(At(map, hearth) == 20 && At(map, origin + IntVec3.East) == 31 && Ground(map) == 51,
            $"two nearby sources: hearth={At(map, hearth)} remaining={At(map, origin + IntVec3.East)} total={Ground(map)}");

        Reset();
        second.filter.SetAllow(ThingDefOf.Silver, true);
        var silver = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Silver), origin, map);
        silver.SetForbidden(false, false);
        var plain = worker.JobOnThing(pawn, silver, true);
        Test.Check(plain?.def.defName == "HaulToInventory", "unrestricted stockpile keeps inventory hauling");
        source = Source(300, origin + IntVec3.East);
        var mixed = worker.JobOnThing(pawn, silver, true);
        Test.S("mixed " + mixed + " queue=" + string.Join(",", mixed.countQueue ?? new()));
        Test.Check(mixed.def == JobDefOf.HaulToCell && mixed.targetA.Thing == silver &&
            mixed.targetQueueA?.Any(x => x.Thing == source) != true,
            "oversized secondary stack deferred to a separate delivery");
        Execute(pawn, mixed);
        Test.Check(silver.Spawned && silver.Position == depot && At(map, hearth) == 4 &&
            At(map, origin + IntVec3.East) == 300, "mixed order delivered silver and left fuel at source");
        second.filter.SetDisallowAll();

        Reset();
        var product = Stack(60);
        pawn.carryTracker.TryStartCarry(product);
        var delivery = HaulAIUtility.HaulToCellStorageJob(pawn, product, hearth, false);
        Execute(pawn, delivery, true);
        Test.Check(At(map, hearth) == 20 && At(map, origin) == 44 && Ground(map) == 64,
            $"already carrying a recipe product: hearth={At(map, hearth)} origin={At(map, origin)} total={Ground(map)}");

        Reset();
        source = Source(300, origin);
        var stale = JobMaker.MakeJob(JobDefOf.HaulToCell, source, hearth);
        stale.count = 300;
        stale.haulMode = HaulMode.ToCellStorage;
        Execute(pawn, stale);
        Test.Check(At(map, hearth) == 20 && At(map, origin) == 284 && Ground(map) == 304,
            $"stale direct haul: hearth={At(map, hearth)} origin={At(map, origin)} total={Ground(map)}");
    }

    internal static void Reload(Map map)
    {
        object profile = Profile(map);
        var cap = AccessTools.Method(profile.GetType(), "LimitFor", new[] {typeof(ThingDef)});
        Test.Check((int)cap.Invoke(profile, new object[] {Fuel}) == 20, "kindling cap 20 persisted");
        Test.Check(At(map, hearth) == 20 && At(map, origin) == 284 && Ground(map) == 304,
            "no lost or displaced kindling on reload");
    }
}
