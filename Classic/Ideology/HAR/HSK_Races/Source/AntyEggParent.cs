using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace HSKRaces;

// Anty's hatcher already serializes the parent and creates the Parent relation.
// Only a laying queen can supply that link, never a generic bench operator.
[StaticConstructorOnStartup]
internal static class AntyEggParent
{
    private static readonly FieldInfo Mother;
    private static readonly FieldInfo FactionAtLaying;

    static AntyEggParent()
    {
        if (!ModsConfig.BiotechActive || !ModsConfig.IsActive("roo.antyracemod")) return;
        var hatcher = AccessTools.TypeByName("Anty_EggClass.Hatcher");
        if (hatcher == null) return;
        Mother = AccessTools.Field(hatcher, "hatcheeParent");
        FactionAtLaying = AccessTools.Field(hatcher, "hatcheeFaction");
        if (Mother?.FieldType != typeof(Pawn) || FactionAtLaying?.FieldType != typeof(Faction)) return;
        new Harmony("hsk.races.anty.eggparent").Patch(
            AccessTools.Method(typeof(GenRecipe), nameof(GenRecipe.MakeRecipeProducts)),
            postfix: new HarmonyMethod(typeof(AntyEggParent), nameof(RecordMother)));
    }

    private static string EggFor(string recipe) => recipe switch
    {
        "Anty_Make_Egg" => "EggAnty",
        "Anty_Make_Egg_Dorylus" => "EggAnty_Dorylus",
        "Anty_Make_Egg_Linepithema" => "EggAnty_Linepithema_humile",
        "Anty_Make_Egg_Solenopsis" => "EggAnty_Solenopsis_Invicta",
        "Anty_Make_Egg_Anoplolepis" => "EggAnty_Anoplolepis_gracilipes",
        "Anty_Make_Egg_Tapinoma" => "EggAnty_Tapinoma_melanocephalum",
        "Anty_Make_Egg_Stigmatomma" => "EggAnty_Stigmatomma",
        _ => null
    };

    private static void RecordMother(RecipeDef recipeDef, Pawn worker, List<Thing> ingredients,
        IBillGiver billGiver, ref IEnumerable<Thing> __result)
    {
        if (__result == null || worker?.def?.defName != "Anty" || worker.Dead ||
            worker.gender != Gender.Female || !worker.DevelopmentalStage.Adult() ||
            (billGiver as Thing)?.def?.defName != "Anty_breeding_Spot" ||
            EggFor(recipeDef?.defName) is not string egg ||
            !string.Equals(recipeDef.modContentPack?.PackageIdPlayerFacing, "roo.antyracemod", StringComparison.OrdinalIgnoreCase) ||
            ingredients?.Any(t => t?.def?.defName == "Nutritional_jelly_thing") != true) return;

        var conditions = worker.health.hediffSet.hediffs;
        if (conditions.Any(h => h.def.defName == "AntyQueenbirth") &&
            conditions.Any(h => h.def.defName == "AntyQueenbirth_Fix" && h.Part?.def.defName == "AntyTool"))
            __result = WithMother(__result, worker, egg);
    }

    private static IEnumerable<Thing> WithMother(IEnumerable<Thing> products, Pawn queen, string expectedEgg)
    {
        foreach (var item in products)
        {
            if (item?.def?.defName == expectedEgg && item is ThingWithComps egg)
            {
                var hatcher = egg.AllComps.FirstOrDefault(c => c.GetType() == Mother.DeclaringType);
                if (hatcher != null && Mother.GetValue(hatcher) == null)
                {
                    Mother.SetValue(hatcher, queen);
                    if (FactionAtLaying.GetValue(hatcher) == null) FactionAtLaying.SetValue(hatcher, queen.Faction);
                }
            }
            yield return item;
        }
    }
}
