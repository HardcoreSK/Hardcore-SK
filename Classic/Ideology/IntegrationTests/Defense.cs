using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
namespace LocalLab;
public partial class Runner {
 static void CallBack(){
  var op=Find.WorldObjects.AllWorldObjects.OfType<MapParent>().First(x=>x.def.defName=="Outpost_Mining");
  Check(op.HasMap&&op.Map.mapPawns.FreeColonistsSpawned.Count==4,"garrison after loading");
  if(!op.HasMap)return;
  var hostiles=op.Map.mapPawns.AllPawnsSpawned.Where(p=>p.HostileTo(Faction.OfPlayer)).ToArray();
  S("raiders after reload "+hostiles.Length);
  foreach(var pawn in hostiles)pawn.Kill(null);
  bool ok=(bool)AccessTools.Method(AccessTools.TypeByName("HskLocal.RemoteAttack"),"Recall").Invoke(null,new object[]{op});
  Check(ok&&!op.HasMap&&((int)Val(op,"PawnCount"))==4,"resume production and remove map");
 }
 static partial void Defense(){
  var p=StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig,M);
  p.points=850;p.forced=true;
  var incident=DefDatabase<IncidentDef>.GetNamed("HSKRemoteAttack");
  var ok=incident.Worker.TryExecute(p);
  var op=Find.WorldObjects.AllWorldObjects.OfType<MapParent>().First(x=>x.def.defName=="Outpost_Mining");
  Check(ok&&op.HasMap,"outpost attacked "+op.Label+" "+op.HasMap);
  if(!op.HasMap)return;
  var hostiles=op.Map.mapPawns.AllPawnsSpawned.Where(p=>p.HostileTo(Faction.OfPlayer)).ToArray();
  Check(hostiles.Length>0,"raiders "+hostiles.Length+" armed "+hostiles.Count(a=>a.equipment?.Primary!=null)+" defenders "+op.Map.mapPawns.FreeColonistsSpawned.Count+" commands "+op.GetGizmos().Count());
  Bench(145,"attack");
 }
}
