using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HSK.ResearchTests;

public static partial class Probe
{
    static int pass;
    // Смена цены только в памяти испытательного профиля.
    static void Fixture()
    {
        if (Mode != "verify") return;
        P("MicroelectronicsBasics").baseCost *= 1.5f;
        if (!P("MicroelectronicsBasics").prerequisites.Contains(P("SteamEngineTech")))
            P("MicroelectronicsBasics").prerequisites.Add(P("SteamEngineTech"));
    }

    static object StaticValue(Type type, string field) => AccessTools.Field(type, field).GetValue(null);
    static void Counts()
    {
        var rules = AccessTools.TypeByName("TechAdvancing.Rules");
        var cfg = AccessTools.TypeByName("TechAdvancing.TechAdvancing_Config_Tab");
        var totals = (Dictionary<TechLevel,int>)StaticValue(rules,"researchProjectStoreTotal");
        var done = (Dictionary<TechLevel,int>)StaticValue(rules,"researchProjectStoreFinished");
        var included = (List<ResearchProjectDef>)StaticValue(rules,"nonIgnoredTechs");
        var a = AccessTools.Method(rules, "RuleA");
        var b = AccessTools.Method(rules, "RuleB");
        int Rule(System.Reflection.MethodInfo method) => (int)(TechLevel)method.Invoke(null, null);
        int deltaA = (int)StaticValue(cfg,"conditionvalue_A");
        int deltaB = (int)StaticValue(cfg,"conditionvalue_B");
        float threshold = (int)StaticValue(cfg,"conditionvalue_B_s") / 100f;
        Write($"TA A={Rule(a)} B={Rule(b)} level={Faction.OfPlayer.def.techLevel} " +
              string.Join(" ", totals.Keys.Select(t => $"{t}={done[t]}/{totals[t]}")));
        Check(Faction.OfPlayer.def.techLevel == TechLevel.Ultra, "legacy floor after denominator change");
        Check(included.Contains(P("Droids_D1")), "TA D1");
        Check(totals.All(x => x.Value == included.Count(p => p.techLevel == x.Key)) &&
              done.All(x => x.Value == included.Count(p => p.techLevel == x.Key && p.IsFinished)), "TA numerator denominator");
        var stage = TechLevel.Spacer;
        int n = totals[stage];
        var saved = new Dictionary<TechLevel,int>(done);
        try
        {
            foreach (var t in totals.Keys) done[t] = t < stage ? totals[t] : 0;
            done[stage] = n - 1;
            int a1 = Rule(a);
            done[stage]++;
            int a2 = Rule(a);
            Check(a1 == (int)stage - 1 + deltaA && a2 > a1, $"A {n - 1}/{n} -> {n}/{n} = {a1}/{a2}");
            foreach (var t in totals.Keys) done[t] = 0;
            int at = (int)Math.Floor(n * threshold);
            done[stage] = at;
            int b1 = Rule(b);
            done[stage]++;
            int b2 = Rule(b);
            Check(b1 < b2 && b2 == (int)stage + deltaB, $"B {at}/{n} -> {at+1}/{n} = {b1}/{b2}");
        }
        finally { foreach (var entry in saved) done[entry.Key] = entry.Value; }
    }

    static void GarageCheck()
    {
        var type = AccessTools.TypeByName("HSK.CustomCompatibility.GarageOrders");
        var garage = Map.components.First(item => item.GetType() == type);
        var r = DefDatabase<RecipeDef>.AllDefs.First(x => x.defName.StartsWith("HSKV_Make_VVE_") &&
            x.recipeUsers?.Count == 1 && x.recipeUsers[0] == ThingDef.Named("VVE_GarageBench") &&
            x.ProducedThingDef?.thingCategories?.Any(c => c.defName == "VVE_CarParts") == true);
        var source = Spawn(ThingDef.Named("HyperTailoringBench"));
        var dest = Spawn(ThingDef.Named("VVE_GarageBench"));
        var first = (Bill_Production)BillUtility.MakeNewBill(r);
        first.repeatCount = 8;
        first.ingredientSearchRadius = 9;
        first.suspended = true;
        var canceled = BillUtility.MakeNewBill(r);
        source.BillStack.AddBill(first);
        source.BillStack.AddBill(canceled);
        while (dest.BillStack.Count < BillStack.MaxCount) dest.BillStack.AddBill(BillUtility.MakeNewBill(r));
        garage.FinalizeInit();
        Check(source.BillStack.Count == 2 && !canceled.ShouldDoNow(), "garage full");
        source.BillStack.Delete(canceled);
        dest.BillStack.Delete(dest.BillStack[0]);
        var pawn = Map.mapPawns.FreeColonistsSpawned.First();
        var job = JobMaker.MakeJob(JobDefOf.DoBill, source);
        job.bill = first;
        pawn.jobs.jobQueue.EnqueueLast(job);
        void Transfer() => AccessTools.Method(type,"Transfer").Invoke(garage,null);
        Transfer();
        Check(first.billStack == source.BillStack, "garage busy queue");
        pawn.jobs.jobQueue.Extract(job);
        Transfer();
        Transfer();
        Check(first.billStack == dest.BillStack && first.suspended && first.repeatCount == 8 &&
            first.ingredientSearchRadius == 9 && source.BillStack.Count == 0 &&
            dest.BillStack.Bills.Count(x => x == first) == 1 && !dest.BillStack.Bills.Contains(canceled),
            "garage move once and cancel");
    }

    static partial void Verify()
    {
        if (Mode == "optional")
        {
            var disabled = new[] { "ghxx.techadvancing", "qwerty19106.researchtreesk", "dubwise.dubsmintmenus",
                "hsk.local.garage", "hsk.local.researchui" };
            Check(!disabled.Any(ModsConfig.IsActive), "optional packages disabled");
            var r = DefDatabase<RecipeDef>.GetNamed("Make_CE_Apparel_ExoFrame");
            var test = new Bill_Production(r);
            Check(!test.ShouldDoNow(), "old bill waits without tree");
            return;
        }
        if (Mode != "verify") return;
        Counts();
        Check(!P("Droids_D1").IsHidden, "D1");
        var d1 = DefDatabase<RecipeDef>.AllDefs.Where(r => r.researchPrerequisite == P("Droids_D1") ||
            r.researchPrerequisites?.Contains(P("Droids_D1")) == true).Select(r => r.defName).ToList();
        Check(d1.Contains("MakeRobotParts") && d1.Contains("MakeHexcell") && d1.Contains("Make_RK_EnergyShield") &&
            d1.Contains("Make_RK_Weapon_ProtoFlameChainSword") && P("RBpowerarmor").prerequisites.Contains(P("Droids_D1")) &&
            P("Kurin_ApparelT4").prerequisites.Contains(P("Droids_D1")), "D1 " + string.Join(" ", d1));
        Check(Queue.SequenceEqual(new[]{P("MicroelectronicsBasics"),P("GeneProcessor")}) &&
            Manager.GetProject() == Queue[0], "queue " + string.Join(",",Queue) + " current " + Manager.GetProject());
        Check(P("Electricity").IsFinished && P("Mechs_E2").IsFinished &&
            !P("SteamEngineTech").IsFinished && !P("Mechs_E1").IsFinished, "no ancestor grants");
        Manager.ResearchPerformed(10000000f, null);
        Check(P("MicroelectronicsBasics").ProgressPercent == .375f && P("Neurosurgery").ProgressPercent == .375f,
            "progress preserved + waiting");
        var bill = Map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .SelectMany(t => t.BillStack.Bills).OfType<Bill_ProductionWithUft>()
            .Single(b => b.recipe.defName == "Make_CE_Apparel_ExoFrame");
        Write("BILL " + bill.GetUniqueLoadID() + " " + bill.BoundUft?.ThingID + " " + bill.PawnRestriction?.ThingID);
        Check(bill.repeatCount == 7 && bill.ingredientSearchRadius == 13 && bill.PawnRestriction != null &&
            !bill.ingredientFilter.Allows(ThingDefOf.WoodLog) && bill.GetStoreMode() == BillStoreModeDefOf.SpecificStockpile &&
            bill.GetSlotGroup() != null, "bill settings and store");
        Check(bill.BoundUft?.BoundBill == bill && bill.BoundUft.workLeft == 100 &&
            bill.BoundUft.ingredients.Single().stackCount == 3, "unfinished and materials");
        var recipe = bill.recipe;
        var old = new Dictionary<ResearchProjectDef,float>(Points);
        try
        {
            foreach (var p in recipe.researchPrerequisites.Append(recipe.researchPrerequisite))
                if (p != null && p != P("Apparel_D1")) Points[p] = p.Cost;
            var orderType = AccessTools.TypeByName("HSK.ResearchProgression.Orders");
            var why = (string)AccessTools.Method(orderType,"Reason").Invoke(null, new object[]{bill});
            Check(!bill.ShouldDoNow() && !bill.PawnAllowedToStartAnew(bill.PawnRestriction) &&
                why.Contains(P("Apparel_D1").LabelCap.ToString()), "wait: " + why);
            var job = JobMaker.MakeJob(JobDefOf.DoBill, (Thing)bill.billStack.billGiver);
            job.bill = bill;
            var driver = new JobDriver_DoBill { job = job, pawn = bill.PawnRestriction };
            AccessTools.Method(orderType,"GuardJob").Invoke(null,new object[]{driver});
            var guard = driver.globalFailConditions.Last();
            Check(guard() == JobCondition.Incompletable, "saved job waits");
            Points[P("Apparel_D1")] = P("Apparel_D1").Cost;
            Check(bill.ShouldDoNow() && guard() == JobCondition.Ongoing && bill.BoundUft.ingredients.Count == 1,
                "same work resumes");
        }
        finally
        {
            Points.Clear();
            foreach (var x in old) Points[x.Key] = x.Value;
        }
        Check(Math.Abs(P("Kiiro_Apparel_I").ProgressPercent - 0.5f) < 0.00001f, "FieldKit once");
        var amount = P("MicroelectronicsBasics").ProgressReal;
        object[] args = { amount, float.NaN, P("MicroelectronicsBasics").Cost, 0f };
        bool known = (bool)AccessTools.Method("HSK.ResearchProgression.Migration:Convert").Invoke(null, args);
        Check(!known && (float)args[3] == amount, "unverified cost keeps saved points");
        if (pass == 2)
        {
            GarageCheck();
            var oldTable = Spawn(ThingDef.Named("TableMachining"));
            var dest = (Building_WorkTable)bill.billStack.billGiver;
            var moved = (Bill_Production)BillUtility.MakeNewBill(bill.recipe);
            moved.suspended = true;
            moved.repeatCount = 4;
            oldTable.BillStack.AddBill(moved);
            var move = AccessTools.Method("HSK.ResearchProgression.Orders:Move");
            move.Invoke(null, new object[]{moved, dest});
            move.Invoke(null, new object[]{moved, dest});
            Check(moved.billStack == dest.BillStack && moved.suspended && moved.repeatCount == 4 &&
                !moved.deleted && dest.BillStack.Bills.Count(b => b == moved) == 1, "manual reparent once");
        }
    }
}
