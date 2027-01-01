using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using ArchitectSense;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HSKStorageMenuLab;

// No links to ThingDefs during load. An absent, partial or ambiguous family stays ungrouped.
public sealed class FamilyDef : Def
{
    public string category;
    public List<string> members = new List<string>();
}

// Temporary menu row only. Never let it become a construction designator.
public sealed class Variants : Designator_SubCategoryItem
{
    public readonly List<Designator_SubCategoryItem> Members;
    private readonly FamilyDef family;

    internal Variants(FamilyDef group, List<Designator_SubCategoryItem> choices, Designator_SubCategory parent)
        : base(choices[0], parent)
    {
        family = group;
        Members = choices;
        SetStuffDef(choices[0].StuffDefRaw ?? choices[0].StuffDef);
    }

    public override string Label => family.label + "…";

    // Forward to the actual ArchitectSense item for the material picker, rotation,
    // copy command and selected variant. Do not select the wrapper itself.
    public List<FloatMenuOption> Options()
    {
        var list = new List<FloatMenuOption>();
        foreach (var choice in Members)
        {
            if (!choice.Visible) continue;
            var index = family.members.IndexOf(choice.PlacingDef.defName);
            string label = choice.LabelCap;
            if (Members.Any(other => other != choice && other.Label == choice.Label))
                label += " · " + (char)('A' + index);
            list.Add(new FloatMenuOption(label, () =>
            {
                if (choice.Visible) choice.ProcessInput(Event.current);
            }, (Texture2D)choice.icon, choice.IconDrawColor));
        }
        return list;
    }

    public override void ProcessInput(Event ev)
    {
        var options = Options();
        if (options.Count != 0)
            Find.WindowStack.Add(new FloatMenu(options, family.LabelCap));
    }
}

[StaticConstructorOnStartup]
public static class Menu
{
    static Menu()
    {
        var show = AccessTools.Method(typeof(Designator_SubCategory), "ShowOptions");
        if (show == null)
        {
            Log.Warning("[HSK storage menu] ArchitectSense.ShowOptions unavailable, keeping original menu.");
            return;
        }
        new Harmony("local.hsk.storagemenulab").Patch(show, transpiler: new HarmonyMethod(typeof(Menu), nameof(Inject)));
    }

    // Only the two display paths of ShowOptions see the projection. BuildCopy,
    // search, keyboard shortcuts and map rendering keep the original collection.
    private static IEnumerable<CodeInstruction> Inject(IEnumerable<CodeInstruction> source)
    {
        var getter = AccessTools.PropertyGetter(typeof(Designator_SubCategory), "ValidSubDesignators");
        var project = AccessTools.Method(typeof(Menu), nameof(Compact));
        int matches = 0;
        foreach (var inst in source)
        {
            yield return inst;
            if (getter == null || !inst.Calls(getter)) continue;
            matches++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, project);
        }
        if (matches == 0) Log.Warning("[HSK storage menu] ArchitectSense menu changed, keeping original menu.");
    }

    public static List<Designator_SubCategoryItem> Compact(List<Designator_SubCategoryItem> visible, Designator_SubCategory parent)
    {
        if (parent?.def?.designationCategory?.defName != "ASFstorage" || !parent.def.preview || visible == null || visible.Count < 2)
            return visible;

        List<Designator_SubCategoryItem> result = visible;
        foreach (var family in DefDatabase<FamilyDef>.AllDefsListForReading)
        {
            if (family.category != parent.def.defName || family.members.Count < 2) continue;
            var choices = new List<Designator_SubCategoryItem>();
            foreach (var item in result)
                if (!(item is Variants) && item?.PlacingDef is ThingDef td && family.members.Contains(td.defName))
                    choices.Add(item);
            if (choices.Count != family.members.Count ||
                !choices.Select(c => c.PlacingDef.defName).SequenceEqual(family.members)) continue;
            var first = (ThingDef)choices[0].PlacingDef;
            if (choices.Any(c => ((ThingDef)c.PlacingDef).size != first.size || c.PlacingDef.designationCategory != first.designationCategory))
                continue;
            if (ReferenceEquals(result, visible)) result = new List<Designator_SubCategoryItem>(visible);
            int index = result.IndexOf(choices[0]);
            result.RemoveAll(choices.Contains);
            result.Insert(index, new Variants(family, choices, parent));
        }
        return result;
    }
}
