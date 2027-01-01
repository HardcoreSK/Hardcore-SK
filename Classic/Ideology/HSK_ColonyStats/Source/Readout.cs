using System;
using System.Globalization;
using HSKFoodTracker;
using HSKWealthDelta;
using UnityEngine;
using Verse;

namespace HSK.ColonyStats;

// Only format existing snapshots and tracker fields. Never scan items, advance a
// tracker or attach an additional component to the game or save file.
internal static class Readout
{
    internal static readonly Color Ink = new Color32(247, 246, 232, 255);
    internal static readonly Color Muted = new Color32(185, 199, 205, 255);
    internal static readonly Color Gold = new Color32(241, 199, 126, 255);
    internal static readonly Color Sage = new Color32(164, 213, 164, 255);
    internal static readonly Color Low = new Color32(255, 151, 129, 255);

    private static readonly NumberFormatInfo Format = new NumberFormatInfo
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = LanguageDatabase.activeLanguage.folderName.StartsWith("Russian", StringComparison.OrdinalIgnoreCase) ? "," : "."
    };

    internal static string Wealth, Delta, WealthTip;
    internal static string Total, Meals, Raw, Soon, Later, Feed, FoodTip, SpoilTip;
    internal static Color ChangeColor, SupplyColor, FeedColor;
    private static WealthSnapshot last, previous;
    private static readonly System.WeakReference<MapComponent_FoodTracker> Tracker = new(null);
    private static int version;
    private static bool animals;

    internal static int SpoilRows => (Soon == null ? 0 : 1) + (Later == null ? 0 : 1);
    internal static int ExtraRows => SpoilRows + (Feed == null ? 0 : 1);

    private static string Money(float value, bool compact)
    {
        if (!float.IsFinite(value)) return "—";
        if (!compact || Math.Abs(value) < 10000000f) return value.ToString("N0", Format);
        if (Math.Abs(value) >= 1e12f) return value.ToString("0.#E+0", Format);
        bool billion = Math.Abs(value) >= 1e9f;
        return (value / (billion ? 1e9f : 1e6f)).ToString("0.#", Format)
            + " " + (billion ? "HSKCS_Billion" : "HSKCS_Million").Translate();
    }

    internal static bool UpdateWealth()
    {
        var manager = Current.Game.GetComponent<WealthSnapshotManager>();
        var now = manager?.GetLatestSnapshot() ?? manager?.EnsureInitialSnapshot();
        if (now == null) return false;
        var yesterday = manager.GetYesterdaySnapshot();
        if (now == last && yesterday == previous) return true;
        last = now;
        previous = yesterday;
        float value = now.TotalWealth;
        Wealth = Money(value, true);
        WealthTip = "WD_TotalWealth".Translate(Money(value, false) + " $");
        if (yesterday == null)
        {
            Delta = "HSKCS_NoHistory".Translate();
            ChangeColor = Muted;
            WealthTip += "\n" + "WD_NoData".Translate();
        }
        else
        {
            float change = value - yesterday.TotalWealth;
            string sign = change > 0 ? "+" : "";
            Delta = sign + Money(change, true) + " $";
            ChangeColor = change > 0 ? Sage : change < 0 ? Low : Muted;
            WealthTip += "\n" + "WD_WidgetDelta".Translate(sign + Money(change, false) + " $");
        }
        WealthTip += "\n\n" + "WD_WidgetTooltip".Translate();
        return true;
    }

    private static string Days(float days) => days >= 999f ? "∞" :
        float.IsFinite(days) ? days.ToString("F1", Format) : "—";

    private static Color Level(float days) => days > 10f ? Sage : days > 4f ? Gold : Low;

    internal static bool UpdateFood(Map map, bool showAnimals)
    {
        var food = map.GetComponent<MapComponent_FoodTracker>();
        if (food == null) return false;
        if (Tracker.TryGetTarget(out var cached) && cached == food && food.Version == version && animals == showAnimals) return true;
        Tracker.SetTarget(food);
        version = food.Version;
        animals = showAnimals;
        Total = Days(food.TotalDays);
        Meals = Days(food.MealDays);
        Raw = Days(food.RawDays);
        SupplyColor = food.TotalDays > 10f && food.MealDays < .1f ? Gold : Level(food.TotalDays);
        string unit = " " + "FT_Days".Translate();
        string Loss(float nutrition)
        {
            if (nutrition < 1f) return null;
            // Keep the native overlay's consumption guard and its two disjoint periods.
            float days = food.DailyConsumption > .01f ? nutrition / food.DailyConsumption : 0f;
            return (days >= 1e7f ? days.ToString("0.#E+0", Format) : days.ToString("F1", Format)) + unit;
        }
        Soon = Loss(food.SpoilingIn2DaysNutrition);
        Later = Loss(food.SpoilingIn5DaysNutrition);
        Feed = showAnimals && food.AnimalConsumption > .001f ? Days(food.AnimalFeedDays) + unit : null;
        FeedColor = Level(food.AnimalFeedDays);
        FoodTip = "FT_WidgetTooltip".Translate(Meals, Raw, food.DailyConsumption.ToString("F1", Format))
            + "\n\n" + "HSKCS_FoodHint".Translate() + "\n" + "FT_DragHint".Translate();
        SpoilTip = "HSKCS_SpoilHint".Translate() + "\n" + "FT_DragHint".Translate();
        return true;
    }
}
