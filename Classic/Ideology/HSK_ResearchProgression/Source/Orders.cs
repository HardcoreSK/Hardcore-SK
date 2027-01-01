using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HSK.ResearchProgression;

internal static class Orders
{
    internal static void Install(Harmony h)
    {
        HarmonyMethod Patch(string name) => new(typeof(Orders), name);
        h.Patch(AccessTools.Method(typeof(Bill_Production), nameof(Bill_Production.ShouldDoNow)), postfix: Patch(nameof(Eligible)));
        h.Patch(AccessTools.Method(typeof(Bill_Medical), nameof(Bill_Medical.ShouldDoNow)), postfix: Patch(nameof(Eligible)));
        h.Patch(AccessTools.Method(typeof(Bill), nameof(Bill.PawnAllowedToStartAnew)), postfix: Patch(nameof(Eligible)));
        h.Patch(AccessTools.PropertyGetter(typeof(Bill), "StatusString"), postfix: Patch(nameof(Status)));
        h.Patch(AccessTools.PropertyGetter(typeof(Bill_Mech), "StatusString"), postfix: Patch(nameof(Status)));
        h.Patch(AccessTools.PropertyGetter(typeof(Bill_Production), "StatusString"), postfix: Patch(nameof(Status)));
        h.Patch(AccessTools.Method(typeof(Bill), nameof(Bill.DoInterface)), postfix: Patch(nameof(Explain)));
        // Уже сохранённый JobDriver минует подбор задания в WorkGiver_DoBill.
        h.Patch(AccessTools.Method(typeof(JobDriver), "SetupToils"), postfix: Patch(nameof(GuardJob)));
    }

    private static bool WrongTable(Bill bill) =>
        bill.billStack?.billGiver is Building_WorkTable t && !t.def.AllRecipes.Contains(bill.recipe);

    private static bool Wait(Bill bill)
    {
        if (bill is not (Bill_Production or Bill_Medical) || bill.recipe is not { } recipe) return false;
        if (WrongTable(bill)) return true;
        // У дубины и короткого лука в XML нет проекта. В «Расколе» BowlRules
        // подставляет его при чтении AvailableNow, в обычной колонии не подставляет.
        // Сохранённый заказ и уже начатая работа должны видеть то же условие.
        bool hasResearch = recipe.researchPrerequisite != null || recipe.researchPrerequisites?.Count > 0
            || recipe.defName is "Make_MeleeWeapon_Club" or "Make_Bow_Short";
        return hasResearch && !recipe.AvailableNow;
    }

    private static void Eligible(Bill __instance, ref bool __result)
    {
        if (__result && Wait(__instance)) __result = false;
    }

    private static void GuardJob(JobDriver __instance)
    {
        if (__instance is not JobDriver_DoBill || __instance.job?.bill is not Bill_Production order ||
            order.recipe == null) return;
        // Гараж ждёт освобождения занятого заказа. Переезд не прерывает работу,
        // но добавленное требование исследования действует и для автодеталей.
        bool garage = Garage(order.recipe);
        __instance.AddEndCondition(() =>
            (garage ? !order.recipe.AvailableNow : Wait(order)) ? JobCondition.Incompletable : JobCondition.Ongoing);
    }

    private static bool Garage(RecipeDef r) =>
        ModsConfig.IsActive("hsk.local.garage") && r.defName.StartsWith("HSKV_Make_VVE_", StringComparison.Ordinal) &&
        r.recipeUsers?.Count == 1 && r.recipeUsers[0].defName == "VVE_GarageBench" &&
        r.ProducedThingDef?.thingCategories?.Any(c => c.defName == "VVE_CarParts") == true;

    private static void Status(Bill __instance, ref string __result)
    {
        if (!Wait(__instance)) return;
        string key = WrongTable(__instance) ? (Garage(__instance.recipe) ? "HRP_Garage" : "HRP_More") : "HRP_Wait";
        __result += " " + key.Translate();
    }

    private static IEnumerable<ThingDef> Tables(RecipeDef r) =>
        DefDatabase<ThingDef>.AllDefs.Where(d => typeof(Building_WorkTable).IsAssignableFrom(d.thingClass) &&
            d.AllRecipes.Contains(r));

    internal static string Reason(Bill bill)
    {
        var r = bill.recipe;
        if (WrongTable(bill))
        {
            if (Garage(r)) return "HRP_GarageTip".Translate();
            var labels = Tables(r).Select(t => t.LabelCap.ToString()).Distinct().ToList();
            return labels.Count == 0 ? "HRP_None".Translate() : "HRP_TableTip".Translate(string.Join(", ", labels));
        }
        var missing = (r.researchPrerequisites ?? new List<ResearchProjectDef>()).Append(r.researchPrerequisite)
            .Where(p => p != null && !p.IsFinished).Select(p => p.LabelCap.ToString()).Distinct().ToList();
        return missing.Count == 0 ? "HRP_Condition".Translate() : "HRP_Study".Translate(string.Join(", ", missing));
    }

    private static void Explain(Bill __instance, Rect __result)
    {
        if (!Mouse.IsOver(__result) || !Wait(__instance)) return;
        TooltipHandler.TipRegion(__result, Reason(__instance));
        var e = Event.current;
        if (e.type != EventType.MouseDown || e.button != 1 || !WrongTable(__instance) ||
            Garage(__instance.recipe) || __instance.billStack.billGiver is not Building_WorkTable source) return;
        e.Use();
        var options = source.Map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .Where(t => CanMove(__instance, t)).OrderBy(t => t.Position.DistanceToSquared(source.Position))
            .Select(t => new FloatMenuOption(t.LabelCap + " " + t.Position, () => Move(__instance, t))).ToList();
        if (options.Count != 0) Find.WindowStack.Add(new FloatMenu(options));
        else Messages.Message("HRP_NoSpace".Translate(), MessageTypeDefOf.RejectInput, false);
    }

    private static bool Busy(Map map, Bill bill)
    {
        foreach (var p in map.mapPawns.AllPawnsSpawned)
        {
            if (p.CurJob?.bill == bill) return true;
            if (p.jobs?.jobQueue is not { } queue) continue;
            for (int i = 0; i < queue.Count; i++)
                if (queue[i].job.bill == bill) return true;
        }
        return false;
    }

    private static bool CanMove(Bill bill, Building_WorkTable dest) =>
        bill.billStack?.billGiver is Building_WorkTable src && src.Spawned && src.Faction == Faction.OfPlayer &&
        src.BillStack.Bills.Contains(bill) && WrongTable(bill) && !Garage(bill.recipe) &&
        dest.Spawned && dest.Map == src.Map && dest.Faction == Faction.OfPlayer &&
        dest.BillStack.Count < BillStack.MaxCount && dest.def.AllRecipes.Contains(bill.recipe) && !Busy(src.Map, bill);

    internal static void Move(Bill bill, Building_WorkTable dest)
    {
        if (!CanMove(bill, dest)) return;
        // BillStack.Delete помечает заказ удалённым и разрывает связи с заготовкой.
        bill.billStack.Bills.Remove(bill);
        dest.BillStack.AddBill(bill);
    }
}
