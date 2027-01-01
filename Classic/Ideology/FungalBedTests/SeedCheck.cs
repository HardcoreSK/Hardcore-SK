using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FaithStorageLab;

// Only for the paused disposable colony. Ask the active worker for a job
// without starting it or advancing any pawn.
public partial class Runner
{
    void CheckSeedJob(Map map, Zone_Growing zone, IntVec3 cell, IntVec3 invalid, ThingDef crop)
    {
        var seed = ThingDef.Named("Seed_glowbulb");
        var giver = DefDatabase<WorkGiverDef>.GetNamed("GrowerSow");
        var worker = giver.Worker as WorkGiver_GrowerSow;
        bool active = worker != null && worker.GetType() == AccessTools.TypeByName("SeedsPlease.WorkGiver_GrowerSowWithSeeds")
            && crop.defName == "Glowstool" && crop.blueprintDef == seed;
        Check(active, "SeedsPlease owns GrowerSow and maps Glowstool to Seed_glowbulb");
        if (!active) return;

        Check(zone.GetPlantDefToGrow() == crop && cell.GetZone(map) == zone && invalid.GetZone(map) == zone
            && invalid != cell && cell.GetPlant(map) == null && invalid.GetPlant(map) == null,
            "mixed zone has two empty cells and the same selected crop");
        var open = AccessTools.DeclaredMethod(AccessTools.TypeByName("SeedsPlease.JobDriver_PlantSowWithSeeds"),
            "IsCellOpenForSowingPlantOfType");
        bool CanContinue(IntVec3 c) => (bool)open.Invoke(null, new object[] { c, map, crop });
        Check(CanContinue(cell), "SeedsPlease continuation accepts fungal substrate");
        Check(!CanContinue(invalid), "SeedsPlease continuation rejects adjacent normal soil");

        var pawn = map.mapPawns.FreeColonistsSpawned.First(p => !p.Downed && !p.WorkTypeIsDisabled(giver.workType)
            && p.carryTracker.CarriedThing == null && !p.inventory.innerContainer.Any(t =>
                t.def.thingCategories?.Any(c => c.defName == "SeedsCategory") == true));
        var inventory = pawn.inventory.innerContainer;
        var spores = ThingMaker.MakeThing(seed);
        // The benchmark save already has spores. Temporarily exclude those
        // stacks from the worker's search without moving or splitting them.
        var available = map.listerThings.ThingsOfDef(seed).Where(t => !t.IsForbidden(pawn.Faction)).ToList();
        var wanted = AccessTools.Field(typeof(WorkGiver_Grower), "wantedPlantDef");
        var previous = wanted.GetValue(null);
        try
        {
            foreach (var t in available) t.SetForbidden(true, false);
            wanted.SetValue(null, null);
            Check(worker.JobOnCell(pawn, cell) == null, "GrowerSow gives no job without available spores");
            if (!inventory.TryAdd(spores, false))
            {
                Check(false, "could not give test pawn a spore");
                return;
            }
            wanted.SetValue(null, null);
            var job = worker.JobOnCell(pawn, cell);
            Check(job?.def.defName == "SowWithSeeds" && job.plantDefToSow == crop && job.targetA.Cell == cell
                && job.targetB.Thing == spores && job.count > 0, "GrowerSow uses the supplied spore for Glowstool: " + job?.def.defName);
            wanted.SetValue(null, null);
            Check(worker.JobOnCell(pawn, invalid)?.def.defName != "SowWithSeeds", "GrowerSow skips normal soil with spores");
        }
        finally
        {
            wanted.SetValue(null, previous);
            foreach (var t in available) t.SetForbidden(false, false);
            if (inventory.Contains(spores)) inventory.Remove(spores);
            if (!spores.Destroyed) spores.Destroy(DestroyMode.Vanish);
        }
    }
}
