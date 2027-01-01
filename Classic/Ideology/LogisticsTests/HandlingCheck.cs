using System;
using System.Linq;
using HSK.Logistics;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLogisticsLab;

public partial class Trial
{
    // Both crates have pathCost 150. The pawn can pick up and deposit from
    // the middle cell without walking. Compare the same job with bonuses off/on.
    void VerifySpeed()
    {
        var src = origin - East;
        var dst = origin + East;
        var def = ThingDef.Named("Seed_Potato");
        var history = map.GetComponent<DeliveryHistory>();
        const int load = 5, previous = 7;
        int CountAt(IntVec3 cell) => cell.GetThingList(map).Where(t => t.def == def).Sum(t => t.stackCount);
        bool handling = LogisticsSettings.Handling, track = LogisticsSettings.Track, drafted = subject.Drafted;
        if (subject.carryTracker.CarriedThing != null || !Clear(src) || !Clear(dst))
            throw new Exception("Expected empty hands and clear handling lane");

        Building_Storage Crate(bool specialized, IntVec3 cell)
        {
            var store = ThingDef.Named(specialized ? "HSKLab_SeedBox" : "JDS_Wooden_Crate_B");
            var box = (Building_Storage)ThingMaker.MakeThing(store,GenStuff.DefaultStuffFor(store));
            box.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(box,cell,map);
            var settings = box.GetStoreSettings();
            settings.filter.SetDisallowAll();
            settings.filter.SetAllow(def,true);
            settings.Priority = cell == src ? StoragePriority.Low : StoragePriority.Normal;
            return box;
        }

        int Trip(bool pickup, bool deposit, bool enabled, bool log = true)
        {
            LogisticsSettings.Handling = enabled;
            LogisticsSettings.Track = log;
            subject.jobs.StopAll();
            subject.Position = origin;
            subject.Notify_Teleported(false);
            // Start the jobs at the same tick phase to reduce interval jitter.
            while ((Tick & 15) != 0) Find.TickManager.DoSingleTick();
            Building_Storage a = null, b = null;
            var cargo = ThingMaker.MakeThing(def);
            var stock = ThingMaker.MakeThing(def);
            try
            {
                a = Crate(pickup,src);
                b = Crate(deposit,dst);
                stock.stackCount = previous;
                cargo.stackCount = load;
                GenSpawn.Spawn(stock,dst,map);
                GenSpawn.Spawn(cargo,src,map);
                Find.TickManager.DoSingleTick();
                if (!StoreUtility.IsGoodStoreCell(dst,map,cargo,subject,Faction.OfPlayer))
                    throw new Exception("Invalid destination for the handling test");
                var job = HaulAIUtility.HaulToCellStorageJob(subject,cargo,dst,true);
                job.count = load;
                job.playerForced = true;
                job.haulOpportunisticDuplicates = false;
                int id = job.loadID, start = Tick;
                subject.jobs.StartJob(job,JobCondition.InterruptForced,tag:JobTag.Misc);
                while (subject.CurJob?.loadID == id && CountAt(dst) == previous && Tick - start < 160)
                {
                    Find.TickManager.DoSingleTick();
                    if (subject.Position != origin) throw new Exception("Unexpected walking during handling test");
                }
                int ticks = Tick - start;
                int moved = CountAt(dst) - previous;
                var reports = history.Rows.Where(r => r.EndTick > start && r.From == src && r.To == dst).ToList();
                S($"HANDLING pickup={pickup} deposit={deposit} enabled={enabled} tracking={log} ticks={ticks} units={moved} entries={reports.Count}");
                if (moved != load || CountAt(src) != 0 || subject.carryTracker.CarriedThing != null)
                    throw new Exception("Incorrect amount delivered in handling test");
                if (reports.Count != (log ? 1 : 0) || reports.Any(r => r.Backpack || r.DefName != def.defName ||
                    r.Units != moved || r.Ticks != ticks || r.EndTick != Tick))
                    throw new Exception("Delivery history does not match the observed drop");
                return ticks;
            }
            finally
            {
                subject.jobs.StopAll();
                if (!cargo.Destroyed) cargo.Destroy(DestroyMode.Vanish);
                if (!stock.Destroyed) stock.Destroy(DestroyMode.Vanish);
                if (a?.Spawned == true) a.Destroy(DestroyMode.Vanish);
                if (b?.Spawned == true) b.Destroy(DestroyMode.Vanish);
            }
        }

        try
        {
            if (!drafted) subject.drafter.Drafted = true;
            foreach (var pickup in new[] { false, true })
            foreach (var deposit in new[] { false, true })
            {
                int off = Trip(pickup,deposit,false);
                int on = Trip(pickup,deposit,true);
                int floor = 30 - (pickup ? 10 : 0) - (deposit ? 10 : 0);
                if (off < 30 || on < floor || (floor < 30 && on >= off))
                    throw new Exception($"Unexpected handling times off={off}, on={on}, minimum={floor}");
            }
            Trip(false,false,true,false);
            S("OK handling: 8 measured paired trips, delivery counts into existing stacks, 1 unlogged control");
        }
        finally
        {
            LogisticsSettings.Handling = handling;
            LogisticsSettings.Track = track;
            if (!drafted) subject.drafter.Drafted = false;
        }
    }
}
