using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchCombat;

[StaticConstructorOnStartup]
public static partial class Probe
{
    static string Dir => GenFilePaths.SaveDataFolderPath;
    static string FileAt(string name) => Path.Combine(Dir,name);
    internal static string Mode;
    static void Log(string text) => File.AppendAllText(FileAt("proof.txt"),text+"\n");
    static void Check(bool ok,string text) => Log((ok?"OK ":"FAIL ")+text);
    static void Test(string name, Action run)
    {
        try {run();} catch(Exception e) {Check(false,name+" "+e);}
    }
    static Probe()
    {
        if(!File.Exists(FileAt("Combat.flag")))return;
        Mode=File.ReadAllText(FileAt("Combat.flag")).Trim();
        Log("boot "+Mode);
        var h=new Harmony("local.lab.combatcheck");
        h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        h.Patch(AccessTools.Method(typeof(Root_Play),"SetupForQuickTestPlay"),postfix:new HarmonyMethod(typeof(Probe),nameof(Size)));
    }
    static void Size(){Find.GameInitData.mapSize=175;}
    static bool loaded, reloadPending;
    static void Menu()
    {
        if(Mode=="reload" && !loaded && !LongEventHandler.ShouldWaitForEvent){
            loaded=true;
            GameDataSaveLoader.LoadGame("Combat");
        }
    }
    static string Names(IEnumerable<Def> defs) => defs==null ? "" : string.Join(",",defs.Where(x=>x!=null).Select(x=>x.defName));
    static string Row(params object[] cols) => string.Join("\t",cols.Select(x=>(x?.ToString()??"").Replace('\n',' ').Replace('\r',' ').Replace('\t',' ')));
    static void Dump()
    {
        var buildings=DefDatabase<ThingDef>.AllDefs.Where(d=>d.category==ThingCategory.Building).ToList();
        var stations=buildings.SelectMany(b=>b.AllRecipes.Select(r=>(r,b))).ToLookup(p=>p.r,p=>p.b);
        File.WriteAllLines(FileAt("recipes.tsv"),new[]{"id\ttech\tusers\tproducts\tinputs\tpack\twork\tskills\tlabel\tdescription"}.Concat(
            DefDatabase<RecipeDef>.AllDefs.Where(r=>r.products?.Count>0).Select(r=>Row(r.defName,
                Names(new[]{r.researchPrerequisite}.Concat(r.researchPrerequisites??new List<ResearchProjectDef>()).Distinct()),Names(stations[r]),
                string.Join(",",r.products.Select(p=>p.thingDef.defName+"="+p.count)),
                string.Join(";",r.ingredients.Select(i=>i.GetBaseCount()+"*"+Names(i.filter.AllowedThingDefs.OrderBy(d=>d.defName)))),
                r.modContentPack?.PackageId,r.workAmount,string.Join(",",r.skillRequirements?.Select(z=>z.skill.defName+"="+z.minLevel)??Array.Empty<string>()),r.label,r.description))));
        File.WriteAllLines(FileAt("research.tsv"),new[]{"id\tcost\tprereqs\thidden"}.Concat(DefDatabase<ResearchProjectDef>.AllDefs.Select(r=>Row(r.defName,r.baseCost,Names(r.prerequisites),Names(r.hiddenPrerequisites)))));
        File.WriteAllLines(FileAt("buildings.tsv"),new[]{"id\ttech\tgun"}.Concat(buildings.Select(b=>Row(b.defName,Names(b.researchPrerequisites),b.building?.turretGunDef?.defName))));
        File.WriteAllLines(FileAt("weapons.tsv"),new[]{"gun\tset\tammo\tpack"}.Concat(DefDatabase<ThingDef>.AllDefs.SelectMany(d=>
            d.comps.OfType<CompProperties_AmmoUser>().Where(c=>c.ammoSet!=null).Select(c=>Row(d.defName,c.ammoSet.defName,Names(c.ammoSet.ammoTypes.Select(a=>a.ammo)),d.modContentPack?.PackageId)))));
        File.WriteAllLines(FileAt("packages.txt"),LoadedModManager.RunningModsListForReading.Select(m=>m.PackageId));
        var types=new[]{typeof(CompAmmoUser),typeof(CombatExtended.Settings),typeof(GenRecipe),typeof(Vehicles.VehicleTurret),typeof(Building_TurretGunCE)};
        var vehicle=AppDomain.CurrentDomain.GetAssemblies().First(a=>a.GetName().Name=="VehiclesCEOverhaul");
        File.WriteAllLines(FileAt("api.txt"),types.Concat(vehicle.GetTypes().Where(t=>t.Name.Contains("Turret")||t.Name.Contains("Ammo"))).SelectMany(t=>
            new[]{"@"+t.FullName}.Concat(t.GetMembers((BindingFlags)62).Where(m=>m.DeclaringType==t).Select(m=>m.ToString()))));
    }
    static partial void Exercise();
    public static void Run()
    {
        Find.TickManager.Pause();
        DebugSettings.godMode=false;
        Log("map "+Find.CurrentMap.Size+" ammo="+CombatExtended.Controller.settings.EnableAmmoSystem);
        Test("выгрузка",Dump);
        if(Mode!="control")Test("проверки",ExerciseImpl);
        if(reloadPending){
            reloadPending=false;
            Mode="reload";
            loaded=true;
            Runner.AllowReload();
            GameDataSaveLoader.LoadGame("Combat");
            return;
        }
        Log("DONE "+Mode);
    }
    static void ExerciseImpl()=>Exercise();
}
public sealed class Runner : GameComponent
{
    static bool ran;
    bool retired;
    internal static void AllowReload()=>ran=false;
    int frames;
    public Runner(Game g){}
    public override void GameComponentUpdate()
    {
        if(retired || ran || Probe.Mode==null || Current.ProgramState!=ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap==null || ++frames<6)return;
        retired=true;
        ran=true;
        Probe.Run();
    }
}
