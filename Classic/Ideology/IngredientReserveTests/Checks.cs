using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace FaithStorageLab;

// Destructive fixtures, for the disposable clone only. Never ship this assembly.
public partial class Runner
{
    static object Call(string type,string method,params object[] args) =>
        AccessTools.Method(AccessTools.TypeByName("HskLocal.Reserve"+type),method).Invoke(null,args);
    static void Dirty()=>Call("Ledger","Invalidate");
    static void Set(Bill_Production b,bool on,bool emergency=true)=>Call("Ui","Set",b,on,emergency);
    static int Free(Thing t,Bill b=null,bool emergency=false)
    {
        var plan=Call("Ledger","For",t.Map,false);
        return (int)AccessTools.Method(plan.GetType(),"Free").Invoke(plan,new object[]{t,b,emergency});
    }
    static bool FindInputs(Bill_Production b,Pawn p,out List<ThingCount> chosen)
    {
        chosen=new List<ThingCount>();
        return (bool)AccessTools.Method(typeof(WorkGiver_DoBill),"TryFindBestBillIngredients")
            .Invoke(null,new object[]{b,p,b.billStack.billGiver,chosen,null});
    }
    static bool Choose(Bill_Production b,out List<ThingCount> chosen,params Thing[] items)
    {
        chosen=new List<ThingCount>();
        return (bool)AccessTools.Method(typeof(WorkGiver_DoBill),"TryFindBestBillIngredientsInSet")
            .Invoke(null,new object[]{items.ToList(),b,chosen,((Thing)b.billStack.billGiver).Position,false,null});
    }
    int step;
    Bill_Production saved;
    Pawn worker;
    int started;
    void RunDelivery(Map map,Bill_Production seed)
    {
        var bench=(Thing)seed.billStack.billGiver;
        worker=map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Downed && !p.InMentalState && p.CanReserve(bench) &&
            !p.WorkTypeIsDisabled(seed.recipe.requiredGiverWorkType) && FindInputs(seed,p,out _))
            .OrderByDescending(p=>p.skills.GetSkill(SkillDefOf.Cooking).Level).First();
        saved=seed;
        FindInputs(seed,worker,out var parts);
        var job=WorkGiver_DoBill.TryStartNewDoBillJob(worker,seed,seed.billStack.billGiver,parts,out _,false);
        Check(job.def==JobDefOf.DoBill && job.countQueue.Single()==4,"real job starts with 4 potatoes");
        job.playerForced=true;
        worker.jobs.StartJob(job,JobCondition.InterruptForced);
        started=Find.TickManager.TicksGame;
        step=-1;
        Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
    }

    void DeliveryFrame()
    {
        var map=saved.Map;
        int elapsed=Find.TickManager.TicksGame-started;
        var created=map.listerThings.ThingsOfDef(ThingDef.Named("Seed_Potato")).Sum(t=>t.stackCount);
        if(created<3 && elapsed<4000 && --step>-7000) return;
        Find.TickManager.Pause();
        var qty=map.listerThings.ThingsOfDef(ThingDef.Named("RawPotatoes")).Sum(t=>t.stackCount);
        Check(created==3 && qty==56,$"live production output={created}, potatoes={qty}, ticks={elapsed}, job={worker.CurJob}");
        step=0;
        S("DONE "+Start.Mode);
    }
    void Advance()
    {
        if(step<0){DeliveryFrame();return;}
        if(step==0 || (!uiTestDone && ++step<180)) return;
        step=0;
        try
        {
            Check(uiTestDone,"UI probe reached repaint");
            Set(saved,true,false);
            GameDataSaveLoader.SaveGame("After");
            S("OK SaveGame");
        }
        catch(Exception ex) { Check(false,ex.ToString()); }
        S("DONE "+Start.Mode);
    }
    partial void RunChecks(Map map)
    {
        if(!GenFilePaths.SaveDataFolderPath.Contains(@"\HSK-Integration17\IngredientReserve\"))
            throw new InvalidOperationException("Run only in IngredientReserve lab");
        Bill_Production Order(string name)=>map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .SelectMany(t=>t.BillStack.Bills.OfType<Bill_Production>()).First(b=>b.recipe.defName==name);
        var seed=Order("ExtractSeedPotato");
        var cook=Order("CookMealFine");
        var saw=Order("MakeWoodPlanks_Hand");
        var raw=ThingDef.Named("RawPotatoes");
        int Count(Bill_Production b)=>b.recipe.WorkerCounter.CountProducts(b);
        var pawn=map.mapPawns.FreeColonistsSpawned.First(p=>!p.Downed && !p.InMentalState && p.needs.food!=null);
        if(Start.Mode=="reload")
        {
            Check((bool)Call("Ui","Enabled",seed) && !(bool)Call("Ui","AllowEmergency",seed),"both flags survived");
            Check(!(bool)Call("Ui","Enabled",saw) && !(bool)Call("Ui","Enabled",cook),"no unrelated flags");
            var list=map.listerThings.ThingsOfDef(raw);
            int held=list.Sum(x=>x.stackCount-Free(x));
            Check(Count(seed)==0 && held==28,"rebuilt from physical inventory, reserve="+held);
            var label=(string)Call("Ui","Inspect","base",list.Single());
            Check(label.Contains("Для задания «") && label.Contains("28 шт.") && label.Contains("свободно 32"),
                "reloaded inspection "+label.Replace("\n"," "));
            Check(FindInputs(seed,pawn,out var pick) && pick.Sum(x=>x.Count)==4,"agronomist after load");
            RunDelivery(map,seed);
            return;
        }
        Thing Spawn(ThingDef def,int n,int x,int z)
        {
            var t=ThingMaker.MakeThing(def);
            t.stackCount=n;
            GenSpawn.Spawn(t,new IntVec3(x,0,z),map);
            t.SetForbidden(false,false);
            return t;
        }
        Check(!(bool)Call("Ui","Enabled",seed) && Count(seed)==23 && seed.targetCount==20,"existing target 20, stock 23, opt-in off");
        var stack=Spawn(raw,60,124,101);
        Set(seed,true);
        Check(Free(stack)==60,"surplus stock releases all");
        var seeds=map.listerThings.ThingsOfDef(ThingDef.Named("Seed_Potato")).ToList();
        var keep=seeds.OrderByDescending(t=>t.stackCount).First();
        foreach(var t in seeds) if(t!=keep) t.Destroy();
        void Stock(int n)
        {
            if(n>0) keep.stackCount=n;
            else keep.Destroy();
            map.resourceCounter.UpdateResourceCounts();
            Dirty();
            var held=60-Free(stack);
            int expected=4*((20-n+2)/3);
            Check(Count(seed)==n && held==expected && Free(stack,seed)==60,
                $"seeds={Count(seed)}/{seed.targetCount}, reserve={held}/{expected}, free={Free(stack)}");
        }
        Stock(10); Stock(15); Stock(20); Stock(5);
        seed.pauseWhenSatisfied=true; seed.paused=true; seed.unpauseWhenYouHave=4;
        Dirty(); Check(Free(stack)==60,"paused above resumption threshold");
        seed.unpauseWhenYouHave=5; Dirty();
        Check(Free(stack)==40,"exact resumption threshold");
        seed.paused=false; seed.pauseWhenSatisfied=false;
        Stock(0);
        stack.SetForbidden(true,false); Dirty(); Check(Free(stack)==60,"forbidden stack ignored");
        stack.SetForbidden(false,false); Dirty(); Check(Free(stack)==32,"permitted again");
        seed.suspended=true; Dirty(); Check(Free(stack)==60,"suspended releases all");
        seed.suspended=false;
        seed.ingredientSearchRadius=3; Dirty(); Check(Free(stack)==60,"radius excludes kitchen");
        seed.ingredientSearchRadius=30;
        seed.repeatMode=BillRepeatModeDefOf.Forever; Dirty(); Check(Free(stack)==56,"forever protects one run");
        seed.repeatMode=BillRepeatModeDefOf.RepeatCount; seed.repeatCount=3; Dirty();
        Check(Free(stack)==48,"three remaining runs");
        seed.repeatMode=BillRepeatModeDefOf.TargetCount;
        var other=new Bill_Production(seed.recipe);
        seed.billStack.AddBill(other);
        stack.stackCount=31; Dirty();
        Check(!Choose(other,out _,stack),"other non-mixing bill blocked with only 3 free");
        Check(Choose(seed,out var one,stack) && one.Single().Count==4,"owner takes 4");
        stack.stackCount=32; Dirty();
        Check(Choose(other,out var two,stack) && two.Single().Count==4 && two[0].Thing==stack,"other non-mixing bill uses 4 free");
        TestJobs(map,seed,other,stack,pawn);
        other.repeatMode=BillRepeatModeDefOf.Forever;
        Set(other,true);
        Check(Free(stack)==0 && Free(stack,other)==4 && Free(stack,seed)==28,"two independent priority orders");
        seed.billStack.Delete(other);
        Check(Free(stack)==4,"bill deletion releases share");
        Set(saw,true);
        var wood=Spawn(ThingDef.Named("WoodLog"),100,110,110);
        Dirty();
        var sawing=map.mapPawns.FreeColonistsSpawned.First(p=>p.CurJob?.bill==saw);
        Check(sawing.CurJob.count==10 && Free(wood)==60 && Free(wood,saw)==100,
            $"sawmill {Count(saw)}/{saw.targetCount}, already in progress={sawing.CurJob.count}, reserve={100-Free(wood)}");
        sawing.jobs.EndCurrentJob(JobCondition.InterruptForced,false);
        Dirty();
        int heldWood=map.listerThings.ThingsOfDef(wood.def).Sum(t=>t.stackCount-Free(t));
        Check(heldWood==50,$"sawmill still needs 5 batches after cancellation, reserve={heldWood}");
        Set(saw,false);
        Check(Free(wood)==100,"sawmill opt-out");
        wood.Destroy();
        var meatDef=cook.recipe.ingredients[0].filter.AllowedThingDefs.First(d=>d.IsMeat && cook.ingredientFilter.Allows(d));
        var meat=Spawn(meatDef,Math.Min(60,meatDef.stackLimit),123,101);
        var originalFilter=cook.ingredientFilter;
        cook.ingredientFilter=new ThingFilter();
        cook.ingredientFilter.SetAllow(raw,true);
        cook.ingredientFilter.SetAllow(meatDef,true);
        int foodNeeded=(int)Math.Ceiling(cook.recipe.ingredients[1].GetBaseCount()/cook.recipe.IngredientValueGetter.ValuePerUnitOf(raw));
        Check((bool)Call("Hunger","IsMeal",cook) && !(bool)Call("Hunger","IsMeal",seed) &&
            (bool)Call("Hunger","FoodIngredient",raw) && !(bool)Call("Hunger","FoodIngredient",wood.def),
            $"kitchen classified, {meatDef}, potatoes per run={foodNeeded}");
        var needs=map.mapPawns.FreeColonistsSpawned.Where(p=>p.needs.food!=null).ToDictionary(p=>p,p=>p.needs.food.CurLevel);
        foreach(var p in needs.Keys) p.needs.food.CurLevel=p.needs.food.MaxLevel;
        stack.stackCount=28+foodNeeded-1; Dirty();
        Check(!Choose(cook,out _,stack,meat),"mixed recipe blocked one unit short");
        Check(!FindInputs(cook,pawn,out _),"full cooking search respects reserve");
        stack.stackCount++; Dirty();
        Check(Choose(cook,out var picks,stack,meat) && picks.Any(x=>x.Thing==stack && x.Count==foodNeeded),
            "mixed recipe uses exact free part");
        Check(FindInputs(cook,pawn,out var full) && full.Any(x=>x.Thing==stack && x.Count==foodNeeded),
            "full kitchen search gets original potato stack: "+string.Join(", ",full));
        var old=Spawn(raw,32,125,101);
        var rot=old.TryGetComp<CompRottable>();
        rot.RotProgress=rot.PropsRot.TicksToRotStart*0.8f;
        Dirty();
        Check(Free(old)==32 && Free(stack)==foodNeeded,"freshest quantity protected");
        Check(Choose(cook,out var sorted,stack,old,meat) && sorted.Any(x=>x.Thing==old),"cook takes older potatoes first");
        Check(Choose(seed,out var fresh,old,stack) && fresh.Single().Thing==stack,"owner takes freshest first");
        var repeat=cook.repeatMode;
        int repetitions=cook.repeatCount;
        cook.repeatMode=BillRepeatModeDefOf.RepeatCount;
        cook.repeatCount=2;
        Set(cook,true);
        Check(Free(meat)==meat.stackCount-20 && Free(old)+Free(stack)==32-foodNeeded,
            $"two mixed batches, protected meat={meat.stackCount-Free(meat)}, potatoes={old.stackCount+stack.stackCount-Free(old)-Free(stack)}");
        Set(cook,false);
        cook.repeatMode=repeat;
        cook.repeatCount=repetitions;
        pawn.needs.food.CurLevel=0;
        Check((bool)Call("Hunger","IsEmergency",map),"starvation detected");
        stack.stackCount=28; Dirty();
        Check(FindInputs(cook,pawn,out var ordinary) && ordinary.Any(x=>x.Thing==old) &&
            !ordinary.Any(x=>x.Thing==stack),"starving with sufficient free potatoes keeps reserve");
        old.stackCount=foodNeeded-2; Dirty();
        Check(FindInputs(cook,pawn,out var partial) && partial.Any(x=>x.Thing==old && x.Count==foodNeeded-2) &&
            partial.Any(x=>x.Thing==stack && x.Count==2),"emergency takes only the missing 2 from reserve");
        old.Destroy(); Dirty();
        Check(Free(stack)==0 && Free(stack,cook,true)==28,"emergency access possible");
        Check(FindInputs(cook,pawn,out var emerg) && emerg.Any(x=>x.Thing==stack && x.Count==foodNeeded),
            "emergency meal can use the reserve: "+string.Join(", ",emerg));
        Set(seed,true,false);
        Check(!FindInputs(cook,pawn,out _),"strict opt-out blocks cook even in famine");
        Set(seed,true);
        pawn.needs.food.CurLevel=pawn.needs.food.MaxLevel;
        Check(!FindInputs(cook,pawn,out _),"feeding colonist restores protection");
        foreach(var pair in needs) pair.Key.needs.food.CurLevel=pair.Value;
        cook.ingredientFilter=originalFilter;
        meat.Destroy();
        stack.stackCount=60; Dirty();
        TestUi(seed,stack);
        saved=seed;
        step=1;
    }
}
