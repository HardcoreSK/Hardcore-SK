using HarmonyLib;
using HSKFoodTracker;
using HSKWealthDelta;
using UnityEngine;
using Verse;

namespace HSK.ColonyStats;

[StaticConstructorOnStartup]
internal static class Panels
{
    private static bool? dragging;
    private static Vector2 offset, origin;
    private static Rect moving;

    static Panels()
    {
        var harmony = new Harmony("hsk.local.colonystats");
        harmony.Patch(AccessTools.Method(typeof(WealthWidgetOverlay), nameof(WealthWidgetOverlay.DrawOverlay)),
            prefix: new HarmonyMethod(typeof(Panels), nameof(Wealth)));
        harmony.Patch(AccessTools.Method(typeof(FoodTrackerOverlay), nameof(FoodTrackerOverlay.DrawOverlay)),
            prefix: new HarmonyMethod(typeof(Panels), nameof(Food)));
    }

    // Replace only the drawing callbacks. The original readout hooks, toggle
    // buttons, map/game components, settings and detail dialogs stay in charge.
    private static bool Wealth() { Show(false); return false; }
    private static bool Food() { Show(true); return false; }

    private static void Show(bool food)
    {
        var e = Event.current;
        if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null || e == null) return;
        if (e.type != EventType.Repaint && !e.isMouse && e.type != EventType.KeyDown) return;
        var settings = HSKFoodTrackerMod.Settings;
        bool hasWealth = WealthWidgetOverlay.showWidget;
        bool hasFood = settings != null && settings.showWidget &&
            Readout.UpdateFood(Find.CurrentMap, settings.showAnimalsInWidget);
        if (food ? !hasFood : !hasWealth || !Readout.UpdateWealth())
        {
            if (dragging == food) dragging = null;
            return;
        }

        Rect box = Layout.Place(food, hasWealth, hasFood);
        if (dragging == food)
        {
            if (e.type == EventType.MouseDrag || e.type == EventType.MouseMove)
            {
                moving = Layout.Move(box, e.mousePosition - offset);
                e.Use();
                return;
            }
            if (e.type == EventType.MouseUp && e.button == 1)
            {
                dragging = null;
                if (moving.position != origin) SavePosition(food, moving.position);
                e.Use();
                return;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                dragging = null;
                e.Use();
                return;
            }
            box = moving;
        }
        bool hover = dragging == null && Mouse.IsOver(box);
        float y = e.mousePosition.y - box.y - Skin.Header - Layout.Row;
        bool spoil = food && y >= 0 && y < Readout.SpoilRows * Layout.Row;
        if (hover && e.type == EventType.MouseDown && e.button == 1)
        {
            dragging = food;
            moving = box;
            origin = box.position;
            offset = e.mousePosition - origin;
            e.Use();
            return;
        }
        if (hover && e.type == EventType.MouseDown && e.button == 0)
        {
            Find.WindowStack.Add(!food ? new Dialog_WealthDelta() :
                spoil ? new Dialog_SpoilingFood() : new Dialog_FoodDetails());
            e.Use();
            return;
        }
        if (e.type != EventType.Repaint) return;
        Skin.Draw(box, food, hover || dragging == food, hover && spoil);
        if (hover) TooltipHandler.TipRegion(box, !food ? Readout.WealthTip :
            spoil ? Readout.SpoilTip : Readout.FoodTip);
    }

    private static void SavePosition(bool food, Vector2 point)
    {
        if (food)
        {
            var settings = HSKFoodTrackerMod.Settings;
            settings.widgetX = point.x;
            settings.widgetY = point.y;
            settings.Write();
        }
        else
        {
            var settings = HSKWealthDeltaMod.Settings;
            settings.widgetX = point.x;
            settings.widgetY = point.y;
            settings.Write();
        }
    }
}
