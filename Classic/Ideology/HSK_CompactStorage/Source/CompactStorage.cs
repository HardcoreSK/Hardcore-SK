using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdaptiveStorage;
using AdaptiveStorage.PrintDatas;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLocal;

public sealed class CompactStorageDef : Def
{
    public int iconsPerCell = 4;
    public float singleSize = 0.76f;
    public float gridSize = 0.40f;
    public bool simpleStorage = true;
    public List<string> profiles = new();
}

[StaticConstructorOnStartup]
internal static class CompactStorage
{
    private static readonly CompactStorageDef Settings;
    private static readonly HashSet<string> Profiles;
    private static readonly ConditionalWeakTable<Thing, Marker> Markers = new();
    private static readonly ConditionalWeakTable<StorageRenderer, Dictionary<IntVec3, Marker>> ClosedCells = new();

    static CompactStorage()
    {
        Settings = DefDatabase<CompactStorageDef>.GetNamed("HSKLocal_CompactStorage");
        Profiles = new HashSet<string>(Settings.profiles);
        var print = AccessTools.DeclaredMethod(typeof(StorageRenderer), "PrintItems");
        if (print == null || print.GetParameters().Length == 0 ||
            print.GetParameters()[0].ParameterType != typeof(List<PrintData>))
        {
            Log.Warning("[HSK Compact Storage] ASF PrintItems changed. Keeping the original layout.");
            return;
        }
        var harmony = new Harmony("hsk.custom.compactstorage");
        harmony.Patch(print,
            prefix: new HarmonyMethod(typeof(CompactStorage), nameof(PrepareIcons)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(StorageRenderer), "SetPrintDataDirty"),
            postfix: new HarmonyMethod(typeof(CompactStorage), nameof(ClosedItem)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GenThing), "ItemCenterAt", new[] {typeof(Thing)}),
            postfix: new HarmonyMethod(typeof(CompactStorage), nameof(ItemCenter)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(SelectionDrawer), nameof(SelectionDrawer.DrawSelectionBracketFor)),
            prefix: new HarmonyMethod(typeof(CompactStorage), nameof(Bracket)));
        Log.Message("[HSK Compact Storage] Compact storage icons and selection enabled.");
    }

    private sealed class Icon
    {
        public OptimizedPrintData Data;
        public List<OptimizedPrintData> Others;
        public long Count;
        public int Order;
    }

    // Shared by stacks with the same visual. Do not retain a Thing, Map or
    // renderer here: a stack can leave storage and survive the building.
    private sealed class Marker
    {
        public IntVec3 Cell;
        public int BuildingId;
        public float X, Z, Size;
        public bool Closed;
        public int LastFrame = -1;
    }

    private static bool Supported(StorageRenderer renderer)
    {
        if (renderer == null || !renderer.Parent.Spawned) return false;
        string profile = renderer.CurrentGraphicVariation?.defName;
        return profile != null && (Profiles.Contains(profile) ||
            Settings.simpleStorage && profile.StartsWith("HSKLocal_JDS_", StringComparison.Ordinal));
    }

    // Crates with built-in artwork have no individual PrintData. ASF can
    // add stacks without ever rebuilding that mesh, so register on arrival.
    private static void ClosedItem(StorageRenderer __instance, Thing __0)
    {
        if (__instance.ShowContainedItems || !Supported(__instance) || !__0.Spawned ||
            __0.def.category != ThingCategory.Item || __0.def.size != IntVec2.One || __0 is Corpse ||
            !__instance.Parent.ContainsAndAllows(__0) || __instance.TryGetPrintDataOf(__0) != null) return;
        var cell = __0.Position;
        var cells = ClosedCells.GetOrCreateValue(__instance);
        if (!cells.TryGetValue(cell, out var marker))
        {
            cells[cell] = marker = new Marker {
                Cell = cell, BuildingId = __instance.Parent.thingIDNumber, Closed = true,
                X = cell.x + 0.5f, Z = cell.z + 0.5f, Size = 0.88f
            };
        }
        Markers.AddOrUpdate(__0, marker);
    }

    // Only the static item mesh is filtered. ASF retains all PrintData,
    // storage references, labels and dynamic drawings.
    private static void PrepareIcons(StorageRenderer __instance, ref List<PrintData> __0)
    {
        if (__0.Count == 0 || !__instance.ShowContainedItems || !Supported(__instance)) return;

        var cells = new Dictionary<IntVec3, List<Icon>>();
        var visible = new List<PrintData>(__0.Count);
        foreach (var data in __0)
        {
            Thing item = data.Thing;
            if (data is not OptimizedPrintData icon || item?.Spawned != true ||
                item.def.category != ThingCategory.Item || item.def.size.x != 1 || item.def.size.z != 1 ||
                !__instance.Parent.ContainsAndAllows(item))
            {
                visible.Add(data);
                continue;
            }

            var cell = item.Position;
            if (!cells.TryGetValue(cell, out var types)) cells[cell] = types = new List<Icon>(4);
            Icon match = null;
            foreach (var other in types)
            {
                var old = other.Data.Thing;
                if (old.def == item.def && old.Stuff == item.Stuff)
                {
                    match = other;
                    break;
                }
            }
            if (match == null)
                types.Add(new Icon { Data = icon, Count = item.stackCount, Order = item.def.index });
            else
            {
                match.Count += item.stackCount;
                if (item.stackCount > match.Data.Thing.stackCount) (match.Data, icon) = (icon, match.Data);
                (match.Others ??= new List<OptimizedPrintData>()).Add(icon);
            }
        }

        int limit = Math.Clamp(Settings.iconsPerCell, 1, 4);
        Vector3 origin = __instance.Parent.DrawPos;
        foreach (var pair in cells)
        {
            var types = pair.Value;
            float singleSize = Math.Clamp(Settings.singleSize, 0.1f, 0.88f);
            Marker At(float x, float z, float size) => new Marker {
                Cell = pair.Key, BuildingId = __instance.Parent.thingIDNumber, X = x, Z = z, Size = size
            };
            if (types.Count > limit)
            {
                types.Sort(CompareAmount);
                // Types outside the visible grid share a cell outline instead
                // of borrowing the icon of an unrelated visible resource.
                var cell = At(pair.Key.x + 0.5f, pair.Key.z + 0.5f, singleSize);
                for (int j = limit; j < types.Count; j++) Bind(types[j], cell, origin);
                types.RemoveRange(limit, types.Count - limit);
            }
            if (types.Count > 1) types.Sort(CompareType);
            for (int i = 0; i < types.Count; i++)
            {
                var data = types[i].Data;
                // Use occupied map cells, not the unrotated footprint of the building.
                float x = pair.Key.x + 0.5f, z = pair.Key.z + 0.5f;
                int count = types.Count;
                if (count > 1 && !(count == 3 && i == 2)) x += i % 2 == 0 ? -0.225f : 0.225f;
                if (count > 2) z += i < 2 ? 0.225f : -0.225f;
                float size = count == 1 ? singleSize : Math.Clamp(Settings.gridSize, 0.1f, 0.43f);
                Bind(types[i], At(x, z, size), origin);
                data.CombinedRotation = 0f;
                data.SetDrawScale(Vector2.one, new Vector2(size, size));
                data.DrawShadow = false;
                visible.Add(data);
            }
        }
        // Replace the argument to this one draw call, never the renderer's list.
        __0 = visible;
    }

    private static void Bind(Icon icon, Marker marker, Vector3 origin)
    {
        Align(icon.Data, marker, origin);
        if (icon.Others != null)
            foreach (var data in icon.Others) Align(data, marker, origin);
    }

    private static void Align(OptimizedPrintData data, Marker marker, Vector3 origin)
    {
        // ASF uses DrawOffset for selection but CombinedDrawOffset for meshes.
        // Keep their horizontal components identical, preserving both heights.
        var graphic = data.GraphicDrawOffset;
        if (graphic.x != 0f || graphic.z != 0f)
            data.GraphicDrawOffset = new Vector3(0f, graphic.y, 0f);
        var offset = data.DrawOffset;
        offset.x = marker.X - origin.x;
        offset.z = marker.Z - origin.z;
        data.DrawOffset = offset;
        Markers.AddOrUpdate(data.Thing, marker);
    }

    private static bool CurrentMarker(Thing item, out Marker marker)
    {
        if (!Markers.TryGetValue(item, out marker) || !item.Spawned || item.Position != marker.Cell) return false;
        var storage = AdaptiveStorage.Utility.ThingExtensions.StoringAdaptiveStorage(item);
        if (storage == null || storage.thingIDNumber != marker.BuildingId || !Supported(storage.Renderer)
            || !storage.ContainsAndAllows(item) || storage.Renderer.ShowContainedItems == marker.Closed) return false;
        var data = storage.Renderer.TryGetPrintDataOf(item);
        return marker.Closed ? data == null : data is OptimizedPrintData;
    }

    private static void ItemCenter(Thing __0, ref Vector3 __result)
    {
        if (!CurrentMarker(__0, out var marker)) return;
        __result.x = marker.X;
        __result.z = marker.Z;
    }

    // The vanilla 0.8 scale is too large for a 2x2 grid. Retain the game's
    // jump animation, materials and select times, scaling around the actual
    // icon. Selection and per-thing extra overlays stay entirely in RimWorld.
    private static bool Bracket(object __0, Material __1, Material ___SelectionBracketMat, Vector3[] ___bracketLocs)
    {
        if (__0 is not Thing item || !CurrentMarker(item, out var marker) || item.CustomRectForSelector.HasValue)
            return true;
        if (__1 == null)
        {
            int frame = Time.frameCount;
            if (marker.LastFrame == frame) return false;
            marker.LastFrame = frame;
        }
        SelectionDrawerUtility.CalculateSelectionBracketPositionsWorld<object>(___bracketLocs, item,
            item.DrawPos, Vector2.one, SelectionDrawer.SelectTimes, Vector2.one, 1f,
            item.def.deselectedSelectionBracketFactor);
        var center = (___bracketLocs[0] + ___bracketLocs[2]) * 0.5f;
        var scale = new Vector3(marker.Size, 1f, marker.Size);
        for (int i = 0; i < 4; i++)
        {
            var position = center + (___bracketLocs[i] - center) * marker.Size;
            var rotation = Quaternion.AngleAxis(-90f * i, Vector3.up);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(position, rotation, scale), __1 ?? ___SelectionBracketMat, 0);
        }
        return false;
    }

    private static int CompareType(Icon a, Icon b)
    {
        int result = a.Order.CompareTo(b.Order);
        return result != 0 ? result : (a.Data.Thing.Stuff?.index ?? -1).CompareTo(b.Data.Thing.Stuff?.index ?? -1);
    }

    private static int CompareAmount(Icon a, Icon b)
    {
        int result = b.Count.CompareTo(a.Count);
        return result != 0 ? result : CompareType(a,b);
    }
}
