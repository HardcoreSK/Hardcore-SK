using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskToolPolicies;

public sealed class PawnColumnWorker_ToolPolicy : PawnColumnWorker
{
    public override int GetMinHeaderHeight(PawnTable table) => Math.Max(65, base.GetMinHeaderHeight(table));
    public override int GetMinWidth(PawnTable table) => Math.Max(154, base.GetMinWidth(table));
    public override int GetOptimalWidth(PawnTable table) => Math.Max(166, GetMinWidth(table));
    public override int GetMaxWidth(PawnTable table) => Math.Max(192, GetMinWidth(table));

    public override int Compare(Pawn a, Pawn b)
    {
        var manager = ToolManager.Current;
        return string.Compare(manager?.Get(a)?.name, manager?.Get(b)?.name, StringComparison.CurrentCultureIgnoreCase);
    }

    public override void DoHeader(Rect rect, PawnTable table)
    {
        base.DoHeader(rect, table);
        var manager = ToolManager.Current;
        if (manager == null) return;
        var button = new Rect(rect.x, rect.yMax - 65f, rect.width, 32f);
        TooltipHandler.TipRegion(button, "HSKTP_Bonus".Translate() + "\n\n" + "HSKTP_ManageTip".Translate());
        if (!Widgets.ButtonText(button, "HSKTP_Manage".Translate())) return;
        var options = new List<FloatMenuOption>
        {
            new("HSKTP_New".Translate(), () => ToolPolicyEditor.Open(table))
        };
        foreach (var policy in manager.policies)
            options.Add(new FloatMenuOption("HSKTP_Edit".Translate(policy.name), () => ToolPolicyEditor.Open(table, policy)));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    public override void DoCell(Rect rect, Pawn pawn, PawnTable table)
    {
        var manager = ToolManager.Current;
        if (manager == null || pawn?.outfits == null || pawn.inventory == null) return;
        var current = manager.Get(pawn);
        var button = rect.ContractedBy(0f, 2f);
        string label = current?.name ?? (button.width < 102f ? "HSKTP_NoneShort" : "HSKTP_None").Translate().ToString();
        Widgets.Dropdown<Pawn, ToolPolicy>(button, pawn, manager.Get, target => Options(manager, target, table),
            label.Truncate(button.width - 6f), dragLabel: label, paintable: true);
        if (Mouse.IsOver(button))
        {
            string detail = current == null ? "HSKTP_NoneTip".Translate().ToString()
                : label + "\n" + string.Join(", ", current.roles.Select(role => ToolCatalog.Label(role)));
            TooltipHandler.TipRegion(button, detail + "\n\n" + "HSKTP_Drag".Translate());
        }
    }

    private static IEnumerable<Widgets.DropdownMenuElement<ToolPolicy>> Options(
        ToolManager manager, Pawn pawn, PawnTable table)
    {
        void Assign(ToolPolicy policy)
        {
            if (manager.Get(pawn) == policy) return;
            manager.Assign(pawn, policy);
            table.SetDirty();
        }
        // The first null payload is the target of painting "No policy" across rows.
        yield return new() { option = new FloatMenuOption("HSKTP_None".Translate(), () => Assign(null)) };
        foreach (var policy in manager.policies)
            yield return new() { payload = policy, option = new FloatMenuOption(policy.name, () => Assign(policy)) };
        var current = manager.Get(pawn);
        if (current != null)
            yield return new() { option = new FloatMenuOption("HSKTP_Edit".Translate(current.name),
                () => ToolPolicyEditor.Open(table, current, pawn)) };
        yield return new() { option = new FloatMenuOption("HSKTP_ForPawn".Translate(pawn.LabelShortCap),
            () => ToolPolicyEditor.Open(table, owner: pawn)) };
    }
}

internal sealed class ToolPolicyEditor : Window
{
    private readonly PawnTable table;
    private readonly ToolManager manager;
    private readonly ToolPolicy editing;
    private readonly Pawn owner;
    private Pawn sample;
    private bool CreatingForPawn => owner != null && editing == null;
    private readonly HashSet<string> roles;
    private string name;
    private Vector2 scroll;
    private bool focus = true;
    private const float Row = 34f;

    public override Vector2 InitialSize => new(Math.Min(UI.screenWidth - 20, 560),
        Math.Min(UI.screenHeight - 20, Math.Min(712f, 332f + ToolCatalog.Roles.Length * Row)));

    internal static void Open(PawnTable table, ToolPolicy policy = null, Pawn owner = null)
        => Find.WindowStack.Add(new ToolPolicyEditor(table, policy, owner));

    private ToolPolicyEditor(PawnTable table, ToolPolicy policy, Pawn owner)
    {
        this.table = table;
        this.owner = owner;
        manager = ToolManager.Current;
        editing = policy;
        var source = editing ?? (owner == null ? null : manager.Get(owner));
        roles = source == null ? new() : new(source.roles.Where(role => ToolCatalog.Roles.Contains(role)));
        name = editing?.name ?? (owner == null ? "HSKTP_Default".Translate().ToString() : owner.LabelShortCap.ToString());
        if (editing == null)
        {
            var stem = name;
            for (int i = 2; Duplicate(name); i++) name = stem + " " + i;
        }
        forcePause = true;
        absorbInputAroundWindow = true;
        doCloseX = true;
    }

    private bool Duplicate(string value) => manager.policies.Any(p => p != editing &&
        string.Equals(p.name, value, StringComparison.CurrentCultureIgnoreCase));

    private void FillFrom(Pawn pawn)
    {
        if (!AssignedWork.CanRead(pawn))
        {
            Messages.Message("HSKTP_NoSample".Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }
        // Only the editor's draft changes. The selected sample never becomes
        // the owner of a policy opened from the column header.
        var selected = AssignedWork.Read(pawn);
        roles.Clear();
        roles.UnionWith(selected);
        sample = pawn;
        scroll = Vector2.zero;
    }

    private void SelectWork()
    {
        if (owner != null)
        {
            FillFrom(owner);
            return;
        }
        var options = new List<FloatMenuOption>();
        foreach (var pawn in table.PawnsListForReading.Where(AssignedWork.CanRead)
                     .OrderBy(p => p.LabelShort, StringComparer.CurrentCultureIgnoreCase))
        {
            options.Add(new FloatMenuOption(pawn.LabelShortCap, () => FillFrom(pawn)));
        }
        if (options.Count > 0) Find.WindowStack.Add(new FloatMenu(options));
        else Messages.Message("HSKTP_NoSample".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    private void DrawWorkButton(float width)
    {
        var button = new Rect(0, 136, 244, 34);
        var source = new Rect(button.xMax + 14, button.y, width - button.width - 14, button.height);
        var pawn = owner ?? sample;
        string label = pawn == null ? "HSKTP_SelectSample".Translate().ToString()
            : "HSKTP_Sample".Translate(pawn.LabelShortCap).ToString();
        string tip = owner == null ? "HSKTP_FillGeneral".Translate().ToString()
            : "HSKTP_FillPersonal".Translate(owner.LabelShortCap).ToString();
        TooltipHandler.TipRegion(new Rect(0, button.y, width, button.height),
            tip + "\n\n" + "HSKTP_FillTip".Translate());
        if (Widgets.ButtonText(button, "HSKTP_FromWork".Translate())) SelectWork();
        Widgets.Label(source, label.Truncate(source.width));
    }

    public override void DoWindowContents(Rect rect)
    {
        var font = Text.Font;
        var anchor = Text.Anchor;
        try
        {
            float w = rect.width, h = rect.height;
            Text.Font = GameFont.Medium;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(0, 0, w - 32, 34), "HSKTP_Title".Translate());
            Text.Font = GameFont.Small;
            var hint = CreatingForPawn ? "HSKTP_PersonalTip".Translate(owner.LabelShortCap)
                : (editing == null ? "HSKTP_NewTip" : "HSKTP_EditTip").Translate();
            Widgets.Label(new Rect(0, 36, w, 52), hint);
            Widgets.Label(new Rect(0, 94, 98, 32), "HSKTP_Name".Translate());
            GUI.SetNextControlName("HSKTP_NameField");
            name = Widgets.TextField(new Rect(100, 94, w - 100, 32), name, 48);
            if (focus) { GUI.FocusControl("HSKTP_NameField"); focus = false; }
            DrawWorkButton(w);
            Widgets.Label(new Rect(0, 180, w, 28), "HSKTP_Roles".Translate(roles.Count, ToolCatalog.Roles.Length));
            Widgets.DrawLineHorizontal(0, 210, w);
            var view = new Rect(0, 0, w - 18, ToolCatalog.Roles.Length * Row);
            Widgets.BeginScrollView(new Rect(0, 217, w, h - 268), ref scroll, view);
            try
            {
                for (int i = 0; i < ToolCatalog.Roles.Length; i++)
                {
                    var role = ToolCatalog.Roles[i];
                    var row = new Rect(0, i * Row, view.width, Row);
                    if (i % 2 == 0) Widgets.DrawLightHighlight(row);
                    Widgets.DrawHighlightIfMouseover(row);
                    if (Mouse.IsOver(row))
                    {
                        var tools = ToolCatalog.Candidates(role).Select(def => def.LabelCap.ToString());
                        TooltipHandler.TipRegion(row, "HSKTP_Bonus".Translate() + "\n\n" + string.Join("\n", tools));
                    }
                    bool enabled = roles.Contains(role);
                    Widgets.CheckboxLabeled(row.ContractedBy(6f, 2f), ToolCatalog.Label(role), ref enabled);
                    if (enabled) roles.Add(role);
                    else roles.Remove(role);
                }
            }
            finally { Widgets.EndScrollView(); }
            Widgets.DrawLineHorizontal(0, h - 46, w);
            float width = (w - 20) / 3;
            if (editing != null && Widgets.ButtonText(new Rect(0, h - 34, width, 34), "HSKTP_Delete".Translate()))
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    "HSKTP_ConfirmDelete".Translate(editing.name), Delete, destructive: true));
            if (Widgets.ButtonText(new Rect(width + 10, h - 34, width, 34), "HSKTP_Cancel".Translate())) Close();
            var save = CreatingForPawn ? "HSKTP_Assign" : "HSKTP_Save";
            if (Widgets.ButtonText(new Rect(w - width, h - 34, width, 34), save.Translate())) Save();
        }
        finally { Text.Font = font; Text.Anchor = anchor; }
    }

    public override void OnAcceptKeyPressed() => Save();

    private void Save()
    {
        string value = name.Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", " ").Trim();
        string error = value.Length == 0 ? "HSKTP_EmptyName" : Duplicate(value) ? "HSKTP_Duplicate"
            : roles.Count == 0 ? "HSKTP_EmptyRoles" : null;
        if (error != null)
        {
            Messages.Message(error.Translate(), MessageTypeDefOf.RejectInput, false);
            return;
        }
        var policy = editing ?? manager.Create(value);
        policy.name = value;
        policy.roles.Clear();
        policy.roles.AddRange(ToolCatalog.Roles.Where(roles.Contains));
        manager.Changed(policy);
        if (CreatingForPawn) manager.Assign(owner, policy);
        table.SetDirty();
        Close();
    }

    private void Delete()
    {
        manager.Delete(editing);
        table.SetDirty();
        Close();
    }
}
