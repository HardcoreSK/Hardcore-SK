using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskOreFaces;

// Only change the map mesh. The live Thing, its graphic for inspect windows,
// the spawn weights, mining code and the saved map all belong to HSK/Minerals.
[StaticConstructorOnStartup]
internal static class OreFaces
{
    private static readonly Dictionary<ThingDef, Family> Families = new();
    private static bool enabled;

    static OreFaces()
    {
        if (!ModsConfig.IsActive("zacharyfoster.minerals")) return;
        var type = AccessTools.TypeByName("Minerals.MineralsMain");
        var settings = type?.GetField("Settings", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        var mineral = AccessTools.TypeByName("Minerals.StaticMineral");
        if (settings == null || mineral == null) return;
        enabled = Read<bool>(settings, "replaceWallsSetting");

        foreach (var id in new[] {
            "Steel", "Silver", "Gold", "Uranium", "Jade", "Nitre", "Coal", "Tin",
            "Copper", "Aluminium", "Titanium", "Tungsten", "Nickel", "Lead",
            "Glowstone", "Salt", "Coldstone", "Tech"
        })
        {
            var suffix = id == "Aluminium" ? "Aluminum" : id;
            var rock = DefDatabase<ThingDef>.GetNamedSilentFail("Mineable" + (id == "Tech" ? "ComponentsIndustrial" : id));
            var solid = DefDatabase<ThingDef>.GetNamedSilentFail("SolidOre" + suffix);
            var weathered = DefDatabase<ThingDef>.GetNamedSilentFail("WeatheredOre" + suffix);
            var hewn = DefDatabase<ThingDef>.GetNamedSilentFail("HewnOre" + id);
            if (rock == null || solid == null || weathered == null || hewn == null) continue;
            var family = new Family(rock, solid);
            if (family.Paths.Count == 0) continue;
            Families[rock] = Families[solid] = Families[weathered] = Families[hewn] = family;
        }
        if (Families.Count == 0) return;

        var harmony = new Harmony("hsk.compatibility.orefaces");
        HarmonyMethod Hook(string name) => new(typeof(OreFaces), name);
        // StaticMineral prints loose rocks directly, but delegates linked rocks to Thing.
        // Intercept only the branch that would actually print each face.
        harmony.Patch(AccessTools.Method(mineral, "Print"), prefix: Hook(nameof(MineralPrint)));
        harmony.Patch(AccessTools.Method(typeof(Thing), nameof(Thing.Print)), prefix: Hook(nameof(ThingPrint)));
        harmony.Patch(AccessTools.Method(typeof(Graphic_Linked), nameof(Graphic_Linked.ShouldLinkWith)),
            prefix: Hook(nameof(Link)));
        harmony.Patch(AccessTools.Method(settings.GetType(), "DoWindowContents"), postfix: Hook(nameof(SettingsChanged)));
        harmony.Patch(AccessTools.Method(typeof(EdificeGrid), "Register"), postfix: Hook(nameof(EdificeChanged)));
        harmony.Patch(AccessTools.Method(typeof(EdificeGrid), "DeRegister"), postfix: Hook(nameof(EdificeChanged)));
        harmony.Patch(AccessTools.Method(typeof(RoofGrid), "SetRoof"), postfix: Hook(nameof(RoofChanged)));
    }

    private static T Read<T>(object source, string name) =>
        (T)AccessTools.Field(source.GetType(), name).GetValue(source);

    private static void SettingsChanged(bool ___replaceWallsSetting)
    {
        if (enabled == ___replaceWallsSetting) return;
        enabled = ___replaceWallsSetting;
        if (Current.Game == null) return;
        foreach (var map in Find.Maps)
            map.mapDrawer?.WholeMapChanged(MapMeshFlagDefOf.Things);
    }

    // Same one-cell neighbourhood (including diagonals) as SolidRock.IsNearPassable.
    private static bool Exposed(IntVec3 at, Map map)
    {
        if (!at.Roofed(map)) return true;
        foreach (var delta in GenAdj.AdjacentCells)
        {
            var c = at + delta;
            if (c.InBounds(map) && !c.Impassable(map)) return true;
        }
        return false;
    }

    private static bool MineralPrint(Thing __instance, SectionLayer __0)
    {
        if (enabled || !__instance.Spawned || !Families.TryGetValue(__instance.def, out var family)) return true;
        family.Rock.graphicData.Graphic.Print(__0, __instance, 0f);
        return false;
    }

    private static bool ThingPrint(Thing __instance, SectionLayer __0)
    {
        if (!enabled || !Families.TryGetValue(__instance.def, out var family) || !__instance.Spawned ||
            !Exposed(__instance.Position, __instance.Map)) return true;
        family.Print(__instance, __0);
        return false;
    }

    // Weathered/Solid don't register as rock in LinkGrid. Connect both sides
    // of the seam during drawing without changing the map's actual link flags.
    private static bool Link(IntVec3 __0, Thing __1, ref bool __result)
    {
        if (__1 == null || !__1.Spawned) return true;
        var map = __1.Map;
        if (enabled)
        {
            // A linked neighbour would otherwise print its corner over the crest
            // of a newly exposed vein. Loose rocks already have no link flags.
            if (__1.def.graphicData == null || (__1.def.graphicData.linkFlags & (LinkFlags.Rock | LinkFlags.Wall)) == 0 ||
                !__0.InBounds(map) || __0.GetEdifice(map) is not Building b || !b.def.CanAffectLinker ||
                !Families.ContainsKey(b.def) || !Exposed(__0, map)) return true;
            __result = false;
            return false;
        }
        if (Families.TryGetValue(__1.def, out var family))
        {
            var flags = family.Rock.graphicData.linkFlags;
            __result = !__0.InBounds(map) ? (flags & LinkFlags.MapEdge) != 0 :
                (map.linkGrid.LinkFlagsAt(__0) & flags) != 0 || IsOre(__0, map);
            return false;
        }
        if (__1.def.graphicData == null || (__1.def.graphicData.linkFlags & LinkFlags.Rock) == 0 ||
            !__0.InBounds(map) || !IsOre(__0, map))
            return true;
        __result = true;
        return false;
    }

    private static bool IsOre(IntVec3 at, Map map) =>
        at.GetEdifice(map) is Building b && Families.ContainsKey(b.def);

    private static void RoofChanged(IntVec3 __0, Map ___map)
    {
        if (enabled && Current.ProgramState == ProgramState.Playing && IsOre(__0, ___map))
            ___map.mapDrawer?.MapMeshDirty(__0, MapMeshFlagDefOf.Things, true, false);
    }

    private static void EdificeChanged(Building __0, Map ___map)
    {
        if (Current.ProgramState != ProgramState.Playing || __0.def.passability != Traversability.Impassable ||
            ___map.mapDrawer == null) return;
        // A newly exposed ore and the walls touching it may be in different sections.
        // With the option off, vanilla already invalidates neighbours of linked walls.
        if (!enabled)
        {
            if (!__0.def.CanAffectLinker && Families.ContainsKey(__0.def))
                ___map.mapDrawer.MapMeshDirty(__0.Position, MapMeshFlagDefOf.Things, true, false);
            return;
        }
        foreach (var c in __0.OccupiedRect())
        foreach (var delta in GenAdj.AdjacentCells)
        {
            var at = c + delta;
            if (at.InBounds(___map) && IsOre(at, ___map))
                ___map.mapDrawer.MapMeshDirty(at, MapMeshFlagDefOf.Things, true, false);
        }
    }

    private sealed class Family
    {
        internal readonly ThingDef Rock;
        internal readonly List<string> Paths;
        private readonly GraphicData graphic;
        private readonly bool terrainColor, snow;
        private readonly FloatRange sizes;
        private readonly float offset, bias, snowThreshold;

        internal Family(ThingDef rock, ThingDef solid)
        {
            Rock = rock;
            graphic = solid.graphicData;
            // Minerals knows about missing texture letters, masks and winter variants.
            Paths = (List<string>)AccessTools.Method(solid.GetType(), "getTexturePaths").Invoke(solid, null);
            terrainColor = Read<bool>(solid, "coloredByTerrain");
            snow = Read<bool>(solid, "hasSnowyTextures");
            snowThreshold = Read<float>(solid, "snowTextureThreshold");
            sizes = Read<FloatRange>(solid, "visualSizeRange");
            offset = Read<float>(solid, "verticalOffset");
            bias = Read<float>(solid, "topVerticesAltitudeBias");
        }

        internal void Print(Thing ore, SectionLayer layer)
        {
            var at = ore.Position;
            var map = ore.Map;
            // Stable across save/load and mesh redraws, independent of the gameplay RNG.
            uint hash = unchecked((uint)Gen.HashCombineInt(at.GetHashCode(), Rock.shortHash) * 2654435761u);
            hash ^= hash >> 16;
            var path = Paths[(int)(hash % Paths.Count)];
            if (snow && !at.Roofed(map) && SnowDepth(at, map) > snowThreshold) path += "_s";
            var color = graphic.color;
            if (terrainColor && at.GetTerrain(map)?.graphic is Graphic terrain && terrain.Color != Color.white)
                color = terrain.Color;
            var mat = GraphicDatabase.Get<Graphic_Single>(path, graphic.shaderType.Shader,
                Vector2.one, color, graphic.colorTwo).MatSingle;
            float size = Mathf.Lerp(sizes.min, sizes.max, (hash >> 16) / 65535f);
            var pos = ore.DrawPos;
            pos.z += offset;
            Printer_Plane.PrintPlane(layer, pos, new Vector2(size, size), mat, 0f, (hash & 256) != 0,
                null, null, bias * size);
        }

        private static float SnowDepth(IntVec3 at, Map map)
        {
            int n = 0;
            float total = 0f;
            foreach (var delta in GenAdj.AdjacentCells)
            {
                var c = at + delta;
                if (!c.InBounds(map) || c.Impassable(map)) continue;
                total += c.GetSnowDepth(map);
                n++;
            }
            return n == 0 ? 0f : total / n;
        }
    }
}
