using HSKFoodTracker;
using HSKWealthDelta;
using UnityEngine;
using Verse;

namespace HSK.ColonyStats;

internal static class Layout
{
    internal const float Width = 252f;
    internal const float Height = 60f;
    internal const float Row = 22f;
    internal const float Gap = 5f;

    // Dubs is optional. Its window is already measured in the same UI points as
    // the readout, including the toolbar. Never modify its position or settings.
    private static Rect Minimap()
    {
        var windows = Find.WindowStack;
        for (int i = 0; i < windows.Count; i++)
        {
            var window = windows[i];
            if (window.GetType().FullName == "DubsMintMinimap.MainTabWindow_MiniMap")
                return window.windowRect;
        }
        return default;
    }

    private static Rect Clamp(Rect box)
    {
        box.x = Mathf.Clamp(Mathf.Round(box.x), 0, Mathf.Max(0, UI.screenWidth - box.width));
        box.y = Mathf.Clamp(Mathf.Round(box.y), 0, Mathf.Max(0, UI.screenHeight - box.height));
        return box;
    }

    private static bool Touches(Rect box, Rect obstacle) =>
        obstacle.width > 0 && box.Overlaps(obstacle.ExpandedBy(Gap));

    private static Rect ClearMap(Rect box, Rect map)
    {
        box = Clamp(box);
        if (!Touches(box, map)) return box;
        if (map.yMax + Gap + box.height <= UI.screenHeight)
            box.y = Mathf.Ceil(map.yMax + Gap);
        else if (map.yMin >= box.height + Gap)
            box.y = Mathf.Floor(map.yMin - Gap - box.height);
        else if (map.xMin >= box.width + Gap)
            box.x = Mathf.Floor(map.xMin - Gap - box.width);
        else
            box.x = Mathf.Ceil(map.xMax + Gap);
        return Clamp(box);
    }

    // On a short screen the native temperature, weather, date and speed controls
    // use most of the area below the minimap. Only adapt positions imported from
    // beyond the right edge. Players can still explicitly drop a panel anywhere.
    private static Rect Fit(Rect box, Rect map, bool imported)
    {
        box = ClearMap(box, map);
        const float controlsHeight = 450f;
        const float controlsWidth = 300f;
        if (!imported || box.yMax + Gap <= UI.screenHeight - controlsHeight ||
            box.xMax <= UI.screenWidth - controlsWidth) return box;

        float above = UI.screenHeight - controlsHeight - Gap - box.height;
        if (above >= 135f && (map.width <= 0 || above >= map.yMax + Gap))
            box.y = above;
        else
        {
            float right = UI.screenWidth - controlsWidth;
            if (map.width > 0 && map.xMax > right) right = Mathf.Min(right, map.xMin);
            box.x = right - Gap - box.width;
            box.y = Mathf.Min(box.y, 150f);
        }
        return ClearMap(box, map);
    }

    internal static Rect Place(bool forFood, bool hasWealth, bool hasFood)
    {
        var w = HSKWealthDeltaMod.Settings;
        var f = HSKFoodTrackerMod.Settings;
        var map = Minimap();
        // Keep the source mods' reset positions. Resolve the legacy 40/24 high
        // stack and coordinates from a larger display without writing them back.
        var wealth = new Rect(w == null || w.widgetX < 0 ? 200 : w.widgetX,
            w == null || w.widgetX < 0 ? 230 : w.widgetY, Width, Height);
        var food = new Rect(f == null || f.widgetX < 0 ? 200 : f.widgetX,
            f == null || f.widgetX < 0 ? 200 : f.widgetY, Width, Height + Readout.ExtraRows * Row);
        // Older versions used two different widths. Preserve a shared right edge
        // even on monitors wider than the one the settings originated on.
        if (hasFood && hasWealth && Mathf.Abs(wealth.x + 200f - food.x - 175f) < 1f
            && Mathf.Abs(food.y - wealth.y - 40f) < 1f)
            wealth.x = food.x = wealth.x + 200f - Width;

        bool importedW = w != null && w.widgetX + Width > UI.screenWidth;
        bool importedF = f != null && f.widgetX + Width > UI.screenWidth;
        Rect a = ClearMap(wealth, map), b = ClearMap(food, map);
        if (!hasWealth || !hasFood || !Touches(a, b))
        {
            a = Fit(a, map, importedW);
            b = Fit(b, map, importedF);
        }
        if (hasFood && hasWealth && Touches(a, b))
        {
            bool foodFirst = food.y < wealth.y;
            Rect top = foodFirst ? b : a, bottom = foodFirst ? a : b;
            // Keep each X position when separating two overlapping saved rectangles.
            var bounds = Rect.MinMaxRect(Mathf.Min(a.x, b.x), top.y,
                Mathf.Max(a.xMax, b.xMax), top.y + a.height + Gap + b.height);
            var pair = Fit(bounds, map, importedW || importedF);
            var chosen = forFood == foodFirst ? top : bottom;
            chosen.x += pair.x - bounds.x;
            chosen.y = pair.y + (forFood == foodFirst ? 0 : top.height + Gap);
            return chosen;
        }
        return forFood ? b : a;
    }

    internal static Rect Move(Rect box, Vector2 position)
    {
        box.position = position;
        return ClearMap(box, Minimap());
    }
}
