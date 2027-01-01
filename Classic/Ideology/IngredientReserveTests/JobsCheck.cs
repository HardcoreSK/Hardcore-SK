using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace FaithStorageLab;

public partial class Runner
{
    void TestJobs(Map map, Bill_Production seed, Bill_Production other, Thing stack, Pawn pawn)
    {
        Dirty();
        int initial=Free(stack,other);
        Check(stack.stackCount==32 && initial==4,"jobs: 28 of 32 protected before reservation");
        if (!FindInputs(seed,pawn,out var inputs) || inputs.Count!=1 || inputs[0].Thing!=stack)
        {
            Check(false,"jobs: owner selects the isolated potato stack");
            return;
        }
        int amount=inputs[0].Count;
        var rival=map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p =>
            p!=pawn && !p.Downed && map.reservationManager.CanReserve(p,stack) &&
            FindInputs(seed,p,out var pick) && pick.Any(x=>x.Thing==stack));
        Check(rival!=null,"jobs: second pawn can select this stack before the first claim");
        if (rival==null) return;

        var manager=map.reservationManager;
        var table=(Thing)seed.billStack.billGiver;
        var ownerJob=JobMaker.MakeJob(JobDefOf.DoBill,table);
        var rivalJob=JobMaker.MakeJob(JobDefOf.DoBill,table);
        ownerJob.bill=seed;
        rivalJob.bill=other;
        ownerJob.targetQueueB=new List<LocalTargetInfo>{stack};
        ownerJob.countQueue=new List<int>{amount};
        // Free() reports policy, while the actual lock is enforced by ReservationManager.
        // Inspect both to distinguish a duplicate debit from a second in-progress batch.
        int Assigned()
        {
            var ledger=AccessTools.TypeByName("HskLocal.ReserveLedger");
            var plan=AccessTools.Method(ledger,"For").Invoke(null,new object[]{map,false});
            var counts=(Dictionary<Thing,int>)AccessTools.Field(plan.GetType(),"assigned").GetValue(plan);
            return counts.TryGetValue(stack,out int n) ? n : 0;
        }
        void Verify(string phase)
        {
            Dirty();
            int free=Free(stack,other), busy=Assigned();
            Check(busy==amount && free==initial+amount && stack.stackCount==32,
                $"jobs: {phase}, assigned={busy}/{amount}, policy free={free}/{initial+amount}");
        }
        try
        {
            bool locked=ownerJob.TryMakePreToilReservations(pawn,false);
            var records=manager.ReservationsReadOnly.Where(r=>r.Job==ownerJob).ToList();
            Check(locked && records.Count>=2 && records.Any(r=>r.Target.Thing==stack),
                $"jobs: DoBill locks workbench and ingredient, records={records.Count}");
            if (!locked) return;
            Verify("queue, multiple reservations for one job");
            // Test the ingredient directly so the bench lock cannot mask a race.
            bool duplicate=manager.Reserve(rival,rivalJob,stack,errorOnFailed:false);
            Check(!duplicate && !FindInputs(seed,rival,out _),
                "jobs: second pawn cannot claim or select the physically reserved stack");
            ownerJob.SetTarget(TargetIndex.B,stack);
            ownerJob.count=amount;
            Verify("HSK target B also present in queue");
            ownerJob.targetQueueB.Clear();
            ownerJob.countQueue.Clear();
            Verify("target B after dequeue");
            manager.ReleaseClaimedBy(pawn,ownerJob);
            Dirty();
            Check(Assigned()==0 && Free(stack,other)==initial && FindInputs(seed,rival,out _),
                "jobs: cancelling returns the same stack to the second pawn");
            Check(manager.Reserve(rival,rivalJob,stack,errorOnFailed:false),
                "jobs: second pawn can now reserve the ingredient");
        }
        finally
        {
            manager.ReleaseClaimedBy(pawn,ownerJob);
            manager.ReleaseClaimedBy(rival,rivalJob);
            JobMaker.ReturnToPool(ownerJob);
            JobMaker.ReturnToPool(rivalJob);
            Dirty();
        }
        Check(Assigned()==0 && Free(stack,other)==initial && stack.stackCount==32,
            "jobs: both test jobs released without changing stack or policy");
    }
}
