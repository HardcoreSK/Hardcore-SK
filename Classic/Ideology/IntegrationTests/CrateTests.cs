using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace LocalLab;

internal static class CrateTests
{
    private static ThingDef Box => ThingDef.Named("JDS_Wooden_Crate_B");
    private static ThingDef Boards => ThingDef.Named("WoodPlank");

    private static string Graphics(Thing t)
    {
        var renderer = AccessTools.Property(t.GetType(), "Renderer")?.GetValue(t);
        if (renderer == null) return "-";
        var variation = AccessTools.Property(renderer.GetType(),"CurrentGraphicVariation")?.GetValue(renderer) as Def;
        return (variation?.defName ?? "none") + "/base=" + AccessTools.Property(renderer.GetType(),"VisibleBaseGraphic")?.GetValue(renderer);
    }

    private static void Inspect(Thing t, string stage)
    {
        var layer = new SectionLayer_ThingsGeneral(t.Map.mapDrawer.SectionAt(t.Position));
        try
        {
            t.Print(layer);
            var mat = t.Graphic.MatAt(t.Rotation, t);
            Test.S($"crate {stage} {t.def.defName} at {t.Position} rot={t.Rotation.AsInt} hp={t.HitPoints} drawer={t.def.drawerType} dontPrint={t.def.dontPrint} asf={Graphics(t)} tex={mat.mainTexture?.name} shader={mat.shader?.name} color={t.DrawColor}");
            foreach (var m in layer.subMeshes)
                Test.S($"mesh {m.material.mainTexture?.name} {m.material.shader?.name} v={m.verts.Count} triangles={m.tris.Count} pos={m.verts.FirstOrDefault()} color={m.colors.FirstOrDefault()} uv={m.uvs.FirstOrDefault()}");
            int count = layer.subMeshes.Sum(m => m.verts.Count);
            Test.Check(count >= 4 && mat.mainTexture != null && mat.mainTexture != BaseContent.BadTex &&
                layer.subMeshes.Any(m => m.tris.Count >= 6 && m.material.mainTexture != null),
                $"{stage} {t.def.defName} rot={t.Rotation.AsInt} vertices={count}");
            if (count == 0)
            {
                t.Graphic.Print(layer, t, 0f);
                Test.S("direct graphic vertices=" + layer.subMeshes.Sum(m => m.verts.Count));
            }
        }
        finally { layer.Dispose(); }
    }

    // VanillaOptimizations invokes storage filter callbacks after one second.
    // Let them run on the original map before closing the laboratory process.
    private static readonly System.Diagnostics.Stopwatch filters = new();
    internal static bool FiltersSettled => filters.ElapsedMilliseconds >= 1600;

    internal static void Prepare(Map map)
    {
        var p = map.mapPawns.FreeColonistsSpawned.First();
        var open = CellRect.CenteredOn(p.Position, 25).Cells
            .Where(x => x.InBounds(map) && x.Standable(map) && !x.Fogged(map)
                && x.GetSlotGroup(map) == null && !x.GetThingList(map).Any(t =>
                    t.def.category == ThingCategory.Item || t is Building || t is Pawn))
            .OrderBy(x => x.DistanceToSquared(p.Position)).ToList();
        var spots = open.Select(x => Enumerable.Range(0,5).Select(i => x + new IntVec3(i * 2,0,0)).ToList())
            .First(row => row.All(cell => open.Contains(cell) && !cell.GetThingList(map).Any()));
        for (int i = 0; i < 5; i++)
        {
            var def = i == 4 ? ThingDef.Named("JDS_Wooden_Crate") : Box;
            var t = ThingMaker.MakeThing(def, Boards);
            t.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(t, spots[i], map, i == 4 ? Rot4.South : new Rot4(i));
            Test.Check(t.MaxHitPoints == 63 && t.def.building.maxItemsInCell == 10, "plank box 63 HP and 10 stacks");
            if (i < 4)
            {
                var store = ((Building_Storage)t).GetStoreSettings();
                store.filter.SetAllow(ThingDefOf.Silver, true);
                if (i % 2 == 1) Fill(t);
            }
        }
        filters.Restart();
    }

    private static void Fill(Thing t)
    {
        var silver = ThingMaker.MakeThing(ThingDefOf.Silver);
        silver.stackCount = 11;
        GenSpawn.Spawn(silver, t.Position, t.Map);
    }

    internal static void Run(Map map)
    {
        Reload(map);
        Inspect(map.listerThings.ThingsOfDef(ThingDef.Named("JDS_Wooden_Crate")).Single(), "control A");
        foreach (var t in map.listerThings.ThingsOfDef(Box))
        {
            Test.Check(t.HitPoints == 63 && t.def.building.maxItemsInCell == 10 &&
                ((Building_Storage)t).GetStoreSettings().filter.Allows(ThingDefOf.Silver), "original crate and filter");
            t.Position.GetFirstThing(map, ThingDefOf.Silver)?.Destroy();
            Inspect(t, "empty");
            Fill(t);
            Inspect(t, "filled");
            if (t.Rotation.AsInt % 2 == 0)
            {
                t.Position.GetFirstThing(map, ThingDefOf.Silver).Destroy();
                Inspect(t, "emptied");
            }
        }
    }

    internal static void Reload(Map map)
    {
        var crates = map.listerThings.ThingsOfDef(Box);
        Test.Check(crates.Count == 4, "four boxes persisted");
        foreach (var t in crates)
        {
            int stored = t.Position.GetThingList(map).Where(x => x.def == ThingDefOf.Silver).Sum(x => x.stackCount);
            Test.Check(stored == (t.Rotation.AsInt % 2 == 0 ? 0 : 11), "inventory on reload " + stored);
            Inspect(t, "reload");
        }
    }

    // Camera+ remaps the normal zoom range. Frame the row by the actual camera size.
    internal static void Frame(Map map)
    {
        var target = map.listerThings.ThingsOfDef(Box).First(t => t.Rotation == Rot4.South);
        float low = 11, high = 55;
        for (int i = 0; i < 10; ++i)
        {
            float zoom = (low + high) / 2;
            Find.CameraDriver.SetRootPosAndSize(target.Position.ToVector3Shifted(), zoom);
            if (Find.Camera.orthographicSize < 4.65f) low = zoom;
            else high = zoom;
        }
    }

    internal static void VerifySection(Map map)
    {
        var camera = Find.CameraDriver;
        Test.S($"camera {camera.MapPosition} root={camera.RootSize} size={Find.Camera.orthographicSize} rect={camera.CurrentViewRect}");
        foreach (var t in map.listerThings.ThingsOfDef(Box))
        {
            var section = map.mapDrawer.SectionAt(t.Position);
            var layer = section.GetLayer(typeof(SectionLayer_ThingsGeneral));
            var single = new SectionLayer_ThingsGeneral(section);
            try
            {
                // Compare with the real printed quad, including Printer_Plane's
                // altitude bias on the upper edge and the exact atlas coordinates.
                t.Print(single);
                var box = single.subMeshes.First(m => m.material.mainTexture.name.Contains("Building"));
                bool matchingQuad = box.verts.Count == 4 && layer.subMeshes.Any(m => m.finalized &&
                    !m.disabled && m.material == box.material && Enumerable.Range(0,4).All(i =>
                    {
                        int index = m.verts.IndexOf(box.verts[i]);
                        return index >= 0 && m.uvs[index] == box.uvs[i];
                    }));
                Test.Check(matchingQuad, "four crate corners in map section " + t.Position);
            }
            finally { single.Dispose(); }
        }
    }

    internal static void Audit(Map map)
    {
        int checkedDefs = 0;
        var center = map.Center;
        var cells = CellRect.CenteredOn(center, 55).Cells.Where(x => x.InBounds(map) &&
            x.Standable(map) && !x.Fogged(map) && !x.GetThingList(map).Any() &&
            x.GetSlotGroup(map) == null).ToHashSet();
        foreach (var def in DefDatabase<ThingDef>.AllDefs.Where(d =>
            d.modContentPack?.PackageId?.ToLowerInvariant() == "jangodsoul.simplestorage" &&
            d.thingClass?.FullName == "AdaptiveStorage.ThingClass" && d != Box))
        {
            try
            {
                var cell = cells.First(x => GenAdj.OccupiedRect(x, Rot4.South, def.size).Cells.All(y => cells.Contains(y)));
                var t = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
                t.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(t, cell, map, Rot4.South);
                try
                {
                    Inspect(t, "audit");
                    checkedDefs++;
                }
                finally { t.Destroy(); }
            }
            catch (Exception ex) { Test.S("FAIL " + def.defName + " " + ex); }
        }
        Test.Check(checkedDefs >= 75, $"other storage definitions checked {checkedDefs}");
    }
}
