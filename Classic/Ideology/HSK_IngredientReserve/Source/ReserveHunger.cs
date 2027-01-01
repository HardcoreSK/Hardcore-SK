using RimWorld;
using Verse;

namespace HskLocal;

internal static class ReserveHunger
{
    private static readonly ThingCategoryDef Meals = DefDatabase<ThingCategoryDef>.GetNamed("FoodMeals");
    private static readonly ThingCategoryDef Raw = DefDatabase<ThingCategoryDef>.GetNamed("FoodRaw");
    private static readonly ThingCategoryDef Supplies = DefDatabase<ThingCategoryDef>.GetNamed("CookingSupplies");

    // Called once per candidate cooking bill, never once per stack. Read the
    // faction's existing list so feeding a pawn ends the override immediately.
    internal static bool IsEmergency(Map map)
    {
        if (map?.mapPawns == null || Faction.OfPlayer == null) return false;
        var pawns = map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer);
        for (int i = 0; i < pawns.Count; i++)
        {
            var pawn = pawns[i];
            if (!pawn.IsColonist || pawn.Dead || pawn.needs?.food == null) continue;
            var hunger = pawn.needs.food.CurCategory;
            if (hunger == HungerCategory.Starving) return true;
            // Malnutrition wears off gradually even after the pawn has eaten.
            if (hunger != HungerCategory.Fed && pawn.health.hediffSet.HasHediff(HediffDefOf.Malnutrition))
                return true;
        }
        return false;
    }

    private static bool Edible(ThingDef def) =>
        def?.category == ThingCategory.Item && def.ingestible?.HumanEdible == true &&
        !def.IsDrug && def.ingestible.preferability != FoodPreferability.NeverForNutrition &&
        def.IsNutritionGivingIngestible;

    internal static bool IsMeal(Bill bill)
    {
        var recipe = bill?.recipe;
        if (recipe == null || recipe.workSkill != SkillDefOf.Cooking) return false;
        var product = recipe.ProducedThingDef;
        // HSK also marks drinks and some medicines as Meal. Require an actual
        // human meal in FoodMeals, including HSK's soups, stews and bulk dishes.
        return Edible(product) && product.IsWithinCategory(Meals) &&
            (product.ingestible.foodType & FoodTypeFlags.Meal) != 0;
    }

    internal static bool FoodIngredient(ThingDef def)
    {
        if (!Edible(def)) return false;
        // HSK rice and beans use the Seed flag. The actual sowing seeds are
        // separate items. Onions are vegetables filed under LuxuryStuffs.
        return def.IsWithinCategory(Raw) || def.IsWithinCategory(Supplies) ||
            (def.ingestible.foodType & FoodTypeFlags.VegetableOrFruit) != 0;
    }
}
