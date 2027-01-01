using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class FloorSchedule
{
    static FloorSchedule()
    {
        var type = DefDatabase<MainButtonDef>.GetNamedSilentFail("AM_LevelSchedule")?.tabWindowClass;
        if (type == null) return;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var selector = type.GetMethod("DrawTimeAssignmentSelectorFor", flags | BindingFlags.Instance,
            null, new[] { typeof(Rect), typeof(bool) }, null);
        var brush = type.GetField("allow", flags | BindingFlags.Static);
        if (selector?.ReturnType != typeof(void) || brush?.FieldType != typeof(bool) || brush.IsInitOnly)
        {
            Log.Warning("[HSK Floor Schedule] Schedule controls changed. Keeping the original buttons.");
            return;
        }
        new Harmony("hsk.custom.floorschedule").Patch(selector,
            prefix: new HarmonyMethod(typeof(FloorSchedule), nameof(DrawSelector)));
    }

    // Both calls share the original brush. The timetable still handles dragging,
    // copying schedules and saving the 24 hourly permissions for each colonist.
    private static bool DrawSelector(Window __instance, Rect __0, bool __1, ref bool ___allow)
    {
        bool permit = __1;
        var oldFont = Text.Font;
        var oldAnchor = Text.Anchor;
        var oldColor = GUI.color;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Color.white;
            string yes = "Allow".Translate(), no = "Unallow".Translate();
            string hint = "HSKFS_PaintHours".Translate();
            float labelWidth = Math.Max(Text.CalcSize(yes).x, Text.CalcSize(no).x);
            float width = Math.Max(144f, Mathf.Ceil(labelWidth) + 60f);
            const float gap = 6f;
            var button = new Rect(permit ? 2f : 2f + width + gap, __0.y + 2f, width, 32f);
            TooltipHandler.TipRegion(button, hint);
            if (Widgets.ButtonText(button, permit ? yes : no))
            {
                ___allow = permit;
                SoundDefOf.Tick_High.PlayOneShotOnCamera();
            }

            // The color chip is a legend for the actual grid, not the selection indicator.
            var chip = new Rect(button.x + 10f, button.y + 9f, 14f, 14f);
            GUI.DrawTexture(chip, permit ? BaseContent.WhiteTex : BaseContent.GreyTex);
            if (___allow == permit)
            {
                GUI.DrawTexture(new Rect(button.xMax - 26f, button.y + 7f, 18f, 18f), Widgets.CheckboxOnTex);
                GUI.color = new Color(0.52f, 0.84f, 1f);
                Widgets.DrawBox(button, 2);
                GUI.color = Color.white;
            }

            if (!permit)
            {
                float x = button.xMax + 14f;
                float remaining = __instance.windowRect.width - x - 30f;
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = ColoredText.SubtleGrayColor;
                if (Text.CalcSize(hint).x <= remaining)
                    Widgets.Label(new Rect(x, button.y, remaining, button.height), hint);
            }
        }
        finally
        {
            GUI.color = oldColor;
            Text.Anchor = oldAnchor;
            Text.Font = oldFont;
        }
        return false;
    }
}
