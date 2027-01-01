using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace LocalLab;

// Only on a disposable test map. An unmodified Benchmark save exercises adding the mod.
internal static class EnterHereTests
{
    private static ThingDef Spot => ThingDef.Named("EnterHereSpot");
    private static Command_Action Mode(Building b, string key) =>
        b.GetGizmos().OfType<Command_Action>().Single(g => g.defaultLabel == key.Translate().ToString());

    internal static void Place(Map map)
    {
        DebugSettings.godMode = false;
        var mod = AccessTools.Field(AccessTools.TypeByName("EnterHere.EnterHereMod"), "Instance").GetValue(null);
        var settings = Traverse.Create(mod).Field("EnterHereSettings").GetValue();
        bool Flag(string key) => Traverse.Create(settings).Field(key).GetValue<bool>();
        Test.Check(Flag("Colonists") && !Flag("EnemyRaids") && !Flag("FriendlyRaids"),
            "player caravans enabled, hostile and friendly raids disabled");
        Test.Check(new Designator_Build(Spot).Visible && Spot.designationCategory != null,
            $"tribal menu {Spot.designationCategory?.label} / {Spot.label}");
        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.InMentalState);
        var pos = map.AllCells.Where(c => c.DistanceToEdge(map) == 10 && c.Standable(map) && !c.Fogged(map))
            .OrderBy(c => c.DistanceToSquared(pawn.Position)).First(c =>
                GenConstruct.CanPlaceBlueprintAt(Spot, c, Rot4.North, map).Accepted &&
                GenRadial.RadialCellsAround(c, 10, true).Any(e => e.InBounds(map) && e.DistanceToEdge(map) == 0 &&
                    e.Standable(map) && !e.Fogged(map) && !e.Roofed(map) && pawn.CanReach(e, PathEndMode.OnCell, Danger.Deadly)));
        var marker = (Building)ThingMaker.MakeThing(Spot);
        marker.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(marker, pos, map);
        Mode(marker, "EH.EnterOnly").action();
        Test.Check(Mode(marker, "EH.ExitOnly") != null, $"placed exit at {pos}");
    }

    internal static void Travel(Map map)
    {
        var marker = map.listerBuildings.AllBuildingsColonistOfDef(Spot).Single();
        Test.Check(Mode(marker, "EH.ExitOnly") != null, $"reloaded {marker.Position} in exit-only mode");
        var p = map.mapPawns.FreeColonistsSpawned.First(a => !a.Downed && !a.InMentalState);
        var neighbors = new List<PlanetTile>();
        Find.WorldGrid.GetTileNeighbors(map.Tile, neighbors);
        var tile = neighbors.First(t => !Find.World.Impassable(t));
        var other = map.AllCells.First(c => c.DistanceToEdge(map) == 0 && c.DistanceTo(marker.Position) > 60 &&
            c.Standable(map) && !c.Fogged(map) && p.CanReach(c, PathEndMode.OnCell, Danger.Deadly));
        CaravanFormingUtility.StartFormingCaravan(new List<Pawn> { p }, new List<Pawn>(), Faction.OfPlayer,
            new List<TransferableOneWay>(), p.Position, other, tile, tile);
        var exit = ((LordJob_FormAndSendCaravan)CaravanFormingUtility.GetFormAndSendCaravanLord(p).LordJob).ExitSpot;
        Test.Check(exit.DistanceToEdge(map) == 0 && exit.DistanceTo(marker.Position) <= 14,
            $"caravan redirected from {other} to {exit}");
        var last = p.Position;
        for (int i = 0; i < 6000 && p.Spawned; i++)
        {
            last = p.Position;
            Find.TickManager.DoSingleTick();
        }
        var caravan = Find.WorldObjects.Caravans.SingleOrDefault(c => c.PawnsListForReading.Contains(p));
        Test.Check(caravan != null && last.DistanceTo(exit) <= 10, $"walked to {last} and formed a world caravan");
        if (caravan == null) return;
        Mode(marker, "EH.ExitOnly").action();
        Test.Check(Mode(marker, "EH.EnterAndExit") != null, "two-way mode");
        CaravanEnterMapUtility.Enter(caravan, map, CaravanEnterMode.Edge);
        Test.Check(p.Spawned && p.Position.DistanceTo(marker.Position) <= 20, $"returned near marker at {p.Position}");
    }
}
