using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskAdditionalStorage;

internal static class MountedStore
{
    private static readonly ConditionalWeakTable<Map, HashSet<IntVec3>> LoadingCells = new();

    internal static void Install(Harmony harmony)
    {
        harmony.Patch(AccessTools.Method(typeof(GridsUtility), nameof(GridsUtility.GetMaxItemsAllowedInCell)),
            transpiler: Patch(nameof(UseStorageCapacity)));
        harmony.Patch(AccessTools.Method(typeof(StoreUtility), "NoStorageBlockersIn"),
            transpiler: Patch(nameof(UseStorageSurface)));
        harmony.Patch(AccessTools.Method(typeof(GenPlace), nameof(GenPlace.HaulPlaceBlockerIn)),
            transpiler: Patch(nameof(UseStorageSurface)));

        harmony.Patch(AccessTools.Method(typeof(Map), nameof(Map.FinalizeLoading)),
            prefix: Patch(nameof(BeginLoad)), finalizer: Patch(nameof(EndLoad)));
        harmony.Patch(AccessTools.Method(typeof(GenSpawn), nameof(GenSpawn.SpawnBuildingAsPossible)),
            transpiler: Patch(nameof(KeepLoadedItems)));
        harmony.Patch(AccessTools.Method(typeof(GenSpawn), nameof(GenSpawn.WipeAndRefundExistingThings)),
            transpiler: Patch(nameof(KeepLoadedItems)));
    }

    private static HarmonyMethod Patch(string name) => new(typeof(MountedStore), name);

    // Keep the wall in the edifice grid. Only the capacity query needs the
    // other building, including its current ASF slot limit and quality.
    private static Building CapacitySource(IntVec3 cell, Map map)
    {
        Building building = cell.GetEdifice(map);
        if (building != null && !building.def.IsWall) return building;
        return Mount.At(cell, map) ?? building;
    }

    private static IEnumerable<CodeInstruction> UseStorageCapacity(IEnumerable<CodeInstruction> instructions)
    {
        var target = AccessTools.Method(typeof(GridsUtility), nameof(GridsUtility.GetEdifice));
        var replacement = AccessTools.Method(typeof(MountedStore), nameof(CapacitySource));
        bool found = false;
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(target))
            {
                instruction.operand = replacement;
                found = true;
            }
            yield return instruction;
        }
        if (!found) throw new MissingMethodException("GetMaxItemsAllowedInCell no longer reads GetEdifice");
    }

    // Leave all other blockers, item stacking, reservation and Kebab limits
    // intact. Never change the shared wall def, even temporarily.
    private static SurfaceType StorageSurface(ThingDef def, IntVec3 cell, Map map) =>
        def.IsWall && Mount.At(cell, map) != null ? SurfaceType.Item : def.surfaceType;

    private static IEnumerable<CodeInstruction> UseStorageSurface(IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        var surface = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.surfaceType));
        bool haul = original.DeclaringType == typeof(GenPlace);
        bool found = false;
        foreach (var instruction in instructions)
        {
            if (!instruction.LoadsField(surface))
            {
                yield return instruction;
                continue;
            }
            // Both methods read the surface on the iterated ThingDef.
            // HaulPlaceBlockerIn has an extra leading argument (haulThing).
            instruction.opcode = haul ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0;
            instruction.operand = null;
            yield return instruction;
            yield return new CodeInstruction(haul ? OpCodes.Ldarg_2 : OpCodes.Ldarg_1);
            yield return CodeInstruction.Call(typeof(MountedStore), nameof(StorageSurface));
            found = true;
        }
        if (!found) throw new MissingFieldException(original.Name + " no longer reads surfaceType");
    }

    // Map.FinalizeLoading spawns every item before any building. Slot groups
    // do not exist yet, and a 2x1 fridge loads after its two 1x1 walls.
    private static void BeginLoad(Map __instance, List<Thing> ___loadedFullThings)
    {
        if (___loadedFullThings == null) return;
        HashSet<IntVec3> cells = null;
        foreach (Thing thing in ___loadedFullThings)
        {
            if (!(thing is Building_Storage unit) || !Mount.IsUnit(unit.def)) continue;
            cells ??= new HashSet<IntVec3>();
            foreach (IntVec3 cell in unit.OccupiedRect()) cells.Add(cell);
        }
        if (cells != null) LoadingCells.Add(__instance, cells);
    }

    private static void EndLoad(Map __instance) => LoadingCells.Remove(__instance);

    private static bool WipesAt(BuildableDef incoming, BuildableDef existing, bool ignoreDestroyable,
        IntVec3 cell, Map map)
    {
        if (existing is ThingDef { category: ThingCategory.Item } &&
            incoming is ThingDef { IsWall: true } &&
            LoadingCells.TryGetValue(map, out var cells) && cells.Contains(cell))
            return false;
        return GenSpawn.SpawningWipes(incoming, existing, ignoreDestroyable);
    }

    // Limit this exception to the two load-time checks: the initial test
    // that would refund the wall, and the wipe that would eject its contents.
    private static IEnumerable<CodeInstruction> KeepLoadedItems(IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        var target = AccessTools.Method(typeof(GenSpawn), nameof(GenSpawn.SpawningWipes));
        bool spawn = original.Name == nameof(GenSpawn.SpawnBuildingAsPossible);
        bool found = false;
        foreach (var instruction in instructions)
        {
            if (!instruction.Calls(target))
            {
                yield return instruction;
                continue;
            }
            instruction.opcode = OpCodes.Ldarg_0;
            instruction.operand = null;
            yield return instruction;
            if (spawn)
                yield return new CodeInstruction(OpCodes.Callvirt,
                    AccessTools.PropertyGetter(typeof(Thing), nameof(Thing.Position)));
            yield return new CodeInstruction(spawn ? OpCodes.Ldarg_1 : OpCodes.Ldarg_3);
            yield return CodeInstruction.Call(typeof(MountedStore), nameof(WipesAt));
            found = true;
        }
        if (!found) throw new MissingMethodException(original.Name + " no longer calls SpawningWipes");
    }
}
