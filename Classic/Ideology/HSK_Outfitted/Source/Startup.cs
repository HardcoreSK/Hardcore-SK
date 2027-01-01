using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HSK.Outfitted;

[StaticConstructorOnStartup]
internal static class Startup
{
    static Startup()
    {
        foreach (var id in new[] { "mitasamodel.outfitted.temporary", "mitasamodel.outfitted",
                                   "notfood.outfitted", "lordkuper.outfitmanager" })
        {
            if (!ModsConfig.IsActive(id)) continue;
            Log.Error($"[HSK Outfitted] Disabled due to active {id}. Use only one apparel optimizer.");
            return;
        }
        new Harmony("hsk.local.outfitted").PatchAll(typeof(Startup).Assembly);
        Log.Message("[HSK Outfitted] Apparel priorities loaded.");
    }
}

[HarmonyPatch(typeof(Dialog_ManageApparelPolicies), "DoContentsRect")]
internal static class OpenEditor
{
    private static readonly AccessTools.FieldRef<Dialog_ManagePolicies<ApparelPolicy>, ApparelPolicy> Selected =
        AccessTools.FieldRefAccess<Dialog_ManagePolicies<ApparelPolicy>, ApparelPolicy>("policyInt");

    private static void Prefix(Dialog_ManageApparelPolicies __instance, ref Rect rect)
    {
        var policy = Selected(__instance);
        if (policy == null) return;
        // Reserve space inside the filter panel. [KV] Save Settings owns the upper-right header.
        var button = new Rect(rect.x, rect.y, rect.width, 32f);
        rect.yMin += 38f;
        int count = Weights.For(policy).Length;
        string label = count == 0 ? "HSKO.Open".Translate() : "HSKO.Active".Translate(count);
        if (Widgets.ButtonText(button, label))
            Find.WindowStack.Add(new Editor(policy));
        TooltipHandler.TipRegion(button, "HSKO.OpenTip".Translate());
    }
}
// The two rows of [KV] buttons reach y=85. Vanilla starts drawing the policy icons at y=74.
// Only inset the apparel dialog and leave other shared policy dialogs untouched.
[HarmonyPatch(typeof(Dialog_ManagePolicies<ApparelPolicy>), nameof(Window.DoWindowContents))]
internal static class SaveSettingsSpacing
{
    private static bool Prepare() => ModsConfig.IsActive("savestoragesettings.kv.rw.fishtmp");

    private static void Prefix(Window __instance, ref Rect inRect)
    {
        if (__instance is Dialog_ManageApparelPolicies) inRect.yMin += 16f;
    }
}
