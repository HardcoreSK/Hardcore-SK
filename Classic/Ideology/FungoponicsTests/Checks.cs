using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UniversalFermenterSK;
using Verse;
using Verse.AI;

namespace RackTest;

public sealed partial class Trial
{
    const string Rack="HSK_FungoponicRack";
    record Crop(string Id,string Plant,string Seed,string Raw,string Reverse,int Yield,float Days)
    {
        public RecipeDef_UF Prepare=>R("HSK_MycPrepare"+Id);
        public RecipeDef_UF Grow=>R("HSK_MycGrow"+Id);
        public ThingDef Spawn=>D("HSK_Spawn"+Id);
    }
    static Crop[] crops={
        new("Button","Plant_Mushroom","Seedmushroom","Rawmushroom","ExtractSeedmushroom",10,5.1f),
        new("Nutri","Plant_Nutrifungus","Seed_Nutrifungus","RawFungus","ExtractSeed_Nutrifungus",9,6f),
        new("Glow","Glowstool","Seed_glowbulb","RawGlowbulb","ExtractSeedglowbulb",5,12f),
        new("Gleam","Agarilux","Seed_Agarilux","GleamcapStem","ExtractSeedgleamcap",4,9f),
        new("Shimmer","Bryolux","Seed_shimmershroom","RawShimmershroom","ExtractSeedshimmershroom",5,18f),
    };
    void Data()
    {
        var rd=(ThingDef_UF)D(Rack);
        var b=(ThingDef_UF)D("CompostBarrel");
        S("MENU "+rd.label+" "+string.Join(",",rd.AllRecipes.Select(r=>r.label))+" | "+string.Join(",",b.AllRecipes.Select(r=>r.label)));
        Check(rd.size==IntVec2.One && rd.slotsCount==1 && rd.AllRecipes.Count==5 &&
            rd.label=="фунгопонная стойка" && rd.uiIcon!=null,"1x1 rack and Russian name");
        Check(b.slotsCount==10 && b.AllRecipes.Contains(R("Make_Fertilizer")) && b.AllRecipes.Contains(R("Make_Fertilizer_x5")),"barrel retained both fertilizer bills");
        var bed=TerrainDef.Named("HSK_FungalSubstrate");
        Check(bed.researchPrerequisites.Select(d=>d.defName).OrderBy(n=>n).SequenceEqual(new[]{"Fungiponics_A1","Terraform_A1"})&&bed.fertility==.9f && bed.costList.Sum(c=>c.count)==10,"bed cost, fertility and tech");
        Check(!D("FungiponicsBasin").canGenerateDefaultDesignator && D("FungiponicsBasin").blueprintDef!=null &&
            D("FungiponicsBasin").frameDef!=null,"old blueprint/frame retained");
        var b1=DefDatabase<ResearchProjectDef>.GetNamed("Fungiponics_B1");
        var progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
        var recipes=crops.SelectMany(c=>new[]{c.Prepare,c.Grow}).ToArray();
        progress[b1]=0;
        Check(!b1.IsFinished && !new Designator_Build(rd).Visible && recipes.All(r=>!r.AvailableNow && !new Bill_Production(r).ShouldDoNow()),"tech lock on rack and all 10 bills, including saved bills");
        Find.ResearchManager.FinishProject(b1,false,null,false);
        Check(b1.IsFinished && new Designator_Build(rd).Visible && recipes.All(r=>r.AvailableNow),"unlock with Fungiponics II");
        Check(BuildCopyCommandUtility.FindAllowedDesignator(rd)!=null && BuildCopyCommandUtility.FindAllowedDesignator(D("FungiponicsBasin"))==null,"new build available and old build copy hidden");
        Check(recipes.Length==10 && recipes.All(r=>!r.defName.Contains("Timber")&&r.ruinedPerDegreePerHour==0&&!r.incompleteProductsCanBeRetrieved&&!r.autoExtract),"no timber crop or premature output");
        foreach(var c in crops)
        {
            var p=c.Prepare;var g=c.Grow;var ex=DefDatabase<RecipeDef>.GetNamed(c.Reverse);
            S($"CROP {D(c.Plant).label} / {D(c.Seed).label} / {c.Spawn.label} / {D(c.Raw).label} {D(c.Plant).plant.harvestYield} {D(c.Plant).plant.growDays}");
            Check(p.ingredients.Count==2 && p.ingredients[0].filter.AllowedThingDefs.Single()==D(c.Seed) && p.ingredients[0].GetBaseCount()==1 &&
                p.ingredients[1].filter.AllowedThingDefs.Single()==D("Compost") && p.ingredients[1].GetBaseCount()==3 &&
                p.products.Single().thingDef==c.Spawn && p.products.Single().count==1 && p.slotsRequired==3 &&
                g.ingredients.Single().filter.AllowedThingDefs.Single()==c.Spawn && g.ingredients.Single().GetBaseCount()==1 &&
                g.products.Single().thingDef==D(c.Raw)&& g.products.Single().count==c.Yield && g.processDays==c.Days && g.slotsRequired==1 &&
                D(c.Plant).plant.harvestedThingDef==D(c.Raw) && b.AllRecipes.Count(r=>r==p)==1 && rd.AllRecipes.Count(r=>r==g)==1 &&
                p.label.Contains("грибницу") && g.label.Contains("вырастить") && c.Spawn.label.Contains("грибница"),"exact in/out and Russian bills "+c.Id);
            Check(ex.products.Any(x=>x.thingDef==D(c.Seed))&&ex.ingredients.Any(i=>i.filter.Allows(D(c.Raw))&&i.GetBaseCount()<=c.Yield) &&
                c.Spawn.tradeability==Tradeability.None && c.Spawn.generateAllowChance==0,"return spores via "+c.Reverse+" without free mycelium");
        }
    }
    partial void Chain();
    partial void RunTests()
    {
        if(!reload)Data();
        Chain();
    }
}
