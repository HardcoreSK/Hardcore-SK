using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HSK.Logistics;

// Keep only value data. Haulers, stacks and whole stores may disappear before the next load.
public sealed class Delivery : IExposable
{
    public string DefName;
    public int Units, Ticks, EndTick;
    public IntVec3 From, To;
    public bool Backpack;

    public void ExposeData()
    {
        Scribe_Values.Look(ref DefName, "resource");
        Scribe_Values.Look(ref Units, "units");
        Scribe_Values.Look(ref Ticks, "ticks");
        Scribe_Values.Look(ref EndTick, "endTick");
        Scribe_Values.Look(ref From, "from");
        Scribe_Values.Look(ref To, "to");
        Scribe_Values.Look(ref Backpack, "backpack");
    }
}

public sealed class DeliveryHistory : MapComponent
{
    public const int Limit = 512;
    private List<Delivery> rows = new();
    public IReadOnlyList<Delivery> Rows => rows;
    public DeliveryHistory(Map map) : base(map) { }

    internal void Record(Delivery delivery)
    {
        if (rows.Count >= Limit) rows.RemoveAt(0);
        rows.Add(delivery);
    }

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref rows, "deliveries", LookMode.Deep);
        if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
        rows ??= new List<Delivery>();
        rows.RemoveAll(r => r == null || string.IsNullOrEmpty(r.DefName) || r.Units <= 0 || r.Ticks < 0);
        if (rows.Count > Limit) rows.RemoveRange(0, rows.Count - Limit);
    }
}

public static class Analytics
{
    public static void Open(Map map)
    {
        if (map != null) Find.WindowStack.Add(new DeliveryWindow(map.GetComponent<DeliveryHistory>()));
    }

    // Drivers are discarded on cancellation and on load. A weak key avoids keeping old
    // pawns/maps alive. Only trips for which we saw the start and the drop are counted.
    private sealed class Leg
    {
        public IntVec3 From;
        public int Start;
        public bool Backpack;
    }
    private static readonly ConditionalWeakTable<JobDriver, Leg> active = new();

    [HarmonyPatch(typeof(JobDriver), nameof(JobDriver.Notify_Starting))]
    private static class StartTrip
    {
        private static void Postfix(JobDriver __instance)
        {
            if (!LogisticsSettings.Track) return;
            var job = __instance.job;
            bool backpack = job?.def?.defName == "UnloadYourHauledInventory";
            if (!backpack && (job?.def != JobDefOf.HaulToCell || job.haulMode != HaulMode.ToCellStorage)) return;
            var pawn = __instance.pawn;
            if (pawn?.Map == null || pawn.Faction != Faction.OfPlayer) return;
            var item = job.targetA.Thing;
            active.Remove(__instance);
            active.Add(__instance, new Leg {
                Backpack = backpack, Start = Find.TickManager.TicksGame,
                From = !backpack && item?.Map == pawn.Map ? item.Position : pawn.Position
            });
        }
    }

    // Both vanilla and Pick Up And Haul use the direct, whole-hand overload from
    // Toils_Haul.PlaceHauledThingInCell. Inspect the cell delta, never job.count,
    // success alone or the final stack size. A full slot can accept a partial stack
    // and still return false, causing a second stop with the remainder.
    [HarmonyPatch]
    private static class Drop
    {
        private struct Attempt
        {
            public Map Map;
            public Leg Leg;
            public ThingDef Def;
            public long Before;
        }

        private static MethodBase TargetMethod() => AccessTools.DeclaredMethod(typeof(Pawn_CarryTracker),
            nameof(Pawn_CarryTracker.TryDropCarriedThing), new[] {
                typeof(IntVec3), typeof(ThingPlaceMode), typeof(Thing).MakeByRefType(), typeof(Action<Thing, int>)
            });

        private static long Units(IntVec3 cell, Map map, ThingDef def)
        {
            long count = 0;
            var items = cell.GetThingList(map);
            for (int i = 0; i < items.Count; ++i)
                if (items[i].def == def) count += items[i].stackCount;
            return count;
        }

        private static void Prefix(Pawn_CarryTracker __instance, IntVec3 dropLoc, ThingPlaceMode mode, out Attempt __state)
        {
            __state = default;
            if (!LogisticsSettings.Track || mode != ThingPlaceMode.Direct) return;
            var pawn = __instance.pawn;
            var driver = pawn?.jobs?.curDriver;
            if (driver == null || !active.TryGetValue(driver, out var leg)) return;
            var map = pawn.Map;
            var job = driver.job;
            var def = __instance.CarriedThing?.def;
            if (map == null || def == null || job == null || !dropLoc.InBounds(map) ||
                (!leg.Backpack && job.haulMode != HaulMode.ToCellStorage) ||
                job.targetB.HasThing || job.targetB.Cell != dropLoc || dropLoc.GetSlotGroup(map) == null) return;
            __state = new Attempt { Map = map, Leg = leg, Def = def, Before = Units(dropLoc, map, def) };
        }

        private static void Postfix(Pawn_CarryTracker __instance, IntVec3 dropLoc, Attempt __state)
        {
            var leg = __state.Leg;
            if (leg == null) return;
            var map = __state.Map;
            long delta = Units(dropLoc, map, __state.Def) - __state.Before;
            if (delta <= 0 || delta > int.MaxValue) return;
            int now = Find.TickManager.TicksGame;
            map.GetComponent<DeliveryHistory>().Record(new Delivery {
                From = leg.From, To = dropLoc, DefName = __state.Def.defName, Units = (int)delta,
                Ticks = now - leg.Start, EndTick = now, Backpack = leg.Backpack
            });
            // Each subsequent unload leg starts here. Never charge the whole
            // inventory job to every delivered item.
            leg.Start = now;
            leg.From = __instance.pawn.Position;
        }
    }
}

internal sealed class DeliveryWindow : Window
{
    private sealed class Resource
    {
        public string Id, Name;
        public ThingDef Def;
        public long Units, Ticks;
        public int Trips, Longest;
    }

    private readonly DeliveryHistory history;
    private readonly Dictionary<string, Resource> groups = new();
    private readonly List<Delivery> legs = new();
    private List<Resource> resources;
    private bool routes, day;
    private string search = "", selected, summary;
    private Vector2 scroll;
    private const float RowHeight = 50;
    private static readonly Color Muted = new(.71f, .8f, .88f);
    private static readonly Color Accent = new(.45f, .88f, .82f);
    private static readonly Color Fill = new(.14f, .42f, .43f);
    public override Vector2 InitialSize => new(Math.Min(UI.screenWidth - 18, 970), Math.Min(UI.screenHeight - 18, 690));

    public DeliveryWindow(DeliveryHistory history)
    {
        this.history = history;
        forcePause = absorbInputAroundWindow = closeOnClickedOutside = doCloseX = true;
        Refresh();
    }

    private static string Time(long ticks)
    {
        long minutes = ticks * 60 / GenDate.TicksPerHour;
        if (ticks > 0 && minutes == 0) return "HSKLA_UnderMinute".Translate();
        return minutes < 60 ? "HSKLA_Minutes".Translate(minutes.ToString())
            : "HSKLA_Hours".Translate((minutes / 60).ToString(), (minutes % 60).ToString("00"));
    }

    private void Refresh()
    {
        scroll = Vector2.zero;
        groups.Clear();
        legs.Clear();
        long total = 0;
        int cutoff = Find.TickManager.TicksGame - GenDate.TicksPerDay;
        string needle = search.Trim();
        foreach (var row in history.Rows)
        {
            if ((day && row.EndTick < cutoff) || (selected != null && selected != row.DefName)) continue;
            if (!groups.TryGetValue(row.DefName, out var r))
            {
                var def = DefDatabase<ThingDef>.GetNamedSilentFail(row.DefName);
                string name = def?.LabelCap.ToString() ?? row.DefName;
                if (needle.Length > 0 && name.IndexOf(needle, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    row.DefName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;
                groups.Add(row.DefName, r = new Resource { Id = row.DefName, Def = def, Name = name });
            }
            r.Units += row.Units;
            r.Ticks += row.Ticks;
            r.Trips++;
            r.Longest = Math.Max(r.Longest, row.Ticks);
            legs.Add(row);
            total += row.Ticks;
        }
        resources = groups.Values.OrderByDescending(g => g.Ticks).ThenBy(g => g.Name).ToList();
        legs.Sort((a, b) => a.Ticks == b.Ticks ? b.EndTick.CompareTo(a.EndTick) : b.Ticks.CompareTo(a.Ticks));
        summary = "HSKLA_Summary".Translate(legs.Count, Time(total), history.Rows.Count, DeliveryHistory.Limit);
    }

    private static void Label(Rect rect, string text, Color color, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var old = GUI.color;
        var anchor = Text.Anchor;
        GUI.color = color;
        Text.Anchor = align;
        Widgets.Label(rect, text.Truncate(Math.Max(1f, rect.width - 3)));
        Text.Anchor = anchor;
        GUI.color = old;
    }

    private static bool Tab(Rect rect, string key, bool active)
    {
        if (active) Widgets.DrawBoxSolid(rect, Fill);
        return Widgets.ButtonText(rect, key.Translate(), !active) && !active;
    }

    public override void DoWindowContents(Rect rect)
    {
        var font = Text.Font;
        try
        {
            float w = rect.width;
            Text.Font = GameFont.Medium;
            Label(new Rect(0, 0, w - 42, 34), "HSKLA_Title".Translate(), Color.white);
            Text.Font = GameFont.Small;
            Label(new Rect(0, 36, w, 26), summary, Muted);
            float tab = w * .20f;
            if (Tab(new Rect(0, 70, tab - 5, 33), "HSKLA_Resources", !routes))
            { routes = false; selected = null; Refresh(); }
            if (Tab(new Rect(tab, 70, tab - 5, 33), "HSKLA_Routes", routes))
            { routes = true; Refresh(); }
            bool nextDay = day;
            Widgets.CheckboxLabeled(new Rect(w - tab, 74, tab, 26), "HSKLA_Day".Translate(), ref nextDay);
            float left = 2 * tab + 8;
            float size = w - left - tab - 54;
            var field = new Rect(left, 70, size, 33);
            var next = search;
            if (selected == null)
            {
                next = Widgets.TextField(field, search);
                if (next.Length == 0) Label(field.ContractedBy(5), "HSKLA_Search".Translate(), Color.gray);
            }
            else Label(field, groups.TryGetValue(selected, out var r) ? r.Name : selected, Accent);
            if (Widgets.ButtonText(new Rect(left + size + 3, 70, 32, 33), "×"))
            { selected = null; next = ""; Refresh(); }
            if (next != search || nextDay != day) { search = next; day = nextDay; Refresh(); }

            var footer = new Rect(0, rect.height - 30, w, 28);
            string hint = !LogisticsSettings.Track ? "HSKLA_Paused" : routes ? "HSKLA_RouteHint" : "HSKLA_Hint";
            Label(footer, hint.Translate(), LogisticsSettings.Track ? Muted : Color.yellow);
            TooltipHandler.TipRegion(footer, "HSKLA_Method".Translate());
            if (legs.Count == 0)
            {
                var empty = history.Rows.Count > 0 ? "HSKLA_NoMatch" : LogisticsSettings.Track ? "HSKLA_Empty" : "HSKLA_Off";
                Label(new Rect(0, 150, w, 42), empty.Translate(),
                    Muted, TextAnchor.MiddleCenter);
                return;
            }

            float width = w - 18;
            Headings(width);
            var viewport = new Rect(0, 144, w, rect.height - 180);
            int count = routes ? legs.Count : resources.Count;
            Widgets.BeginScrollView(viewport, ref scroll, new Rect(0, 0, width, count * RowHeight));
            try
            {
                for (int i = Math.Max(0, (int)(scroll.y / RowHeight)); i < count && i * RowHeight < scroll.y + viewport.height; ++i)
                {
                    var row = new Rect(0, i * RowHeight, width, RowHeight - 2);
                    if ((i & 1) == 0) Widgets.DrawLightHighlight(row);
                    if (routes) RouteRow(row, legs[i]);
                    else if (ResourceRow(row, resources[i]))
                    {
                        selected = resources[i].Id;
                        routes = true;
                        Refresh();
                        break;
                    }
                }
            }
            finally { Widgets.EndScrollView(); }
        }
        finally { Text.Font = font; }
    }

    private void Headings(float w)
    {
        void Header(float start, float end, string key, bool right = true)
            => Label(new Rect(w * start + 5, 111, w * (end - start) - 10, 28), key.Translate(),
                Muted, right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        Header(0, .30f, "HSKLA_Item", false);
        Header(.30f, .41f, "HSKLA_Units");
        if (routes)
        {
            Header(.41f, .56f, "HSKLA_Time");
            Header(.56f, .78f, "HSKLA_From", false);
            Header(.78f, 1, "HSKLA_To", false);
        }
        else
        {
            Header(.41f, .52f, "HSKLA_Trips");
            Header(.52f, .68f, "HSKLA_Total");
            Header(.68f, .84f, "HSKLA_Mean");
            Header(.84f, 1, "HSKLA_Max");
        }
    }

    private static void Value(Rect row, float start, float end, string value, Color color)
        => Label(new Rect(row.width * start + 5, row.y, row.width * (end - start) - 10, row.height),
            value, color, TextAnchor.MiddleRight);

    private static void Item(Rect row, Resource item, string sub = null)
    {
        if (item.Def != null) Widgets.ThingIcon(new Rect(6, row.y + 7, 33, 33), item.Def);
        float w = .30f * row.width - 48;
        Label(new Rect(46, row.y, w, sub == null ? 43 : 25), item.Name, Color.white);
        if (sub == null) return;
        Text.Font = GameFont.Tiny;
        Label(new Rect(46, row.y + 23, w, 22), sub, Muted);
        Text.Font = GameFont.Small;
    }

    private bool ResourceRow(Rect row, Resource r)
    {
        Widgets.DrawHighlightIfMouseover(row);
        Item(row, r);
        Value(row, .30f, .41f, r.Units.ToString(), Color.white);
        Value(row, .41f, .52f, r.Trips.ToString(), Color.white);
        Value(row, .52f, .68f, Time(r.Ticks), Accent);
        Value(row, .68f, .84f, Time(r.Ticks / r.Trips), Color.white);
        Value(row, .84f, 1, Time(r.Longest), Color.white);
        float fraction = (float)r.Ticks / Math.Max(1, resources[0].Ticks);
        Widgets.DrawBoxSolid(new Rect(46, row.yMax - 6, (.30f * row.width - 48) * fraction, 3), Fill);
        TooltipHandler.TipRegion(row, r.Name + "\n" + "HSKLA_Ticks".Translate(r.Ticks.ToString()) + "\n\n" + "HSKLA_Method".Translate());
        return Widgets.ButtonInvisible(row);
    }

    private void RouteRow(Rect row, Delivery delivery)
    {
        var r = groups[delivery.DefName];
        Item(row, r, (delivery.Backpack ? "HSKLA_Backpack" : "HSKLA_Haul").Translate());
        Value(row, .30f, .41f, delivery.Units.ToString(), Color.white);
        Value(row, .41f, .56f, Time(delivery.Ticks), Accent);
        TooltipHandler.TipRegion(new Rect(0, row.y, row.width * .56f, row.height), r.Name + "\n" +
            "HSKLA_Ticks".Translate(delivery.Ticks) + "\n" +
            "HSKLA_Age".Translate(Time(Math.Max(0, Find.TickManager.TicksGame - delivery.EndTick))) +
            "\n\n" + "HSKLA_Method".Translate());
        Endpoint(row, .56f, delivery.From);
        Endpoint(row, .78f, delivery.To);
    }

    private void Endpoint(Rect row, float start, IntVec3 cell)
    {
        if (!cell.InBounds(history.map)) return;
        var slot = cell.GetSlotGroup(history.map);
        string name = slot == null ? "HSKLA_Ground".Translate().ToString() : SlotGroup.GetGroupLabel(slot);
        var box = new Rect(row.width * start + 3, row.y + 2, row.width * .22f - 6, row.height - 4);
        Widgets.DrawHighlightIfMouseover(box);
        Label(new Rect(box.x + 3, box.y, box.width - 6, 24), name, Accent);
        Text.Font = GameFont.Tiny;
        Label(new Rect(box.x + 3, box.y + 23, box.width - 6, 20), $"{cell.x}, {cell.z}", Muted);
        Text.Font = GameFont.Small;
        TooltipHandler.TipRegion(box, name + "\n" + "HSKLA_Jump".Translate());
        if (!Widgets.ButtonInvisible(box)) return;
        Close();
        CameraJumper.TryJump(cell, history.map);
    }
}
