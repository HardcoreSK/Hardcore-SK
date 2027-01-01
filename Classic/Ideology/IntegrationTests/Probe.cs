using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace LocalLab;
[StaticConstructorOnStartup]
public static class Test {
 public static string dir=GenFilePaths.SaveDataFolderPath;
 public static string mode;
 public static void S(string s)=>File.AppendAllText(Path.Combine(dir,"proof.txt"),s+"\n");
 public static void Check(bool ok,string s)=>S((ok?"OK ":"FAIL ")+s);
 static Test(){
  var marker=Path.Combine(dir,"probe.txt");
  if(!File.Exists(marker))return;
  mode=File.ReadAllText(marker).Trim();
  S("boot "+mode);
  var h=new Harmony("local.integration.lab");
  if(mode=="newtribe" || mode=="newhaul" || mode=="newbow" || mode=="newhearth" || mode=="newmask" || mode=="newexit" || mode=="newquests" || mode=="newlimit" || mode=="newcrate" || mode=="newleather")TribalUnlocks.SelectScenario(h);
  h.Patch(AccessTools.Method(typeof(Root_Play),"SetupForQuickTestPlay"),prefix:new HarmonyMethod(typeof(Test),"Seed"),postfix:new HarmonyMethod(typeof(Test),"Size"));
  h.Patch(AccessTools.Method(typeof(Map),"Dispose"),prefix:new HarmonyMethod(typeof(Test),"TraceDispose"));
  h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Test),"Menu"));
 }
 static void Seed(){Rand.PushState(865433);}
 static void Size(){Find.GameInitData.mapSize=175;Rand.PopState();S("world "+Find.World.info.seedString+" tile "+Find.GameInitData.startingTile);}
 static void TraceDispose(Map __instance){S("DISPOSE "+__instance.uniqueID+" "+__instance.Size+" "+Environment.StackTrace.Substring(0,Math.Min(490,Environment.StackTrace.Length)));}
 static bool boot;static int frames;
 static void Menu(){
   if(boot||LongEventHandler.ShouldWaitForEvent||++frames<8)return;
   boot=true;Summary();
   if(mode.Contains("menu"))S("DONE menu");
   else GameDataSaveLoader.LoadGame("Benchmark");
 }
 public static void Summary(){
  File.WriteAllLines(Path.Combine(dir,"hashes.txt"),DefDatabase<ThingDef>.AllDefs.Cast<Def>().Concat(DefDatabase<TerrainDef>.AllDefs).Select(a=>(a is TerrainDef?"R":"T")+" "+a.shortHash+" "+a.defName+" "+a.modContentPack?.PackageId));
  File.WriteAllLines(Path.Combine(dir,"trees.txt"),DefDatabase<ThinkTreeDef>.AllDefs.SelectMany(d=>d.thinkRoot.ThisAndChildrenRecursive.Select(n=>d.defName+" "+n.UniqueSaveKey+" "+n.GetType().FullName)));
  var lang=LanguageDatabase.activeLanguage;
  var errs=lang.loadErrors.Concat(lang.defInjections.SelectMany(p=>p.loadErrors)).ToList();
  S("lang "+lang.folderName+" "+errs.Count);
  foreach(var e in errs)S("TRANS "+e);
  foreach(var x in LoadedModManager.RunningModsListForReading)S("MOD "+x.PackageId+" "+string.Join(",",x.assemblies.loadedAssemblies.Select(a=>a.GetName().Name)));
  foreach(var m in Harmony.GetAllPatchedMethods().ToList()){
   var ps=Harmony.GetPatchInfo(m);
   if(ps.Owners.Any(k=>k.Contains("sonsalt")||k.Contains("outpost")||k.ToLower().Contains("ancient")||k.ToLower().Contains("breadmo")||k.Contains("hsk.custom")))S("PATCH "+m.DeclaringType+"."+m.Name+" "+string.Join(",",ps.Owners));
  }
 }
}
public partial class Runner:GameComponent {
 static int phase; static bool finished;bool retired; int frames;
 public Runner(Game g){}
 public override void FinalizeInit(){if(Test.mode!=null) Test.S("init "+phase);}
 public static void S(string s)=>Test.S(s);
 public static void Check(bool ok,string s)=>Test.Check(ok,s);
 public static Map M=>Find.Maps.First(m=>m.IsPlayerHome);
 public static void Bench(int n,string label){
  var t=Find.TickManager;var first=t.TicksGame;long bytes=GC.GetTotalMemory(false);
  var sw=Stopwatch.StartNew();
  for(int j=0;j<n;j++)t.DoSingleTick();
  sw.Stop();
  S("BENCH "+label+" ticks "+(t.TicksGame-first)+" ms "+sw.ElapsedMilliseconds+" tps "+(int)(n/sw.Elapsed.TotalSeconds)+" MB "+bytes/1048576+" -> "+GC.GetTotalMemory(false)/1048576+" pawns "+M.mapPawns.AllPawnsSpawned.Count+" maps "+Find.Maps.Count+" objects "+Find.WorldObjects.AllWorldObjects.Count);
 }
 static void Raid(float points){
  var fac=Find.FactionManager.AllFactionsVisible.Where(f=>f.HostileTo(Faction.OfPlayer)&&f.def.humanlikeFaction && f.def.pawnGroupMakers?.Any(a=>a.kindDef==PawnGroupKindDefOf.Combat)==true).OrderBy(f=>f.def.techLevel).First();
  var p=StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig,M);
  p.points=points;p.faction=fac;p.forced=true;p.raidArrivalMode=PawnsArrivalModeDefOf.EdgeWalkIn;p.raidStrategy=RaidStrategyDefOf.ImmediateAttack;
  var sw=Stopwatch.StartNew();bool ok=IncidentDefOf.RaidEnemy.Worker.TryExecute(p);
  var bad=M.mapPawns.AllPawnsSpawned.Where(a=>a.Faction==fac).ToList();
  Check(ok&&bad.Count>0,"raid "+points+" "+fac.def.defName+" count "+bad.Count+" createMs "+sw.ElapsedMilliseconds+" weapons "+bad.Count(a=>a.equipment?.Primary!=null));
  Bench(300,"raid"+points);S("jobs "+string.Join(" ",bad.GroupBy(a=>a.CurJobDef?.defName??"none").Select(g=>g.Key+"="+g.Count()))+" lords "+string.Join(" ",bad.Select(a=>a.GetLord()?.LordJob?.GetType().Name).Distinct()));
 }
 public override void GameComponentUpdate(){
  if(retired||Test.mode==null||finished||Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||Find.CurrentMap==null||++frames<8)return;
  Find.TickManager.Pause();
  try{
   if(phase==0){
    if(Test.mode.Contains("new"))Test.Summary();
    if(Test.mode=="newtribe")TribalUnlocks.Verify(false,false);
    if(Test.mode=="newmask")SkullMaskTests.Equip(M);
    if(Test.mode=="newquests")CityQuestTests.Prepare();
    if(Test.mode=="newleather")BowyerTests.PrepareOldBills(M);
    S("map "+M.Tile+" colonists "+M.mapPawns.FreeColonistsSpawned.Count+" tick "+Find.TickManager.TicksGame+" seed "+Find.World.info.seedString);
    if(Test.mode=="newcrate"){CrateTests.Prepare(M);phase=5;return;}
    if(Test.mode.Contains("new"))GameDataSaveLoader.SaveGame("Benchmark");
    if(Test.mode=="newquests" || Test.mode=="newleather"){finished=true;S("DONE control");return;}
    phase=1;
    if(Test.mode.Contains("new")){retired=true;GameDataSaveLoader.LoadGame("Benchmark");return;}
   }
   if(phase==1){
    if(Test.mode=="newhaul")HaulTests.Run(M);
    if(Test.mode=="newbow")BowyerTests.Run(M);
    if(Test.mode=="newtribe")TribalUnlocks.Research();
    if(Test.mode.Contains("bench")){
     Rand.PushState(986745);
     try{ Bench(100,"warm");Bench(600,"quiet");Raid(700);Raid(3900); }finally{Rand.PopState();}
    }
    if(Test.mode=="leather")BowyerTests.UseOldBills(M);
    else if(Test.mode=="crate")CrateTests.Run(M);
    else if(Test.mode=="newlimit" || Test.mode=="limit")LimitTests.Run(M);
    else if(Test.mode=="quests")CityQuestTests.Run();
    else if(Test.mode=="newexit" || Test.mode=="exit")EnterHereTests.Place(M);
    else if(Test.mode=="newmask" || Test.mode=="mask")SkullMaskTests.Run(M);
    else if(Test.mode=="newhearth")HearthTests.Run(M);
    else Extra();
    if(Test.mode.Contains("city")){phase=9;frames=-10;return;}
   }
   if(phase==5){
    if(!CrateTests.FiltersSettled)return;
    GameDataSaveLoader.SaveGame("Benchmark");finished=true;S("DONE control");return;
   }
   if(phase==9||phase==1){
    if(phase==9){Status();Bench(120,"urban");Status();}
    GameDataSaveLoader.SaveGame("RoundTrip");retired=true;phase=2;GameDataSaveLoader.LoadGame("RoundTrip");return;
   }
   if(phase==2){
    if(Test.mode=="newhaul")HaulTests.Reload(M);
    if(Test.mode=="crate"){
     CrateTests.Reload(M);Find.ScreenshotModeHandler.Active=true;CrateTests.Frame(M);phase=3;frames=-12;return;
    }
    if(Test.mode=="newlimit" || Test.mode=="limit")LimitTests.Reload(M);
    if(Test.mode=="newbow")BowyerTests.Reload(M);
    if(Test.mode=="leather")BowyerTests.CheckOldBills(M);
    if(Test.mode=="newhearth")HearthTests.Reload(M);
    if(Test.mode=="newmask" || Test.mode=="mask")SkullMaskTests.Reload(M);
    if(Test.mode=="newexit" || Test.mode=="exit")EnterHereTests.Travel(M);
    if(Test.mode=="quests")CityQuestTests.Reload();
    if(Test.mode=="newtribe")TribalUnlocks.Verify(true,true);
    S("reload "+M.mapPawns.FreeColonistsSpawned.Count+" tick "+Find.TickManager.TicksGame);
    Status();After();Bench(120,"reload");finished=true;S("DONE play");
   }
   if(phase==3){
    CrateTests.Frame(M);phase=6;frames=-10;return;
   }
   if(phase==6){
    CrateTests.VerifySection(M);
    ScreenshotTaker.TakeNonSteamShot("Crates");phase=7;frames=-8;return;
   }
   if(phase==7){
    Find.CameraDriver.SetRootPosAndSize(M.listerThings.ThingsOfDef(ThingDef.Named("JDS_Wooden_Crate_B")).First(t=>t.Rotation==Rot4.South).DrawPos,16f);
    phase=8;frames=-10;return;
   }
   if(phase==8){
    S("overview "+Find.CameraDriver.MapPosition+" size="+Find.Camera.orthographicSize);
    ScreenshotTaker.TakeNonSteamShot("Overview");phase=4;frames=-8;return;
   }
   if(phase==4){
    Find.ScreenshotModeHandler.Active=false;CrateTests.Audit(M);S("reload tick "+Find.TickManager.TicksGame);finished=true;S("DONE play");
   }
  }catch(Exception e){finished=true;S("FAIL "+e);S("DONE fail");}
 }
 static partial void Extra();
 static partial void After();
}
