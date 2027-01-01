using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace LocalLab;

// Separate process and disposable newhearth colony. No changes to player data.
internal static class HearthTests
{
    private static ThingDef Hearth => ThingDef.Named("OpenHearth");
    private static WorkGiverDef Cooking => DefDatabase<WorkGiverDef>.GetNamed("DoBillsCook");
    private static WorkGiver_DoBill Cook => (WorkGiver_DoBill)Cooking.Worker;
    private static WorkGiver_Refuel Haul => (WorkGiver_Refuel)DefDatabase<WorkGiverDef>.GetNamed("Refuel").Worker;
    private static Command_Toggle Toggle(Building_WorkTable t) => t.GetGizmos().OfType<Command_Toggle>()
        .Single(g => g.defaultLabel == "Только для готовки");
    private static Thing Stack(Map map, IntVec3 pos, string id, int count)
    {
        var thing = ThingMaker.MakeThing(ThingDef.Named(id));
        thing.stackCount = count;
        GenSpawn.Spawn(thing, pos, map);
        thing.SetForbidden(false,false);
        return thing;
    }

    internal static void Run(Map map)
    {
        DebugSettings.godMode = false;
        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.WorkTypeIsDisabled(Cooking.workType));
        pawn.jobs.StopAll();
        pawn.pather.StopDead();
        pawn.skills.GetSkill(SkillDefOf.Cooking).Level = 12;
        var center = CellRect.CenteredOn(pawn.Position,25).Cells.OrderBy(c => c.DistanceToSquared(pawn.Position))
            .First(c => CellRect.CenteredOn(c,3).Cells.All(v => v.InBounds(map) && v.Standable(map) && !v.Fogged(map)
                && v.GetThingList(map).All(o => o is Plant || o is Filth)));
        pawn.Position = center + IntVec3.South;
        pawn.Notify_Teleported();
        Building_WorkTable Spawn(IntVec3 at)
        {
            var t = (Building_WorkTable)ThingMaker.MakeThing(Hearth, ThingDef.Named("BlocksLimestone"));
            t.SetFaction(Faction.OfPlayer);
            return (Building_WorkTable)GenSpawn.Spawn(t, at, map, Rot4.North);
        }
        var table = Spawn(center);
        var other = Spawn(center + IntVec3.East * 3);
        var fuel = table.GetComp<CompRefuelable>();
        var wood = Stack(map,center + IntVec3.West * 2,"WoodLog",40);
        var button = Toggle(table);
        Test.Check(!button.isActive() && Haul.HasJobOnThing(pawn,table), "default HSK hauling at " + table.Label);
        button.toggleAction();
        Test.Check(Toggle(table).isActive() && !Toggle(other).isActive() && Haul.HasJobOnThing(pawn,other),
            "toggle scoped to selected hearth");
        Test.Check(!Haul.HasJobOnThing(pawn,table) && Haul.JobOnThing(pawn,table) == null &&
            Haul.HasJobOnThing(pawn,table,true), "no automatic delivery, explicit order still possible");
        Test.Check(Cook.JobOnThing(pawn,table) == null, "no bill");
        other.Destroy(DestroyMode.Vanish);
        var r = table.def.AllRecipes.Single(x => x.defName == "CookRoastedMeat");
        var bill = (Bill_Production)r.MakeNewBill();
        bill.SetStoreMode(BillStoreModeDefOf.DropOnFloor);
        bill.SetPawnRestriction(pawn);
        bill.ingredientFilter.SetDisallowAll();
        bill.ingredientFilter.SetAllow(ThingDef.Named("Meat_Muffalo"),true);
        table.BillStack.AddBill(bill);
        Job Offer()
        {
            bill.nextTickToSearchForIngredients = -1;
            return Cook.JobOnThing(pawn,table);
        }
        Test.Check(Offer() == null, "no permitted ingredients");
        var meat = Stack(map,center + IntVec3.East * 2,"Meat_Muffalo",40);
        bill.suspended = true;
        Test.Check(Offer() == null, "suspended");
        bill.suspended = false;
        bill.repeatCount = 0;
        Test.Check(Offer() == null, "completed");
        bill.repeatCount = 1;
        bill.repeatMode = BillRepeatModeDefOf.TargetCount;
        bill.targetCount = 0;
        Test.Check(Offer() == null, "stock target met");
        bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
        bill.SetPawnRestriction(map.mapPawns.FreeColonistsSpawned.First(p => p != pawn));
        Test.Check(Offer() == null, "different cook");
        bill.SetPawnRestriction(pawn);
        fuel.allowAutoRefuel = false;
        Test.Check(Offer() == null, "auto-refueling disabled");
        fuel.allowAutoRefuel = true;
        var filter = (ThingFilter)AccessTools.Field(fuel.GetType(), "filterFuelCurrent").GetValue(fuel);
        filter.SetDisallowAll();
        Test.Check(Offer() == null, "fuel filter empty");
        filter.SetAllow(ThingDefOf.WoodLog,true);
        float target = fuel.TargetFuelLevel;
        fuel.TargetFuelLevel = 2;
        Test.Check(Offer()?.count == 2, "respect lower target fuel level");
        fuel.TargetFuelLevel = target;
        var delivery = Offer();
        Test.Check(delivery?.def.defName == "HSK_FuelForCooking" && delivery.targetA.Thing == wood &&
            delivery.targetB.Thing == table && delivery.count == 5 && delivery.bill == bill, "five logs for cook " + delivery);
        if (delivery == null) return;
        Test.Check(delivery.GetReport(pawn).Contains("очаг"), "Russian fuel job report");
        delivery.workGiverDef = Cooking;
        pawn.jobs.StartJob(delivery);
        Test.Check(pawn.HasReserved(meat, delivery), "ingredients reserved during fuel trip");
        for (int i=0; i<200 && pawn.CurJob == delivery && !pawn.IsCarrying(); i++) Find.TickManager.DoSingleTick();
        Test.Check(pawn.carryTracker.CarriedThing?.stackCount == 5 && wood.stackCount == 35 && pawn.CurJob == delivery,
            "save while carrying five logs from a stack of forty");
    }

    internal static void Reload(Map map)
    {
        var table = (Building_WorkTable)map.listerThings.ThingsOfDef(Hearth).Single();
        var fuel = table.GetComp<CompRefuelable>();
        var bill = (Bill_Production)table.BillStack.Bills.Single();
        var pawn = bill.PawnRestriction;
        Test.Check(Toggle(table).isActive() && pawn.CurJob?.def.defName == "HSK_FuelForCooking" &&
            pawn.CurJob.bill == bill && pawn.carryTracker.CarriedThing?.stackCount == 5,
            "mode, fuel job, five logs and bill survive reload");
        Test.Check(pawn.CurJob?.targetQueueB?.Count > 0 && pawn.HasReserved(pawn.CurJob.targetQueueB[0], pawn.CurJob),
            "ingredients reserved after reload");
        bool seen = false;
        bool lit = false;
        var working = AccessTools.Property(fuel.GetType(), "IsWorking");
        for (int i=0; i<2400 && bill.repeatCount > 0; i++)
        {
            Find.TickManager.DoSingleTick();
            if (pawn.CurJob?.def == JobDefOf.DoBill && pawn.CurJob.bill == bill)
            {
                seen = true;
                if (fuel.Fuel == 4 && (bool)working.GetValue(fuel)) lit = true;
            }
        }
        Test.Check(seen, "same cook proceeds to meal");
        Test.Check(lit, "one log burning and four in reserve while cooking");
        Test.Check(bill.repeatCount == 0 && map.listerThings.ThingsOfDef(ThingDef.Named("RoastedMeat")).Count > 0,
            $"roasted meat produced, remaining={bill.repeatCount}, job={pawn.CurJob}");
        Test.Check(!Haul.HasJobOnThing(pawn,table) && Cook.JobOnThing(pawn,table) == null, "no idle refill");
        int burn = (int)AccessTools.Field(fuel.GetType(),"currentFuelBurnDuration").GetValue(fuel);
        Test.Check(burn > 0 && fuel.Fuel == 4, $"one log consumed, reserve {fuel.Fuel}, burn ticks remaining {burn}");
        IntVec3 EmptySpot() => CellRect.CenteredOn(table.Position,3).Cells.First(c => c.Standable(map) && !c.Fogged(map) &&
            c.GetThingList(map).All(o => o is Plant || o is Filth));
        Job AnotherServing()
        {
            foreach (var t in table.Position.GetThingList(map).Where(t => t.def.category == ThingCategory.Item).ToList())
                t.Destroy(DestroyMode.Vanish);
            Stack(map,EmptySpot(),"Meat_Muffalo",40);
            bill.repeatCount = 1;
            bill.nextTickToSearchForIngredients = -1;
            return Cook.JobOnThing(pawn,table);
        }
        var again = AnotherServing();
        Test.Check(again?.def == JobDefOf.DoBill && again.bill == bill,
            $"reuse fire without another trip, offer={again} ready={table.CurrentlyUsableForBills()} next={bill.nextTickToSearchForIngredients}");
        if (again?.def == JobDefOf.DoBill)
        {
            pawn.jobs.StopAll();
            again.workGiverDef = Cooking;
            pawn.jobs.StartJob(again);
            for (int i=0; i<2000 && pawn.CurJob == again; i++) Find.TickManager.DoSingleTick();
            Test.Check(bill.repeatCount == 0 && fuel.Fuel == 4, "second meal cooked without restocking");
        }
        bill.suspended = true;
        var duration = AccessTools.Field(fuel.GetType(),"currentFuelBurnDuration");
        duration.SetValue(fuel,0);
        float reserve = fuel.Fuel;
        for (int i=0;i<80;i++) Find.TickManager.DoSingleTick();
        Test.Check(fuel.Fuel == reserve, "stored fuel does not burn at idle");
        Toggle(table).toggleAction();
        for (int i=0;i<80;i++) Find.TickManager.DoSingleTick();
        Test.Check(!Toggle(table).isActive() && fuel.Fuel < reserve, "normal idle heating restored");

        // Simulate an empty hearth and a single remaining log in this test colony.
        Toggle(table).toggleAction();
        duration.SetValue(fuel,0);
        fuel.ConsumeFuel(fuel.Fuel);
        foreach (var wood in map.listerThings.ThingsOfDef(ThingDefOf.WoodLog).ToList())
            wood.SetForbidden(true,false);
        var last = Stack(map,EmptySpot(),"WoodLog",1);
        bill.suspended = false;
        var partial = AnotherServing();
        Test.Check(partial?.def.defName == "HSK_FuelForCooking" && partial.targetA.Thing == last,
            "short supply still allows cooking");
        if (partial == null) return;
        pawn.jobs.StopAll();
        partial.workGiverDef = Cooking;
        pawn.jobs.StartJob(partial);
        bool lastLit = false;
        for (int i=0; i<2600 && bill.repeatCount > 0; i++)
        {
            Find.TickManager.DoSingleTick();
            if (pawn.CurJob?.def == JobDefOf.DoBill && !fuel.HasFuel && (bool)working.GetValue(fuel)) lastLit = true;
        }
        Test.Check(lastLit && bill.repeatCount == 0 && !fuel.HasFuel && last.Destroyed,
            "last available log delivered and meal cooked without waiting for five");
    }
}
