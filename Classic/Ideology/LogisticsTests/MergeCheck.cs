using System;
using System.Linq;
using HarmonyLib;
using HSK.Logistics;
using HSKKebabLimits;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLogisticsLab;

public partial class Trial
{
    void VerifyMerge()
    {
        var seed = ThingDef.Named("Seed_Potato");
        var box = ThingDef.Named("HSKLab_SeedBox");
        var merger = new WorkGiver_Merge();
        bool enabled = LogisticsSettings.Merge;
        int radius = LogisticsSettings.MergeRadius;
        var slots = new Building_Storage[2];
        var samples = new Thing[2];
        subject.jobs.StopAll();
        subject.Position = origin;
        subject.Notify_Teleported(false);
        try
        {
            LogisticsSettings.Merge = true;
            LogisticsSettings.MergeRadius = 4;
            for (int i = 0; i < 2; i++)
            {
                var b = slots[i] = (Building_Storage)ThingMaker.MakeThing(box, GenStuff.DefaultStuffFor(box));
                b.SetFactionDirect(Faction.OfPlayer);
                GenSpawn.Spawn(b, origin + East * (i == 0 ? 2 : 6), map);
                b.GetStoreSettings().Priority = StoragePriority.Low;
                var item = samples[i] = ThingMaker.MakeThing(seed);
                item.stackCount = i == 0 ? 5 : 14;
                if (!GenPlace.TryPlaceThing(item, b.Position, map, ThingPlaceMode.Direct))
                    throw new Exception("Seed placement failed");
            }
            Consolidation.Reset(map);
            var source = samples[0];
            var target = samples[1];
            var destination = slots[1].GetStoreSettings();
            if (merger.ShouldSkip(subject) || !merger.PotentialWorkThingsGlobal(subject).Contains(source))
                throw new Exception("HaulMerge did not see the new seed stack");
            void Expect(string test, Thing item, bool allowed = false)
            {
                var job = merger.JobOnThing(subject, item);
                bool correct = allowed
                    ? job?.def == JobDefOf.HaulToCell && job.count == 5 && job.targetA.Thing == source &&
                      job.targetB.Cell == target.Position && !job.haulOpportunisticDuplicates &&
                      job.haulMode == HaulMode.ToCellStorage
                    : job == null;
                if (job != null) JobMaker.ReturnToPool(job);
                if (!correct) throw new Exception("Bad merge offer: " + test);
                S("OK merge " + test);
            }
            Expect("exact radius and count", source, true);
            Expect("no reverse", target);
            LogisticsSettings.Merge = false;
            Expect("disabled", source);
            LogisticsSettings.Merge = true;
            LogisticsSettings.MergeRadius = 3;
            Expect("radius", source);
            LogisticsSettings.MergeRadius = 4;
            destination.Priority = StoragePriority.Normal;
            Expect("priority", source);
            destination.Priority = StoragePriority.Low;

            var unrelated = destination.filter.AllowedThingDefs.First(d => d != seed);
            destination.filter.SetAllow(unrelated, false);
            Expect("different filter still accepting potatoes", source);
            destination.filter.SetAllow(unrelated, true);
            var limits = StockpileProfileStore.Get(destination);
            limits.SetLimitFor(seed, 15);
            Expect("Kebab cap 15", source);
            limits.RemoveLimitFor(seed);
            var alias = AccessTools.Method(AccessTools.TypeByName("HskLocal.BillStorage"), "SetAlias")
                .CreateDelegate<Action<Building_Storage, string>>();
            alias(slots[0], "Тест");
            Expect("HSK alias", source);
            alias(slots[0], null);
            target.SetForbidden(true, false);
            Expect("forbidden target", source);
            target.SetForbidden(false, false);

            var bill = map.listerBuildings.allBuildingsColonist.OfType<IBillGiver>()
                .Where(g => g.BillStack != null).SelectMany(g => g.BillStack.Bills).OfType<Bill_Production>().First();
            var original = bill.GetIncludeSlotGroup();
            try
            {
                bill.SetIncludeGroup(slots[0].GetSlotGroup());
                Expect("bill count storage", source);
            }
            finally { bill.SetIncludeGroup(original); }
            var second = map.mapPawns.FreeColonistsSpawned.First(p => p != subject && !p.Downed && p.CurJob != null);
            var otherJob = second.CurJob;
            if (!second.Reserve(target, otherJob, errorOnFailed: false))
                throw new Exception("Cannot reserve merge destination for test");
            try { Expect("another pawn reserved target", source); }
            finally { map.reservationManager.Release(target, second, otherJob); }
            Expect("all guards cleared", source, true);

            var stale = merger.JobOnThing(subject, source);
            stale.playerForced = true;
            int pending = stale.loadID, issued = Tick;
            subject.jobs.StartJob(stale, JobCondition.InterruptForced, tag: JobTag.Misc);
            alias(slots[1], "Поменяли назначение");
            while (subject.CurJob?.loadID == pending && Tick - issued < 300)
                Find.TickManager.DoSingleTick();
            if (subject.CurJob?.loadID == pending || !source.Spawned || source.Position != slots[0].Position ||
                source.stackCount != 5 || !target.Spawned || target.stackCount != 14)
                throw new Exception("Stale merge moved stock after a name change");
            alias(slots[1], null);
            subject.jobs.StopAll();
            subject.Position = origin;
            subject.Notify_Teleported(false);
            S("OK merge reassigned destination during approach");
            Expect("fresh offer", source, true);
            var transfer = merger.JobOnThing(subject, source);
            int begin = Tick, id = transfer.loadID;
            transfer.playerForced = true;
            subject.jobs.StartJob(transfer, JobCondition.InterruptForced, tag: JobTag.Misc);
            int carried = 0;
            while (subject.CurJob?.loadID == id && Tick - begin < 600)
            {
                Find.TickManager.DoSingleTick();
                if (subject.carryTracker.CarriedThing is Thing held && held.def == seed)
                    carried = Math.Max(carried, held.stackCount);
            }
            Thing[] At(int i) => slots[i].Position.GetThingList(map).Where(t => t.def == seed).ToArray();
            var result = At(1);
            S($"MERGE transfer 5+14 carried={carried} source={At(0).Length} dest={result.Length} total={result.Sum(t=>t.stackCount)} ticks={Tick-begin}");
            if (carried != 5 || At(0).Length != 0 || result.Length != 1 || result[0].stackCount != 19)
                throw new Exception("HaulToCell did not free one slot and retain 19 seeds");
            Expect("no second trip", result[0]);
        }
        finally
        {
            subject.jobs.StopAll();
            foreach (var t in samples)
                if (t != null && !t.Destroyed) t.Destroy(DestroyMode.Vanish);
            foreach (var b in slots)
                if (b?.Spawned == true) b.Destroy(DestroyMode.Vanish);
            subject.Position = origin;
            subject.Notify_Teleported(false);
            LogisticsSettings.Merge = enabled;
            LogisticsSettings.MergeRadius = radius;
            Consolidation.Reset(map);
        }
    }
}
