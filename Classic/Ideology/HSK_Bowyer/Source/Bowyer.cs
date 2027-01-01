using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskLocal;

// ThingDef.costList must keep concrete material costs for HSK's valuation
// and pawn budgets. Only the two generated wrapping slots are interchangeable.
[StaticConstructorOnStartup]
internal static class Bowyer
{
    private static readonly ThingCategoryDef Leathers = DefDatabase<ThingCategoryDef>.GetNamed("Leathers");
    private static readonly RecipeDef Recurve = DefDatabase<RecipeDef>.GetNamed("Make_Bow_Recurve");
    private static readonly RecipeDef Heavy = DefDatabase<RecipeDef>.GetNamed("Make_NorbalBow_Grape");

    static Bowyer()
    {
        if (Leathers == null || Recurve == null || Heavy == null) return;
        // Category membership is available only after the def database is resolved.
        ExpandWrapping(Recurve);
        ExpandWrapping(Heavy);
        var h = new Harmony("hsk.custom.bowyer");
        h.Patch(AccessTools.Method(typeof(RecipeDefGenerator), nameof(RecipeDefGenerator.SetIngredients)),
            postfix: new HarmonyMethod(typeof(Bowyer), nameof(ExpandWrapping)));
        h.Patch(AccessTools.Method(typeof(Bill), nameof(Bill.ExposeData)),
            postfix: new HarmonyMethod(typeof(Bowyer), nameof(UpgradeOldFilter)));
    }

    private static void ExpandWrapping(RecipeDef r)
    {
        if (r != Recurve && r != Heavy) return;
        var wrap = r.ingredients.FirstOrDefault(i => i.IsFixedIngredient && i.FixedIngredient.defName == "Leather_Plain");
        if (wrap == null)
        {
            Log.Warning("[HSK Bowyer] Check leather ingredient for " + r.defName);
            return;
        }

        // Retain order, quantities and no-mixing rules. Wood remains the first
        // ingredient and determines the material of the finished weapon.
        wrap.filter.SetAllow(Leathers, true);
        wrap.filter.customSummary = "HSK_BowWrappingLeather".Translate();
        r.fixedIngredientFilter.SetAllow(Leathers, true);
        r.defaultIngredientFilter?.SetAllow(Leathers, true);
    }

    private static void UpgradeOldFilter(Bill __instance)
    {
        var bill = __instance;
        if (bill.recipe != Recurve && bill.recipe != Heavy) return;
        if (Scribe.mode != LoadSaveMode.LoadingVars && Scribe.mode != LoadSaveMode.Saving) return;

        // A pre-upgrade bill saved only wood choices. Mark new saves so that
        // even a deliberate ban on every leather survives the next load.
        bool hasLeatherFilter = Scribe.mode == LoadSaveMode.Saving;
        Scribe_Values.Look(ref hasLeatherFilter, "hskBowLeatherFilter", false);
        if (!hasLeatherFilter && bill.ingredientFilter != null &&
            !Leathers.DescendantThingDefs.Any(d => bill.ingredientFilter.Allows(d)))
            bill.ingredientFilter.SetAllow(Leathers, true);
    }
}

// Keep CE's shared MetallicArrow category and all saved ammo references intact.
// The upstream translations already own these DefInjected keys.
[StaticConstructorOnStartup]
internal static class BoltNames
{
    private static readonly AmmoDef Heavy, Arrow;
    private static readonly string SharedLabel, HeavyLabel, ArrowLabel, MixedLabel;

    static BoltNames()
    {
        if (LanguageDatabase.activeLanguage?.folderName.Split(' ')[0] != "Russian") return;
        Heavy = DefDatabase<ThingDef>.GetNamedSilentFail("Ammo_Bolt_Metallic") as AmmoDef;
        if (Heavy == null) return;
        Heavy.label = "HSK_BowHeavy".Translate();
        Heavy.description = "HSK_BowHeavyDesc".Translate();
        Heavy.ClearCachedData();
        var projectile = DefDatabase<ThingDef>.GetNamedSilentFail("Projectile_MetallicBolt");
        if (projectile != null)
        {
            projectile.label = Heavy.label;
            projectile.ClearCachedData();
        }
        var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("MakeAmmo_Bolt_Metallic");
        if (recipe != null)
        {
            recipe.label = "HSK_BowHeavyRecipe".Translate();
            recipe.description = "HSK_BowHeavyRecipeDesc".Translate();
            recipe.jobString = "HSK_BowHeavyJob".Translate();
            recipe.ClearCachedData();
        }
        var light = DefDatabase<RecipeDef>.GetNamedSilentFail("MakeAmmo_Bolt_Light");
        if (light != null)
        {
            light.label = "HSK_BowLightRecipe".Translate();
            light.ClearCachedData();
        }

        Arrow = DefDatabase<ThingDef>.GetNamedSilentFail("Ammo_Arrow_Steel") as AmmoDef;
        if (Heavy.ammoClass == null || Arrow?.ammoClass != Heavy.ammoClass) return;
        SharedLabel = Heavy.ammoClass.LabelCap.ToString();
        HeavyLabel = Heavy.LabelCap.ToString();
        ArrowLabel = "HSK_BowMetalArrow".Translate();
        MixedLabel = "HSK_BowMixedAmmo".Translate();
        var h = new Harmony("hsk.custom.bowyer.boltnames");
        h.Patch(AccessTools.DeclaredPropertyGetter(typeof(GizmoAmmoStatus), nameof(GizmoAmmoStatus.Title)),
            postfix: new HarmonyMethod(typeof(BoltNames), nameof(AmmoTitle)));
        h.Patch(AccessTools.DeclaredMethod(typeof(Command_Reload), "BuildAmmoOptions"),
            postfix: new HarmonyMethod(typeof(BoltNames), nameof(AmmoOptions)));
    }

    private static void AmmoTitle(GizmoAmmoStatus __instance, ref string __result)
    {
        var ammo = __instance.compAmmo?.CurrentAmmo;
        if (ammo != Heavy && ammo != Arrow) return;
        if (__result.EndsWith(SharedLabel, StringComparison.Ordinal))
            __result = __instance.prefix + (ammo == Heavy ? HeavyLabel : ArrowLabel);
    }

    private static void AmmoOptions(List<Command_Reload> ___others, List<FloatMenuOption> __result)
    {
        // CE combines weapons by category. Keep its counts and selection actions.
        foreach (var option in __result)
        {
            string label = option.Label;
            if (string.IsNullOrEmpty(label) || !label.EndsWith(SharedLabel, StringComparison.Ordinal)) continue;
            int offset = label.Length - SharedLabel.Length;
            if (offset > 0 && (offset < 2 || label[offset - 2] != ')' || label[offset - 1] != ' ')) continue;
            bool bolts = false, arrows = false;
            foreach (var cmd in ___others)
            {
                var user = cmd.compAmmo;
                foreach (var link in user.CurAmmoSet.ammoTypes)
                {
                    if (link.ammo != Heavy && link.ammo != Arrow) continue;
                    var inventory = user.CompInventory?.ammoList;
                    if (inventory != null && !DebugSettings.godMode && !inventory.Any(t => t.def == link.ammo)) continue;
                    bolts |= link.ammo == Heavy;
                    arrows |= link.ammo == Arrow;
                }
            }
            if (bolts || arrows)
                option.Label = label.Substring(0, offset)
                    + (bolts && arrows ? MixedLabel : bolts ? HeavyLabel : ArrowLabel);
        }
    }
}
