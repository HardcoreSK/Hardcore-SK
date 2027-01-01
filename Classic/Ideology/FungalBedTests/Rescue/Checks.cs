using System;
using System.Linq;
using RimWorld;
using SK;
using Verse;

namespace FaithStorageLab;

// Separate LabProbe fixture. Run with snapshots of a cave immediately before
// and during construction. No player save or running colony is modified.
public partial class Runner
{
    int step;
    void Advance() {}

    partial void RunChecks(Map map)
    {
        var bed = DefDatabase<TerrainDef>.GetNamed("HSK_FungalSubstrate");
        var worker = map.mapPawns.FreeColonistsSpawned.First();
        ClusterPlant Wild(string def, Func<ClusterPlant, bool> predicate) =>
            map.listerThings.ThingsOfDef(ThingDef.Named(def)).OfType<ClusterPlant>()
                .First(p => !p.sown && !p.cluster.DestroyedOrNull() && predicate(p));

        bool Pending(ClusterPlant p) => p.Position.GetThingList(map)
            .Any(t => t.def.entityDefToBuild == bed);

        void Complete(ClusterPlant p)
        {
            var c = p.Position;
            var site = c.GetThingList(map).Single(t=>t.def.entityDefToBuild == bed);
            Check(!p.Dying && !p.isOnCavePlantGrower && c.GetZone(map)==null,
                "wild before construction " + p.def.defName + " " + c + " " + c.GetTerrain(map));
            if (site is Blueprint_Build bp)
            {
                if (!bp.TryReplaceWithSolidThing(worker, out site, out _))
                    throw new Exception("Could not place frame at "+c);
            }
            var frame = (Frame)site;
            foreach (var cost in bed.costList)
            {
                int count = frame.ThingCountNeeded(cost.thingDef);
                if (count <= 0) continue;
                var raw = ThingMaker.MakeThing(cost.thingDef);
                raw.stackCount = count;
                if (!frame.resourceContainer.TryAdd(raw)) throw new Exception("Cannot fill frame");
            }
            frame.CompleteConstruction(worker);
            Check(!p.Destroyed && p.Spawned && c.GetTerrain(map)==bed && !p.sown && c.GetZone(map)==null,
                "bed completed under wild " + p.def.defName);
        }

        string soilWarning = "CaveworldFlora.UnadaptedSoil".Translate().ToString();
        void Grow(ClusterPlant p)
        {
            var root = p.cluster;
            int hp = p.HitPoints;
            float start = p.Growth;
            Check(p.isOnCavePlantGrower && !p.Dying && p.isGrowingNow && !p.GetInspectString().Contains(soilWarning),
                "healthy on substrate " + p.def.defName + " " + p.Position);
            for (int i=0; i<10 && !p.Destroyed; i++) p.TickLong();
            Check(!p.Destroyed && p.Growth>start && p.HitPoints==hp && !p.sown && p.cluster==root,
                "kept HP, wild status and root " + p.def.defName + " HP " + hp + " growth " + start + " -> " + p.Growth);
        }
        bool OnBed(ClusterPlant p) => p.Position.GetTerrain(map)==bed;
        if (Start.Mode=="audit")
        {
            var p=Wild("Agarilux", q=>Pending(q) && q.Growth>0.4f);
            for(int i=0;i<7;i++) p.TickLong();
            Complete(p);
            for(int i=0;i<7;i++) p.TickLong();
            S("INSPECT " + p.GetInspectString().Replace('\n',' '));
            Check(p.Dying && p.HitPoints==55 && Math.Round(p.Growth*100)==44 && p.GetInspectString().Contains(soilWarning),
                "reproduced 55 HP at 44 percent with soil warning");
            GameDataSaveLoader.SaveGame("After");
            return;
        }
        if (Start.Mode=="reload")
        {
            var p=Wild("Agarilux", OnBed);
            Check(p.HitPoints==55, "loaded damaged wild mushroom");
            Grow(p);
            for (int i=0;i<1000 && !p.Destroyed && p.Growth<1;i++) p.TickLong();
            Check(!p.Destroyed && p.CanYieldNow() && p.HitPoints==55, "damaged mushroom matured without healing cheat");
            return;
        }
        foreach (var name in new[]{"Agarilux","Glowstool"})
        {
            var p=Wild(name,Pending);
            Complete(p);
            Grow(p);
        }
    }
}
