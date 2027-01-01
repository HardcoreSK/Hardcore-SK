using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using SK;
using Verse;

namespace FaithStorageLab;

// Private lab only. Uses a disposable autosave and the real HSK definitions.
public partial class Runner
{
    int step;
    void Advance() {}

    partial void RunChecks(Map map)
    {
        // Compare with a real unmodified launch. Hospitality adds guest beds
        // dynamically, so sorting the final database is not a valid baseline.
        void CheckHashes<T>() where T : Def, new()
        {
            var defs = DefDatabase<T>.AllDefs.ToDictionary(d=>d.defName, d=>d.shortHash);
            var path = System.IO.Path.Combine(Start.Root, typeof(T).Name + ".tsv");
            System.IO.File.WriteAllLines(path,defs.Select(p=>p.Key+"\t"+p.Value));
            if (Start.Mode=="audit") return;
            var baseline = System.IO.Path.Combine(Start.Root, "..", "baseline", typeof(T).Name + ".tsv");
            var previous=System.IO.File.ReadLines(baseline).Select(line=>line.Split('\t')).ToList();
            var changed=previous.Where(row=>!defs.TryGetValue(row[0], out ushort id) || id!=ushort.Parse(row[1])).ToList();
            Check(!changed.Any(), "old hashes " + typeof(T).Name + " " + previous.Count + " " +
                string.Join(",",changed.Take(8).Select(row=>row[0])));
        }
        CheckHashes<TerrainDef>();
        CheckHashes<ThingDef>();
        if (Start.Mode=="audit") return;
        var bed = DefDatabase<TerrainDef>.GetNamed("HSK_FungalSubstrate");
        var gravel = DefDatabase<TerrainDef>.GetNamed("FungalGravel");
        var glow = ThingDef.Named("Glowstool");
        var button = ThingDef.Named("Plant_Mushroom");
        var nutri = ThingDef.Named("Plant_Nutrifungus");
        var clusters = new[] { glow, ThingDef.Named("Agarilux"), ThingDef.Named("Bryolux") };
        var potato = ThingDefOf.Plant_Potato;
        if (Start.Mode == "reload")
        {
            foreach (var def in clusters)
            {
                var saved = map.listerThings.ThingsOfDef(def).OfType<ClusterPlant>().Where(p =>
                    p.sown && p.Position.GetTerrain(map) == bed && p.Position.GetZone(map) is Zone_Growing z
                    && z.PlantDefToGrow == def).ToArray();
                Check(saved.Length == 1 && saved[0].isOnCavePlantGrower && !saved[0].Dying &&
                    saved[0].CanYieldNow(), "saved bed, crop and zone " + def.defName);
            }
            return;
        }

        Check(bed.label == "грибной субстрат" && bed.Removable && bed.designationCategory.defName == "SK_category_terraform"
            && bed.canGenerateDefaultDesignator && !gravel.canGenerateDefaultDesignator, "Russian substrate and separate Tunneler gravel");
        Check(bed.researchPrerequisites.Select(d=>d.defName).OrderBy(n=>n).SequenceEqual(new[]{"Fungiponics_A1","Terraform_A1"})
            && clusters.All(f=>f.plant.sowResearchPrerequisites.Any(r=>r.defName=="Fungiponics_B1")), "research preserved");
        S("COST "+string.Join(" ", bed.costList.Select(c=>c.thingDef.label+"="+c.count)));
        Check(bed.costList.Sum(c=>c.count)==10 && bed.costList.Any(c=>c.thingDef.defName=="Compost" && c.count==6), "paid each cell");
        var build = new Designator_Build(bed);
        S("INITIAL "+build.Visible+" "+string.Join(",",bed.researchPrerequisites.Select(p=>p.defName+"="+p.IsFinished)));
        foreach (var r in bed.researchPrerequisites.Concat(glow.plant.sowResearchPrerequisites))
            if (!r.IsFinished) Find.ResearchManager.FinishProject(r, false, null, false);
        Check(build.Visible && BuildCopyCommandUtility.FindAllowedDesignator(bed)!=null,"buildable in current ideology "+Faction.OfPlayer.ideos.PrimaryIdeo.HasMeme(MemeDefOf.Tunneler));
        var basin = (Building_PlantGrower)ThingMaker.MakeThing(ThingDef.Named("FungiponicsBasin"), ThingDefOf.WoodLog);
        Check(clusters.All(d=>PlantUtility.CanSowOnGrower(d,basin)), "old basin menu intact");

        var center = map.mapPawns.FreeColonistsSpawned.First().Position;
        var origin = GenRadial.RadialCellsAround(center,100,true).First(t=>t.InBounds(map) &&
            !t.CloseToEdge(map,10) && t.Standable(map) && CellRect.CenteredOn(t,3).All(c=>
                !c.Roofed(map) && c.Standable(map) && c.GetZone(map)==null && !c.GetTerrain(map).layerable &&
                c.GetEdifice(map)==null && c.GetThingList(map).All(v=>v is Plant) &&
                map.glowGrid.GroundGlowAt(c, true, true) <= 0f));
        IntVec3 C(int x,int z=0)=>origin+new IntVec3(x,0,z);
        var soil = TerrainDefOf.Soil;
        foreach (var c in CellRect.CenteredOn(origin,3))
        {
            c.GetPlant(map)?.Destroy();
            map.terrainGrid.SetTerrain(c,soil);
        }
        bool CanBuild(IntVec3 c)=>GenConstruct.CanPlaceBlueprintAt(bed,c,Rot4.North,map).Accepted;
        Check(!CanBuild(origin), "no roof blocked");
        foreach (var c in CellRect.CenteredOn(origin,3)) map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
        S("SITE "+origin+" temp "+origin.GetTemperature(map)+" glow "+map.glowGrid.GroundGlowAt(origin,true));
        Check(CanBuild(origin), "constructed roof accepted "+GenConstruct.CanPlaceBlueprintAt(bed,origin,Rot4.North,map).Reason);
        var worker = map.mapPawns.FreeColonistsSpawned.First();
        var bp = GenConstruct.PlaceBlueprintForBuild(bed, origin, map, Rot4.North, Faction.OfPlayer, null);
        Check(bp.TryReplaceWithSolidThing(worker, out var created, out _) && created is Frame,"blueprint became a frame");
        var frame = (Frame)created;
        foreach (var cost in bed.costList)
        {
            var raw=ThingMaker.MakeThing(cost.thingDef);
            raw.stackCount=cost.count;
            Check(frame.ThingCountNeeded(cost.thingDef)==cost.count && frame.resourceContainer.TryAdd(raw),
                "frame accepts "+cost);
        }
        frame.CompleteConstruction(worker);
        Check(origin.GetTerrain(map)==bed && frame.Destroyed,"construction complete");
        Check(CanBuild(C(1)), "adjacent substrate allowed");
        map.terrainGrid.SetTerrain(C(1),bed);
        map.terrainGrid.SetTerrain(C(2),bed);
        var rock = DefDatabase<TerrainDef>.GetNamed("Granite_RoughHewn");
        map.roofGrid.SetRoof(C(3),RoofDefOf.RoofRockThick);
        map.terrainGrid.SetTerrain(C(3),rock);
        Check(CanBuild(C(3)), "mined stone under mountain accepted");
        map.terrainGrid.SetTerrain(C(3),bed);
        map.terrainGrid.RemoveTopLayer(C(3),false);
        Check(C(3).GetTerrain(map)==rock, "removal restores rock");
        map.terrainGrid.SetTerrain(C(3),gravel);
        Zone_Growing Zone(IntVec3 c)
        {
            var zone = new Zone_Growing(map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            zone.AddCell(c);
            return zone;
        }
        bool Can(ThingDef d, Zone_Growing z)=>PlantUtility.CanSowOnGrower(d,z);
        var mixed = Zone(origin);
        var plain = Zone(C(-2));
        var vanilla = Zone(C(3));
        Check(mixed.PlantDefToGrow==button && Can(button,mixed) && Can(nutri,mixed) && !Can(potato,mixed), "new bed default and menu");
        Check(clusters.All(d=>Can(d,mixed) && Can(d,vanilla) && !Can(d,plain)), "cave menu on both beds only");
        Check(Can(potato,plain) && Can(button,plain) && Can(potato,vanilla), "unchanged regular soil and gravel crops");
        Find.Selector.ClearSelection();
        Find.Selector.Select(mixed,playSound:false);
        var browser=Activator.CreateInstance(AccessTools.TypeByName("NicePlantsMenu.Dialog_PlantBrowser"));
        var list=(System.Collections.IEnumerable)AccessTools.Field(browser.GetType(),"plantsAvailable").GetValue(browser);
        var crops=list.Cast<object>().Select(r=>(ThingDef)AccessTools.Field(r.GetType(),"plant").GetValue(r)).ToList();
        Check(clusters.All(d=>crops.Contains(d)) && crops.Contains(button) && crops.Contains(nutri) && !crops.Contains(potato),
            "Nice Plants Menu "+string.Join(",",crops.Select(d=>d.defName)));
        Find.Selector.ClearSelection();
        Check(new Designator_ZoneAdd_Growing().CanDesignateCell(C(1)).Accepted,"growing zone on bed");
        mixed.SetPlantDefToGrow(potato);
        Check(!potato.CanNowPlantAt(origin,map), "no potato bypass");
        mixed.SetPlantDefToGrow(glow);
        mixed.AddCell(C(-1));
        Check(glow.CanNowPlantAt(origin,map) && !glow.CanNowPlantAt(C(-1),map),"mixed cells guarded");
        map.roofGrid.SetRoof(origin,null);
        Check(!glow.CanNowPlantAt(origin,map), "roof removed blocks sowing");
        map.roofGrid.SetRoof(origin,RoofDefOf.RoofConstructed);
        CheckSeedJob(map,mixed,origin,C(-1),glow);
        Plant Spawn(ThingDef d, IntVec3 c)
        {
            var plant=(Plant)GenSpawn.Spawn(d,c,map);
            plant.sown=true;
            plant.Growth=0.15f;
            return plant;
        }
        var normal=Spawn(button,C(-2));
        map.terrainGrid.SetTerrain(C(0,1),bed);
        var cultivated=Spawn(button,C(0,1));
        Check(cultivated.GrowthRateFactor_Light==1 && normal.GrowthRateFactor_Light==0,"button darkness benefit only on substrate");
        Check(cultivated.GrowthRate>0 && !cultivated.Dying, "button can grow in the dark");
        vanilla.SetPlantDefToGrow(glow);
        var traditional=(ClusterPlant)Spawn(glow,C(3));
        Check(traditional.isOnCavePlantGrower && traditional.isGrowingNow && !traditional.Dying,"cluster grows on ideology gravel");
        var wild=(ClusterPlant)Spawn(glow,C(-1));
        wild.sown=false;
        Check(!wild.isOnCavePlantGrower && wild.Dying, "no growth loophole on plain soil");
        wild.Destroy();
        for(int i=0;i<clusters.Length;i++)
        {
            var d=clusters[i];
            var cell=C(i);
            var zone=i==0?mixed:Zone(cell);
            zone.SetPlantDefToGrow(d);
            Check(d.CanNowPlantAt(cell,map), "adjacent crop ready "+d.defName);
            var p=(ClusterPlant)Spawn(d,cell);
            p.sown=false;
            Check(p.isOnCavePlantGrower && !p.Dying && p.isGrowingNow && !p.sown,
                "existing mushroom supported on bed "+d.defName);
            p.sown=true;
            Check(!p.Dying && p.isGrowingNow && Math.Abs(p.fertilityGrowthRateFactor-0.8f)<0.001f,
                "growth "+d.defName+" rate "+p.GrowthRate+" factor "+p.fertilityGrowthRateFactor);
            for(int j=0;j<1800 && !p.Destroyed && p.Growth<1f;j++) p.TickLong();
            Check(!p.Destroyed && p.CanYieldNow() && p.YieldNow()>0 && !p.Dying, "mature "+d.defName+" "+d.plant.harvestedThingDef);
        }
        GameDataSaveLoader.SaveGame("After");
    }
}
