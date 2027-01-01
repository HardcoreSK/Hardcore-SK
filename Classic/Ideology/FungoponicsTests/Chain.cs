using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UniversalFermenterSK;
using Verse;
using Verse.AI;

namespace RackTest;

public sealed partial class Trial
{
    Pawn subject;
    static int subjectId;
    static long[] stored;
    static int[] ingIds;
    static int start;
    WorkGiver_Scanner Fill=> (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.GetNamed("UF_WorkGiver_FillUniversalFermenter").Worker;
    WorkGiver_Scanner Take=> (WorkGiver_Scanner)DefDatabase<WorkGiverDef>.GetNamed("UF_WorkGiver_TakeProductOutOfUniversalFermenter").Worker;
    Room Room=>origin.GetRoom(map);
    int Tick=>Find.TickManager.TicksGame;
    int Count(ThingDef d)=>map.listerThings.ThingsOfDef(d).Where(t=>t.Position.InHorDistOf(origin,7f)).Sum(t=>t.stackCount);
    void RunJob(Building_UF b,bool load)
    {
        subject.jobs.StopAll();
        Room.Temperature=21;
        var giver=load?Fill:Take;
        if(!giver.HasJobOnThing(subject,b,false))
        {
            S("NO JOB "+JobFailReason.Reason+" worker="+subject.ThingID+" skill="+subject.skills.GetSkill(SkillDefOf.Plants).Level+
                " usable="+b.CurrentlyUsableForBills()+" temp="+b.AmbientTemperature+" orders="+
                string.Join(",",b.BillStack.Bills.Select(o=>o.recipe.defName+"="+o.ShouldDoNow())));
        }
        var job=giver.JobOnThing(subject,b,false);
        Check(job!=null&&(!load?Take.HasJobOnThing(subject,b,true):true),giver.def.defName+" "+b.def.defName);
        job.playerForced=true;
        var id=job.loadID;
        S("JOB "+job+" tick "+Tick+" on "+b.Position+
            (load?" hauling "+string.Join(",",job.targetQueueB.Select(x=>x.Thing.ThingID))+" n="+string.Join(",",job.countQueue):""));
        int tick=Tick;
        subject.jobs.StartJob(job,JobCondition.InterruptForced,tag:JobTag.Misc);
        while(subject.CurJob?.loadID==id && Tick-tick<1800)
        {
            if(Tick%10==0) Room.Temperature=21;
            Find.TickManager.DoSingleTick();
        }
        Check(Tick-tick<1800 && b.Empty!=load,"finished job in "+(Tick-tick)+" ticks; now "+b.GetInspectString().Replace("\n"," "));
    }
    Bill_Production Order(Building_UF b,RecipeDef_UF r)
    {
        var order=new Bill_Production(r){repeatMode=BillRepeatModeDefOf.RepeatCount,repeatCount=1,ingredientSearchRadius=7};
        order.SetStoreMode(BillStoreModeDefOf.DropOnFloor);
        b.BillStack.AddBill(order);
        return order;
    }
    void Climate(Building_UF b)
    {
        var p=b.progresses.Single();
        foreach(var temp in new[]{-10,46,5,35,20})
        {
            Room.Temperature=temp;
            p.TickRare();
            b.CachesInvalid();
            var before=p.ProgressTicks;
            b.DoTicks(1000);
            long delta=p.ProgressTicks-before;
            var expected=temp<0||temp>40?0:temp==20?1000:500;
            var inspect=b.GetInspectString().Replace("\n"," ");
            Check(delta==expected && !b.AnyRuined && !b.AnyFinished && !Take.HasJobOnThing(subject,b,true) &&
                (b.def.defName!=Rack || inspect.Contains(temp switch {-10=>"холодно",46=>"жарко",20=>"скорость",_=>"замедлен"})),
                "temperature "+temp+"°C +" +delta+" "+inspect);
        }
    }
    void Finish(Building_UF b)
    {
        Room.Temperature=21;
        var p=b.progresses.Single();
        p.TickRare();b.CachesInvalid();
        var remaining=(int)Math.Ceiling(p.Process.processDays*60000d)-p.ProgressTicks;
        b.DoTicks((int)remaining+1);
        Check(p.Finished && !b.AnyRuined && b.innerContainer.Count>0 && (b.def.defName!=Rack||b.GetInspectString().Contains("готов")),"mature batch waits for hauling "+p.Process.defName);
        var used=b.innerContainer.ToArray();
        RunJob(b,false);
        Check(b.innerContainer.Count==0 && used.All(t=>t.Destroyed)&&!Take.HasJobOnThing(subject,b,true),"inputs consumed once and no second collection");
    }
    partial void Chain()
    {
        if(Probe.Tag=="Definitions")return;
        if(!reload)
        {
            start=Tick;
            var worker=map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Downed && !p.InMentalState && p.drafter!=null &&
                !p.skills.GetSkill(SkillDefOf.Plants).TotallyDisabled && !p.WorkTagIsDisabled(WorkTags.Hauling))
                .OrderByDescending(p=>p.skills.GetSkill(SkillDefOf.Plants).Level).First();
            worker.jobs.StopAll();
            worker.Position=C(1,0);
            worker.Notify_Teleported(false);
            worker.drafter.Drafted=true;
            worker.skills.GetSkill(SkillDefOf.Plants).Level=16;
            subject=worker;subjectId=worker.thingIDNumber;
            var barrel=Spawn<Building_UF>("CompostBarrel",0,0);
            var racks=new List<Building_UF>();
            for(int i=0;i<5;i++)racks.Add(Spawn<Building_UF>(Rack,1+i,2));
            Find.TickManager.DoSingleTick();
            Check(!Room.UsesOutdoorTemperature && racks.All(r=>r.Spawned && r.OccupiedRect().Area==1),"five adjacent one-cell racks");
            S("WORKER "+worker.ThingID+" skill "+worker.skills.GetSkill(SkillDefOf.Plants).Level+" "+worker.Position);
            Room.Temperature=21;
            GenSpawn.Spawn(Make("Compost",17),C(0,-1),map);
            for(int i=0;i<5;i++)
            {
                var c=crops[i];var rack=racks[i];
                var order=Order(barrel,c.Prepare);
                S("START "+c.Id+" compost="+Count(D("Compost"))+" spore="+Count(D(c.Seed)));
                Check(!Fill.HasJobOnThing(subject,barrel,true),"no free batch without spores "+c.Id);
                GenSpawn.Spawn(Make(c.Seed,2),C(1,-1),map);
                Room.Temperature=-7;
                Check(!Fill.HasJobOnThing(subject,barrel,true),"no loading in cold");
                Room.Temperature=21;
                int available=Count(D("Compost"));
                if(i==0){order.repeatMode=BillRepeatModeDefOf.TargetCount;order.targetCount=1;}
                RunJob(barrel,true);
                var p=barrel.progresses.Single();
                Check(p.Process==c.Prepare && barrel.LeftSlots==7 && Count(D("Compost"))==available-3 && Count(D(c.Seed))==1 &&
                    barrel.innerContainer.Count==2 && !order.ShouldDoNow(),"exact seed + 3 compost, no oversupply "+c.Id);
                order.suspended=true;
                if(i==0)Climate(barrel);
                Finish(barrel);
                Check(Count(c.Spawn)==1,"one mycelium "+c.Id);
                var grow=Order(rack,c.Grow);
                RunJob(rack,true);
                Check(Count(c.Spawn)==0&&rack.LeftSlots==0&&rack.innerContainer.Single().def==c.Spawn&&!grow.ShouldDoNow(),"correct rack "+c.Id);
                if(i==0)Climate(rack);
                rack.DoTicks(65000);
                foreach(var left in map.listerThings.ThingsOfDef(D(c.Seed)).Where(t=>t.Position.InHorDistOf(origin,7f)).ToList())left.Destroy();
            }
            Check(Count(D("Compost"))==2,"5 x 3 compost for five batches");
            GenSpawn.Spawn(Make("Compost",1),C(-1,-1),map);
            GenSpawn.Spawn(Make(crops[0].Seed),C(1,-1),map);
            Order(barrel,crops[0].Prepare);
            RunJob(barrel,true);
            barrel.DoTicks(14000);
            barrelTicks=barrel.progresses.Single().ProgressTicks;
            stored=racks.Select(r=>r.progresses.Single().ProgressTicks).ToArray();
            ingIds=racks.Select(r=>r.innerContainer.Single().thingIDNumber).ToArray();
            S("SAVE "+string.Join(",",stored));
            return;
        }
        subject=map.mapPawns.FreeColonistsSpawned.Single(p=>p.thingIDNumber==subjectId);
        var partialBarrel=(Building_UF)origin.GetEdifice(map);
        Check(partialBarrel.progresses.Single().ProgressTicks==barrelTicks && partialBarrel.progresses.Single().ingredients.All(t=>partialBarrel.innerContainer.Contains(t))
            && partialBarrel.innerContainer.Sum(t=>t.stackCount)==4,"barrel preserved both ingredients and progress");
        var all=Enumerable.Range(0,5).Select(i=>(Building_UF)C(i+1,2).GetEdifice(map)).ToList();
        for(int i=0;i<5;i++)
        {
            var b=all[i];var c=crops[i];var p=b.progresses.Single();
            Check(b.innerContainer.Single().thingIDNumber==ingIds[i] && p.ingredients.Single()==b.innerContainer.Single() &&
                p.Process==c.Grow && p.ProgressTicks==stored[i] && b.BillStack.Bills.Single().recipe==c.Grow,"saved ingredient reference, order and progress "+c.Id);
        }
        for(int i=0;i<5;i++)
        {
            var c=crops[i];var b=all[i];int count=Count(D(c.Raw));
            Finish(b);
            Check(Count(D(c.Raw))==count+c.Yield && !Fill.HasJobOnThing(subject,b,true),"original harvest "+c.Raw+" x"+c.Yield+" with no restart");
        }
        Finish(partialBarrel);
        Check(Count(crops[0].Spawn)==1,"one mycelium from stored two-stack compost and spores after load");
        var old=(Building_UF)C(-2,2).GetEdifice(map);
        int fertilizer=Count(D("Fertilizer"));
        Finish(old);
        Check(Count(D("Fertilizer"))==fertilizer+5,"legacy fertilizer x5 still produced on extraction");
        S("TICKS "+(Tick-start));
    }
    static long barrelTicks;
}
