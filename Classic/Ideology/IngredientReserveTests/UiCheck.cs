using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace FaithStorageLab;

public partial class Runner
{
    bool uiTestDone;
    Bill_Production uiTestBill;

    void TestUi(Bill_Production bill, Thing stack)
    {
        var type = AccessTools.TypeByName("HskLocal.ReserveUi");
        object Call(string name, params object[] args) =>
            AccessTools.Method(type, name).Invoke(null, args);
        bool Flags(Bill_Production b, bool enabled, bool emergency) =>
            (bool)Call("Enabled", b) == enabled && (bool)Call("AllowEmergency", b) == emergency;
        void Hook(Type owner, string method, string patch)
        {
            var info = Harmony.GetPatchInfo(AccessTools.DeclaredMethod(owner, method));
            Check(info != null && info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers)
                .Any(p => p.PatchMethod.DeclaringType == type && p.PatchMethod.Name == patch),
                "Reserve hook " + method + " -> " + patch);
        }

        Hook(typeof(Dialog_BillConfig), "DoIngredientConfigPane", "Controls");
        Hook(typeof(Bill_Production), "ExposeData", "Expose");
        Hook(typeof(Bill_Production), "Clone", "Copy");
        Hook(typeof(InspectPaneFiller), "DrawInspectStringFor", "InspectSelection");
        if (ModsConfig.IsActive("falconne.bwm"))
            Hook(AccessTools.TypeByName("ImprovedWorkbenches.ExtendedBillDataStorage"), "MirrorBills", "Mirror");
        var inspectMethod = AccessTools.DeclaredMethod(typeof(InspectPaneFiller), "DrawInspectStringFor");
        Check(PatchProcessor.GetCurrentInstructions(inspectMethod)
            .Count(i => i.Calls(AccessTools.Method(type, "Inspect"))) == 1, "Reserve inspection IL injected once");

        var ledger = AccessTools.TypeByName("HskLocal.ReserveLedger");
        string Describe(Type t, object value) => (string)AccessTools.Method(ledger, "Describe", new[] { t })
            .Invoke(null, new[] { value });
        var status = Describe(typeof(Thing), stack);
        var inspect = (string)Call("Inspect", "original", stack);
        Check(!string.IsNullOrEmpty(status) && inspect.Contains(status) && inspect.EndsWith("original")
            && !inspect.Contains("\n\n"), "Reserve partial stack status preserves base inspection: " + inspect);
        var details = Describe(typeof(Bill_Production), bill);
        var tip = (string)Call("Description", bill);
        Check(!string.IsNullOrEmpty(details) && tip.Contains(details) && !tip.Contains("HSKIR_"),
            "Reserve bill tooltip shows status: " + tip);

        Check(Flags(bill, true, true), "Reserve enabled with emergency access");
        var copy = (Bill_Production)bill.Clone();
        Check(Flags(copy, true, true), "Reserve clone retains enabled setting");
        Call("Set", copy, false, false);
        var disabled = (Bill_Production)copy.Clone();
        Check(Flags(disabled, false, false), "Reserve disabled clone retains emergency preference");
        Call("Set", copy, true, false);
        Check(Flags(bill, true, true) && Flags(copy, true, false) && Flags(disabled, false, false),
            "Reserve clone settings independent");
        uiTestBill = bill;
    }

    public override void GameComponentOnGUI()
    {
        if (uiTestBill == null || uiTestDone || Event.current.type != EventType.Repaint) return;
        uiTestDone = true;
        var bill = uiTestBill;
        uiTestBill = null;
        try
        {
            var ui = AccessTools.TypeByName("HskLocal.ReserveUi");
            object[] args = { bill, 0f, 50f, 376f, 720f };
            GUI.BeginGroup(new Rect(0f, 0f, 1f, 1f));
            try
            {
                AccessTools.Method(ui, "Controls").Invoke(null, args);
                var window = new Dialog_BillConfig(bill, ((Thing)bill.billStack.billGiver).Position);
                AccessTools.Method(typeof(Dialog_BillConfig), "DoIngredientConfigPane")
                    .Invoke(window, new object[] { 0f, 50f, 376f, 720f });
            }
            finally { GUI.EndGroup(); }
            Check((float)args[2] == 106f && (float)args[4] == 664f,
                "Reserve both food toggles render and retain filter bottom");
            foreach (var key in new[] { "HSKIR_Reserve", "HSKIR_Emergency" })
            {
                string text = key.Translate();
                Check(text != key && Text.CalcSize(text).x <= 342f, "Reserve label fits: " + text);
            }
        }
        catch (Exception ex) { Check(false, "Reserve controls failed during Repaint: " + ex); }
    }
}
