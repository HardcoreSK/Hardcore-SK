using System;
using HarmonyLib;
using RimWorld;
using SK;
using Verse;

namespace HskLocal;

public sealed class PlaceWorker_FungalSubstrate : PlaceWorker
{
    public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot,
        Map map, Thing thingToIgnore = null, Thing thing = null)
    {
        if (!loc.Roofed(map)) return "HSK_FungalRoof".Translate();
        var ground = loc.GetTerrain(map);
        if (ground.layerable || ground.IsWater || (ground.IsFloor && !ground.IsRock))
            return "HSK_FungalGround".Translate();
        return true;
    }
}

[StaticConstructorOnStartup]
internal static class FungalBeds
{
    private static readonly TerrainDef Bed = DefDatabase<TerrainDef>.GetNamed("HSK_FungalSubstrate");
    private static readonly TerrainDef Gravel = DefDatabase<TerrainDef>.GetNamedSilentFail("FungalGravel");
    private static readonly ThingDef Button = ThingDef.Named("Plant_Mushroom");
    private static readonly ThingDef Nutri = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_Nutrifungus");
    private static readonly ThingDef Timber = ThingDef.Named("Plant_Timbershroom");
    private static readonly ThingDef Glow = ThingDef.Named("Glowstool");
    private static readonly ThingDef Gleam = ThingDef.Named("Agarilux");
    private static readonly ThingDef Shimmer = ThingDef.Named("Bryolux");

    static FungalBeds()
    {
        var h = new Harmony("hsk.custom.fungalbeds");
        void After(System.Reflection.MethodInfo method, string patch) =>
            h.Patch(method, postfix: new HarmonyMethod(typeof(FungalBeds), patch));
        After(AccessTools.DeclaredMethod(typeof(PlantUtility), nameof(PlantUtility.CanSowOnGrower)), nameof(Menu));
        After(AccessTools.DeclaredMethod(typeof(Zone_Growing), nameof(Zone_Growing.AddCell)), nameof(DefaultCrop));
        // Both CanNowPlantAt and SeedsPlease's follow-up sowing use this overload.
        After(AccessTools.DeclaredMethod(typeof(PlantUtility), nameof(PlantUtility.CanEverPlantAt),
            new[] {typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(bool), typeof(bool)}), nameof(CheckCell));
        After(AccessTools.DeclaredPropertyGetter(typeof(ClusterPlant), nameof(ClusterPlant.isOnCavePlantGrower)), nameof(Grower));
        After(AccessTools.DeclaredPropertyGetter(typeof(ClusterPlant), nameof(ClusterPlant.fertilityGrowthRateFactor)), nameof(Fertility));
        After(AccessTools.DeclaredPropertyGetter(typeof(Plant), nameof(Plant.GrowthRateFactor_Light)), nameof(ButtonLight));
    }

    private static bool IsCluster(ThingDef crop) => crop == Glow || crop == Gleam || crop == Shimmer;
    private static bool IsBed(TerrainDef terrain) => terrain == Bed || (Gravel != null && terrain == Gravel);

    private static void DefaultCrop(Zone_Growing __instance, IntVec3 c, ref ThingDef ___plantDefToGrow)
    {
        // A new zone normally defaults to potatoes. Never change an existing order.
        if (___plantDefToGrow == null && __instance.Cells.Count == 1 && c.GetTerrain(__instance.Map) == Bed
            && Button.plant.sowResearchPrerequisites.TrueForAll(r => r.IsFinished))
            ___plantDefToGrow = Button;
    }

    private static bool TimberAllowed(Map map) =>
        !Timber.plant.mustBePermanentDarknessToSow || map.gameConditionManager.IsAlwaysDarkOutside;

    private static void Menu(ThingDef plantDef, object obj, ref bool __result)
    {
        if (obj is not Zone_Growing zone || zone.Map == null) return;
        if (IsCluster(plantDef) || plantDef == Timber)
        {
            // Do not add a global Ground tag. Nice Plants Menu and vanilla both use this check.
            if (plantDef == Timber && !TimberAllowed(zone.Map)) return;
            foreach (var cell in zone.Cells)
                if (IsBed(cell.GetTerrain(zone.Map)) && cell.Roofed(zone.Map))
                {
                    __result = PollutionUtility.CanPlantAt(plantDef, zone);
                    return;
                }
            return;
        }
        if (!__result || plantDef == Button || plantDef == Nutri) return;
        foreach (var cell in zone.Cells)
            if (cell.GetTerrain(zone.Map) != Bed) return;
        __result = false;
    }

    private static void CheckCell(ThingDef plantDef, IntVec3 c, Map map, ref bool __result)
    {
        // A zone can be enlarged, resurfaced, or mixed. Validate the actual sowing
        // cell without touching natural spawns, hydroponics or existing basins.
        if (!__result || c.GetZone(map) is not Zone_Growing zone || zone.GetPlantDefToGrow() != plantDef
            || c.GetEdifice(map) is Building_PlantGrower) return;
        var ground = c.GetTerrain(map);
        if (IsCluster(plantDef) || plantDef == Timber)
        {
            __result = IsBed(ground) && c.Roofed(map) && (plantDef != Timber || TimberAllowed(map))
                && map.glowGrid.GroundGlowAt(c, ignoreCavePlants: true) <= 0f;
        }
        else if (ground == Bed)
        {
            __result = c.Roofed(map) && (plantDef == Button ||
                (plantDef == Nutri && map.glowGrid.GroundGlowAt(c, ignoreCavePlants: true) <= 0f));
        }
    }

    private static bool OnBed(ClusterPlant plant, out TerrainDef ground)
    {
        ground = null;
        // Completing a bed over a wild cave mushroom replaces its rough rock.
        // The new terrain supports that plant too. Preserve its cluster and sown flag.
        if (!plant.Spawned || !IsCluster(plant.def)) return false;
        ground = plant.Position.GetTerrain(plant.Map);
        return IsBed(ground) && plant.Position.Roofed(plant.Map) &&
            plant.Position.GetEdifice(plant.Map) is not Building_PlantGrower;
    }

    private static void Grower(ClusterPlant __instance, ref bool __result)
    {
        // SK otherwise requires a live wild cluster root and adjacent natural rock.
        if (!__result && OnBed(__instance, out _)) __result = true;
    }

    private static void Fertility(ClusterPlant __instance, ref float __result)
    {
        // SK uses a fixed 1.0 on cave rock and in basins. Only beds use soil sensitivity.
        if (OnBed(__instance, out var ground))
            __result = PlantUtility.GrowthRateFactorFor_Fertility(__instance.def, ground.fertility);
    }

    private static void ButtonLight(Plant __instance, ref float __result)
    {
        if (__instance.def == Button && __instance.sown && __instance.Spawned
            && __instance.Position.GetTerrain(__instance.Map) == Bed && __instance.Position.Roofed(__instance.Map)
            && __instance.Position.GetEdifice(__instance.Map) is not Building_PlantGrower)
            __result = 1f;
    }
}
