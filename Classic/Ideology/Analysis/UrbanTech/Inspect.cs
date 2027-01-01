using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace UrbanTech;
[StaticConstructorOnStartup]
public static class Probe
{
    static int frames;
    static bool boot;
    internal static readonly string root = GenFilePaths.SaveDataFolderPath;
    internal static bool lab;
    internal static void S(string line) => File.AppendAllText(Path.Combine(root,"proof.txt"),line+"\n");
    static Probe()
    {
        if(!root.Contains(@"\HSK-Integration17\UrbanTech17\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab = true;
        new Harmony("local.urban.tech").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        S("BOOT");
    }
    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames < 10) return;
        boot=true;
        try
        {
            if(!ModsConfig.IsActive("carbineaction.ancienturbanruins.hsk") || !ModsConfig.IdeologyActive || ModsConfig.BiotechActive) throw new Exception("Profile");
            S($"OK AUR on. Ideology. {VersionControl.CurrentVersionString}");
            GameDataSaveLoader.LoadGame("Benchmark");
        }
        catch(Exception ex){S("FAIL "+ex);S("DONE menu");}
    }
}
public class Audit:GameComponent
{
    bool done;
    int frames;
    public Audit(Game g){}
    static void Need(bool b, string s) { if(!b)throw new Exception(s); }
    static string Id(Def d)=>d?.defName??"";
    static string L<T>(IEnumerable<T> defs) where T:Def=>defs==null?"":string.Join(",",defs.Select(d=>Id(d)));
    static string Mod(Def d)=>d.modContentPack?.PackageId??"";
    static string F(params object[] row)=>string.Join("\t",row.Select(v=>(v?.ToString()??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ')));
    static StreamWriter Start(string name,string header){
        var w=new StreamWriter(Path.Combine(Probe.root,name+".tsv"));
        w.WriteLine(header.Replace(' ','\t'));return w;
    }
    static void Test(){
        var type=AccessTools.TypeByName("ResearchTreeSK.ResearchUnlocks");
        var unlock=AccessTools.Method(type,"For");
        var info=AccessTools.TypeByName("ResearchTreeSK.UnlockInfo");
        var target=AccessTools.Property(info,"Def");
        var hint=AccessTools.Property(info,"Description");
        using var all=Start("All","kind id mod label description type category size menu tech requires tables products details");
        using var edges=Start("Tree","project kind id mod label hint");
        var users=new Dictionary<RecipeDef,List<ThingDef>>();
        foreach(var d in DefDatabase<ThingDef>.AllDefs){
            if (d.category==ThingCategory.Building && !d.IsBlueprint && !d.IsFrame)
                foreach(var recipe in d.AllRecipes) {
                    if(!users.ContainsKey(recipe))users[recipe]=new List<ThingDef>();
                    users[recipe].Add(d);
                }
            all.WriteLine(F("ThingDef",Id(d),Mod(d),d.label,d.description,d.thingClass,d.category,d.size,Id(d.designationCategory),d.techLevel,L(d.researchPrerequisites),"","",L(d.thingCategories)));
        }
        using var inputs=Start("Use","id available candidates");
        foreach(var d in DefDatabase<RecipeDef>.AllDefs){
            if (Id(d).StartsWith("AM_D")) {
                var possible=DefDatabase<ThingDef>.AllDefs.Where(t=>d.fixedIngredientFilter.Allows(t)&&d.ingredients.Any(i=>i.filter.Allows(t))&&d.fixedIngredientFilter.Allows(new ThingWithComps { def=t })).ToList();
                inputs.WriteLine(F(Id(d),d.AvailableNow,L(possible)));
            }
            var req=new List<ResearchProjectDef>();
            if(d.researchPrerequisite!=null)req.Add(d.researchPrerequisite);
            if(d.researchPrerequisites!=null)req.AddRange(d.researchPrerequisites);
            users.TryGetValue(d,out var tables);
            all.WriteLine(F("RecipeDef",Id(d),Mod(d),d.label,d.description,d.workerClass,d.IsSurgery?"surgery":"recipe","","","",L(req),L(tables),d.products==null?"":string.Join(",",d.products.Select(q=>Id(q.thingDef)+"*"+q.count)),d.jobString));
        }
        foreach(var d in DefDatabase<TerrainDef>.AllDefs)all.WriteLine(F("TerrainDef",Id(d),Mod(d),d.label,d.description,"","","",Id(d.designationCategory),"",L(d.researchPrerequisites),"","",""));
        foreach(var p in DefDatabase<ResearchProjectDef>.AllDefs){
            all.WriteLine(F("ResearchProjectDef",Id(p),Mod(p),p.label,p.description,"",Id(p.tab),p.baseCost,"",p.techLevel,L(p.prerequisites),Id(p.requiredResearchBuilding),L(p.hiddenPrerequisites),L(p.requiredResearchFacilities)));
            var list=(System.Collections.IEnumerable)unlock.Invoke(null,new object[]{p});
            var again=(System.Collections.IEnumerable)unlock.Invoke(null,new object[]{p});
            Need(list.Cast<object>().SequenceEqual(again.Cast<object>()), "unstable "+Id(p));
            foreach(var entry in list){
                var d=(Def)target.GetValue(entry);
                edges.WriteLine(F(p.defName,d.GetType().Name,Id(d),Mod(d),d.label,hint.GetValue(entry)));
                if(Id(d) is "AM_VirutalMiner" or "HSK_UnpackAncientCPU")Probe.S("TREE "+Id(d)+" "+d.label);
            }
        }
        TestProcessor();
        Probe.S("OK loaded "+Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count+" colonists. Research "+DefDatabase<ResearchProjectDef>.DefCount+" things "+DefDatabase<ThingDef>.DefCount);
        foreach(var s in LanguageDatabase.activeLanguage.loadErrors)Probe.S("RU "+s);
    }
    static void TestProcessor()
    {
        bool reload = File.ReadAllText(Path.Combine(Probe.root,"probe.txt")).Trim()=="reload";
        var map = Find.CurrentMap;
        var center = DefDatabase<ThingDef>.GetNamed("AM_VirutalMiner");
        var tableDef = DefDatabase<ThingDef>.GetNamed("TableElectronics");
        var bench = map.listerThings.ThingsOfDef(tableDef).OfType<Building_WorkTable>().First(x=>x.Faction==Faction.OfPlayer);
        var open = DefDatabase<RecipeDef>.GetNamed("HSK_UnpackAncientCPU");
        var cpu = DefDatabase<ThingDef>.GetNamed("AM_CPU");
        var package = DefDatabase<ThingDef>.GetNamed("AM_PackagedCPU");
        var first = DefDatabase<ResearchProjectDef>.GetNamed("MicroelectronicsBasics");
        var tier = DefDatabase<ResearchProjectDef>.GetNamed("Components_D2");
        var progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
        Need(first.IsFinished && tableDef.IsResearchFinished,"electronics bench");
        Need(center.researchPrerequisites.SequenceEqual(new[]{tier}) && open.researchPrerequisite==tier,"prerequisite");
        Need(!first.description.Contains("вычислительный центр") && tier.description.Contains("вычислительный центр"),"research translation");
        Need(center.costList.Count==8 && center.costList.Single(c=>c.thingDef==cpu).count==1 &&
             center.costList.Single(c=>Id(c.thingDef)=="Microchips").count==2 &&
             center.costList.Single(c=>Id(c.thingDef)=="ComponentSpacer").count==5,"construction costs");
        Need(tableDef.AllRecipes.Count(r=>r==open)==1 && open.recipeUsers.SequenceEqual(new[]{tableDef}),"bench recipe list");
        Need(open.ingredients.Count==1 && open.ingredients[0].CountRequiredOfFor(package,open)==1,"one package");
        Need(open.fixedIngredientFilter.AllowedThingDefs.Single()==package &&
             open.ingredients.Single().filter.AllowedThingDefs.Single()==package,"filter");
        Need(open.products.Count==1 && open.products.Single().thingDef==cpu && open.products.Single().count==1,"output");
        if(reload)
        {
            Need(tier.IsFinished && open.AvailableNow && center.IsResearchFinished,"reload tech");
            Need(bench.BillStack.Bills.Count(b=>b.recipe==open)==1,"reload bill");
            Need(map.listerThings.ThingsOfDef(cpu).Sum(t=>t.stackCount)==1,"reloaded processor");
            Probe.S("OK reload unlocks, bill and one CPU");
            return;
        }
        Need(!tier.IsFinished && !open.AvailableNow && !center.IsResearchFinished,"early access");
        Probe.S("OK locked with Electronics I on copied colony");
        void Complete(ResearchProjectDef d){
            if (d.prerequisites!=null)
                foreach(var k in d.prerequisites) if(!k.IsFinished) Complete(k);
            progress[d]=d.Cost;
        }
        foreach(var pre in tier.prerequisites) Complete(pre);
        Need(!open.AvailableNow && !center.IsResearchFinished,"parents must not suffice");
        Probe.S("OK locked after Electronics III + Components I");
        Complete(tier);
        Need(open.AvailableNow && center.IsResearchFinished,"Components II");
        Probe.S("OK both unlocked only after Components II");
        var job=new Bill_Production(open);
        bench.BillStack.AddBill(job);
        var pawn=map.mapPawns.FreeColonistsSpawned.First();
        var input=ThingMaker.MakeThing(package);
        Need(job.ingredientFilter.Allows(input),"input allowed on bill");
        var result=GenRecipe.MakeRecipeProducts(open,pawn,new List<Thing>{input},input,bench).Single();
        open.Worker.ConsumeIngredient(input,open,map);
        Need(input.Destroyed && result.def==cpu && result.stackCount==1,"unpack result");
        Need(GenPlace.TryPlaceThing(result,bench.Position,map,ThingPlaceMode.Near),"place processor");
        Probe.S("OK consumed sealed CPU, made one processor via GenRecipe");
        GameDataSaveLoader.SaveGame("TechCopy");
        Probe.S("OK saved TechCopy");
    }
    public override void GameComponentUpdate()
    {
        if(!Probe.lab || done || Find.CurrentMap==null || LongEventHandler.ShouldWaitForEvent) return;
        Find.TickManager.Pause();
        if(++frames<15)return;
        done=true;
        try{Test();}
        catch(Exception ex){Probe.S("FAIL "+ex);}
        Probe.S("DONE load");
    }
}
