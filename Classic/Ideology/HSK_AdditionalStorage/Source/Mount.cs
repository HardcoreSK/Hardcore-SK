using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskAdditionalStorage;

[StaticConstructorOnStartup]
internal static class Mount
{
    static Mount()
    {
        var harmony = new Harmony("hsk.local.additionalstorage");
        MountedStore.Install(harmony);
        // HSK can package the contents before ASF starts removing the unit.
        // Take them out before either path can change their storage index.
        harmony.Patch(AccessTools.Method(typeof(MinifyUtility), nameof(MinifyUtility.MakeMinified)),
            prefix: new HarmonyMethod(typeof(Mount), nameof(BeforePacking)) { priority = Priority.First });
        harmony.Patch(AccessTools.Method("AdaptiveStorage.ThingClass:OnDeSpawn"),
            prefix: new HarmonyMethod(typeof(Mount), nameof(BeforeStorageRemoval)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(Building), nameof(Building.DeSpawn)),
            prefix: new HarmonyMethod(typeof(Mount), nameof(BeforeRemoval)),
            postfix: new HarmonyMethod(typeof(Mount), nameof(AfterRemoval)));
    }

    internal static bool IsUnit(ThingDef def) =>
        def?.defName is "HSK_WallCabinet" or "sbz_SingleWallFridge" or "sbz_DoubleWallFridge";

    internal static Building_Storage At(IntVec3 cell, Map map) =>
        map?.haulDestinationManager != null && cell.InBounds(map) &&
        map.haulDestinationManager.SlotGroupParentAt(cell) is Building_Storage s && IsUnit(s.def) ? s : null;

    private static void BeforePacking(Thing __0)
    {
        if (__0 is Building_Storage unit) BeforeStorageRemoval(unit);
    }

    private static void BeforeStorageRemoval(Building_Storage __instance)
    {
        if (IsUnit(__instance.def) && __instance.Spawned) Unload(__instance, __instance.Map);
    }

    // Capture attachments while the wall is still in the grid.
    private static void BeforeRemoval(Building __instance, out List<Thing> __state)
    {
        __state = null;
        var map = __instance.Map;
        if (map == null || !__instance.def.IsWall) return;
        foreach (var c in __instance.OccupiedRect())
        {
            var things = c.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
            {
                var t = things[i];
                if (!IsUnit(GenConstruct.BuiltDefOf(t.def) as ThingDef)) continue;
                __state ??= new List<Thing>();
                if (!__state.Contains(t)) __state.Add(t);
            }
        }
    }

    // Only the loss of an actual wall triggers this. Older wall-less fixtures
    // already present in a save remain usable until the player removes them.
    private static void AfterRemoval(List<Thing> __state)
    {
        if (__state == null) return;
        foreach (var t in __state)
        {
            if (!t.Spawned) continue;
            if (t is Blueprint or Frame) t.Destroy(DestroyMode.Cancel);
            else if (t.def.Minifiable) t.Uninstall();
            else t.Destroy(DestroyMode.Deconstruct);
        }
    }

    private static void Unload(Building unit, Map map)
    {
        var rect = unit.OccupiedRect();
        bool Clear(IntVec3 c) => c.InBounds(map) && !rect.Contains(c) &&
            c.Standable(map) && !c.Fogged(map) && c.GetFirstItem(map) == null &&
            c.GetSlotGroup(map) == null && !c.ContainsStaticFire(map);
        foreach (var c in rect)
        {
            foreach (var t in c.GetThingList(map).Where(t => t.def.category == ThingCategory.Item).ToList())
            {
                // Pick an empty nearby cell first so the same stack, its
                // ingredients and its rot progress survive removal intact.
                var spot = GenRadial.RadialCellsAround(c, 9f, false).FirstOrDefault(Clear, IntVec3.Invalid);
                if (!spot.IsValid)
                    spot = map.AllCells.Where(x => !rect.Contains(x) && x.Standable(map) && !x.Fogged(map) &&
                        x.GetFirstItem(map) == null && !x.ContainsStaticFire(map) &&
                        (x.GetSlotGroup(map) == null || x.GetSlotGroup(map).Settings.AllowedToAccept(t)))
                        .OrderBy(x => x.DistanceToSquared(c)).FirstOrDefault(IntVec3.Invalid);
                if (!spot.IsValid) continue;
                t.DeSpawn();
                GenSpawn.Spawn(t, spot, map, t.Rotation);
            }
        }
    }
}

public sealed class MountPlacement : PlaceWorker
{
    public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot,
        Map map, Thing thingToIgnore = null, Thing thing = null)
    {
        var rect = GenAdj.OccupiedRect(loc, rot, checkingDef.Size);
        foreach (var c in rect)
        {
            if (!c.InBounds(map) || c.GetEdifice(map)?.def.IsWall != true)
                return "HSKMount_NeedWall".Translate();
            foreach (var t in c.GetThingList(map))
            {
                if (t == thingToIgnore || t == thing) continue;
                if (GenConstruct.BuiltDefOf(t.def) is ThingDef other &&
                    (Mount.IsUnit(other) || other.HasModExtension<SK.WallAttachmentExtension>()))
                    return "HSKMount_InUse".Translate();
            }
            var facing = rot.FacingCell;
            if (!Free(c + facing) || !Free(c - facing))
                return "HSKMount_NoAccess".Translate();
        }
        return AcceptanceReport.WasAccepted;

        bool Free(IntVec3 c) => c.InBounds(map) && c.Walkable(map);
    }
}
