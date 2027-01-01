using System;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace HskEvents;

// Include even letters opening a specialized dialog (growth, trade, modded UI).
// Preserve the native icon, visibility rules, jump target and click handling.
[StaticConstructorOnStartup]
internal static class LetterPreview
{
    private static readonly Func<Letter,string> Mouseover = AccessTools.MethodDelegate<Func<Letter,string>>(
        AccessTools.Method(typeof(Letter),"GetMouseoverText"));

    static LetterPreview()
    {
        new Harmony("hsk.local.events.preview").Patch(
            AccessTools.Method(typeof(Letter), nameof(Letter.CheckForMouseOverTextAt)),
            prefix: new HarmonyMethod(typeof(LetterPreview), nameof(Show)));
    }

    private static bool Show(Letter __instance, float __0)
    {
        float x = UI.screenWidth - Letter.DrawWidth - 12;
        if (Event.current.type != EventType.Repaint || !Mouse.IsOver(new Rect(x,__0,Letter.DrawWidth,Letter.DrawHeight)))
            return true;
        TaggedString original = Mouseover(__instance);
        string body = original.Resolve();
        if (body.NullOrEmpty()) return true;
        var font = Text.Font;
        Text.Font = GameFont.Small;
        float width = Mathf.Min(424, x-30);
        float textH = Mathf.Ceil(Text.CalcHeight(body,width-24))+6;
        Text.Font = font;
        float h = textH + 118;
        if (h > UI.screenHeight-16 || width < 220) return true;
        string scene = EventArt.ForLetter(__instance);
        Find.LetterStack.Notify_LetterMouseover(__instance);
        var popup = new Rect(x-width-10, Mathf.Clamp(__0-h/2,8,UI.screenHeight-h-8),width,h);
        Find.WindowStack.ImmediateWindow(2768333,popup,WindowLayer.Super,() =>
        {
            var oldColor = GUI.color;
            var oldFont = Text.Font;
            var oldAnchor = Text.Anchor;
            try
            {
                GUI.color = Color.white;
                EventArt.Draw(new Rect(2,2,width-4,94),scene);
                Widgets.DrawBoxSolid(new Rect(2,96,width-4,1),EventsTab.Gold);
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                Widgets.Label(new Rect(12,106,width-24,textH),body);
            }
            finally
            {
                Text.Anchor = oldAnchor;
                Text.Font = oldFont;
                GUI.color = oldColor;
            }
        });
        return false;
    }
}
