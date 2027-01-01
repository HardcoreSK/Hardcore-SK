using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace HSK.Outfitted;

internal sealed class Editor : Window
{
    private const float RowHeight = 44f;
    private const float Step = 0.1f;
    private const float MaxWeight = 2.5f;
    private static readonly Color Muted = new(0.73f, 0.77f, 0.81f);
    private static readonly Color Positive = new(0.59f, 0.89f, 0.75f);
    private static readonly Color Negative = new(1f, 0.77f, 0.51f);

    private readonly ApparelPolicy policy;
    private readonly QuickSearchWidget search = new() { maxSearchTextLength = 72 };
    private readonly List<StatDef> matches = new();
    private readonly List<StatDef> selected = new();
    private Dictionary<string, float> draft;
    private Vector2 leftScroll;
    private Vector2 rightScroll;

    internal Editor(ApparelPolicy policy)
    {
        this.policy = policy;
        forcePause = absorbInputAroundWindow = doCloseX = true;
        closeOnAccept = false;
        Replace(Weights.Read(policy));
    }

    public override Vector2 InitialSize => new(Math.Min(UI.screenWidth - 20f, 990f),
                                              Math.Min(UI.screenHeight - 20f, 684f));

    internal void Save()
    {
        Weights.Write(policy, draft);
        Close();
    }

    private void Replace(Dictionary<string, float> values)
    {
        draft = values;
        selected.Clear();
        foreach (var stat in Weights.Available)
            if (draft.ContainsKey(stat.defName)) selected.Add(stat);
        rightScroll = Vector2.zero;
        Refresh();
    }

    private void Refresh()
    {
        leftScroll = Vector2.zero;
        matches.Clear();
        foreach (var stat in Weights.Available)
        {
            if (draft.ContainsKey(stat.defName)) continue;
            if (search.filter.Matches(stat.label) || search.filter.Matches(stat.defName)
                || search.filter.Matches(stat.category?.label))
                matches.Add(stat);
        }
        search.noResultsMatched = matches.Count == 0;
    }

    internal void ApplyPreset(string key)
    {
        var values = new Dictionary<string, float>();
        foreach (var preset in Presets.All)
        {
            if (preset.Key != key) continue;
            foreach (var (id, value) in preset.Weights)
                if (values.Count < Weights.Limit && Weights.Available.Any(s => s.defName == id))
                    values[id] = value;
            break;
        }
        if (values.Count != 0) Replace(values);
        else Messages.Message("HSKO.Unavailable".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    private void CopyMenu()
    {
        var choices = new List<FloatMenuOption>();
        foreach (var other in Current.Game.outfitDatabase.AllOutfits)
        {
            if (other == policy || Weights.For(other).Length == 0) continue;
            choices.Add(new FloatMenuOption(other.label, () => Replace(Weights.Read(other))));
        }
        if (choices.Count != 0) Find.WindowStack.Add(new FloatMenu(choices));
        else Messages.Message("HSKO.NoCopy".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    public override void DoWindowContents(Rect rect)
    {
        var font = Text.Font;
        var anchor = Text.Anchor;
        var color = GUI.color;
        try
        {
            float w = rect.width;
            float h = rect.height;
            float split = Mathf.Round(w * 0.39f);
            float x = split + 16f;
            float half = (w - x - 8f) / 2f;
            Text.Anchor = TextAnchor.MiddleLeft;
            Text.Font = GameFont.Medium;
            string title = "HSKO.EditorTitle".Translate(policy.label);
            Widgets.Label(new Rect(0f, 0f, w - 32f, 34f), title.Truncate(w - 32f));
            Text.Font = GameFont.Small;
            GUI.color = Muted;
            Widgets.LabelFit(new Rect(0f, 34f, w, 28f), "HSKO.Summary".Translate());
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(0f, 66f, w);
            Widgets.LabelFit(new Rect(0f, 72f, split, 26f), "HSKO.Available".Translate(matches.Count));
            Widgets.LabelFit(new Rect(x, 72f, w - x, 26f), "HSKO.Selected".Translate(selected.Count, Weights.Limit));

            search.OnGUI(new Rect(0f, 102f, split, 30f), Refresh);
            if (!search.filter.Active && !search.CurrentlyFocused())
            {
                GUI.color = Muted;
                Widgets.LabelFit(new Rect(34f, 102f, split - 40f, 30f), "HSKO.Search".Translate());
                GUI.color = Color.white;
            }
            var role = new Rect(x, 101f, half, 32f);
            var copy = new Rect(role.xMax + 8f, role.y, half, role.height);
            if (Widgets.ButtonText(role, "HSKO.Preset".Translate()))
                Find.WindowStack.Add(new FloatMenu(Presets.All.Select(p =>
                    new FloatMenuOption(p.Key.Translate(), () => ApplyPreset(p.Key))).ToList()));
            if (Widgets.ButtonText(copy, "HSKO.Copy".Translate())) CopyMenu();
            TooltipHandler.TipRegion(role, "HSKO.PresetTip".Translate());
            TooltipHandler.TipRegion(copy, "HSKO.CopyTip".Translate());

            float height = h - 230f;
            DrawList(new Rect(0f, 142f, split, height), matches, ref leftScroll, false);
            DrawList(new Rect(x, 142f, w - x, height), selected, ref rightScroll, true);

            GUI.color = Muted;
            var hint = new Rect(0f, h - 86f, w, 36f);
            Widgets.LabelFit(hint, "HSKO.Legend".Translate());
            TooltipHandler.TipRegion(hint, "HSKO.WeightTip".Translate());
            GUI.color = Color.white;
            Widgets.DrawLineHorizontal(0f, h - 48f, w);
            if (Widgets.ButtonText(new Rect(0f, h - 37f, 160f, 37f), "HSKO.Reset".Translate()))
                Replace(new Dictionary<string, float>());
            if (Widgets.ButtonText(new Rect(w - 302f, h - 37f, 146f, 37f), "HSKO.Cancel".Translate()))
                Close();
            if (Widgets.ButtonText(new Rect(w - 146f, h - 37f, 146f, 37f), "HSKO.Save".Translate()))
                Save();
        }
        finally
        {
            GUI.color = color;
            Text.Anchor = anchor;
            Text.Font = font;
        }
    }

    private void DrawList(Rect panel, List<StatDef> stats, ref Vector2 scroll, bool active)
    {
        Widgets.DrawMenuSection(panel);
        if (stats.Count == 0)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = Muted;
            Widgets.Label(panel.ContractedBy(16f), (active ? "HSKO.Empty" : "HSKO.NoResults").Translate());
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.MiddleLeft;
            return;
        }
        Rect outer = panel.ContractedBy(4f);
        Rect view = new(0f, 0f, outer.width - 18f, stats.Count * RowHeight);
        scroll.y = Mathf.Clamp(scroll.y, 0f, Mathf.Max(0f, view.height - outer.height));
        Widgets.BeginScrollView(outer, ref scroll, view);
        try
        {
            int first = Math.Max(0, Mathf.FloorToInt(scroll.y / RowHeight));
            int end = Math.Min(stats.Count, Mathf.CeilToInt((scroll.y + outer.height) / RowHeight));
            for (int i = first; i < end; i++)
            {
                var row = new Rect(0f, i * RowHeight, view.width, RowHeight);
                if (i % 2 == 0) Widgets.DrawLightHighlight(row);
                Widgets.DrawHighlightIfMouseover(row);
                var stat = stats[i];
                if (active)
                {
                    if (!DrawWeight(row, stat)) continue;
                    draft.Remove(stat.defName);
                    selected.RemoveAt(i);
                    Refresh();
                }
                else
                {
                    if (!DrawChoice(row, stat)) continue;
                    if (selected.Count >= Weights.Limit)
                    {
                        Messages.Message("HSKO.Limit".Translate(Weights.Limit), MessageTypeDefOf.RejectInput, false);
                        break;
                    }
                    draft.Add(stat.defName, 1f);
                    selected.Add(stat);
                    matches.RemoveAt(i);
                    search.noResultsMatched = matches.Count == 0;
                    rightScroll.y = selected.Count * RowHeight;
                }
                // A click moved this row to the other list. Recompute the visible range next frame.
                break;
            }
        }
        finally
        {
            Widgets.EndScrollView();
        }
    }

    private static void StatLabel(Rect rect, StatDef stat)
    {
        string title = stat.label.NullOrEmpty() ? stat.defName : stat.LabelCap.ToString();
        Widgets.Label(rect, title.Truncate(rect.width));
        if (Mouse.IsOver(rect))
            TooltipHandler.TipRegion(rect, title + " (" + stat.defName + ")\n\n" + stat.description);
    }

    private static bool DrawChoice(Rect row, StatDef stat)
    {
        float width = row.width - 42f;
        StatLabel(new Rect(8f, row.y + 1f, width, 24f), stat);
        Text.Font = GameFont.Tiny;
        GUI.color = Muted;
        string category = stat.category?.LabelCap.ToString();
        Widgets.Label(new Rect(8f, row.y + 23f, width, 18f),
            (category.NullOrEmpty() ? stat.defName : category).Truncate(width));
        Text.Font = GameFont.Medium;
        GUI.color = Positive;
        Widgets.Label(new Rect(row.xMax - 26f, row.y, 24f, row.height), "+");
        Text.Font = GameFont.Small;
        GUI.color = Color.white;
        return Widgets.ButtonInvisible(row);
    }

    // Return true when the player removes this stat.
    private bool DrawWeight(Rect row, StatDef stat)
    {
        float y = row.center.y;
        float slider = row.width < 380f ? 0f : Math.Min(146f, row.width * 0.26f);
        float start = row.xMax - 152f - slider;
        StatLabel(new Rect(8f, row.y, start - 14f, row.height), stat);
        float value = draft[stat.defName];
        if (Widgets.ButtonText(new Rect(start, y - 13f, 26f, 26f), "-")) value -= Step;
        // Quantize once below. The vanilla slider can report a change and play a sound
        // every frame when its rounded float differs from the stored tenth by one ULP.
        if (slider > 0f)
            value = Widgets.HorizontalSlider(new Rect(start + 30f, y - 6f, slider - 8f, 14f),
                value, -MaxWeight, MaxWeight);
        if (Widgets.ButtonText(new Rect(start + 26f + slider, y - 13f, 26f, 26f), "+")) value += Step;
        value = Mathf.Clamp(Mathf.Round(value * 10f) / 10f, -MaxWeight, MaxWeight);
        if (value != draft[stat.defName]) draft[stat.defName] = value;
        var number = new Rect(row.xMax - 96f, row.y, 56f, row.height);
        Text.Anchor = TextAnchor.MiddleCenter;
        GUI.color = value < 0f ? Negative : value > 0f ? Positive : Muted;
        Widgets.Label(number, value.ToString("+0.0;-0.0;0.0"));
        GUI.color = Color.white;
        Text.Anchor = TextAnchor.MiddleLeft;
        TooltipHandler.TipRegion(number, "HSKO.WeightTip".Translate());
        return Widgets.ButtonImage(new Rect(row.xMax - 27f, y - 9f, 18f, 18f),
            TexButton.CloseXSmall, tooltip: "HSKO.Remove".Translate());
    }
}
