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
    static void AssertLog(bool value,string label)
    {
        if(!value) throw new Exception(label);
        S("OK "+label);
    }
    void VerifyAll()
    {
        // Keep independent checks running even if one of them fails.
        void Check(string name,Action action)
        {
            try { action(); } catch(Exception e) { S("FAIL "+name+" "+e); }
        }
        Check("speed",VerifySpeed);
        Check("merge",VerifyMerge);
        Check("seed claims",VerifySeeds);
        Check("supply",VerifySupply);
        Check("reserve",VerifyReserve);
    }

    void VerifySeeds()
    {
        var d=ThingDef.Named("Seed_Potato");
        var box=NewBox("HSKLab_SeedBox",origin+East*2,d,StoragePriority.Normal);
        var lot=ThingMaker.MakeThing(d);
        lot.stackCount=9;
        GenSpawn.Spawn(lot,box.Position,map);
        var other=map.mapPawns.FreeColonistsSpawned.First(x=>x!=subject && x.CurJob!=null && !x.Downed);
        var driverType=AccessTools.TypeByName("SeedsPlease.JobDriver_PlantSowWithSeeds");
        var reserve=AccessTools.Method(driverType,"ReserveSeedsIfWillPlantWholeStack");
        var driver=(JobDriver)Activator.CreateInstance(driverType);
        driver.pawn=subject;
        var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SowWithSeeds"),origin,lot);
        driver.job=job;
        job.count=9;
        var toil=(Toil)reserve.Invoke(driver,null);
        bool Blocked()=>toil.endConditions.Any(c=>c()==JobCondition.Incompletable);
        try
        {
            AssertLog(!Blocked(),"seed box initially available");
            AssertLog(other.Reserve(lot,other.CurJob,errorOnFailed:false),"first planter secured the seed stack");
            try
            {
                AssertLog(Blocked(),"second whole-stack request expires before Reserve");
                job.count=4;
                AssertLog(!Blocked(),"partial sowing retains SeedsPlease rules");
                job.count=9;
            }
            finally { map.reservationManager.Release(lot,other,other.CurJob); }
            AssertLog(!Blocked(),"seed available to next planter after release");
        }
        finally
        {
            JobMaker.ReturnToPool(job);
            lot.Destroy(DestroyMode.Vanish);
            box.Destroy(DestroyMode.Vanish);
        }
    }

    void VerifyReserve()
    {
        var m=map.GetComponent<LogisticsMap>();
        var desk=map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>().First(x=>x.def.defName=="PlantProcessingTable");
        var cells=map.AllCells.Where(c=>c.Standable(map)&&!c.Fogged(map)&&map.zoneManager.ZoneAt(c)==null &&
            !c.GetThingList(map).Any(t=>t is Building || t is Pawn || t is Plant || t is Frame ||
            t is Blueprint || t.def.category==ThingCategory.Item) && c!=desk.InteractionCell)
            .OrderBy(c=>c.DistanceToSquared(desk.Position)).Take(2).ToList();
        var d=ThingDef.Named("RawPotatoes");
        var a=NewBox("JDS_Wooden_Crate_B",cells[0],d,StoragePriority.Normal);
        var b=NewBox("JDS_Wooden_Crate_B",cells[1],d,StoragePriority.Normal);
        var stock=ThingMaker.MakeThing(d);
        stock.stackCount=60;
        GenSpawn.Spawn(stock,a.Position,map);
        var order=new Bill_Production(DefDatabase<RecipeDef>.GetNamed("ExtractSeedPotato"));
        order.repeatMode=BillRepeatModeDefOf.RepeatCount;
        order.repeatCount=7;
        desk.BillStack.AddBill(order);
        var reserve=AccessTools.Method(AccessTools.TypeByName("HskLocal.ReserveUi"),"Set")
            .CreateDelegate<Action<Bill_Production,bool,bool>>();
        subject.drafter.Drafted=false;
        subject.jobs.StopAll();
        AssertLog(m.Set(a,b,d,10,60),"potato transfer set");
        var rule=m.Routes.Last();
        try
        {
            reserve(order,true,true);
            var limited=m.Offer(subject);
            S("RESERVE "+limited+" amount="+limited?.count);
            AssertLog(limited?.targetA.Thing==stock && limited.count==32,"28 of 60 potatoes reserved for seven batches");
            JobMaker.ReturnToPool(limited);
            reserve(order,false,true);
            var free=m.Offer(subject);
            AssertLog(free?.targetA.Thing==stock && free.count==60,"all 60 potatoes available when reserve disabled");
            JobMaker.ReturnToPool(free);
        }
        finally
        {
            m.Remove(rule);
            reserve(order,false,true);
            desk.BillStack.Delete(order);
            subject.drafter.Drafted=true;
            stock.Destroy(DestroyMode.Vanish);
            a.Destroy(DestroyMode.Vanish);
            b.Destroy(DestroyMode.Vanish);
        }
    }

    Building_Storage NewBox(string id,IntVec3 where,ThingDef def,StoragePriority priority)
    {
        var storage=ThingDef.Named(id);
        var b=(Building_Storage)ThingMaker.MakeThing(storage,GenStuff.DefaultStuffFor(storage));
        b.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(b,where,map);
        b.GetStoreSettings().filter.SetDisallowAll();
        b.GetStoreSettings().filter.SetAllow(def,true);
        b.GetStoreSettings().Priority=priority;
        return b;
    }

    string DeliveryState()
    {
        var model=map.GetComponent<LogisticsMap>();
        var deliveries=map.GetComponent<DeliveryHistory>().Rows;
        return string.Join(";",model.Routes.Select(r=>$"{r.From}->{r.To} {r.Low}/{r.Goal} {r.Item} paused={r.Paused} {LogisticsMap.Stock(model.FindStore(r.From),r.Def)}/{LogisticsMap.Stock(model.FindStore(r.To),r.Def)}")) + " records="+deliveries.Count + " total="+deliveries.Sum(r=>r.Units)+" ticks="+deliveries.Sum(r=>r.Ticks);
    }

    void ReportPhysical()
    {
        var m=map.GetComponent<LogisticsMap>();
        foreach (var r in m.Routes)
            foreach (int id in new[]{r.From,r.To})
            {
                var slot=map.haulDestinationManager.AllGroupsListForReading.FirstOrDefault(x=>LogisticsMap.Id(x.parent)==id);
                S($"ADDRESS {id} slot={slot?.parent} usable={LogisticsMap.Usable(slot?.parent)} resolved={m.FindStore(id)} stock={LogisticsMap.Stock(slot?.parent,r.Def)}");
            }
    }

    void VerifySupply()
    {
        subject.jobs.StopAll();
        subject.Position=origin;
        subject.Notify_Teleported(false);
        var d=ThingDef.Named("Seed_Potato");
        var model=map.GetComponent<LogisticsMap>();
        var a=NewBox("JDS_Wooden_Crate_B",origin-East,d,StoragePriority.Critical);
        var b=NewBox("HSKLab_SeedBox",origin+East*4,d,StoragePriority.Low);
        var floor=new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile,map.zoneManager);
        map.zoneManager.RegisterZone(floor);
        floor.AddCell(origin+East*10);
        floor.GetStoreSettings().filter.SetDisallowAll();
        floor.GetStoreSettings().filter.SetAllow(d,true);
        var stock=ThingMaker.MakeThing(d);
        stock.stackCount=60;
        GenSpawn.Spawn(stock,a.Position,map);
        Find.TickManager.DoSingleTick();
        bool Gizmo(System.Collections.Generic.IEnumerable<Gizmo> list) => list.OfType<Command_Action>().Any(g=>g.defaultLabel=="HSKL_Title".Translate());
        AssertLog(Gizmo(a.GetGizmos())&&Gizmo(b.GetGizmos())&&Gizmo(floor.GetGizmos()),"RU Logistics command on wood, seed and zone");
        AssertLog(!model.Set(a,b,d,20,20)&&!model.Set(a,a,d,0,20)&&!model.Set(a,b,ThingDef.Named("RawPotatoes"),0,20),"invalid, self and incompatible rules rejected");
        AssertLog(model.Set(a,b,d,5,20) && !model.Set(b,a,d,5,20) && !model.Set(floor,b,d,5,20),"rule 5->20, reject return and duplicate source");
        AssertLog(model.Set(a,floor,d,2,7),"same source to second buffer on floor");
        model.Routes[1].Paused=true;
        var giver=DefDatabase<WorkGiverDef>.GetNamed("HaulGeneral").Worker;
        subject.drafter.Drafted=false;
        subject.jobs.StopAll();
        Job Next() => giver.NonScanJob(subject);
        int In(ISlotGroupParent s)=>LogisticsMap.Stock(s,d);
        AssertLog(!StoreUtility.IsGoodStoreCell(b.Position,map,stock,subject,Faction.OfPlayer),"ordinary deliveries cannot overfill");
        model.Routes[0].Paused=true;
        AssertLog(Next()==null && StoreUtility.IsGoodStoreCell(b.Position,map,stock,subject,Faction.OfPlayer),"pause restores ordinary hauling");
        model.Routes[0].Paused=false;
        stock.SetForbidden(true,false);
        AssertLog(Next()==null,"forbidden source");
        stock.SetForbidden(false,false);
        var cap=StockpileProfileStore.Get(b.GetStoreSettings());
        cap.SetLimitFor(d,12);
        StockpileCapacityRules.InvalidateHaulCachesForParent(b,cap);
        var limited=Next();
        S("LIMIT "+limited);
        AssertLog(limited?.count==12,"Kebab cap lower than target");
        JobMaker.ReturnToPool(limited);
        void Deliver(int units,ISlotGroupParent dst)
        {
            var j=Next();
            S("OFFER "+j+" count="+j?.count+" tag="+j?.dutyTag);
            AssertLog(LogisticsMap.IsDelivery(j)&&j.count==units&&j.targetB.Cell==dst.Position,"real HaulGeneral exact "+units);
            int before=In(dst),start=Tick,id=j.loadID;
            j.playerForced=true;
            subject.jobs.StartJob(j,JobCondition.InterruptForced,tag:JobTag.Misc);
            var p=map.mapPawns.FreeColonistsSpawned.First(x=>x!=subject && !x.Drafted && !x.Downed);
            AssertLog(giver.NonScanJob(p)==null,"no simultaneous second delivery");
            while(subject.CurJob?.loadID==id && In(dst)==before && Tick-start < 1600)
                Find.TickManager.DoSingleTick();
            S($"SUPPLIED {In(a)}->{In(dst)} ticks={Tick-start} now={subject.CurJob}");
            AssertLog(In(dst)==before+units,"received exact "+units);
            subject.jobs.StopAll();
        }
        Deliver(12,b);
        AssertLog(Next()==null,"held at Kebab limit");
        cap.RemoveLimitFor(d);
        StockpileCapacityRules.InvalidateHaulCachesForParent(b,cap);
        LogisticsSettings.Track=false;
        try { Deliver(8,b); }
        finally { LogisticsSettings.Track=true; }
        var stack=b.GetSlotGroup().HeldThings.Single(t=>t.def==d);
        AssertLog(!model.Routes[0].Filling && !StoreUtility.TryFindBestBetterStorageFor(stack,subject,map,StoragePriority.Low,Faction.OfPlayer,out _,out _),"stop immediately at target even with tracking off, no reverse to higher priority");
        stack.SplitOff(14).Destroy(DestroyMode.Vanish);
        AssertLog(In(b)==6 && Next()==null,"no delivery at six");
        var spare=stock.SplitOff(1);
        GenSpawn.Spawn(spare,origin+East*3,map);
        var normal=JobMaker.MakeJob(JobDefOf.HaulToCell,spare,a.Position);
        normal.haulMode=HaulMode.ToCellStorage;
        normal.haulOpportunisticDuplicates=true;
        normal.playerForced=true;
        normal.count=6;
        int idNormal=normal.loadID,issued=Tick;
        subject.jobs.StartJob(normal,JobCondition.InterruptForced,tag:JobTag.Misc);
        while (subject.CurJob?.loadID==idNormal && Tick-issued<1200) Find.TickManager.DoSingleTick();
        subject.jobs.StopAll();
        AssertLog(In(b)==6 && In(a)==40,"ordinary multi-pickup kept buffer intact");
        stack.SplitOff(1).Destroy(DestroyMode.Vanish);
        Deliver(15,b);
        model.Routes[1].Paused=false;
        Deliver(7,floor);
        model.Routes[1].Paused=true;
        AssertLog(In(a)==18&&In(b)==20&&In(floor)==7&&Next()==null,"source 18, crate 20, floor 7 and consumed 15 of 60");
        subject.drafter.Drafted=true;
    }

    void ObserveWork()
    {
        var pool=map.listerBuildings.allBuildingsColonist.OfType<Building_Storage>().Where(b=>b.def.defName=="JDS_Wooden_Crate_B").ToList();
        var seeds=DefDatabase<ThingCategoryDef>.GetNamed("SeedsCategory").DescendantThingDefs.ToHashSet();
        var model=map.GetComponent<LogisticsMap>();
        var desk=map.listerBuildings.allBuildingsColonist.First(t=>t.def.defName=="PlantProcessingTable");
        var p=map.AllCells.Where(c=>Clear(c)&& !c.GetThingList(map).Any(t=>t is Plant)).OrderBy(c=>c.DistanceToSquared(desk.Position)).First();
        var stack=pool.SelectMany(s=>s.GetSlotGroup().HeldThings).Where(t=>seeds.Contains(t.def)&&t.stackCount>=20&&!t.IsForbidden(Faction.OfPlayer)).OrderByDescending(t=>t.stackCount).First();
        var box=NewBox("HSKLab_SeedBox",p,stack.def,StoragePriority.Low);
        AssertLog(model.Set(stack.GetSlotGroup().parent,box,stack.def,5,20),"natural test route set at "+p+" from "+stack);
        int deliveries=0,compact=0;
        var history=map.GetComponent<DeliveryHistory>();
        LogSeeds = elapsed=>{
            var stocks=pool.SelectMany(b=>b.GetSlotGroup().HeldThings).Where(t=>seeds.Contains(t.def)).ToList();
            deliveries=history.Rows.Count(r=>r.To==p && r.DefName==stack.def.defName);
            compact=history.Rows.Count(r=>seeds.Any(t=>t.defName==r.DefName)&&r.To!=p);
            S($"DAILY {elapsed} B={stocks.Count} stacks total={stocks.Sum(t=>t.stackCount)} supply={LogisticsMap.Stock(box,stack.def)} trips={deliveries} seedOthers={compact} history={history.Rows.Count} bag={history.Rows.Count(r=>r.Backpack)}");
        };
        LogSeeds(0);
        Observe();
        AssertLog(deliveries>0 && history.Rows.Where(r=>r.To==p).All(r=>r.Units<=20),"automatic supply recorded");
    }
}
