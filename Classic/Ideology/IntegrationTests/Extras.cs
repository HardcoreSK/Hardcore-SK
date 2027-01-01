using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
namespace LocalLab;
public partial class Runner {
 static void TestCase(string n,Action a){try{a();}catch(Exception e){S("FAIL "+n+" "+e);}}
 static PlanetTile Tile(){
   if(TileFinder.TryFindNewSiteTile(out PlanetTile tile,M.Tile,4,22))return tile;
   throw new Exception("no tile");
 }
 static Pawn Worker(){
  var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
  foreach(var s in p.skills.skills)if(!s.TotallyDisabled)s.Level=14;
  return p;
 }
 static object Val(object o,string n)=>AccessTools.Field(o.GetType(),n)?.GetValue(o)??AccessTools.Property(o.GetType(),n)?.GetValue(o);
 static object Call(object o,string name,params object[] args)=>AccessTools.Method(o.GetType(),name).Invoke(o,args);
 static void Status(){
  foreach(var map in Find.Maps)S("STATUS map "+map.uniqueID+" "+map.Size+" "+map.Parent?.def+" idx "+map.Index+" disposed "+map.Disposed+" pawns "+map.mapPawns.FreeColonistsSpawned.Count+" links "+string.Join(",",map.listerThings.AllThings.OfType<MapPortal>().Select(t=>t.def+"="+(Val(t,"customMap") as Map)?.uniqueID)));
 }
 static void Battery(){
  var op=WorldObjectMaker.MakeWorldObject(DefDatabase<WorldObjectDef>.GetNamed("Outpost_Artillery"));
  if(!TileFinder.TryFindNewSiteTile(out PlanetTile tile,M.Tile,3,7))throw new Exception("no battery tile");
  op.Tile=tile;op.SetFaction(Faction.OfPlayer);
  AccessTools.Field(op.GetType(),"Name").SetValue(op,"Тестовая батарея");
  Find.WorldObjects.Add(op);
  int n=0;
  for(int j=0;j<28&&n<2;j++){
   var worker=Worker();
   if((bool)Call(op,"IsCapable",worker)&& (bool)Call(op,"AddPawn",worker))n++;
   else GenSpawn.Spawn(worker,CellFinder.RandomClosewalkCellNear(M.Center,M,12),M);
  }
  S("artillery workers "+n+" at "+op.Tile+" distance "+Find.WorldGrid.ApproxDistanceInTiles(op.Tile,M.Tile));
  Check(n==2,"two artillery crew");
  var target=new GlobalTargetInfo(new IntVec3(24,0,24),M);
  int shells()=>Find.WorldObjects.AllWorldObjects.Count(t=>t.def.defName=="TravelingShell");
  Call(op,"Fire",target);
  Check(shells()==0,"no free artillery fire");
  var ammo=ThingMaker.MakeThing(ThingDef.Named("Shell_HighExplosive"));ammo.stackCount=2;
  Call(op,"AddItem",ammo);Call(op,"Fire",target);
  Check(shells()==2&&!((IEnumerable<Thing>)Val(op,"Things")).Any(),"CE strike "+shells()+" cooldown "+Val(op,"cooldownTicksLeft"));
  int seen=0;
  for(int i=0;i<720;i++){
   Find.TickManager.DoSingleTick();
   if(i%10==0)seen=Math.Max(seen,M.listerThings.AllThings.Count(a=>a.def.defName=="Bullet_81mmMortarShell_HE"));
  }
  Check(shells()==0&&seen>0,"CE arrivals "+seen);
 }
 static void Mine(){
  var op=WorldObjectMaker.MakeWorldObject(DefDatabase<WorldObjectDef>.GetNamed("Outpost_Mining"));
  op.Tile=Tile();op.SetFaction(Faction.OfPlayer);
  AccessTools.Field(op.GetType(),"Name").SetValue(op,"Тестовая шахта");
  Find.WorldObjects.Add(op);
  for(int j=0;j<4;j++)S("add "+Call(op,"AddPawn",Worker()));
  S("mine "+op.Tile+" "+Val(op,"PawnCount")+" "+Val(op,"choice"));
  var trs=((IEnumerable)Call(op,"GetExtraOptions")).Cast<object>().ToList();
  S("resources "+string.Join(" ",trs.Select(r=>Val(r,"Thing"))));
  Check(trs.Count>0&&trs.All(r=>Val(r,"Thing")!=ThingDefOf.ComponentIndustrial),"mining resources");
  var res=trs.Select(r=>(ThingDef)Val(r,"Thing")).First(a=>a.defName=="Iron"||a.defName.Contains("Iron"));
  AccessTools.Field(op.GetType(),"choice").SetValue(op,res);
  var result=((IEnumerable<Thing>)Call(op,"ProducedThings")).ToList();
  Check(result.Any(),"produced "+string.Join(" ",result));
  var setting=AccessTools.Field(AccessTools.TypeByName("Outposts.OutpostsMod"),"Settings")?.GetValue(null);
  if(setting!=null)S("delivery "+Val(setting,"DeliveryMethod"));
  Call(op,"Produce");S("delivered "+op.GetInspectString());Bench(110,"outpost");
 }
 static void City(){
  var part=DefDatabase<SitePartDef>.GetNamed("AM_StreetSite");
  var site=SiteMaker.MakeSite(part,Tile(),Find.FactionManager.AllFactions.FirstOrDefault(x=>x.def.defName=="AM_EnemyPirate"),true,670f,DefDatabase<WorldObjectDef>.GetNamed("AM_CustomSite"));
  var ext=part.modExtensions.First(x=>x.GetType().Name=="ModExtension_Map");
  var data=((IEnumerable)Val(ext,"maps")).Cast<Def>().First();
  AccessTools.Field(site.GetType(),"mapDef").SetValue(site,data);
  S("street "+site.Tile+" "+data.defName+" "+Val(data,"size"));
  Find.WorldObjects.Add(site);
  var m=GetOrGenerateMapUtility.GetOrGenerateMap(site.Tile,new IntVec3(122,1,122),null);
  Check(m!=null,"city "+m.Size+" things "+m.listerThings.AllThings.Count+" pawns "+m.mapPawns.AllPawnsSpawned.Count);
  var fighters=m.mapPawns.AllPawnsSpawned.Where(q=>q.RaceProps.Humanlike&&q.equipment?.Primary!=null).ToList();
  S("urban kits "+fighters.Count+" CEammo "+fighters.Count(q=>q.equipment.Primary.AllComps.Any(c=>c.GetType().Name=="CompAmmoUser"))+" "+string.Join(" ",fighters.Select(q=>q.equipment.Primary.def.defName).Distinct().Take(8)));
  var entrances=m.listerThings.AllThings.OfType<MapPortal>().Where(a=>a.GetType().Name=="MapEntrance").ToList();
  Check(entrances.Count>0,"entrances "+entrances.Count+" "+string.Join(" ",entrances.Select(a=>a.def.defName).Distinct().Take(14)));
  var en=entrances.First();var floor=en.GetOtherMap();
  Check(floor!=null,"floor "+floor.Size+" "+floor.listerThings.AllThings.Count+" pawns "+floor.mapPawns.AllPawnsSpawned.Count);
  var back=(Thing)Val(en,"Exit");
  Check(back.Map==floor&&Val(back,"entrance")==en,"exit links "+en.GetDestinationLocation());
  var p=Worker();GenSpawn.Spawn(p,en.Position,m);p.DeSpawn();GenSpawn.Spawn(p,en.GetDestinationLocation(),floor);en.OnEntered(p);
  Check(p.Map==floor,"inside "+p);Status();
 }
 static partial void Vehicles();
 static partial void Defense();
 static partial void Extra(){
  if(!Test.mode.Contains("bench"))Bench(430,"land");
  if(Test.mode.Contains("voe"))TestCase("mine",Mine);
  if(Test.mode.Contains("city"))TestCase("city",City);
  if(Test.mode.Contains("car"))TestCase("cars",VehiclesTest);
  if(Test.mode.Contains("fleet"))TestCase("fleet",Fleet);
  if(Test.mode.Contains("guns"))TestCase("battery",Battery);
  if(Test.mode.Contains("mech")&&!Test.mode.Contains("replay"))TestCase("mechanized",Mech);
  if(Test.mode.Contains("attack"))TestCase("defense",DefenseTest);
 }
 static void VehiclesTest(){Vehicles();}
 static void DefenseTest(){Defense();}
 static partial void After(){
  if(Test.mode.Contains("voe")){
   var op=Find.WorldObjects.AllWorldObjects.FirstOrDefault(a=>a.def.defName=="Outpost_Mining");
   Check(op!=null,"reload outpost "+op?.Label+" workers "+(op==null?"-":Val(op,"PawnCount")));
  }
  if(Test.mode.Contains("city")){
   var street=Find.Maps.First(m=>m.Parent.def.defName=="AM_CustomSite");
   Check(street.listerThings.AllThings.OfType<MapPortal>().Any(e=>Val(e,"customMap") is Map floor && floor.mapPawns.FreeColonistsSpawned.Count>0),"reload city + floor");
  }
  if(Test.mode.Contains("attack"))CallBack();
  if(Test.mode.Contains("city"))TestCase("exit",()=>{
   var floor=Find.Maps.First(m=>m.Parent.def.defName=="AM_CustomMap_SubMap");
   var back=floor.listerThings.AllThings.OfType<MapPortal>().First(a=>a.GetType().Name=="MapExit");
   var p=floor.mapPawns.FreeColonistsSpawned.First();
   var en=(MapPortal)Val(back,"entrance");
   p.DeSpawn(); GenSpawn.Spawn(p,back.GetDestinationLocation(),en.Map);back.OnEntered(p);
   Check(p.Map==en.Map,"back on street");
  });
  Details();
 }
 static partial void Details();
}
