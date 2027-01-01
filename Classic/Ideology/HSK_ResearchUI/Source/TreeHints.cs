using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ResearchTreeSK;
using RimWorld;
using Verse;

namespace HSK.ResearchUI;

internal static class TreeHints
{
    private static readonly System.WeakReference<Game> Previous = new(null);

    internal static void Install(Harmony h)
    {
        HarmonyMethod Patch(string name) => new(typeof(TreeHints), name);
        h.Patch(AccessTools.Method(typeof(MainTabWindow_ResearchTree), "PreOpen"), prefix: Patch(nameof(Opening)));
        h.Patch(AccessTools.Method(typeof(ResearchManager), "FinishProject"), postfix: Patch(nameof(Changed)));
        h.Patch(AccessTools.Method(typeof(ResearchSidebar), "Draw"), transpiler: Patch(nameof(ProjectText)));
        h.Patch(AccessTools.Method(typeof(Dialog_ResearchInfo), "DrawContent"), transpiler: Patch(nameof(ProjectText)));
        h.Patch(AccessTools.Method(typeof(NodeDrawer), "Tooltip"), transpiler: Patch(nameof(ProjectText)));
        h.Patch(AccessTools.Method(typeof(UnlockIcon), "Draw"), transpiler: Patch(nameof(IconText)));
        h.Patch(AccessTools.Method(typeof(ResearchSidebar), "DrawUnlocks"), transpiler: Patch(nameof(RowText)));
    }

    private static void Changed() => Details.Refresh();

    private static void Opening(ref TreeScreen ___screen)
    {
        if (!Previous.TryGetTarget(out var previous) || previous != Current.Game)
        {
            Previous.SetTarget(Current.Game);
            ___screen = null;
        }
        Changed();
    }

    private static string Append(string text, string detail) =>
        string.IsNullOrEmpty(detail) ? text : string.IsNullOrEmpty(text) ? detail : text + "\n\n" + detail;

    private static string Card(ResearchProjectDef p) => Append(ResearchText.Description(p), Details.Get(p, true));
    private static string Page(ResearchProjectDef p) => Append(ResearchText.Description(p), Details.Get(p));
    private static string Icon(string original, UnlockIcon icon) =>
        Mouse.IsOver(icon.Rect) ? Append(original, Details.Get(icon.Def)) : original;

    // DrawUnlocks вызывает getter структуры через адрес. Оставляем родной
    // HyperlinkWithIcon и меняем только подпись строки под указателем.
    private static string Row(ref UnlockInfo info, UnityEngine.Rect rect) =>
        Mouse.IsOver(rect) ? Append(info.Description, Details.Get(info.Def)) : info.Description;

    private static IEnumerable<CodeInstruction> ProjectText(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var getter = AccessTools.Method(typeof(ResearchText), nameof(ResearchText.Description));
        foreach (var i in instructions)
            yield return i.Calls(getter) ? CodeInstruction.Call(typeof(TreeHints),
                original.DeclaringType == typeof(NodeDrawer) ? nameof(Card) : nameof(Page)).MoveLabelsFrom(i).MoveBlocksFrom(i) : i;
    }

    private static IEnumerable<CodeInstruction> IconText(IEnumerable<CodeInstruction> instructions)
    {
        var tooltip = AccessTools.Field(typeof(UnlockIcon), "tooltip");
        foreach (var i in instructions)
        {
            yield return i;
            if (!i.LoadsField(tooltip)) continue;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(TreeHints), nameof(Icon));
        }
    }

    private static IEnumerable<CodeInstruction> RowText(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        var getter = AccessTools.PropertyGetter(typeof(UnlockInfo), nameof(UnlockInfo.Description));
        var rect = original.GetMethodBody().LocalVariables;
        var index = -1;
        foreach (var local in rect)
            if (local.LocalType == typeof(UnityEngine.Rect))
            {
                if (index >= 0) { index = -1; break; }
                index = local.LocalIndex;
            }
        foreach (var i in instructions)
        {
            if (index < 0 || !i.Calls(getter)) { yield return i; continue; }
            yield return CodeInstruction.LoadLocal(index).MoveLabelsFrom(i).MoveBlocksFrom(i);
            yield return CodeInstruction.Call(typeof(TreeHints), nameof(Row));
        }
    }
}
