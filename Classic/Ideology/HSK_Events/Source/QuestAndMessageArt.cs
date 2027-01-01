using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskEvents;

[StaticConstructorOnStartup]
internal static class QuestAndMessageArt
{
    private const float MessageInset = 46f;
    private static bool messageLabelFound;
    private static bool messageArtEnabled;

    static QuestAndMessageArt()
    {
        var harmony = new Harmony("hsk.local.events.panels");
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MainTabWindow_Quests), "DoTitle"),
            prefix: Patch(nameof(ReserveTitleIcons)), postfix: Patch(nameof(QuestBanner)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(MainTabWindow_History), "DoArchivableRow"),
            postfix: Patch(nameof(ArchiveThumbnail)));

        // In 1.7 the immediate-window callback owns the label, mouse handling,
        // highlighting and fade-out. Find it by its captured owner, never by
        // the compiler's display-class number. Only its label call changes.
        try
        {
            var callback = typeof(Message).GetNestedTypes(AccessTools.all)
                .Where(t => t.GetFields(AccessTools.all).Any(f => f.FieldType == typeof(Message)))
                .SelectMany(t => t.GetMethods(AccessTools.allDeclared))
                .SingleOrDefault(m => m.Name.StartsWith("<Draw>b__", StringComparison.Ordinal) &&
                    m.ReturnType == typeof(void) && m.GetParameters().Length == 0);
            if (callback == null) throw new MissingMethodException("Verse.Message.Draw callback");
            harmony.Patch(callback, transpiler: Patch(nameof(WithThumbnail)));
            if (!messageLabelFound) throw new MissingMethodException("Verse.Message.Draw label");
            harmony.Patch(AccessTools.Method(typeof(Message), nameof(Message.CalculateRect)),
                postfix: Patch(nameof(ExpandMessage)));
            messageArtEnabled = true;
        }
        catch (Exception ex)
        {
            Log.Warning("[HSK Events] Retaining native message layout. " + ex.GetBaseException().Message);
        }
    }

    private static HarmonyMethod Patch(string name) => new(typeof(QuestAndMessageArt), name);

    // Dismiss and charity icons are anchored to the original top right corner.
    // The title receives its own copy of the rect. Let the original scroll view
    // account for the full illustration in its normal curY measurement.
    private static void ReserveTitleIcons(ref Rect __0, Quest ___selected, out float __state)
    {
        __state = __0.width;
        float reserve = ___selected != null && ___selected.charity && ModsConfig.IdeologyActive ? 102f : 44f;
        if (__0.width > reserve + 100f) __0.width -= reserve;
    }

    private static void QuestBanner(Rect __0, ref float __1, Quest ___selected, float __state)
    {
        if (___selected == null || __state <= 0f) return;
        float height = Mathf.Clamp(Mathf.Floor(__state / 4.1f), 72f, 162f);
        var banner = new Rect(__0.x, __1 + 4f, __state, height);
        __1 = banner.yMax + 6f;
        if (Event.current.type != EventType.Repaint) return;
        var tint = GUI.color;
        try
        {
            GUI.color = Color.white;
            EventArt.Draw(banner, EventArt.ForQuest(___selected));
        }
        finally { GUI.color = tint; }
    }

    // The 30px slot follows the pin. Retain the native letter type as a badge.
    // Input stays with the game's row, including hover preview and right-click.
    private static void ArchiveThumbnail(Rect __0, IArchivable __1)
    {
        if (Event.current.type != EventType.Repaint || __1 == null) return;
        var box = new Rect(__0.x + 35f, __0.y + 2f, 30f, __0.height - 4f);
        var tint = GUI.color;
        try
        {
            GUI.color = Color.white;
            string scene = __1 switch
            {
                Message message => EventArt.ForMessage(message),
                Letter letter => EventArt.ForLetter(letter),
                _ => "Settlement"
            };
            EventArt.Thumbnail(box, scene);
            var icon = __1.ArchivedIcon;
            if (icon == null) return;
            Rect badge = new Rect(box.xMax - 13f, box.yMax - 12f, 15f, 13f);
            Widgets.DrawBoxSolid(badge, new Color(.05f, .08f, .12f, .90f));
            GUI.color = __1.ArchivedIconColor;
            Widgets.DrawTextureFitted(badge, icon, .92f);
        }
        finally { GUI.color = tint; }
    }

    // Widen the existing hitbox towards the left, leaving the text and 26px
    // line spacing in place. Collision checks read Message.lastDrawRect.
    private static void ExpandMessage(Message __instance, ref Rect __result)
    {
        if (!messageArtEnabled || Current.ProgramState != ProgramState.Playing) return;
        __result.x = Mathf.Max(0f, __result.x - MessageInset);
        __result.width += MessageInset;
        __instance.lastDrawRect = __result;
    }

    private static IEnumerable<CodeInstruction> WithThumbnail(IEnumerable<CodeInstruction> instructions,
        MethodBase __originalMethod)
    {
        var code = instructions.ToList();
        var label = AccessTools.Method(typeof(Widgets), nameof(Widgets.Label),
            new[] { typeof(Rect), typeof(string) });
        var owner = __originalMethod.DeclaringType.GetFields(AccessTools.allDeclared)
            .Single(f => f.FieldType == typeof(Message));
        int index = code.FindIndex(i => i.Calls(label));
        if (index < 0 || code.FindLastIndex(i => i.Calls(label)) != index) return code;
        // Keep any branch labels on the first instruction of the substitution.
        code[index].opcode = OpCodes.Ldarg_0;
        code[index].operand = null;
        code.Insert(index + 1, new CodeInstruction(OpCodes.Ldfld, owner));
        code.Insert(index + 2, CodeInstruction.Call(typeof(QuestAndMessageArt), nameof(MessageLabel)));
        messageLabelFound = true;
        return code;
    }

    private static void MessageLabel(Rect rect, string text, Message message)
    {
        if (messageArtEnabled && Current.ProgramState == ProgramState.Playing)
        {
            if (Event.current.type == EventType.Repaint)
            {
                var tint = GUI.color;
                try
                {
                    float height = Mathf.Min(rect.height + 2f, 23f);
                    var box = new Rect(rect.x - 3f, Mathf.Round(rect.center.y - height / 2f - 1f),
                        MessageInset - 4f, height);
                    EventArt.Thumbnail(box, EventArt.ForMessage(message));
                }
                finally { GUI.color = tint; }
            }
            rect.xMin += MessageInset;
        }
        Widgets.Label(rect, text);
    }
}
