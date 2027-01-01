using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchIndustry;

public partial class Probe
{
    static readonly string[] Machines = { "ElectricSmithy", "ElectricSmelter", "TableSawmillElectric", "ElectricCrematorium" };
    static partial void Run()
    {
        worker = Map.mapPawns.FreeColonistsSpawned.First(p => !p.skills.GetSkill(SkillDefOf.Crafting).TotallyDisabled &&
            !p.skills.GetSkill(SkillDefOf.Cooking).TotallyDisabled);
        worker.skills.GetSkill(SkillDefOf.Crafting).Level = 15;
        worker.skills.GetSkill(SkillDefOf.Cooking).Level = 15;
        Case("gates", Gates);
        Case("early", Early);
        Case("glass", Glass);
        Case("power", Grid);
        Case("research", Research);

        Case("food", Food);
        Case("equipment", Gear);
        Extra();
    }
    static partial void Extra();

    static void Gates()
    {
        foreach (var mask in new[] {0, 1, 2, 3})
        {
            Reset();
            if ((mask & 1) != 0) Learn("Metals_C1");
            if ((mask & 2) != 0) Learn("MicroelectronicsBasics");
            foreach (var id in Machines)
            {
                bool open = (mask & 1) != 0 && (!Candidate || mask == 3);
                Check(T(id).IsResearchFinished == open && new Designator_Build(T(id)).Visible == open, $"mask={mask} {id} open={open}");
            }
            Check(!T("Vent").IsResearchFinished && !T("SolarWeb-Stratum-RotaryTurbineVent").IsResearchFinished, "vent " + mask);
        }
        Learn("AirConditioning");
        Check(T("Vent").IsResearchFinished && T("SolarWeb-Stratum-RotaryTurbineVent").IsResearchFinished, "vent after");
        Check(Ids(T("RK_ElectricSmithy").researchPrerequisites) == "Metals_C1,MicroelectronicsBasics" &&
            Ids(T("RK_FueledSmithy").researchPrerequisites) == "Metallurgy_B2" &&
            Ids(T("Kiiro_FueledSmithy").researchPrerequisites) == "Kiiro_Smithing" &&
            Ids(T("Kiiro_ElectricSmithy").researchPrerequisites) == "Kiiro_Smithing,Metals_C1,Electricity", "race smithies");
        Reset("Research_table_C1");
        Check(!P("Glass_B1").IsFinished && !P("Glass_C1").IsFinished && T("LabTerminal").IsResearchFinished, "purchased glass");
        Add("Glass", 70);
        Make("FirePit","MakeCopperBars_Hand",25,"Copper");
        Make("FirePit","MakeTinBars_Hand",3,"Tin");
        Make("FirePit","MakeBronze_Hand",5,"CopperBar","TinBar");
        Make("FabricationBench","Make_ComponentIndustrial",3,"Bronze");
        Make("FirePit","MakeSilverBars_Hand",2,"Silver","Copper");
        Make("TableElectronics","MakeElectronicComponents",2,"CopperBar","Glass","ComponentIndustrial","SilverBar");
        Pay("LabTerminal","CopperBar");
        Check(stock["Glass"] == 0 && stock["ElectronicComponents"] == 3,"purchased terminal 70 glass");
    }

    static void Early()
    {
        Reset();
        stock.Clear();
        Pay("TableStonecutterNeolithic","WoodLog");
        inputs.Add("Leather_Plain");
        Make("TableStonecutterNeolithic","Make_StoneBlocksGranite",100,"ChunkGranite");
        Pay("PrimitiveResearchBench","BlocksGranite");
        Pay("CraftingSpot","BlocksGranite");
        Pay("TableSawmillHand","WoodLog");
        Pay("LeatherworkerTable","BlocksGranite");
        Pay("FirePit","BlocksGranite");
        Bench("PrimitiveResearchBench");
        var any = R("Make_StoneBlocksAny");
        Check(any.AvailableNow && !any.ingredients[0].filter.Allows(T("ZF_ChunkPegmatite")) &&
            !any.ingredients[0].filter.Allows(T("ZF_ChunkDunite")) && !R("CutHardStoneBlocks").AvailableNow &&
            !R("CutUltraHardStoneBlocks").AvailableNow, "stone filter");
        Make("TableSawmillHand","MakeWoodPlanks_Hand",55,"WoodLog");
        Make("CraftingSpot","Make_ComponentMedieval",20,"WoodPlank");
        Check(!T("FabricationBench").IsResearchFinished && !P("Craft_B1").IsFinished,"pre-bronze fasteners");
        Learn("Craft_B1","Research_table_B1","Apparel_A1");
        Pay("SimpleResearchBench","WoodPlank");
        Check(P("Armor_IronAge").PrerequisitesCompleted == !Candidate && !P("Metallurgy_B2").IsFinished, "iron armor before");
        Make("LeatherworkerTable","Make_Patchleather",1,"Leather_Plain");
        Make("FirePit","MakeCopperBars_Hand",600,"Copper");
        Make("FirePit","MakeTinBars_Hand",120,"Tin");
        Make("FirePit","MakeBronze_Hand",240,"CopperBar","TinBar");
        Pay("FabricationBench","Bronze");
        Make("FabricationBench","Make_ComponentIndustrial",60,"Bronze");
        Make("FabricationBench","MakeWires_Hand",2,"CopperBar");
        Make("FabricationBench","MakeSimpleMechanism_Hand",30,"Bronze","ComponentIndustrial");
        Pay("FueledSmithy","BlocksGranite");
        Check(!P("Electricity").IsFinished && !T("ElectricSmithy").IsResearchFinished && T("FueledSmithy").IsResearchFinished, "fuel before electricity");
        Learn("Metallurgy_B2");
        Check(P("Armor_IronAge").PrerequisitesCompleted && !P("Metallurgy_B3").IsFinished, "iron era");
        Pay("Bloomery","BlocksGranite");
        Make("Bloomery","MakeIronBloom_Bloomery",1,"Iron");
        Make("FueledSmithy","MakeWroughtIron_Forge",1,"IronBloom","Coal");
        Learn("Metallurgy_B3");
        Pay("TableFurnace","BlocksGranite");
        Make("TableFurnace","MakePigIron_Furnace",1,"Iron");
        Check(P("Electricity").PrerequisitesCompleted == !Candidate && !T("SteamEngine").IsResearchFinished &&
            !T("WoodFiredGenerator").IsResearchFinished,"before steam");
        Learn("Metallurgy_B4");
        Pay("Foundry","BlocksGranite");
        Make("Foundry","MakeCastIron",1,"PigIron");
        Check(!R("PuddleWroughtIronFromCastIron").AvailableNow,"before puddling");
        Learn("Metallurgy_B5");
        Make("Foundry","PuddleWroughtIronFromCastIron",1,"CastIron");
        Learn("SteamEngineTech");
        Check(P("Electricity").PrerequisitesCompleted && T("SteamEngine").IsResearchFinished &&
            Map.listerThings.ThingsOfDef(T("SteamEngine")).Count == 0,"no blower installed");
    }

    static void Glass()
    {
        Learn("Ceramics_A1","Ceramics_B1","Glass_B1","Stonecutting","Metallurgy_B3");
        Check(!P("Glass_C1").IsFinished && R("MakeGlassBatch").AvailableNow == !Candidate, "early glass");
        Pay("Vile_CeramicKiln","BlocksGranite");
        Pay("TableStonecutter","Bronze");
        Make("TableStonecutter","MakeSand_Hand_Chunk",30,"ChunkGranite");
        Make("Vile_CeramicKiln","MakeGlassBatch_Process",14,"SandResource");
        Make("TableFurnace","MakeGlass",7,"GlassBatch");
        Learn("Electricity","MicroelectronicsBasics","Research_table_C1");
        Pay("TableElectronics","Bronze");
        Make("FirePit","MakeSilverBars_Hand",15,"Silver","Copper");
        Make("TableElectronics","MakeElectronicComponents",2,"CopperBar","Glass","ComponentIndustrial","SilverBar");
        Pay("LabTerminal","Bronze");
        Check(stock["ElectronicComponents"] == 3 && stock["Glass"] == 0 && !P("Glass_C1").IsFinished, "local terminal 70 glass");
    }

    static void Grid()
    {
        Learn("Hygiene_13","Metals_C1","MicroelectronicsBasics");
        Pay("WoodFiredGenerator","Bronze");
        Pay("WaterButt","BlocksGranite");
        Pay("WindPump","Bronze");
        Pay("WaterWellInlet","BlocksGranite");
        var gen = Place("WoodFiredGenerator",131,92);
        var water = gen.AllComps.OfType<CompRefuelable>().Single(x => x.GetType() == typeof(CompRefuelable));
        water.ConsumeFuel(water.Fuel);
        var well = Place("WaterWellInlet",120,92);
        var pump = Place("WindPump",124,92);
        var barrel = Place("WaterButt",128,92);
        for (int x=120; x<=131; x++)
            if (!new IntVec3(x,0,92).GetThingList(Map).OfType<Building>().Any(o=>o.AllComps.Any(c=>c.GetType().Name=="CompPipe")))
                { Pay("sewagePipeHidden","BlocksGranite"); Place("sewagePipeHidden",x,92); }
        var bus = gen.OccupiedRect().minZ - 1;
        Log("GENPOS " + gen.OccupiedRect() + " bus=" + bus);
        for (int x=130; x<=159; x++) { Spend("Wire",1); Place("PowerConduit",x,bus); }
        int n = 0;
        foreach (var name in Machines) benches[name] = Place(name,135 + n++ * 6,bus+2);
        var source = gen.GetComp<CompPowerTrader>();
        Map.powerNetManager.UpdatePowerNetsAndConnections_First();
        Ticks(250);
        foreach (var name in Machines)
        {
            var c = benches[name].GetComp<CompPowerTrader>();
            if (c.PowerNet == null) c.TryManualReconnect(false);
        }
        for (int i=0;i<20 && (water.Fuel<0.11f || source.PowerOutput<=0 || Machines.Any(m=>!benches[m].GetComp<CompPowerTrader>().PowerOn));i++)
            Ticks(150);
        foreach (var b in new[]{well,pump,barrel,gen})
            Log("GRID " + b.def.defName + " " + b.GetInspectString().Replace('\n',' '));
        Log("STEAM " + source.PowerOutput + " water=" + water.Fuel);
        Check(water.Fuel > 0 && source.PowerOutput > 0 && !P("ElectricPumps").IsFinished, "wind water");
        foreach (var name in Machines)
        {
            var load = benches[name].GetComp<CompPowerTrader>();
            Log($"NET {name} src={source.PowerNet?.GetHashCode()} dst={load.PowerNet?.GetHashCode()} parent={load.connectParent?.parent} active={load.PowerOn}");
            Check(source.PowerNet != null && load.PowerNet == source.PowerNet && load.PowerOn, "powered " + name + " W=" + load.PowerOutput);
        }
    }

    static void Research()
    {
        Learn("Research_table_C1");
        var low = (Building_ResearchBench)Place("SimpleResearchBench",115,50);
        var terminal = Place("LabTerminal",115,52);
        var power = terminal.GetComp<CompPowerTrader>();
        power.PowerOn = true;
        Check(P("Glass_C1").CanBeResearchedAt(low,false),"terminal online");
        power.PowerOn = false;
        Check(!P("Glass_C1").CanBeResearchedAt(low,false),"terminal offline");
        power.PowerOn = true;
        Learn("Oil_Industry_C2");
        Check(P("Oil_Industry_C3").PrerequisitesCompleted && P("Oil_Industry_C5").PrerequisitesCompleted, "parallel oil");
        Learn("Oil_Industry_C6");
        Check(!P("Oil_Industry_C3").IsFinished && !P("Oil_Industry_C4").IsFinished,"lab without paraffin");
        Learn("Glass_C1","Electronics_C2");
        Check(P("Research_table_C2").CanBeResearchedAt(low,false),"high bench at simple");
        Science();
        low.Destroy();
        var high = (Building_ResearchBench)Place("HiTechResearchBench",115,50);
        high.GetComp<CompPowerTrader>().PowerOn = true;
        Check(P("Oil_Industry_C3").CanBeResearchedAt(high,false),"senior bench");
        Check(P("MultiAnalyzer").CanBeResearchedAt(high,false),"analyzer on high");
        Learn("MultiAnalyzer");
        Pay("MultiAnalyzer","Bronze");
        var analyzer = Place("MultiAnalyzer",118,50);
        var watts = analyzer.GetComp<CompPowerTrader>();
        watts.PowerOn = true;
        Check(P("Research_table_D2").CanBeResearchedAt(high,false),"analyzer connected");
        watts.PowerOn = false;
        Check(!P("Research_table_D2").CanBeResearchedAt(high,false),"analyzer disconnected");
        watts.PowerOn = true;
        LastStation();
        var lab = Place("LabStation",115,48);
        lab.GetComp<CompPowerTrader>().PowerOn = true;
        Check(P("ShipBasics").CanBeResearchedAt(high,false),"laboratory connected");
        lab.GetComp<CompPowerTrader>().PowerOn = false;
        Check(!P("ShipBasics").CanBeResearchedAt(high,false),"laboratory disconnected");
    }

    static void Food()
    {
        Reset("Food_B3");
        Add("Cheese",25);
        Make("TableGrill","MakePotatoesCheese",1,"Cheese","RawPotatoes");
        Check(R("MakeCheeseGrilled").AvailableNow == !Candidate && !P("Bakery_B1").IsFinished,"sandwich before bakery");
        Learn("Food_B1");
        Check(R("MakeFriedOnions").AvailableNow == !Candidate,"onions before stove");
        Learn("Food_B4");
        Add("Flour",10);
        Make("FueledStove","MakeFriedOnions",1,"Flour","Rawonion");
        Learn("AntyNutritionaljelly");
        Make("FueledStove","CookNutritional_jelly",1,"Meat_Muffalo");
        Learn("PackagedSurvivalMeal");
        Check(!P("Bakery_B1").IsFinished && R("MakeCheeseGrilledBulk").AvailableNow == !Candidate,"bulk before bakery");
        Learn("Bakery_B1");
        stock["Cheese"] = stock["Flour"] = 0;
        Make("CheeseBasin","Make_Cheese",10,"Milk");
        Make("GrindStone","MakeFlour",10,"Rawwheat");
        Make("TableOven","MakeBread",6,"Flour");
        Make("TableGrill","MakeCheeseGrilled",1,"Cheese","bread");
        Make("TableGrill","MakePotatoesCheese",1,"Cheese","RawPotatoes");
        Make("FueledStove","MakeFriedOnions",1,"Flour","Rawonion");
        Check(R("MakeCheeseGrilledBulk").AvailableNow,"bulk with bakery");
        Reset("Food_C3");
        Check(T("TableCoffee").IsResearchFinished && T("ElectricBrewery").IsResearchFinished &&
            T("NutrientPasteDispenser").IsResearchFinished == !Candidate && T("Hopper").IsResearchFinished == !Candidate, "drinks");
        Reset("Food_C2");
        Check(!T("TableCoffee").IsResearchFinished && !T("ElectricBrewery").IsResearchFinished &&
            T("NutrientPasteDispenser").IsResearchFinished == Candidate && T("Hopper").IsResearchFinished, "paste");
        var dispenser = (Building_NutrientPasteDispenser)Place("NutrientPasteDispenser",130,50);
        dispenser.GetComp<CompPowerTrader>().PowerOn = true;
        var cell = dispenser.OccupiedRect().AdjacentCellsCardinal.First();
        Place("Hopper",cell.x,cell.z);
        var potatoes = ThingMaker.MakeThing(T("RawPotatoes"));
        potatoes.stackCount = 50;
        GenSpawn.Spawn(potatoes,cell,Map);
        Check(dispenser.TryDispenseFood()?.def == T("MealNutrientPaste"),"feed from hopper");
    }

    static void Gear()
    {
        worker.skills.GetSkill(SkillDefOf.Crafting).Level = 15;
        Reset("MicroelectronicsBasics");
        var r = R("Make_CE_Apparel_ExoFrame");
        var table = (IBillGiver)Place("HyperTailoringBench",125,35);
        var existing = (Bill_Production)r.MakeNewBill();
        existing.ingredientSearchRadius = 21;
        table.BillStack.AddBill(existing);
        Check(r.AvailableNow == !Candidate && !T("HyperTailoringBench").IsResearchFinished, "exo before");
        Log("OLD ShouldDoNow=" + existing.ShouldDoNow() + " AvailableNow=" + existing.recipe.AvailableNow);
        Learn("Apparel_D1");
        foreach (var item in T("CE_Apparel_ExoFrame").costList) Add(item.thingDef.defName,item.count);
        Add("Steel",60);
        benches["HyperTailoringBench"] = (Building)table;
        Make("HyperTailoringBench","Make_CE_Apparel_ExoFrame",1,"Steel","ComponentIndustrial","Carbon","SyntheticFibers","Compaste","Hexcell");
        Check(existing.recipe.AvailableNow && existing.ingredientSearchRadius == 21,"exo after");
    }

    static partial void Reload()
    {
        var dispenser = Map.listerThings.ThingsOfDef(T("NutrientPasteDispenser")).OfType<Building_NutrientPasteDispenser>().Single();
        dispenser.GetComp<CompPowerTrader>().PowerOn = true;
        Check(!P("Food_C2").IsFinished && dispenser.TryDispenseFood()?.def == T("MealNutrientPaste"),"installed hopper retained");
        var table = Map.listerThings.ThingsOfDef(T("HyperTailoringBench")).OfType<IBillGiver>().Single();
        Check(table.BillStack.Bills.Any(b=>b.recipe == R("Make_CE_Apparel_ExoFrame") && b.ingredientSearchRadius == 21), "bill reload");
    }
}
