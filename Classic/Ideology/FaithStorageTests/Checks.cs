using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using HSKFaithTracker;

namespace FaithStorageLab;

public partial class Runner
{
    static Type store => AccessTools.TypeByName("HskLocal.BillStorage");
    static object Call(string method,params object[] args) => AccessTools.Method(store,method).Invoke(null,args);
    static List<ISlotGroup> Choices(Bill_Production bill,bool count) => (List<ISlotGroup>)Call("Choices",bill,count);
    static string alias="Доски • ящик 68";
    Bill_Production bill;
    Window dialog,selector;
    int step;
    static string wanted;
    static void SimulateButton(string __0, ref bool __result)
    {
        if (wanted==null || __0!=wanted) return;
        S("OK pressed "+__0);
        wanted=null;
        __result=true;
    }

    partial void RunChecks(Map map)
    {
        if(Start.Mode=="audit")return;
        if(Start.Mode=="delivery"){DoDelivery(map);return;}
        var tracker=Current.Game.GetComponent<GameComponent_FaithTracker>();
        S($"SCORE {tracker.Score} forecast {tracker.SeasonForecast} annual {tracker.YearlyPenaltyForecast}");
        foreach(var rec in tracker.Records) S("RECORD "+rec.ritualName+" "+rec.Points);
        Check(tracker.Score==5 && tracker.YearlyPenaltyForecast==0 && tracker.SeasonForecast==-1,"historical journal and forecast");
        int measured=0,neutral=0;
        foreach(var meme in DefDatabase<MemeDef>.AllDefs)
        {
            var ext=meme.GetModExtension<MemeEffectExtension>();
            bool passive=meme.category==MemeCategory.Structure || meme.defName.StartsWith("VVE_") ||
                new[]{"Loyalist","Individualist","Collectivist"}.Contains(meme.defName);
            if(passive) neutral++; else measured++;
            var scores=new[]{ext?.ComputeSeasonTotal(0,3)??0,ext?.ComputeSeasonTotal(1,2)??0,ext?.ComputeSeasonTotal(3,0)??0};
            Check(scores.SequenceEqual(passive?new[]{0,0,0}:new[]{-1,0,1}),"MEME "+meme.defName+" "+string.Join(",",scores));
        }
        Check(measured==22&&neutral==16,"checked 38 memes");
        var ideology=Faction.OfPlayer.ideos.PrimaryIdeo;
        foreach (int i in new[]{0,1,2})
        {
            var sample=new GameComponent_FaithTracker(Current.Game){proselytizePoints=i*2};
            Check(sample.SeasonForecast==i-1,"forecast for conversions "+i);
            AccessTools.Method(sample.GetType(),"SeasonProselytizer").Invoke(sample,null);
            AccessTools.Method(sample.GetType(),"SeasonPassiveMemes").Invoke(sample,null);
            Check(sample.Score==i-1 && sample.Records.Count==Math.Abs(i-1),"season for conversions "+i);
        }
        var old=new GameComponent_FaithTracker(Current.Game);
        old.Records.Add(new RitualRecord{ritualName="Итог 5500 года",type=RitualRecordType.Fulfilled,tick=Find.TickManager.TicksGame-3600001,customWeight=30});
        old.Records.Add(new RitualRecord{ritualName="Old",type=RitualRecordType.FaithDecay,tick=Find.TickManager.TicksGame-3600001,customWeight=-12});
        old.RecordRitual("New",RitualRecordType.Missed,0,0,false);
        AccessTools.Method(old.GetType(),"CleanupRecords").Invoke(old,null);
        Check(old.Records.Count==1 && old.Score==-2,"expired history removed, missed ritual retained");
        var tip=(string)AccessTools.Method(typeof(IdeoUIUtility),"GetMemeTip").Invoke(null,new object[]{ideology.memes.First(m=>m.defName=="Proselytizer"),ideology});
        Check(tip.Contains("HSKFB_Measured".Translate().ToString())&&!tip.Contains("-4 .. +4"),"updated belief tooltip");
        var fest=ideology.PreceptsListForReading.OfType<Precept_Ritual>().First(x=>x.def.defName=="Festival");
        Check(Patch_RitualCompleted.GetRitualWeight(fest)==4 && !tracker.TryRecordRitualFaith(fest,4),"festival +4, duplicate refused");
        var person=map.mapPawns.FreeColonistsSpawned.First();
        var faith=person.needs.TryGetNeed<Need_Faith>();
        Check(PawnsFinder.AllMaps_FreeColonists.All(p=>Math.Abs(p.needs.TryGetNeed<Need_Faith>().CurLevel-65f/120f)<.001f),"all colonists refreshed on load");
        S("NEED "+faith.CurLevel+" "+faith.GetTipString().Replace("\n"," "));
        Check(Math.Abs(faith.CurLevel-65f/120f)<.001f,"faith at neutral mood");
        var bench=map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>().First(x=>x.def.defName=="TableSawmillHand" && x.BillStack.Bills.Any(y=>y.recipe.defName=="MakeWoodPlanks_Hand"));
        bill=bench.BillStack.Bills.OfType<Bill_Production>().First(x=>x.recipe.defName=="MakeWoodPlanks_Hand");
        var wood=bill.recipe.ProducedThingDef;
        var all=map.haulDestinationManager.AllGroupsListForReading;
        var zone=all.First(x=>x.parent is Zone_Stockpile && SlotGroup.GetGroupLabel(x)=="Доски");
        var crates=all.Where(x=>(x.parent as Thing)?.def.defName=="JDS_Wooden_Crate_B").ToList();
        var crate=Start.Mode=="reload"?crates.First(x=>SlotGroup.GetGroupLabel(x)==alias):crates.First(x=>!x.HeldThings.Any());
        if(Start.Mode!="reload")
        {
            crate.Settings.filter.SetDisallowAll();
            crate.Settings.filter.SetAllow(wood,true);
            Call("SetAlias",crate.parent,alias);
            bill.repeatMode=BillRepeatModeDefOf.TargetCount;
            bill.targetCount=20;
        }
        Check(SlotGroup.GetGroupLabel(crate)==alias,"alias");
        foreach(bool count in new[]{true,false})
        {
            var list=Choices(bill,count);
            S($"CHOICES {count} {list.Count} / {all.Count} crates={list.OfType<SlotGroup>().Count(x=>crates.Contains(x))}");
            Check(list.Contains(zone)&&list.Contains(crate)&&!list.Any(g=>!g.Settings.AllowedToAccept(wood))&&!list.Any(g=>SlotGroup.GetGroupLabel(g)=="Дрова"),"planks filters "+count);
        }
        if(Start.Mode!="reload")
        {
            Call("Select",bill,true,crate);
            Call("Select",bill,false,zone);
            Check(bill.GetIncludeSlotGroup()==crate && bill.GetSlotGroup()==zone,"independent storage");
            Call("Select",bill,false,crate);
            var item=ThingMaker.MakeThing(wood);
            item.stackCount=13;
            GenSpawn.Spawn(item,crate.CellsList.First(),map);
        }
        Check(bill.GetIncludeSlotGroup()==crate && bill.GetSlotGroup()==crate && bill.GetStoreMode()==BillStoreModeDefOf.SpecificStockpile,"both persisted "+Start.Mode);
        int actual=bill.recipe.WorkerCounter.CountProducts(bill);
        Check(actual==13,"only 13 planks counted actual="+actual);
        bill.suspended=false;
        bill.pauseWhenSatisfied=false;
        Check(bill.targetCount==20 && bill.ShouldDoNow(),"work at 13 of 20");
        var plank=crate.HeldThings.First(t=>t.def==wood);
        plank.stackCount=20;
        Check(!bill.ShouldDoNow(),"stop at 20 of 20");
        plank.stackCount=13;
        crate.Settings.filter.SetAllow(wood,false);
        Check(!Choices(bill,true).Contains(crate)&&!Choices(bill,false).Contains(crate),"changed filter hides crate");
        crate.Settings.filter.SetAllow(wood,true);
        var extra=ThingMaker.MakeThing(wood);
        var carrier=map.mapPawns.FreeColonistsSpawned.First(p=>!p.Downed && !p.Dead);
        bool found=StoreUtility.TryFindBestBetterStoreCellForIn(extra,carrier,map,StoragePriority.Unstored,carrier.Faction,bill.GetSlotGroup(),out var cell);
        Check(found && crate.CellsList.Contains(cell),"actual delivery cell "+cell+" expected "+crate.CellsList.First());
        extra.Destroy();
        Check((bool)Call("Open",false,bill,true)==false,"unpressed");
        new Harmony("local.lab.buttons").Patch(AccessTools.Method(typeof(Listing_Standard),"ButtonText"),postfix:new HarmonyMethod(typeof(Runner),nameof(SimulateButton)));
        dialog=new Dialog_BillConfig(bill,bench.Position);
        Find.WindowStack.Add(dialog);
        step=1;
    }

    // Continue the existing sawmill job after loading the round-trip save.
    // No testing hook into the production or hauling toils.
    void DoDelivery(Map map)
    {
        var bench=map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>().First(x=>x.def.defName=="TableSawmillHand" && x.BillStack.Bills.Any(y=>y.recipe.defName=="MakeWoodPlanks_Hand"));
        bill=bench.BillStack.Bills.OfType<Bill_Production>().First(x=>x.recipe.defName=="MakeWoodPlanks_Hand");
        var crate=bill.GetSlotGroup();
        int Count()=>bill.recipe.WorkerCounter.CountProducts(bill);
        Check(crate==bill.GetIncludeSlotGroup() && SlotGroup.GetGroupLabel(crate)==alias && Count()==13 && bill.ShouldDoNow(),"ready for delivery");
        var worker=map.mapPawns.FreeColonistsSpawned.Single(p=>p.CurJob?.bill==bill);
        var job=worker.CurJob;
        var sample=ThingMaker.MakeThing(bill.recipe.ProducedThingDef);
        var other=HaulAIUtility.HaulToCellStorageJob(worker,sample,crate.CellsList.First(),false);
        Check(other.haulOpportunisticDuplicates,"normal haul keeps opportunistic pickup");
        JobMaker.ReturnToPool(other);
        sample.Destroy();
        S("ROUTE start "+worker.Position+" bench "+bench.Position+" crate "+crate.CellsList.First());
        int t=0;
        bool carried=false;
        string previous="";
        for(;t<6000;t++)
        {
            Find.TickManager.DoSingleTick();
            var cargo=worker.carryTracker.CarriedThing;
            string current=worker.CurJob?.def.defName+" "+cargo?.def.defName+" "+cargo?.stackCount;
            if(current!=previous)S("ROUTE "+t+" "+worker.Position+" "+current);
            previous=current;
            if(cargo?.def==bill.recipe.ProducedThingDef && crate.CellsList.Contains(worker.CurJob.targetB.Cell))
            {
                if(!carried)Check(!worker.CurJob.haulOpportunisticDuplicates,"bill output ignores loose stock");
                carried=true;
            }
            if(Count()>=20 || (worker.CurJob!=job && cargo==null && t>10))break;
        }
        Check(carried,"carried output to selected crate");
        Check(Count()==13+bill.recipe.products[0].count && !bill.ShouldDoNow(),"delivered to crate, final stock "+Count()+" after "+t+" ticks");
    }

    void Advance()
    {
        if(step==0)return;
        try
        {
            step++;
            if(step==7)wanted="IncludeSpecific".Translate(alias);
            if(step==34)wanted=string.Format(bill.GetStoreMode().LabelCap,alias);
            if(step==12 || step==39)
            {
                selector=Find.WindowStack.Windows.First(x=>x.GetType().Name=="StoragePicker");
                Check((bool)AccessTools.Field(selector.GetType(),"counting").GetValue(selector)==(step==12),"window "+step);
            }
            if(step==18 || step==45)
            {
                var t=selector.GetType();
                AccessTools.Field(t,"query").SetValue(selector,"яЩиК 68");
                AccessTools.Method(t,"Filter").Invoke(selector,null);
                var count=((System.Collections.ICollection)AccessTools.Field(t,"visible").GetValue(selector)).Count;
                Check(count==1,"search "+step+" rows="+count);
            }
            if(step==30||step==59)selector.Close();
            if(step==65)dialog.Close();
            if(step==72)
            {
                if(Start.Mode=="check")GameDataSaveLoader.SaveGame("After");
                step=0;
                S("DONE "+Start.Mode);
            }
        }
        catch(Exception e){step=0;S("FAIL "+e);S("DONE failed");}
    }
}
