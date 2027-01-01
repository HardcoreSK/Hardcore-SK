using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskEvents;

// Skin the live window. It still owns the pause, input, sounds, callbacks and
// the current node. No substitute letter, second timer or save-time delegate.
[StaticConstructorOnStartup]
public static class Modal
{
    private sealed class State
    {
        internal EventScope Origin;
        internal DiaNode Node;
        internal Vector2 Story, Options;
        internal bool Busy;
    }

    private static readonly ConditionalWeakTable<Window, State> Windows = new();
    private static readonly AccessTools.FieldRef<Dialog_NodeTree, DiaNode> Node =
        AccessTools.FieldRefAccess<Dialog_NodeTree, DiaNode>("curNode");
    private static readonly AccessTools.FieldRef<Dialog_NodeTree, string> Title =
        AccessTools.FieldRefAccess<Dialog_NodeTree, string>("title");
    private static readonly AccessTools.FieldRef<Dialog_NodeTree, float> Ready =
        AccessTools.FieldRefAccess<Dialog_NodeTree, float>("makeInteractiveAtTime");
    private static readonly AccessTools.FieldRef<Dialog_NodeTreeWithFactionInfo, Faction> Related =
        AccessTools.FieldRefAccess<Dialog_NodeTreeWithFactionInfo, Faction>("faction");
    private static readonly AccessTools.FieldRef<Dialog_MessageBox, float> Created =
        AccessTools.FieldRefAccess<Dialog_MessageBox, float>("creationRealTime");
    private static readonly Color Ink = new Color32(19, 30, 45, 255);
    private static readonly Color Rule = new Color32(62, 83, 106, 255);
    private static readonly Color Light = new Color32(233, 239, 248, 255);
    private static readonly Color Veil = new(.02f, .04f, .08f, .34f);

    static Modal()
    {
        var harmony = new Harmony("hsk.local.events.modal");
        harmony.Patch(AccessTools.Method(typeof(Window), "SetInitialSizeAndPosition"),
            postfix: new HarmonyMethod(typeof(Modal), nameof(Prepare)));
        harmony.Patch(AccessTools.Method(typeof(Window), nameof(Window.WindowOnGUI)),
            prefix: new HarmonyMethod(typeof(Modal), nameof(DimBehindMessage)));
        foreach (var type in new[] {typeof(Dialog_NodeTree), typeof(Dialog_MessageBox)})
            harmony.Patch(AccessTools.DeclaredMethod(type, nameof(Window.DoWindowContents)),
                prefix: new HarmonyMethod(typeof(Modal), nameof(Contents)));
    }

    public static bool IsStyled(Window window) => window != null && Windows.TryGetValue(window, out _);

    private static void DimBehindMessage(Window __instance)
    {
        if (__instance is Dialog_MessageBox && Event.current.type == EventType.Repaint && IsStyled(__instance))
            Widgets.DrawBoxSolid(new Rect(0,0,UI.screenWidth,UI.screenHeight), Veil);
    }

    private static bool Supported(Window window)
    {
        if (window is Dialog_NodeTree tree && (tree.GetType() == typeof(Dialog_NodeTree) ||
            tree.GetType() == typeof(Dialog_NodeTreeWithFactionInfo)))
        {
            var options = Node(tree)?.options;
            return options != null && options.Count > 0 && options.All(o => o != null) &&
                (EventScope.Current.Informational ||
                options.Any(o => o.action != null || o.link != null || o.linkLateBind != null || o.resolveTree));
        }
        return window is Dialog_MessageBox box && box.GetType() == typeof(Dialog_MessageBox) &&
            box.image == null && (EventScope.Current.Informational || !box.buttonBText.NullOrEmpty() ||
                !box.buttonAText.NullOrEmpty());
    }

    private static float Footer(Window w) => w is Dialog_NodeTreeWithFactionInfo f &&
        Related(f) is { Hidden: false } ? 79f : 0f;

    private static void Prepare(Window __instance)
    {
        var window = __instance;
        if (!IsStyled(window))
        {
            if (EventScope.Current == null || Current.ProgramState != ProgramState.Playing ||
                !Supported(window)) return;
            Windows.Add(window, new State { Origin = EventScope.Current });
            bool acknowledgement = window is Dialog_NodeTree dialog && Node(dialog).options.All(o =>
                o.resolveTree && o.action == null && o.link == null && o.linkLateBind == null);
            if (!EventScope.Current.Informational && !acknowledgement)
            {
                window.forcePause = true;
                window.absorbInputAroundWindow = true;
            }
            if (window is Dialog_NodeTree tree && tree.screenFillColor == Color.clear)
                tree.screenFillColor = Veil;
        }
        int count = window is Dialog_NodeTree t ? Node(t).options.Count : 2;
        float w = Mathf.Min(UI.screenWidth - 32f, 824f);
        // PreOpen can run outside OnGUI, so estimate the initial height without
        // GUIStyle. Wrapped text and options are measured again during drawing.
        string text = Story(window);
        int lines = text.Count(c => c == '\n') + 1 + text.Length / 105;
        float h = Mathf.Min(UI.screenHeight - 28f, 408f + Mathf.Min(328, 18*lines) +
            Footer(window) + Mathf.Min(2, (count-1)/2)*54);
        window.windowRect = new Rect((UI.screenWidth-w)*.5f, (UI.screenHeight-h)*.5f, w, h).Rounded();
    }

    private static string Heading(Window w, State state)
    {
        string title = w is Dialog_NodeTree tree ? Title(tree) : ((Dialog_MessageBox)w).title;
        if (title.NullOrEmpty()) title = state.Origin.Title;
        if (!title.NullOrEmpty()) return title;
        string fallback = state.Origin.Scene is "Traveller" or "Demand" or "Guests" ? state.Origin.Scene : "Notice";
        return ("HSKEvents_" + fallback).Translate().Resolve();
    }

    private static string Story(Window w)
    {
        string text = (w is Dialog_NodeTree tree ? Node(tree).text : ((Dialog_MessageBox)w).text).Resolve() ?? "";
        // Core SK embeds an untranslated passion label and size-only headings
        // in the two variants of the wanderer dialog. Keep the original node intact.
        if (Windows.TryGetValue(w, out var state) && state.Origin.IsWanderer)
            text = text.Replace(" (Major)", " (" + "HSKEvents_Major".Translate() + ")")
                .Replace("<size=", "<color=#F5C676><size=").Replace("</size>", "</size></color>");
        return text;
    }

    private static Decision Record(Window w, State state, string answer) => new()
    {
        id = state.Origin.Letter?.ID ?? Decisions.History.NextEventId,
        tick = Find.TickManager.TicksGame,
        title = Heading(w, state), description = Story(w),
        answer = answer, scene = state.Origin.Scene
    };

    public static bool Choose(Dialog_NodeTree tree, int index)
    {
        if (!Windows.TryGetValue(tree, out var state) || !tree.IsOpen || state.Busy ||
            Time.realtimeSinceStartup < Ready(tree)) return false;
        var options = Node(tree).options;
        if (index < 0 || index >= options.Count) return false;
        var option = options[index];
        if (option.disabled || option.hyperlink.def != null) return false;
        state.Busy = true;
        try
        {
            var record = Record(tree, state, Decisions.Label(option));
            Decisions.Activate(option);
            if (!state.Origin.Informational && option.resolveTree && option.action != null && !Decisions.Live(state.Origin.Letter))
                Decisions.History.Remember(record);
            return true;
        }
        finally { state.Busy = false; }
    }

    private static bool Contents(Window __instance, Rect __0)
    {
        if (!Windows.TryGetValue(__instance, out var state)) return true;
        var tree = __instance as Dialog_NodeTree;
        if (tree != null && state.Node != Node(tree))
        {
            state.Node = Node(tree);
            state.Story = state.Options = Vector2.zero;
        }
        var font = Text.Font;
        var anchor = Text.Anchor;
        var wrap = Text.WordWrap;
        var color = GUI.color;
        try
        {
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = true;
            GUI.color = Color.white;
            var rect = __0;
            rect.height -= Footer(__instance);
            if (rect.height < 270f || rect.width < 320f) return true;
            Draw(__instance, state, rect);
            return false;
        }
        finally
        {
            Text.Font = font;
            Text.Anchor = anchor;
            Text.WordWrap = wrap;
            GUI.color = color;
        }
    }

    private static void Draw(Window window, State s, Rect r)
    {
        var tree = window as Dialog_NodeTree;
        var box = window as Dialog_MessageBox;
        Widgets.DrawBoxSolidWithOutline(r, Ink, Rule);
        float banner = EventsTab.DrawArt(r, s.Origin.Scene);
        r.yMin += banner;
        Widgets.DrawBoxSolid(new Rect(r.x+1, r.y-1, r.width-2, 1), EventsTab.Gold);
        r = r.ContractedBy(18f);

        float pauseWidth = window.forcePause ? Text.CalcSize("HSKEvents_Paused".Translate()).x + 22 : 0f;
        float x = r.xMax - pauseWidth;
        if (window.forcePause)
        {
            for (int i=0; i<2; ++i)
                Widgets.DrawBoxSolid(new Rect(x+i*6, r.y+10, 3, 14), EventsTab.Gold);
            EventsTab.Label(new Rect(x+16,r.y,pauseWidth-16,34), "HSKEvents_Paused".Translate(),
                EventsTab.Gold, GameFont.Small, TextAnchor.MiddleRight);
        }
        string title = Heading(window,s);
        var heading = new Rect(r.x,r.y,x-r.x-12,34);
        Text.Font = GameFont.Medium;
        string shortTitle = title.Truncate(heading.width-2);
        EventsTab.Label(heading,shortTitle,Light,GameFont.Medium);
        if (shortTitle != title) TooltipHandler.TipRegion(heading,title);
        Widgets.DrawBoxSolid(new Rect(r.x, r.y+45, r.width, 1), Rule);
        r.yMin += 60;

        int count = tree != null ? s.Node.options.Count : 1 + (box.buttonBText != null ? 1 : 0) +
            (box.buttonCText != null ? 1 : 0);
        float delay = box == null ? 0f : box.interactionDelay - (Time.realtimeSinceStartup - Created(box));
        string Caption(int i) => tree != null ? Decisions.Label(s.Node.options[i]) :
            i == count-1 ? box.buttonAText + (delay > 0f ? " ("+Mathf.CeilToInt(delay)+")" : "") :
            i == 0 && box.buttonBText != null ? box.buttonBText : box.buttonCText;
        int columns = box == null || r.width < 600 ? 2 : count;
        float available = r.width-18;
        float col = Mathf.Floor((available-10*(columns-1))/columns);
        var heights = new float[(count+columns-1)/columns];
        for (int i=0; i<count; i++)
            heights[i/columns] = Mathf.Max(heights[i/columns], 44,
                Mathf.Ceil(Text.CalcHeight(Caption(i),col-14))+16);
        float total = Mathf.Max(0, heights.Sum()+8*(heights.Length-1));
        float footer = Mathf.Min(total,Mathf.Max(44,r.height*.45f));
        float top = r.yMax-footer;
        string story = Story(window);
        float textWidth = r.width-18;
        float textHeight = Mathf.Ceil(Text.CalcHeight(story,textWidth))+6;
        var area = new Rect(r.x,r.y,r.width,top-r.y-20);
        Widgets.BeginScrollView(area, ref s.Story, new Rect(0,0,textWidth,textHeight));
        try { EventsTab.Label(new Rect(0,0,textWidth,textHeight),story,Light,GameFont.Small,TextAnchor.UpperLeft); }
        finally { Widgets.EndScrollView(); }

        int selected = -1;
        var actions = new Rect(r.x,top,r.width,footer);
        if (total <= footer) actions.x += 9;
        Widgets.BeginScrollView(actions, ref s.Options, new Rect(0,0,available,total));
        try
        {
            float y=0;
            for (int i=0; i<count; i++)
            {
                int row = i/columns;
                float left = (i%columns)*(col+10);
                var b = new Rect(left,y,i == count-1 ? available-left : col,heights[row]);
                var opt = tree != null ? s.Node.options[i] : null;
                if (opt?.hyperlink.def != null)
                    Widgets.HyperlinkWithIcon(b,opt.hyperlink,Caption(i));
                else
                {
                    bool blocked = opt != null ? opt.disabled || Time.realtimeSinceStartup < Ready(tree)
                        : i == count-1 && delay > 0;
                    if (opt?.disabled == true && !opt.disabledReason.NullOrEmpty())
                        TooltipHandler.TipRegion(b,opt.disabledReason);
                    bool primary = opt != null ? i == 0 : i == count-1;
                    if (EventsTab.Button(b,Caption(i), primary,blocked,
                        box != null && primary && box.buttonADestructive)) selected=i;
                }
                if (i%columns == columns-1) y += heights[row]+8;
            }
        }
        finally { Widgets.EndScrollView(); }
        if (selected < 0) return;
        if (tree != null) Choose(tree,selected);
        else if (!s.Busy && box.IsOpen)
        {
            s.Busy = true;
            try
            {
                bool a = selected == count-1, b = !a && selected == 0 && box.buttonBText != null;
                bool close = a || b || box.buttonCClose;
                var action = a ? box.buttonAAction : b ? box.buttonBAction : box.buttonCAction;
                var record = Record(box, s, Caption(selected));
                action?.Invoke();
                if (close)
                {
                    box.Close();
                    if (!s.Origin.Informational && action != null && !Decisions.Live(s.Origin.Letter))
                        Decisions.History.Remember(record);
                }
            }
            finally { s.Busy = false; }
        }
    }
}
