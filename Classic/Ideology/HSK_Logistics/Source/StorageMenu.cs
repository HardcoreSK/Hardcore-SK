using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using ArchitectSense;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HSK.Logistics;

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

[HarmonyPatch(typeof(Designator_SubCategory), "ShowOptions")]
public static class Menu
{
    // Only the two display paths of ShowOptions see the projection. BuildCopy,
    // search, keyboard shortcuts and map rendering keep the original collection.
    [HarmonyTranspiler]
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
        if (matches == 0) Log.Warning("[HSK Logistics] ArchitectSense menu changed, keeping original menu.");
    }

    public static List<Designator_SubCategoryItem> Compact(List<Designator_SubCategoryItem> visible, Designator_SubCategory parent)
    {
        if (!LogisticsSettings.Compact || parent?.def?.designationCategory?.defName != "ASFstorage" ||
            !parent.def.preview || visible == null || visible.Count < 2)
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

public static class StorageProfiles
{
    // Narrow, permanent roles only. A player filter on an ordinary shelf,
    // a general refrigerator or a mixed skip never turns it into a specialist.
    private static readonly HashSet<string> Profiles = new HashSet<string>(StringComparer.Ordinal)
    {
        "HSKLab_SeedBox", "HayBale", "SK_Hayloft", "SK_Meat_Hook",
        "JDSBeer_Crate", "JDS_Bulk_Water", "BarShelf", "TrayRackSingle",
        "JDSVending_Machine", "JDSVending_Machine_two", "FoodDisplayCounter",
        "JDS_1ResourcesCrate", "JDS_2ResourcesCrate", "JDS_3ResourcesCrate",
        "JDS_4ResourcesCrate", "JDS_5ResourcesCrate", "JDS_6ResourcesCrate",
        "JDS_7ResourcesCrate", "JDS_8ResourcesCrate", "JDS_9ResourcesCrate",
        "JDS_10ResourcesCrate", "JDS_11ResourcesCrate", "JDS_12ResourcesCrate",
        "JDS_13ResourcesCrate", "JDS_14ResourcesCrate", "JDS_15ResourcesCrate",
        "JDSwheelbarrow", "JDS_Industrial_Dumpster_Chunk", "JDS_Industrial_Dumpster_Slag",
        "JDSPallet_Can", "JDS_ChemfuelPump", "JDSPallet_Container", "JDS_Large_Can_Pallet",
        "JDSSilo", "JDS_Large_Chemfuel_Storage", "TextileRack", "ClothingRack",
        "Commode", "JDSLarge_locker", "JDSmaller_locker", "SK_Medicine_Cabinet",
        "JDS_Med_Storage", "JDS_File_Shelf", "Bookcase", "BookcaseSmall",
        "JDSAmmo_BoxA", "JDSAmmo_BoxB", "JDSAmmo_BoxC", "JDSAmmo_Crate",
        "JDSAmmo_Crate_Piles", "SK_WeaponsCabinet", "SK_WeaponsLocker",
        "Storage_AmmoContainer", "Storage_ExplosiveContainer", "JDSMilitaryGradeCrateSmall",
        "JDSMilitary_Grade_Crate_Long", "JDSMilitary_Grade_Crate_Small_Pile",
        "JDSMilitary_Grade_crate_Large"
    };

    public static bool HasProfile(ThingDef storage) =>
        storage?.building?.fixedStorageSettings?.filter != null && Profiles.Contains(storage.defName);

    public static bool IsSpecialized(ThingDef storage, ThingDef cargo) =>
        cargo != null && HasProfile(storage) && storage.building.fixedStorageSettings.filter.Allows(cargo);
}

// Keep the original mod's DefInjected keys unique. These texts refer to actual
// filters or changed capacities and should never rename a player's storage group.
[StaticConstructorOnStartup]
internal static class StorageText
{
    static StorageText()
    {
        var lang = LanguageDatabase.activeLanguage?.folderName.Split(' ')[0];
        if (lang != "Russian" && lang != "English") return;
        Update("IndustrialChest", "Chest");
        Update("ClutterLockerA", "Locker");
        Update("SK_DeepStorage_Skip", "Skip");
        Update("JDS_8ResourcesCrate", "Ore", true);
        for (int i = 11; i <= 15; ++i)
            Update("JDS_" + i + "ResourcesCrate", "Chunks", true);
    }

    private static void Update(string id, string key, bool rename = false)
    {
        var def = DefDatabase<ThingDef>.GetNamedSilentFail(id);
        if (def == null) return;
        if (rename) def.label = ("HSKLog_Storage_" + key).Translate();
        def.description = ("HSKLog_Storage_" + key + "_Desc").Translate();
        def.ClearCachedData();
    }
}
