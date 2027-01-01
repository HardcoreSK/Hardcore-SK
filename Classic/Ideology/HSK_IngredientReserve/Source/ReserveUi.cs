using System.Collections.Generic;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HskLocal;

internal static class ReserveUi
{
    // Keep settings on the bill's lifetime, even for bills in the clipboard.
    private sealed class Options
    {
        internal bool enabled;
        internal bool emergency = true;
    }

    private static readonly ConditionalWeakTable<Bill_Production, Options> settings = new();
    private static readonly Dictionary<RecipeDef, bool> foodRecipes = new();

    internal static bool Enabled(Bill_Production bill) =>
        bill != null && settings.TryGetValue(bill, out var options) && options.enabled;

    internal static bool AllowEmergency(Bill_Production bill) =>
        bill == null || !settings.TryGetValue(bill, out var options) || options.emergency;

    internal static void Set(Bill_Production bill, bool enabled, bool allowEmergency)
    {
        if (bill == null || (Enabled(bill) == enabled && AllowEmergency(bill) == allowEmergency)) return;
        if (!enabled && allowEmergency)
            settings.Remove(bill);
        else
        {
            var options = settings.GetValue(bill, _ => new Options());
            options.enabled = enabled;
            options.emergency = allowEmergency;
        }
        ReserveLedger.Invalidate();
    }

    internal static void Install(Harmony h)
    {
        HarmonyMethod Patch(string name) => new HarmonyMethod(typeof(ReserveUi), name);
        h.Patch(AccessTools.DeclaredMethod(typeof(Bill_Production), nameof(Bill_Production.ExposeData)),
            postfix: Patch(nameof(Expose)));
        h.Patch(AccessTools.DeclaredMethod(typeof(Bill_Production), nameof(Bill_Production.Clone)),
            postfix: Patch(nameof(Copy)));
        h.Patch(AccessTools.DeclaredMethod(typeof(Dialog_BillConfig), "DoIngredientConfigPane"),
            prefix: Patch(nameof(Controls)));
        h.Patch(AccessTools.DeclaredMethod(typeof(InspectPaneFiller), "DrawInspectStringFor"),
            transpiler: Patch(nameof(InspectSelection)));

        // Better Workbench Management can copy settings without calling Bill.Clone.
        if (!ModsConfig.IsActive("falconne.bwm")) return;
        var storage = AccessTools.TypeByName("ImprovedWorkbenches.ExtendedBillDataStorage");
        var mirror = storage == null ? null : AccessTools.DeclaredMethod(storage, "MirrorBills",
            new[] { typeof(Bill_Production), typeof(Bill_Production), typeof(bool) });
        if (mirror != null) h.Patch(mirror, postfix: Patch(nameof(Mirror)));
    }

    private static void Expose(Bill_Production __instance)
    {
        if (Scribe.mode != LoadSaveMode.Saving && Scribe.mode != LoadSaveMode.LoadingVars) return;
        bool enabled = Enabled(__instance);
        bool emergency = AllowEmergency(__instance);
        Scribe_Values.Look(ref enabled, "hskReserveIngredients", false);
        Scribe_Values.Look(ref emergency, "hskReserveEmergency", true);
        if (Scribe.mode == LoadSaveMode.LoadingVars) Set(__instance, enabled, emergency);
    }

    private static void Copy(Bill_Production __instance, Bill __result)
    {
        if (__result is Bill_Production clone) Set(clone, Enabled(__instance), AllowEmergency(__instance));
    }

    private static void Mirror(Bill_Production __0, Bill_Production __1)
    {
        if (__0 != null && __1 != null && __0.recipe == __1.recipe)
            Set(__1, Enabled(__0), AllowEmergency(__0));
    }

    private static bool CanUseFood(RecipeDef recipe)
    {
        if (foodRecipes.TryGetValue(recipe, out var food)) return food;
        foreach (var ingredient in recipe.ingredients)
            foreach (var def in ingredient.filter.AllowedThingDefs)
                if (ReserveHunger.FoodIngredient(def)) return foodRecipes[recipe] = true;
        return foodRecipes[recipe] = false;
    }

    // Only the scrollable filter loses height. Its bottom edge and search radius stay put.
    private static void Controls(Bill_Production ___bill, float x, ref float y, float width, ref float height)
    {
        var bill = ___bill;
        if (!ReserveLedger.Supported(bill)) return;
        bool enabled = Enabled(bill);
        bool emergency = AllowEmergency(bill);
        GameFont font = Text.Font;
        try
        {
            Text.Font = GameFont.Small;
            var row = new Rect(x + 2f, y, width - 4f, 24f);
            Toggle(row, "HSKIR_Reserve", ref enabled);
            if (Mouse.IsOver(row))
                TooltipHandler.TipRegion(row, new TipSignal(() => Description(bill), bill.GetHashCode() ^ 0x5D1A8));
            float used = 28f;
            if (enabled && CanUseFood(bill.recipe))
            {
                row.y += 28f;
                Toggle(row, "HSKIR_Emergency", ref emergency);
                TooltipHandler.TipRegion(row, "HSKIR_EmergencyTip".Translate());
                used += 28f;
            }
            Set(bill, enabled, emergency);
            y += used;
            height -= used;
        }
        finally
        {
            Text.Font = font;
        }
    }

    private static void Toggle(Rect row, string key, ref bool value)
    {
        string label = key.Translate();
        float available = row.width - 30f;
        if (Text.CalcSize(label).x > available) label = (key + "Short").Translate();
        Widgets.DrawHighlightIfMouseover(row);
        Widgets.CheckboxLabeled(row, label.Truncate(available), ref value);
    }

    private static string Description(Bill_Production bill)
    {
        string tip = "HSKIR_ReserveTip".Translate();
        string status = ReserveLedger.Describe(bill);
        return string.IsNullOrEmpty(status) ? tip : status + "\n\n" + tip;
    }

    // Limit this to the selection pane. Tooltips, trade lists and map scans also use
    // GetInspectString, and individual Thing subclasses may override that method.
    private static IEnumerable<CodeInstruction> InspectSelection(IEnumerable<CodeInstruction> instructions)
    {
        var getString = AccessTools.Method(typeof(ISelectable), nameof(ISelectable.GetInspectString));
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (!instruction.Calls(getString)) continue;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(ReserveUi), nameof(Inspect));
        }
    }

    internal static string Inspect(string text, ISelectable sel)
    {
        if (sel is not Thing thing || !thing.Spawned || thing.def.category != ThingCategory.Item) return text;
        var status = ReserveLedger.Describe(thing);
        if (string.IsNullOrEmpty(status)) return text;
        return string.IsNullOrEmpty(text) ? status : status + "\n" + text;
    }
}
