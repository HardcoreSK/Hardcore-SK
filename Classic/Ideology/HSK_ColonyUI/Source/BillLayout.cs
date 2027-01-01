using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace HskLocal;

[StaticConstructorOnStartup]
internal static class BillLayout
{
    static BillLayout()
    {
        if (!ModsConfig.IsActive("falconne.bwm")) return;
        var type = AccessTools.TypeByName("ImprovedWorkbenches.BillConfig_DoWindowContents_Patch");
        var draw = type == null ? null : AccessTools.DeclaredMethod(type, "DrawFilters");
        if (draw == null || !draw.IsStatic || draw.GetParameters().Length != 2 ||
            draw.GetParameters()[1].ParameterType != typeof(Rect))
        {
            Log.Warning("[HSK Bill Layout] Better Workbench Management changed its drawing method.");
            return;
        }
        new Harmony("hsk.custom.billlayout").Patch(draw,
            transpiler: new HarmonyMethod(typeof(BillLayout), nameof(Reflow)));
    }

    // Both vanilla and Change Style Anytime use the row from H-90 to H-60.
    // What's Missing shifts xMin for BWM's top toolbar, leaving xMax intact.
    internal static Rect FilterRect(Rect inRect)
    {
        float width = Math.Max(1, (int)((inRect.xMax - 2f * Listing.ColumnSpacing) / 3f));
        return new Rect(0f, inRect.yMax - 58f, width, 58f);
    }

    private static void BeginFilters(Listing listing, Rect original, Rect inRect)
    {
        listing.Begin(FilterRect(inRect));
    }

    private static void Away(Listing_Standard listing, string label, ref bool enabled,
        string tooltip, float height, float widthPct)
    {
        listing.CheckboxLabeled(label.Truncate(Math.Max(1f, listing.ColumnWidth - 30f)),
            ref enabled, tooltip, 24f, widthPct);
    }

    private static bool FilterButton(Listing_Standard listing, string label, string tag, float widthPct)
    {
        // The optional checkbox and BWM's normal blank line can differ in height.
        listing.Gap(26f - listing.CurHeight);
        return listing.ButtonText(label.Truncate(Math.Max(1f, listing.ColumnWidth - 12f)), tag, widthPct);
    }

    // Change only the output controls in BWM's postfix. Its click handlers, bill
    // links, top toolbar and the style selector keep their original code.
    private static IEnumerable<CodeInstruction> Reflow(IEnumerable<CodeInstruction> source)
    {
        var code = source.ToList();
        int FindCall(string name, int count) => code.FindIndex(i =>
            i.operand is MethodInfo m && m.Name == name && typeof(Listing).IsAssignableFrom(m.DeclaringType)
            && m.GetParameters().Length == count);
        int begin = FindCall(nameof(Listing.Begin), 1);
        int away = FindCall(nameof(Listing_Standard.CheckboxLabeled), 5);
        int button = FindCall(nameof(Listing_Standard.ButtonText), 3);
        if (begin < 0 || away <= begin || button <= away ||
            !code.Any(x => x.LoadsConstant("IW.OutputFilterSpecificLabel")) ||
            !code.Any(x => x.LoadsConstant("IW.OutputFilterLabel")))
        {
            Log.Warning("[HSK Bill Layout] Unrecognized output controls. Keeping the original layout.");
            return code;
        }
        foreach (var instruction in code)
        {
            if (instruction.LoadsConstant("IW.OutputFilterSpecificLabel")) instruction.operand = "HSKBL_Specific";
            else if (instruction.LoadsConstant("IW.OutputFilterLabel")) instruction.operand = "HSKBL_Extra";
            else if (instruction.LoadsConstant("IW.CountAwayLabel")) instruction.operand = "HSKBL_Away";
        }
        code[button].opcode = OpCodes.Call;
        code[button].operand = AccessTools.Method(typeof(BillLayout), nameof(FilterButton));
        code[away].opcode = OpCodes.Call;
        code[away].operand = AccessTools.Method(typeof(BillLayout), nameof(Away));
        code[begin].opcode = OpCodes.Ldarg_1;
        code[begin].operand = null;
        code.Insert(begin + 1, CodeInstruction.Call(typeof(BillLayout), nameof(BeginFilters)));
        return code;
    }
}
