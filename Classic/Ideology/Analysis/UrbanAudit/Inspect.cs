using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace UrbanAudit;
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
        if(!root.Contains(@"\HSK-Integration17\UrbanAudit17\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab = true;
        new Harmony("local.urban.names").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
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
                if(p.defName=="AM_RecyclingAssembly")Probe.S("TREE "+Id(d)+" "+d.label);
            }
        }
        var bench=DefDatabase<ThingDef>.GetNamed("AM_AncientDismantlingWorkbench");
        var tech=DefDatabase<ResearchProjectDef>.GetNamed("AM_RecyclingAssembly");
        var precision=DefDatabase<ResearchProjectDef>.GetNamed("PrecisionRifling");
        var bills=bench.AllRecipes.Where(d=>Id(d).StartsWith("AM_D")).ToList();
        var mech=DefDatabase<RecipeDef>.GetNamed("ButcherCorpseMechanoid");
        var oldMech=mech.AvailableNow;
        Need(bench.designationCategory==null && bills.Count==5, "unexpected bench or recipes");
        var progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
        bool hasTech=progress.TryGetValue(tech,out var oldTech);
        bool hasRifle=progress.TryGetValue(precision,out var oldRifle);
        try{
            for(int i=0;i<4;i++){
                progress[tech]=(i&1)==0?0:tech.Cost;
                progress[precision]=(i&2)==0?0:precision.Cost;
                int count=bills.Count(d=>d.AvailableNow);
                Probe.S("BILLS basic="+tech.IsFinished+" precision="+precision.IsFinished+" count="+count);
                Need(count==((i&1)==0?0:i==1?4:5),"bill count");
                Need(mech.AvailableNow==oldMech,"mech changed");
                Need(bills.Single(q=>Id(q)=="AM_DecomposingWeaponsI").AvailableNow==(i==3),"precise");
            }
        }finally{
            if(hasTech)progress[tech]=oldTech;else progress.Remove(tech);
            if(hasRifle)progress[precision]=oldRifle;else progress.Remove(precision);
        }
        Probe.S("OK bills 0/4/0/5, mech independent");
        Probe.S("OK loaded "+Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count+" colonists. Research "+DefDatabase<ResearchProjectDef>.DefCount+" things "+DefDatabase<ThingDef>.DefCount);
        foreach(var s in LanguageDatabase.activeLanguage.loadErrors)Probe.S("RU "+s);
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
