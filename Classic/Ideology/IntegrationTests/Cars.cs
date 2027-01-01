using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Vehicles;
namespace LocalLab;
public partial class Runner {
 static VehicleDef Model(string id)=>DefDatabase<ThingDef>.AllDefs.OfType<VehicleDef>().First(x=>x.defName=="VVE_"+id);
 static IntVec3 Park(Map m,int min=3)=>GenRadial.RadialCellsAround(m.Center,m.Size.x/2-5,true).First(p=>CellRect.CenteredOn(p,min).Cells.All(c=>c.Standable(m)&&c.GetEdifice(m)==null&&c.GetFirstPawn(m)==null&&!c.GetTerrain(m).IsWater));
 static void Crew(VehiclePawn car,int n){
  for(int i=0;i<n;i++){var p=Worker();if(!car.TryAddPawn(p)){GenSpawn.Spawn(p,M.Center,M);break;}}
  Check(car.AllPawnsAboard.Count>0,"crew "+car+" "+car.AllPawnsAboard.Count);
 }
 static partial void Vehicles(){
  var build=DefDatabase<ThingDef>.AllDefs.OfType<VehicleBuildDef>().First(a=>a.thingToSpawn==Model("Bulldog")&&a.frameDef!=null);
  var map=Find.Maps.FirstOrDefault(m=>m.Parent.def.defName=="AM_CustomSite")??M;
  var pos=Park(map);
  S("build "+build+" "+string.Join(" ",build.costList.Select(a=>a.thingDef.defName+"*"+a.count))+" "+string.Join(",",build.researchPrerequisites??new List<ResearchProjectDef>()));
  var worker=Worker();GenSpawn.Spawn(worker,CellFinder.RandomClosewalkCellNear(pos,map,7),map);
  var frame=(Frame)ThingMaker.MakeThing(build.frameDef);
  frame.SetFaction(Faction.OfPlayer);
  GenSpawn.Spawn(frame,pos,map,Rot4.North);
  foreach(var cost in build.costList){var t=ThingMaker.MakeThing(cost.thingDef);t.stackCount=cost.count;frame.GetDirectlyHeldThings().TryAdd(t);}
  bool prev=DebugSettings.godMode;
  try{DebugSettings.godMode=true;frame.CompleteConstruction(worker);}finally{DebugSettings.godMode=prev;}
  var tank=map.mapPawns.AllPawnsSpawned.OfType<VehiclePawn>().First(c=>c.def==build.thingToSpawn);
  Check(tank.Spawned,"built "+tank+" map "+tank.Map.Parent.def);
  Crew(tank,2);
  if(Test.mode.Contains("drive"))TestCase("drive",()=>{
   var dest=pos+new IntVec3(0,0,2);
   var fuel=tank.CompFueledTravel;
   if(fuel!=null)fuel.Refuel(fuel.FuelCapacity);
   tank.ignition.Drafted=true;
   tank.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto,dest));
   Bench(250,"drive");
   Check(tank.Position!=pos,"drive "+pos+" to "+tank.Position+" job "+tank.CurJobDef+" drafted "+tank.Drafted);
  });
  var stat=tank.statHandler;
  float hp()=>stat.components.Sum(c=>c.Health);
  var before=hp();var attacker=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Find.FactionManager.RandomEnemyFaction());
  GenSpawn.Spawn(attacker,CellFinder.RandomClosewalkCellNear(pos,map,12),map);
  var bullet=ThingDef.Named("Bullet_762x51mmNATO_AP");
  var owners=Harmony.GetPatchInfo(AccessTools.Method(typeof(VehicleStatHandler),"ApplyDamage")).Prefixes;
  S("armor "+string.Join(",",owners.Select(p=>p.owner+"_"+p.priority)));
  for(int i=0;i<9;i++){
   var damage=new DamageInfo(bullet.projectile.damageDef,32f,i<2?2f:105f,90f,attacker,null,bullet);
   stat.ApplyDamage(damage,new IntVec2(0,i%3-1));
   if(i==1)S("lowPen "+before+" -> "+hp());
  }
  Check(hp()<before,"penetration "+before+" -> "+hp()+" crewInjury "+tank.AllPawnsAboard.Count(p=>p.health.hediffSet.hediffs.Any(t=>t is Hediff_Injury))+" dmg parts "+stat.components.Count(c=>c.HealthPercent<1));
  var car=VehicleSpawner.GenerateVehicle(Model("Mule"),Faction.OfPlayer);
  Crew(car,1);
  var caravan=CaravanHelper.MakeVehicleCaravan(new[]{car},Faction.OfPlayer,Tile(),true);
  Check(caravan.Spawned,"vehicle caravan "+caravan.Tile+" count "+caravan.PawnsListForReading.Count);
  var op=Find.WorldObjects.AllWorldObjects.FirstOrDefault(x=>x.def.defName=="Outpost_Mining");
  if(op!=null)Check(!(bool)Call(op,"AddPawn",car)&&car.AllPawnsAboard.Count==1,"vehicle kept in caravan");
  Bench(140,"tank");
 }
 static void Fleet(){
  var ship=VehicleSpawner.GenerateVehicle(Model("Dinghy"),Faction.OfPlayer);
  var anchor=new IntVec3(14,0,14);
  foreach(var cell in CellRect.CenteredOn(anchor,6).Cells)M.terrainGrid.SetTerrain(cell,DefDatabase<TerrainDef>.GetNamed("WaterOceanDeep"));
  GenSpawn.Spawn(ship,anchor,M,Rot4.North,WipeMode.Vanish);
  var air=VehicleSpawner.GenerateVehicle(Model("Mosquito"),Faction.OfPlayer);
  GenSpawn.Spawn(air,Park(M),M,Rot4.North,WipeMode.Vanish);
  Check(ship.Spawned&&ship.Position.GetTerrain(M).IsWater,"watercraft "+ship+" on "+ship.Position.GetTerrain(M));
  Check(air.Spawned&&air.CompVehicleLauncher!=null,"aircraft with launcher "+air);
  Bench(80,"fleet");
 }
 static void Mech(){
  var f=Find.FactionManager.AllFactionsVisible.First(a=>a.HostileTo(Faction.OfPlayer)&&a.def.defName=="Pirate");
  var p=StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig,M);
  p.faction=f;p.points=14000;p.forced=true;p.raidArrivalMode=PawnsArrivalModeDefOf.EdgeWalkIn;p.raidStrategy=RaidStrategyDefOf.ImmediateAttack;
  var ok=IncidentDefOf.RaidEnemy.Worker.TryExecute(p);
  var pawns=M.mapPawns.AllPawnsSpawned.Where(a=>a.Faction==f).ToArray();
  var vehicles=pawns.OfType<VehiclePawn>().ToList();
  Check(ok&&vehicles.Count>0,"pirate 14000 pawns "+pawns.Length+" armor "+string.Join(" ",vehicles.Select(v=>v.def.defName+"*"+v.AllPawnsAboard.Count)));
  Bench(480,"mech");
 }
 static partial void Details(){
  if(Test.mode.Contains("mech")){
    var hostile=M.mapPawns.AllPawnsSpawned.OfType<VehiclePawn>().Where(v=>v.HostileTo(Faction.OfPlayer)).ToList();
    var start=hostile.Select(v=>v.Position).ToArray();
    Bench(610,"mechReload");
    Check(hostile.Count>0&&hostile.Where((v,i)=>v.Position!=start[i]).Any(),"enemy vehicles "+hostile.Count+" moving "+hostile.Where((v,i)=>v.Position!=start[i]).Count());
  }
  if(!Test.mode.Contains("car"))return;
  Check(Find.Maps.Any(m=>m.mapPawns.AllPawnsSpawned.OfType<VehiclePawn>().Any(p=>p.def==Model("Bulldog"))),"reload tank");
  Check(Find.WorldObjects.Caravans.Any(p=>p.PawnsListForReading.Any(a=>a is VehiclePawn)),"reload caravan");
 }
}
