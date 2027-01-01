using System.Linq;
using RimWorld;
using Verse;

namespace ResearchIndustry;

public partial class Probe
{
    static partial void Extra()
    {
        Case("oil branches", () =>
        {
            Reset("Oil_Industry_C4");
            Check(P("Oil_Industry_C3").IsFinished && P("Oil_Industry_C2").IsFinished &&
                !P("Oil_Industry_C5").IsFinished && !P("Oil_Industry_C6").IsFinished, "paraffin without laboratory");
            Reset("Oil_Industry_C6");
            Check(P("Oil_Industry_C5").IsFinished && P("Oil_Industry_C2").IsFinished &&
                !P("Oil_Industry_C3").IsFinished && !P("Oil_Industry_C4").IsFinished, "laboratory without paraffin");
        });

        Case("fish", () =>
        {
            Reset("Research_table_C2", "Fish_C1");
            Check(T("AquacultureBasin").IsResearchFinished && T("Hopper").IsResearchFinished == !Candidate, "fish before culinary");
            Learn("Food_C2");
            Check(T("Hopper").IsResearchFinished, "fish with hopper");
            var basin = Place("AquacultureBasin", 145, 52);
            var cell = basin.OccupiedRect().AdjacentCellsCardinal.First();
            Check(!(bool)Call(basin, "ConsumeFoodFromHoppers"), "fish empty");
            Place("Hopper", cell.x, cell.z);
            var feed = ThingMaker.MakeThing(T("RawPotatoes"));
            feed.stackCount = feed.def.stackLimit;
            int before = feed.stackCount;
            GenSpawn.Spawn(feed, cell, Map);
            Check((bool)Call(basin, "ConsumeFoodFromHoppers") && (feed.Destroyed || feed.stackCount < before),
                "fish fed from hopper " + before + " -> " + feed.stackCount);
        });

        Case("alternatives", () =>
        {
            Reset("Fungiponics_B1");
            var crops = new [] {"Button","Nutri","Glow","Gleam","Shimmer"};
            Check(crops.All(c => R("HSK_MycGrow" + c).AvailableNow && R("HSK_MycPrepare" + c).AvailableNow == !Candidate),
                "substrate does not gate cultivation");
            Learn("SewageSludgeComposting");
            Check(crops.All(c => R("HSK_MycPrepare" + c).AvailableNow &&
                T("CompostBarrel").AllRecipes.Contains(R("HSK_MycPrepare" + c))), "five inherited recipes");
            Reset("Metals_C1");
            Check(R("MakeSilicon_Electric").AvailableNow == !Candidate && R("MakeSilicon_Set").AvailableNow == !Candidate,
                "silicon before electronics");
            Learn("MicroelectronicsBasics");
            Check(R("MakeSilicon_Electric").AvailableNow && R("MakeSilicon_Set").AvailableNow == !Candidate, "first silicon");
            Learn("Metals_C3");
            Check(R("MakeSilicon_Set").AvailableNow && T("EAF").IsResearchFinished, "large silicon");
            Reset("Craft_B1");
            Check(R("MakeBronze_Hand").AvailableNow && R("MakeBronze_Foundry").AvailableNow == !Candidate &&
                R("Make_ComponentMedievalBronze").AvailableNow == !Candidate, "casting before foundry");
            Learn("Metallurgy_B4");
            Check(R("MakeBronze_Foundry").AvailableNow && R("Make_ComponentMedievalBronze").AvailableNow, "casting after foundry");
            Reset("Firefoam","Brewing");
            Check(!T("DrugLab").IsResearchFinished && !T("ElectricBrewery").IsResearchFinished, "early brewery");
            Add("Salt",10);
            Add("Sulfur",15);
            Add("RawCoconut",25);
            worker.skills.GetSkill(SkillDefOf.Intellectual).Level = 12;
            Make("Brewery","MakeSurfactant_CoconutSubstitute",1,"Salt","Sulfur","RawCoconut");
            Check(R("MakeSurfactant").AvailableOnNow(Bench("Brewery")) && R("MakeSurfactant").AvailableNow &&
                T("Brewery").AllRecipes.Contains(R("MakeSurfactant")), "surfactant on brewery");
        });

        Case("apparel", () =>
        {
            Reset("Apparel_A1");
            Check(R("Make_Apparel_FSDesertRobe").AvailableNow == !Candidate,"robe before bench");
            Learn("Apparel_B1");
            Check(R("Make_Apparel_FSDesertRobe").AvailableNow && R("Make_Apparel_Sunshades").AvailableNow == !Candidate,
                "manual tailoring");
            Learn("Fabrication");
            Check(R("Make_Apparel_Sunshades").AvailableNow && R("Make_Apparel_Earmuff").AvailableNow,"electric tailoring");
            Reset("NobleApparel");
            Check(R("Make_Apparel_Beret").AvailableNow == !Candidate,"beret before electric tailoring");
            Learn("Fabrication");
            Check(R("Make_Apparel_Beret").AvailableNow,"beret after electric tailoring");
        });

        // Отдельные ветви рас. Доказываем фактический доступ на одной допустимой станции.
        Case("HAR", () =>
        {
            foreach (var route in new[] {
                ("Make_Kurin_Middle_Body_Armor","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kurin_OnSkin_Armored_Gothic_Dress","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kurin_OnSkin_Bikini_Armor","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kurin_OnSkin_Military_Uniform","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kurin_Overhead_Bikini_Armor_Headgear","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kurin_Overhead_Military_Helmet","Kurin_Electric_Tailoring_Bench","Kurin_CombatT3","Kurin_ApparelT2"),
                ("Make_Kiiro_Glasses","Kiiro_MachiningBench","Kiiro_Machining","Glass_B1"),
                ("Make_Kiiro_RainHat","Kiiro_FueledSmithy","Kiiro_Apparel_III","Armor_IronAge"),
                ("Make_Kiiro_SingleGlass","Kiiro_MachiningBench","Kiiro_Machining","Glass_B1"),
                ("Make_Kiiro_MinerHat","Kiiro_MachiningBench","Kiiro_Machining","Armor_B2"),
                ("Make_Kiiro_FirefoamPopPack","TableMachining","Kiiro_Machining","Firefoam"),
                ("Make_RB_Glasses","RB_MoonTableMachining","EFClothing","Lunarmachining"),
                ("Make_RK_Mask","TableMachining","Ratkin_Apparel_C1","FlakArmor"),
                ("Make_RK_MaskB","TableMachining","Ratkin_Apparel_C1","FlakArmor"),
                ("Make_RK_BulletProofHelmet","TableMachining","Ratkin_Apparel_C1","FlakArmor"),
                ("Make_RB_Safehelmet","RB_MoonTableMachining","EFClothing","Lunarmachining"),
                ("Make_RK_BattleSuit","TableMachining","Ratkin_Apparel_C1","FlakArmor"),
                ("Make_AT_AP_Glass_A","AntyCopyTableMachining","AntyClothing","AntyMachining"),
                ("AntyCorpsesqueeze","AntyTableButcher","Mediumcolony","AntyMassiveButchering")
            })
            {
                Reset(route.Item3, route.Item4);
                var def = T(route.Item2);
                foreach (var tech in def.researchPrerequisites) Learn(tech.defName);
                var r = R(route.Item1);
                var b = Bench(route.Item2);
                Check(r.AvailableNow && r.AvailableOnNow(b) && def.AllRecipes.Contains(r), route.Item1 + " " + route.Item2);
            }
        });
        Learn("Apparel_D1");
    }
}
