using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HskClassic;

internal static class MeatOrigins
{
    // AssortedTweaks uses temporary ThingDefs named after the butchered race.
    // The race is saved with each stack. Its ingestible must not be shared
    // with Meat_Human, even when reconstructing ingredients on load.
    static readonly Func<object, object> clone = (Func<object, object>)
        AccessTools.Method(typeof(object), "MemberwiseClone").CreateDelegate(typeof(Func<object, object>));

    internal static void Install(Harmony harmony)
    {
        if (ModsConfig.IsActive("thelonetec.assortedtweaks"))
        {
            foreach (var method in new[] {
                "AssortedTweaks.Pawn_ButcherProducts_RegularMeatPatch:Postfix",
                "AssortedTweaks.CorrectIngredients:SetAsMeat" })
                harmony.Patch(AccessTools.Method(method),
                    transpiler: new HarmonyMethod(typeof(MeatOrigins), nameof(IsolateSource)));
        }
        harmony.Patch(AccessTools.Method(typeof(CompIngredients), nameof(CompIngredients.AllowStackWith)),
            postfix: new HarmonyMethod(typeof(MeatOrigins), nameof(KeepSeparate)) { priority = Priority.Last });
        harmony.Patch(AccessTools.Method(typeof(FoodUtility),
            nameof(FoodUtility.IsHumanlikeCorpseOrHumanlikeMeatOrIngredient)),
            postfix: new HarmonyMethod(typeof(MeatOrigins), nameof(IncludePlainMeat)));
    }

    static IEnumerable<CodeInstruction> IsolateSource(IEnumerable<CodeInstruction> instructions)
    {
        var ingestible = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.ingestible));
        var source = AccessTools.Field(typeof(IngestibleProperties), nameof(IngestibleProperties.sourceDef));
        foreach (var code in instructions)
        {
            if (code.StoresField(ingestible))
                yield return CodeInstruction.Call(typeof(MeatOrigins), nameof(AssignProperties)).MoveLabelsFrom(code);
            else if (code.StoresField(source))
                yield return CodeInstruction.Call(typeof(MeatOrigins), nameof(AssignSource)).MoveLabelsFrom(code);
            else yield return code;
        }
    }

    static void AssignProperties(ThingDef ingredient, IngestibleProperties properties)
    {
        ingredient.ingestible = ingredient.race?.Humanlike == true && properties != null
            ? (IngestibleProperties)clone(properties) : properties;
    }

    static void AssignSource(IngestibleProperties properties, ThingDef source)
    {
        // The butcher patch also writes directly to the shared meat after
        // registering the ingredient. Leave its default source intact.
        if (source?.race?.Humanlike == true && source.race.meatDef?.ingestible == properties) return;
        properties.sourceDef = source;
    }

    internal static ThingDef Source(ThingDef ingredient)
    {
        if (ingredient?.race?.Humanlike == true)
            return DefDatabase<ThingDef>.GetNamedSilentFail(ingredient.defName);
        if (ingredient?.IsMeat != true) return null;
        var source = ingredient.ingestible?.sourceDef;
        return source?.race?.Humanlike == true ? source : null;
    }

    // When CompIngredients exists but is empty, the game otherwise skips
    // the raw meat itself. Keep event recording consistent with the preview.
    static void IncludePlainMeat(Thing __0, ref bool __result)
    {
        if (!__result && __0.def.IsMeat && Source(__0.def) != null)
            __result = true;
    }

    static bool IncludesAll(List<ThingDef> first, List<ThingDef> second)
    {
        foreach (var ingredient in first)
        {
            var race = Source(ingredient);
            if (race == null) continue;
            bool present = false;
            foreach (var other in second)
                if (Source(other) == race) { present = true; break; }
            if (!present) return false;
        }
        return true;
    }

    // Merging two finished dishes must not retroactively change the
    // ingredients of either one. A recipe may still use several races.
    static void KeepSeparate(CompIngredients __instance, Thing __0, ref bool __result)
    {
        if (!__result) return;
        var left = __instance.ingredients;
        var right = __0.TryGetComp<CompIngredients>()?.ingredients;
        if (left != null && right != null)
            __result = IncludesAll(left, right) && IncludesAll(right, left);
    }
}
