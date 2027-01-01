using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ResearchTreeSK;
using RimWorld;
using Verse;

namespace HSK.ResearchUI;

// ResearchTree SK infers "allows building" directly from researchPrerequisites.
// Keep the original requirements (including for found objects) and never drop
// unknown entries. Stratum roofs, in particular, have their own designators.
[StaticConstructorOnStartup]
internal static class ResearchUI
{
    private static readonly Dictionary<ResearchProjectDef, IReadOnlyList<UnlockInfo>> Views = new();
    private static IReadOnlyList<UnlockInfo> weapons, crafts;

    static ResearchUI()
    {
        var harmony = new Harmony("hsk.custom.researchui");
        TreeHints.Install(harmony);
        harmony.Patch(AccessTools.Method(typeof(ResearchGraph), "IsHidden"),
            postfix: new HarmonyMethod(typeof(BowlRules), nameof(BowlRules.TreeHidden)));
        harmony.Patch(
            AccessTools.Method(typeof(ResearchUnlocks), nameof(ResearchUnlocks.For)),
            postfix: new HarmonyMethod(typeof(ResearchUI), nameof(AfterFor)));
    }

    private static bool IsHidden(Def def, IReadOnlyList<UnlockInfo> entries)
    {
        // HSK Logistics groups these visual variants into single buttons.
        // Only collapse variants when the same research also lists the
        // primary crate and both still have the same localized purpose.
        if (def is ThingDef crate && crate.modContentPack?.PackageId == "jangodsoul.simplestorage"
            && ModsConfig.IsActive("hsk.logistics"))
        {
            string primary = crate.defName switch
            {
                "JDS_8ResourcesCrate" or "JDS_9ResourcesCrate" => "JDS_2ResourcesCrate",
                "JDS_6ResourcesCrate" => "JDS_5ResourcesCrate",
                "JDS_12ResourcesCrate" or "JDS_13ResourcesCrate" or "JDS_14ResourcesCrate" or
                "JDS_15ResourcesCrate" => "JDS_11ResourcesCrate",
                _ => null
            };
            if (primary != null)
                foreach (var e in entries)
                    if (e.Def is ThingDef other && other.defName == primary &&
                        other.designationCategory != null && other.designationCategory == crate.designationCategory &&
                        other.size == crate.size && other.label == crate.label &&
                        other.building?.fixedStorageSettings?.filter is ThingFilter originalFilter &&
                        crate.building?.fixedStorageSettings?.filter is ThingFilter variantFilter &&
                        new HashSet<ThingDef>(originalFilter.AllowedThingDefs).SetEquals(variantFilter.AllowedThingDefs))
                        return true;
        }
        if (def is not BuildableDef { designationCategory: null }) return false;
        if (def is ThingDef bed && bed.thingClass?.FullName == "Hospitality.Building_GuestBed"
            && bed.defName.EndsWith("Guest", StringComparison.Ordinal))
        {
            string original = bed.defName.Substring(0, bed.defName.Length - 5);
            foreach (var e in entries)
                if (e.Def is ThingDef other && other.defName == original && other.designationCategory != null)
                    return true;
            return false;
        }

        return def.modContentPack?.PackageId?.ToLowerInvariant() switch
        {
            "carbineaction.ancienturbanruins.hsk" => def.defName is
                "AM_ArmoredGate" or "AM_ArmoredGate_invincible" or "AM_ArmoredGateL" or
                "AM_ArmoredGateS" or "AM_ArmoredGateXS" or "AM_RollingShutter" or
                "AM_RollingShutter_NoHP" or "AM_RollingShutter_I" or "AM_RollingShutter_I_HP" or
                "AM_RollingShutter_II" or "AM_RollingShutter_II_HP" or "AM_RollingShutter_III" or
                "AM_RollingShutter_III_HP" or "AM_TransportPod" or "AM_LargeScreenTelevision" or
                "AM_SmallGenerator",
            "ludeon.rimworld" => def.defName is "FermentingBarrel" or "Telescope" or "AncientBridge",
            "oskarpotocki.vanillafactionsexpanded.core" => def.defName == "KCSG_PowerConduit",
            "skyarkhangel.hsk" => def.defName is "CellDoor" or "CounterTopModular" or "RimColony",
            "rooboid.paintings.ex" => def.defName is "RBPApparel_Smock" or "RBPApparel_CreativeBeret",
            "linya.hskmorebalance.core" => def.defName is "HMH_QuicksandMoat" or
                "RockyDirt-Quicksand" or "Quicksand-RockyDirt",
            _ => false
        };
    }

    // The upstream list is built once. Cache the view per project, without
    // editing the upstream list, recipes, designators or the save.
    private static void AfterFor(ResearchProjectDef __0, ref IReadOnlyList<UnlockInfo> __result)
    {
        if (__result == null || __0 == null) return;
        if (__0 == BowlRules.Weapons)
        {
            __result = BowlStudies.Active ? weapons ??= BowlRules.Simple.Select(id => DefDatabase<RecipeDef>.GetNamed(id))
                .Select(r => new UnlockInfo(r, "ResearchTreeSK.AllowsCraftingX".Translate(r.LabelCap))).ToArray()
                : Array.Empty<UnlockInfo>();
            return;
        }
        if (__result.Count == 0) return;
        if (!Views.TryGetValue(__0, out var view))
        {
            List<UnlockInfo> filtered = null;
            for (int i = 0; i < __result.Count; i++)
            {
                if (!IsHidden(__result[i].Def, __result))
                {
                    filtered?.Add(__result[i]);
                    continue;
                }
                if (filtered != null) continue;
                filtered = new List<UnlockInfo>(__result.Count - 1);
                for (int j = 0; j < i; j++) filtered.Add(__result[j]);
            }
            view = filtered ?? __result;
            // В некоторых профилях дерево заполняет строки раньше финального
            // перевода. Кэшируем подпись по текущему рецепту без правки исходной коллекции.
            List<UnlockInfo> translated = null;
            for (int i = 0; i < view.Count; i++)
            {
                if (view[i].Def is not RecipeDef recipe || recipe.ProducedThingDef?.GetType().FullName != "CombatExtended.AmmoDef"
                    || view[i].Description?.Contains(recipe.LabelCap.ToString(), StringComparison.OrdinalIgnoreCase) == true)
                    continue;
                translated ??= view.ToList();
                translated[i] = new UnlockInfo(recipe, "ResearchTreeSK.AllowsCraftingX".Translate(recipe.LabelCap));
            }
            if (translated != null) view = translated;
            // У части сгенерированных рецептов на обычном старте нет
            // исследования. Показываем их как стартовые, не меняя допуск.
            if (__0.defName == "Craft_0")
            {
                var entries = view.ToList();
                foreach (var id in BowlRules.Simple)
                {
                    var r = DefDatabase<RecipeDef>.GetNamedSilentFail(id);
                    if (r != null && r.researchPrerequisite == null && r.researchPrerequisites.NullOrEmpty()
                        && !entries.Any(u => u.Def == r))
                        entries.Add(new UnlockInfo(r, r.LabelCap + " — " + Details.T("Initial")));
                }
                view = entries;
            }
            Views[__0] = view;
        }
        __result = __0.defName == "Craft_0" && BowlStudies.Active
            ? crafts ??= view.Where(u => u.Def is not RecipeDef r || !BowlRules.Simple.Contains(r.defName)).ToArray()
            : view;
    }
}
