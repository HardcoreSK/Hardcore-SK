using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace LocalLab;

// For the isolated bowyer probes only. Never run on a player's colony.
internal static class BowyerTests
{
    private static ThingDef Bench => ThingDef.Named("HSK_BowyerTable");
    private static RecipeDef Recipe(string name) => DefDatabase<RecipeDef>.GetNamed(name);
    private static ResearchProjectDef Project(string name) => DefDatabase<ResearchProjectDef>.GetNamed(name);
    private static void Finish(string name) => Find.ResearchManager.FinishProject(Project(name), false, null, false);

    private static void Menu(Building_WorkTable table, int expected)
    {
        int count = Bench.AllRecipes.Count(r => r.AvailableNow && r.AvailableOnNow(table));
        Test.Check(count == expected, $"bowyer menu {count} expected {expected}");
    }

    internal static void PrepareOldBills(Map map)
    {
        var center = CellRect.CenteredOn(map.mapPawns.FreeColonistsSpawned.First().Position,25).Cells
            .First(c => CellRect.CenteredOn(c,2).Cells.All(v => v.InBounds(map) && v.Standable(map) && !v.Fogged(map)
                && v.GetThingList(map).All(o => o is Plant || o is Filth)));
        var table = (Building_WorkTable)ThingMaker.MakeThing(Bench, ThingDefOf.WoodLog);
        table.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(table, center, map, Rot4.North);
        foreach (var name in new[]{"Make_Bow_Recurve","Make_NorbalBow_Grape"})
        {
            var old = (Bill_Production)Recipe(name).MakeNewBill();
            old.suspended = true;
            old.repeatCount = 3;
            old.ingredientSearchRadius = 30;
            old.ingredientFilter.SetAllow(ThingDef.Named("Bamboo"), false);
            table.BillStack.AddBill(old);
            Test.Check(old.recipe.ingredients.Any(i => i.IsFixedIngredient && i.FixedIngredient.defName == "Leather_Plain") &&
                !old.IsFixedOrAllowedIngredient(ThingDef.Named("Leather_Patch")), "old fixed leather " + name);
        }
    }

    internal static void Run(Map map)
    {
        DebugSettings.godMode = false;
        Test.Check(Faction.OfPlayer.def.defName == "PlayerTribe" && !Project("Craft_B1").IsFinished &&
            new Designator_Build(Bench).Visible && Bench.designationCategory.defName == "Production",
            $"tribal build {Bench.label} with {Project("Bow_A1").label} before smithing");
        Test.Check(Bench.Minifiable && Bench.CostStuffCount == 80 && Bench.CostList.Single().count == 6 &&
            Bench.CostList.Single().thingDef.defName == "ComponentMedieval" && Bench.constructionSkillPrerequisite == 3,
            "portable bench cost, construction and materials");
        Test.Check(Bench.uiIcon != BaseContent.BadTex && Bench.graphic.ShouldDrawRotated &&
            Enumerable.Range(0,4).All(i => Bench.graphic.MatAt(new Rot4(i)) != BaseContent.BadMat),
            "icon and materials for all rotations");
        var worker = DefDatabase<WorkGiverDef>.GetNamed("HSK_DoBillsBowyerTable");
        Test.Check(worker.fixedBillGiverDefs.Single() == Bench && worker.workType.defName == "Smithing",
            $"work {worker.workType.labelShort} / {worker.label}");
        string[] weapons = {"Bow_Great", "Bow_Recurve", "NorbalBow_Grape", "Arbalest", "Crossbow", "Norbal_Scorpion"};
        string[] ammo = {"Arrow_Stone", "Arrow_Steel", "Arrow_Venom", "Arrow_Flame", "Arrow_Explosive",
            "Bolt_Light", "Bolt_Metallic", "Bolt_Venom", "Bolt_Explosive"};
        var all = weapons.Select(n => Recipe("Make_" + n)).Concat(ammo.Select(n => Recipe("MakeAmmo_" + n))).ToList();
        Test.Check(Bench.AllRecipes.Count == all.Count && all.All(r => Bench.AllRecipes.Contains(r)), "exactly 15 bowyer recipes");
        foreach (var r in all)
        {
            bool stone = r.defName == "MakeAmmo_Arrow_Stone";
            var users = r.AllRecipeUsers.ToList();
            Test.Check(users.Count == (stone ? 2 : 1) && users.Contains(Bench) &&
                (!stone || users.Contains(ThingDef.Named("CraftingSpot"))),
                $"{r.defName} at {string.Join(",", users.Select(u => u.defName))}");
        }
        Test.Check(Recipe("Make_Bow_Short").AllRecipeUsers.Single().defName == "CraftingSpot" &&
            new[]{"Make_Bow_Compound", "Make_Crossbow_Compound", "MakeAmmo_BalistaBolt"}.All(id =>
                !Recipe(id).AllRecipeUsers.Contains(Bench)), "basic bow, compound weapons and ballista stay separate");
        Test.Check(weapons.Take(3).Select(n => Recipe("Make_" + n).skillRequirements.Single().minLevel)
            .SequenceEqual(new[]{3,5,7}), "bow skill progression 3/5/7");
        foreach (string name in new[]{"NorbalArcher","NorbalSage"})
        {
            var kind = DefDatabase<PawnKindDef>.GetNamed(name);
            float cost = PawnWeaponGenerator.CheapestNonDerpPriceFor(ThingDef.Named("NorbalBow_Grape"));
            Test.Check(kind.weaponMoney.min >= cost && kind.weaponMoney.max == 290, $"{name} bow {cost} budget {kind.weaponMoney}");
        }

        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.WorkTypeIsDisabled(worker.workType));
        var center = CellRect.CenteredOn(pawn.Position,25).Cells.OrderBy(c => c.DistanceToSquared(pawn.Position))
            .First(c => CellRect.CenteredOn(c,2).Cells.All(v => v.InBounds(map) && v.Standable(map) && !v.Fogged(map)
                && v.GetThingList(map).All(o => o is Plant || o is Filth)));
        var table = (Building_WorkTable)ThingMaker.MakeThing(Bench, ThingDefOf.WoodLog);
        table.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(table, center, map, Rot4.North);
        Test.Check(table.CurrentlyUsableForBills(), "available without electricity or fuel");
        Menu(table, 8);

        Find.ResearchManager.ResetAllProgress();
        Finish("Craft_0");
        Test.Check(!new Designator_Build(Bench).Visible && Recipe("Make_Bow_Short").AvailableNow &&
            Recipe("MakeAmmo_Arrow_Stone").AvailableNow, "basic bow and stone arrows before Bow_A1");
        Finish("Bow_A1");
        Test.Check(new Designator_Build(Bench).Visible, "Bow_A1 unlock");
        Menu(table, 4);
        Finish("RecurveBow");
        Menu(table, 8);
        Test.Check(!Project("Craft_B1").IsFinished && !new Designator_Build(ThingDef.Named("FueledSmithy")).Visible,
            "tribal bows without forge");
        pawn.skills.GetSkill(SkillDefOf.Crafting).Level = 12;
        CheckWrapping();
        Craft(map, table, pawn, worker, "Make_Bow_Recurve", ("WoodLog",62), ("ComponentMedieval",8), ("Leather_Wolf",10));
        Craft(map, table, pawn, worker, "Make_NorbalBow_Grape", ("WoodLog",75), ("ComponentMedieval",12), ("Leather_Patch",15));
        Craft(map, table, pawn, worker, "MakeAmmo_Arrow_Steel", ("WoodLog",5), ("Steel",5));
        Finish("Craft_B1");
        Menu(table, 8);
        Finish("Greatbow");
        Menu(table, 13);
        Craft(map, table, pawn, worker, "Make_Arbalest", ("WoodPlank",50), ("ComponentMedieval",7), ("ComponentIndustrial",2));
        Craft(map, table, pawn, worker, "MakeAmmo_Bolt_Light", ("WoodLog",10), ("Steel",12));
        Finish("Bow_B2");
        Menu(table, 15);
        var saved = (Bill_Production)Recipe("Make_Arbalest").MakeNewBill();
        saved.repeatCount = 2;
        saved.suspended = true;
        table.BillStack.AddBill(saved);
    }

    private static void CheckWrapping()
    {
        var leathers = DefDatabase<ThingCategoryDef>.GetNamed("Leathers").DescendantThingDefs.ToHashSet();
        Test.S("leathers " + string.Join(", ", leathers.Select(x => x.defName + "=" + x.label)));
        foreach (var (name, amount) in new[]{("Make_Bow_Recurve",10), ("Make_NorbalBow_Grape",15)})
        {
            var recipe = Recipe(name);
            var wrap = recipe.ingredients.Single(i => i.filter.Allows(ThingDef.Named("Leather_Plain")));
            var bill = recipe.MakeNewBill();
            Test.Check(leathers.SetEquals(wrap.filter.AllowedThingDefs) && leathers.Count > 1 &&
                leathers.All(l => bill.IsFixedOrAllowedIngredient(l) && wrap.CountRequiredOfFor(l, recipe, bill) == amount),
                $"{name} accepts all {leathers.Count} leathers, {wrap.Summary}");
            Test.Check(!recipe.allowMixingIngredients && recipe.productHasIngredientStuff &&
                recipe.ingredients[0].filter.Allows(ThingDefOf.WoodLog) &&
                !leathers.Any(l => recipe.ingredients[0].filter.Allows(l)) &&
                !wrap.filter.Allows(ThingDefOf.WoodLog) && !wrap.filter.Allows(ThingDefOf.Cloth),
                "wood remains primary, wrapping excludes cloth and wood");
            bill.ingredientFilter.SetAllow(ThingDef.Named("Leather_Wolf"), false);
            Test.Check(!bill.IsFixedOrAllowedIngredient(ThingDef.Named("Leather_Wolf")) &&
                bill.IsFixedOrAllowedIngredient(ThingDef.Named("Leather_Patch")), "individual leather can be excluded");
        }
    }

    internal static void UseOldBills(Map map)
    {
        var table = (Building_WorkTable)map.listerThings.ThingsOfDef(Bench).Single();
        var worker = DefDatabase<WorkGiverDef>.GetNamed("HSK_DoBillsBowyerTable");
        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.WorkTypeIsDisabled(worker.workType));
        pawn.skills.GetSkill(SkillDefOf.Crafting).Level = 12;
        var leather = DefDatabase<ThingCategoryDef>.GetNamed("Leathers");
        CheckWrapping();
        foreach (var old in table.BillStack.Bills.OfType<Bill_Production>())
        {
            Test.Check(old.suspended && old.repeatCount == 3 && old.ingredientSearchRadius == 30 &&
                !old.ingredientFilter.Allows(ThingDef.Named("Bamboo")) && old.ingredientFilter.Allows(ThingDefOf.WoodLog) &&
                leather.DescendantThingDefs.All(l => old.IsFixedOrAllowedIngredient(l)),
                "migrated old order with prior wood filter, radius, count and suspension " + old.recipe.defName);
            old.ingredientFilter.SetAllow(leather, false);
        }
        var heavy = table.BillStack.Bills.OfType<Bill_Production>().Single(b => b.recipe.defName == "Make_NorbalBow_Grape");
        var patch = ThingDef.Named("Leather_Patch");
        heavy.ingredientFilter.SetAllow(patch, true);
        heavy.suspended = false;
        Craft(map, table, pawn, worker, heavy.recipe.defName, ("WoodLog",75), ("ComponentMedieval",12), ("Leather_Patch",15));
        heavy.suspended = true;
    }

    internal static void CheckOldBills(Map map)
    {
        var table = (Building_WorkTable)map.listerThings.ThingsOfDef(Bench).Single();
        var orders = table.BillStack.Bills.OfType<Bill_Production>().ToList();
        Test.Check(orders.Count == 2, "both old bills retained");
        foreach (var order in orders)
        {
            bool heavy = order.recipe.defName == "Make_NorbalBow_Grape";
            Test.Check(order.suspended && !order.ingredientFilter.Allows(ThingDef.Named("Bamboo")) &&
                order.ingredientFilter.Allows(ThingDefOf.WoodLog) && order.ingredientSearchRadius == 30 &&
                DefDatabase<ThingCategoryDef>.GetNamed("Leathers").DescendantThingDefs.All(l =>
                    order.IsFixedOrAllowedIngredient(l) == (heavy && l.defName == "Leather_Patch")),
                "manual leather exclusions persisted " + order.recipe.defName);
        }
    }

    private static void Craft(Map map, Building_WorkTable table, Pawn pawn, WorkGiverDef worker,
        string name, params (string id, int count)[] materials)
    {
        pawn.jobs.StopAll();
        pawn.pather.StopDead();
        pawn.Position = table.InteractionCell;
        pawn.Notify_Teleported();
        var prior = table.BillStack.Bills.OfType<Bill_Production>().SingleOrDefault(b => b.recipe.defName == name);
        var bill = prior ?? (Bill_Production)Recipe(name).MakeNewBill();
        bill.SetPawnRestriction(pawn);
        bill.SetStoreMode(BillStoreModeDefOf.DropOnFloor);
        if (prior == null) table.BillStack.AddBill(bill);
        var center = table.InteractionCell;
        void Stack(string id, int count, int dx)
        {
            var material = ThingMaker.MakeThing(ThingDef.Named(id));
            material.stackCount = count;
            GenSpawn.Spawn(material, center + new IntVec3(dx,0,-1), map);
            material.SetForbidden(false,false);
        }
        for (int i = 0; i < materials.Length; i++)
            Stack(materials[i].id, materials[i].count + (prior != null && materials[i].id == "Leather_Patch" ? 3 : 0), i-1);
        var giver = (WorkGiver_DoBill)worker.Worker;
        var job = giver.JobOnThing(pawn, table, true);
        Test.Check(job?.bill == bill && job.countQueue.OrderBy(n => n).SequenceEqual(materials.Select(m => m.count).OrderBy(n => n)),
            $"ingredient pickup {name} via {job}");
        if (job?.bill != bill) return;
        // ThingsOfDef returns a shared empty list before the first instance spawns.
        var output = bill.recipe.products.Single();
        int Count() => map.listerThings.ThingsOfDef(output.thingDef)
            .Where(t => !t.def.MadeFromStuff || t.Stuff.defName == materials[0].id).Sum(t => t.stackCount);
        int before = Count();
        job.workGiverDef = worker;
        job.playerForced = true;
        pawn.jobs.StartJob(job);
        bool fast = DebugSettings.fastCrafting;
        try
        {
            DebugSettings.fastCrafting = true;
            for (int i = 0; i < 4000 && pawn.CurJob == job; i++)
                Find.TickManager.DoSingleTick();
        }
        finally { DebugSettings.fastCrafting = fast; }
        Test.Check(Count() == before + output.count, $"crafted {name} on map {before} -> {Count()}, job {pawn.CurJob}");
        if (prior != null)
            Test.Check((center + new IntVec3(1,0,-1)).GetFirstThing(map, ThingDef.Named("Leather_Patch"))?.stackCount == 3,
                "consumed 15 patchleather from 18");
    }

    internal static void Reload(Map map)
    {
        var table = (Building_WorkTable)map.listerThings.ThingsOfDef(Bench).Single();
        Menu(table,15);
        Test.Check(table.BillStack.Bills.OfType<Bill_Production>().Any(b =>
            b.suspended && b.repeatCount == 2 && b.recipe.defName == "Make_Arbalest"), "bowyer bill survived reload");
    }
}
