using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchIndustry;

public partial class Probe
{
    // Консоль и переработчики Rimefeller. Ускоряем только работу оборудования.
    // Бак получает объём местной партии химтоплива без имитации работы носильщика.
    static void Refine()
    {
        Learn("Oil_Industry_C3","BiofuelRefining");
        Check(!P("Oil_Industry_C4").IsFinished, "refiners without paraffin");
        Pay("ResourceConsole","Bronze");
        Pay("FuelStorage","Bronze");
        Pay("PolymerRefiner","Bronze");
        Pay("SulphateRefiner","Bronze");
        Pay("RefineryLoadingBay","Bronze");
        Pay("RefineryLoadingBay","Bronze");
        var tank = Place("FuelStorage",120,70);
        var console = Place("ResourceConsole",115,70);
        var units = new [] { Place("PolymerRefiner",126,70), Place("SulphateRefiner",133,70) };
        var bays = new [] { Place("RefineryLoadingBay",126,72), Place("RefineryLoadingBay",133,72) };
        for (int x=120; x<=133; x++)
        {
            if (new IntVec3(x,0,70).GetThingList(Map).OfType<Building>().Any(o=>o == tank || units.Contains(o))) continue;
            Pay("OilPipeline","Bronze");
            Place("OilPipeline",x,70);
        }
        Ticks(220);
        var storage = tank.AllComps.Single(c=>c.GetType().Name=="CompStorageTank");
        Spend("Chemfuel",2800);
        Traverse.Create(storage).Field("Storage").SetValue(2800d);
        var net = Get(storage,"pipeNet");
        Call(net,"Tick");
        console.GetComp<CompPowerTrader>().PowerOn = true;
        var stack = ((IBillGiver)console).BillStack;
        for (int j=0;j<units.Length;j++)
        {
            var def = T(j == 0 ? "Polymers" : "Sulphates");
            var batches = j == 0 ? 30 : 9;
            var count = j == 0 ? 20 : 10;
            var unit = units[j];
            unit.GetComp<CompPowerTrader>().PowerOn = true;
            var comp = unit.AllComps.Single(c=>c.GetType().Name.StartsWith("CompRefinery"));
            var world = Get(comp,"MapComp");
            Check(net != null && net == Get(comp,"pipeNet"),"pipe " + def);
            var bill = (Bill)Activator.CreateInstance(AccessTools.TypeByName("Rimefeller.Bill_Refinery"), def);
            Traverse.Create(bill).Field("repeatCount").SetValue(batches);
            stack.AddBill(bill);
            Call(console,"Used");
            Call(world,"RefreshActiveRefineryProducts");
            Check((bool)Call(world,"RefineryProductionEnabled",def), "refine order " + def);
            int steps = 0;
            for (int n=0;n<batches;n++)
            {
                var cell = bays[j].Position;
                Thing output = null;
                for (int i=0;i<2500 && output == null;i++)
                {
                    Call(net,"Tick");
                    storage.CompTick();
                    comp.CompTick();
                    steps++;
                    output = cell.GetFirstThing(Map,def);
                }
                if (output == null) throw new Exception($"Нет выдачи {def} {n} buffer={Get(comp,"Buffer")} fuel={Get(net,"TotalFuel")} {unit.GetInspectString()}");
                if (output.stackCount != count) throw new Exception("Размер партии " + def + " " + output.stackCount);
                Add(def.defName, output.stackCount);
                output.Destroy();
            }
            unit.GetComp<CompPowerTrader>().PowerOn = false;
            Log($"REFINE {def} {batches}x{count} steps={steps} fuel={Get(storage,"Storage")}");
        }
        double remaining = Convert.ToDouble(Get(storage,"Storage"));
        Check(remaining > 0 && remaining < 2800, "net fuel consumed " + (2800 - remaining));
    }

    static void Science()
    {
        Learn("Glass_C1","Metals_C1","Concrete_C1","Stonecutting","Oil_Industry_C5","BiofuelRefining","MicroelectronicsBasics");
        Make("TableStonecutter","MakeSand_Hand_Chunk",30,"ChunkGranite");
        Make("Vile_CeramicKiln","MakeGlassBatch_Process",28,"SandResource");
        Make("TableFurnace","MakeGlass",14,"GlassBatch");
        Make("TableElectronics","MakeElectronicComponents",7,"CopperBar","Glass","ComponentIndustrial","SilverBar");
        Pay("ConcreteMixer","Bronze");
        Make("TableStonecutter","MakeCrushedStone_Hand_Chunk",6,"ChunkGranite");
        Make("ConcreteMixer","MixConcrete",6,"SandResource","CrushedStone");
        Make("ConcreteMixer","MakeReinforcedConcrete_Hand",9,"Bronze","ConcreteResource");
        Pay("TableChemlab","Bronze");
        Pay("BiofuelRefinery","Bronze");
        Pay("ElectricSmelter","Bronze");
        Make("BiofuelRefinery","Make_ChemfuelFromWood",80,"WoodLog");
        Refine();
        Learn("Oil_Industry_C6","Electronics_C2");
        Make("TableChemlab","MakePlasticSulphateBulk",3,"Polymers","Sulphates");
        Make("TableChemlab","MakeRubber",9,"Polymers","Sulphates");
        Make("ElectricSmelter","MakeSilicon_Electric",20,"SandResource");
        Make("FirePit","MakeGoldBars_Hand",4,"Gold","Copper");
        Make("TableElectronics","MakeIntegratedCircuits",4,"Silicon","Plastic","ElectronicComponents","GoldBar");
        Learn("Research_table_C2");
        Pay("HiTechResearchBench","Bronze");
    }

    static void LastStation()
    {
        Learn("Electronics_D1","Research_table_D2");
        Make("TableChemlab","MakeSyntheticFibers",4,"Polymers","Sulphates");
        Make("TableChemlab","MakeCarbon",2,"Polymers","Coal","Rubber");
        Make("TableChemlab","MakeCarbonAlloy",2,"SyntheticFibers","Carbon");
        worker.skills.GetSkill(SkillDefOf.Crafting).Level = 16;
        Make("TableElectronics","MakeMicrochipIntegratedCircuits",3,"Electronics","CarbonAlloy","GoldBar");
        Pay("LabStation","Bronze");
        Log("BALANCE " + string.Join(" ",stock));
    }
}
