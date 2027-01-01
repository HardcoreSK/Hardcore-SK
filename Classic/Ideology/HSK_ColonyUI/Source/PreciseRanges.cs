using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class PreciseRanges
{
    private const float Gutter = 26f;

    static PreciseRanges()
    {
        var harmony = new Harmony("hsk.custom.preciseranges");
        harmony.Patch(AccessTools.Method(typeof(ThingFilterUI), "DrawHitPointsFilterConfig"),
            prefix: new HarmonyMethod(typeof(PreciseRanges), nameof(HitPoints)));
        harmony.Patch(AccessTools.Method(typeof(ThingFilterUI), "DrawQualityFilterConfig"),
            prefix: new HarmonyMethod(typeof(PreciseRanges), nameof(Quality)));
        if (ModsConfig.IsActive("kebabebak.hsk.kebab.limits")) StackEditor.Install(harmony);
    }

    // Reserve a separate hit target. The original drag controls retain the entire
    // remaining row, including their labels, mouse capture and keyboard modifiers.
    private static bool Pencil(float right, float y, float height)
    {
        var rect = new Rect(right - 21f, y + (height - 20f) * .5f, 20f, 20f);
        if (Mouse.IsOver(rect)) TooltipHandler.TipRegion(rect, "HSKR_Edit".Translate());
        return Widgets.ButtonImage(rect, TexButton.Rename);
    }

    private static void HitPoints(ref float __0, ref float __1, ThingFilter __2)
    {
        __1 -= Gutter;
        if (!Pencil(__1 + Gutter, __0, 32f)) return;
        var range = __2.AllowedHitPointsPercents;
        int min = Mathf.RoundToInt(range.min * 100), max = Mathf.RoundToInt(range.max * 100);
        Find.WindowStack.Add(new RangeEditor("HSKR_HitPoints", min, max, 0, 100,
            (lo, hi) => __2.AllowedHitPointsPercents = new FloatRange(lo / 100f, hi / 100f)));
    }

    private static void Quality(ref float __0, ref float __1, ThingFilter __2)
    {
        __1 -= Gutter;
        if (!Pencil(__1 + Gutter, __0, 32f)) return;
        var range = __2.AllowedQualityLevels;
        Find.WindowStack.Add(new RangeEditor("HSKR_Quality", (int)range.min + 1, (int)range.max + 1,
            1, QualityUtility.QualityCount, (lo, hi) => __2.AllowedQualityLevels =
                new QualityRange((QualityCategory)(lo - 1), (QualityCategory)(hi - 1)), quality: true));
    }

    // The limit mod is optional. Its slider operates in a non-linear space.
    // Reuse the installed conversion and commit methods, including cache
    // invalidation, per-item overrides and overflow handling.
    private static class StackEditor
    {
        private const string Ns = "HSKKebabLimits.";
        private static FieldInfo active, percentage, multistack, expand;
        private static MethodInfo get, commit, similar, display;
        private static Func<int> upper;
        private static Func<float, int> count;
        private static Func<int, float> fraction;

        internal static void Install(Harmony harmony)
        {
            var row = AccessTools.TypeByName(Ns + "StockpileFilterSliderRow");
            var scale = AccessTools.TypeByName(Ns + "LogarithmicStackScale");
            var profile = AccessTools.TypeByName(Ns + "StockpileLimitBundle");
            var store = AccessTools.TypeByName(Ns + "StockpileProfileStore");
            var context = AccessTools.TypeByName(Ns + "ActiveStockpileTabContext");
            var settings = AccessTools.TypeByName(Ns + "KebabLimitsModSettings");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            var draw = row?.GetMethod("DrawSliderOrDirectInput", flags, null,
                new[] { typeof(Rect), typeof(FloatRange).MakeByRefType() }, null);
            active = context?.GetField("ActiveStorageSettings", flags);
            percentage = settings?.GetField("PercentageMode", flags);
            get = store?.GetMethod("Get", new[] { typeof(StorageSettings) });
            similar = profile?.GetProperty("SimilarStackCountRaw")?.GetMethod;
            display = profile?.GetProperty("FilterListDisplayMode")?.GetMethod;
            multistack = profile?.GetField("allowedMultistack");
            expand = profile?.GetField("expandFilterCategories");
            if (profile != null)
                commit = row?.GetMethod("CommitProfileChanges", flags, null, new[] {
                    profile, typeof(FloatRange), typeof(bool), typeof(int), typeof(int), typeof(bool) }, null);
            var maximum = scale?.GetProperty("MaxStackSize")?.GetMethod;
            var absolute = scale?.GetMethod("ToAbsoluteCount", new[] { typeof(float) });
            var normalized = scale?.GetMethod("ToNormalizedFraction", new[] { typeof(int) });
            if (draw == null || active?.FieldType != typeof(StorageSettings) || percentage?.FieldType != typeof(bool)
                || get == null || get.ReturnType != profile || commit == null || similar == null || display == null
                || multistack == null || expand == null || maximum?.ReturnType != typeof(int)
                || absolute?.ReturnType != typeof(int) || normalized?.ReturnType != typeof(float))
            {
                Log.Warning("[HSK Precise Ranges] Unsupported limits API. Keeping the original stack slider.");
                return;
            }
            upper = maximum.CreateDelegate<Func<int>>();
            count = absolute.CreateDelegate<Func<float, int>>();
            fraction = normalized.CreateDelegate<Func<int, float>>();
            harmony.Patch(draw, prefix: new HarmonyMethod(typeof(StackEditor), nameof(Stack)));
        }

        private static void Stack(ref Rect __0, ref FloatRange __1)
        {
            __0.width -= Gutter;
            if (!Pencil(__0.xMax + Gutter, __0.y, __0.height)) return;
            var storage = (StorageSettings)active.GetValue(null);
            if (storage == null) return;
            var range = __1;
            bool percent = (bool)percentage.GetValue(null);
            int Decode(float n) => percent ? Mathf.RoundToInt(n * 100) : count(n);
            float Encode(int n) => percent ? n / 100f : fraction(n);
            int min = Decode(range.min), max = Decode(range.max);
            Find.WindowStack.Add(new RangeEditor(percent ? "HSKR_StackPct" : "KebabLimitsStackLimit",
                min, max, 0, percent ? 100 : upper(), (lo, hi) =>
                {
                    // Preserve fractions that rounded to the same visible value.
                    var next = new FloatRange(lo == min ? range.min : Encode(lo), hi == max ? range.max : Encode(hi));
                    if (next != range) Commit(storage, next);
                }, separate: true));
        }

        private static void Commit(StorageSettings storage, FloatRange next)
        {
            // ITab_Storage clears the context at the end of FillTab. Supply the
            // original storage only for the duration of the native commit.
            var profile = get.Invoke(null, new object[] { storage });
            object previous = active.GetValue(null);
            try
            {
                active.SetValue(null, storage);
                commit.Invoke(null, new[] { profile, next, multistack.GetValue(profile),
                    similar.Invoke(profile, null), display.Invoke(profile, null), expand.GetValue(profile) });
            }
            finally { active.SetValue(null, previous); }
        }
    }
}

internal sealed class RangeEditor : Window
{
    private readonly string title;
    private readonly int lower, upper;
    private readonly bool quality, separate;
    private readonly Action<int, int> commit;
    private string from, to;
    private bool focus = true;
    public override Vector2 InitialSize => new Vector2(414f, quality ? 354f : 232f);

    internal RangeEditor(string titleKey, int min, int max, int lower, int upper,
        Action<int, int> commit, bool quality = false, bool separate = false)
    {
        title = titleKey.Translate();
        this.lower = lower;
        this.upper = upper;
        this.commit = commit;
        this.quality = quality;
        this.separate = separate;
        from = min.ToString();
        to = max.ToString();
        forcePause = absorbInputAroundWindow = doCloseX = true;
    }

    private bool Valid(out int lo, out int hi)
    {
        bool numbers = int.TryParse(from, out lo) & int.TryParse(to, out hi);
        return numbers && lo >= lower && hi <= upper && (separate ? lo < hi : lo <= hi);
    }

    public override void DoWindowContents(Rect rect)
    {
        float col = (rect.width - 14f) * .5f, right = col + 14f;
        Widgets.Label(new Rect(0, 0, rect.width - 28, 26), title);
        Widgets.Label(new Rect(0, 34, col, 24), "HSKR_From".Translate());
        Widgets.Label(new Rect(right, 34, col, 24), "HSKR_To".Translate());
        GUI.SetNextControlName("HSKR_From");
        from = Widgets.TextField(new Rect(0, 58, col, 30f), from, 10);
        GUI.SetNextControlName("HSKR_To");
        to = Widgets.TextField(new Rect(right, 58, col, 30f), to, 10);
        if (focus) { GUI.FocusControl("HSKR_To"); focus = false; }

        bool valid = Valid(out int lo, out int hi);
        var color = GUI.color;
        GUI.color = valid ? ColoredText.SubtleGrayColor : ColorLibrary.RedReadable;
        string hint = valid ? "HSKR_Bounds" : (separate ? "HSKR_Different" : "HSKR_Invalid");
        Widgets.Label(new Rect(0, 95, rect.width, 48), hint.Translate(lower, upper));
        GUI.color = color;
        if (quality)
        {
            for (int n = lower; n <= upper; ++n)
            {
                int i = n - lower;
                var cell = new Rect(i < 4 ? 0 : right, 132f + (i % 4) * 28f, col, 26f);
                if (valid && n >= lo && n <= hi) Widgets.DrawLightHighlight(cell);
                Widgets.LabelFit(cell, "  " + n + "   " + ((QualityCategory)(n - 1)).GetLabel());
            }
        }

        if (Widgets.ButtonText(new Rect(0, rect.height - 36, col, 34), "HSKR_Reset".Translate()))
        {
            from = lower.ToString();
            to = upper.ToString();
        }
        GUI.color = valid ? color : ColoredText.SubtleGrayColor;
        if (Widgets.ButtonText(new Rect(right, rect.height - 36, col, 34), "Accept".Translate())) Apply();
        GUI.color = color;
    }

    public override void OnAcceptKeyPressed()
    {
        Event.current?.Use();
        Apply();
    }

    private void Apply()
    {
        if (!Valid(out int lo, out int hi)) return;
        commit(lo, hi);
        Close();
    }
}
