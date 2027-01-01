using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Verse;
using RimWorld;

namespace ResearchJoint;
public static partial class Probe
{
    static void CheckSlag(RecipeDef recipe, Thing item, List<Thing> results, string station)
    {
        var limits = item.def.smeltProducts;
        if (recipe.specialProducts?.SingleOrDefault().ToString() != "Smelted"
            || limits == null || item.stackCount != 1
            || results.Count != limits.Count
            || limits.Any(limit => !results.Any(x => x.def == limit.thingDef && x.stackCount > 0 && x.stackCount <= limit.count)))
            throw new Exception("Состав переплавки " + item.def.defName);
        S(Row("Переплавка", station, item.def.defName, string.Join(",", results.Select(x => x.def.defName + "=" + x.stackCount))));
    }

    static void CheckProducts()
    {
        string path = Path.Combine(Output, "test-crafts.tsv");
        if (!File.Exists(path))
            return;
        var entries = new List<string>();
        var prefer = "Corpse_Human Steel WoodLog Cloth Leather_Plain SteelBar IronBar CottonFabric WoolSheep".Split(' ');
        foreach (var line in File.ReadAllLines(path))
        {
            var ids = line.Split('\t');
            var used = new List<Thing>();
            var recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(ids[0]);
            var table = DefDatabase<ThingDef>.GetNamedSilentFail(ids[1]);
            Bill_Production bill = null;
            IBillGiver giver = null;
            MemeDef added = null;
            try
            {
                if (recipe == null || table == null || !table.AllRecipes.Contains(recipe))
                    throw new Exception("Отсутствует рецепт");
                if (!recipe.AvailableNow && recipe.defName == "Make_Apparel_TortureCrown" && ModsConfig.IdeologyActive)
                {
                    // При исходной идеологии корона закрыта даже после получения всех знаний.
                    // На время этого заказа добавляем один из допустимых мемов колонии.
                    var meme = recipe.memePrerequisitesAny.First();
                    var memes = Faction.OfPlayer.ideos.PrimaryIdeo.memes;
                    if (!memes.Contains(meme))
                    {
                        memes.Add(meme);
                        added = meme;
                        S(Row("Мем", ids[0], ids[1], added.defName, recipe.AvailableNow));
                    }
                }
                if (!table.IsResearchFinished || !recipe.AvailableNow)
                    throw new Exception("Нет допуска");
                if (!recipe.PawnSatisfiesSkillRequirements(worker))
                    throw new Exception("Навык");
                var station = Fixture(ids[1]);
                if (!recipe.AvailableOnNow(station, null))
                    throw new Exception("Станок");
                giver = (IBillGiver)station;
                bill = new Bill_Production(recipe);
                giver.BillStack.AddBill(bill);
                foreach (var input in recipe.ingredients)
                {
                    var choices = input.filter.AllowedThingDefs.Where(d => recipe.fixedIngredientFilter.Allows(d) && bill.ingredientFilter.Allows(d));
                    var d = input.IsFixedIngredient ? input.FixedIngredient : choices.OrderBy(x => Array.IndexOf(prefer, x.defName)is int r && r >= 0 ? r : 999).ThenBy(x => x.defName).First();
                    var number = input.CountRequiredOfFor(d, recipe, bill);
                    if (number <= 0)
                        throw new Exception("Количество " + d.defName);
                    Thing part;
                    if (d.IsCorpse)
                    {
                        if (d.defName != "Corpse_Human")
                            throw new Exception("Источник " + d.defName);
                        var donor = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist);
                        donor.Kill(null);
                        part = donor.Corpse;
                        if (part == null || part.def != d)
                            throw new Exception("Нет тела");
                    }
                    else
                        part = Make(d);
                    part.stackCount = number;
                    used.Add(part);
                }

                var stuff = used.FirstOrDefault(x => x.def.IsStuff) ?? used.FirstOrDefault();
                var results = GenRecipe.MakeRecipeProducts(recipe, worker, used, stuff, giver)
                    .Select(x => x is MinifiedThing packed ? packed.InnerThing : x).ToList();
                float efficiency = recipe.efficiencyStat == null ? 1 : worker.GetStatValue(recipe.efficiencyStat);
                if (recipe.workTableEfficiencyStat != null)
                    efficiency *= station.GetStatValue(recipe.workTableEfficiencyStat);
                if (recipe.defName == "ExtractMetalFromSlag")
                {
                    // При Smelted состав зависит от исходного обломка. Отдельно проверяем оба фильтра.
                    CheckSlag(recipe, used.Single(), results, ids[1]);
                    var input = recipe.ingredients.Single();
                    var other = input.filter.AllowedThingDefs.Single(x => x != used.Single().def
                        && recipe.fixedIngredientFilter.Allows(x) && bill.ingredientFilter.Allows(x));
                    var item = Make(other);
                    item.stackCount = input.CountRequiredOfFor(other, recipe, bill);
                    CheckSlag(recipe, item, GenRecipe.MakeRecipeProducts(recipe, worker, new List<Thing> { item }, item, giver).ToList(), ids[1]);
                }
                else if (recipe.products.Any(p => results.Where(x => x.def == p.thingDef).Sum(x => x.stackCount) != (int)Math.Ceiling(p.count * efficiency)))
                    throw new Exception("Выход " + string.Join(",", results.Select(x => x.def.defName + "=" + x.stackCount)) + " коэффициент " + efficiency);
                entries.Add(Row(ids[0], ids[1], "OK", string.Join(",", used.Select(x => x.def.defName + "=" + x.stackCount)), string.Join(",", results.Select(x => x.def.defName + "=" + x.stackCount)), efficiency, recipe.efficiencyStat?.defName, recipe.workTableEfficiencyStat?.defName));
            }
            catch (Exception e)
            {
                entries.Add(Row(ids[0], ids[1], "Проверить", e.Message));
            }
            finally
            {
                if (giver != null && bill != null && giver.BillStack.Bills.Contains(bill))
                    giver.BillStack.Delete(bill);
                if (added != null)
                {
                    Faction.OfPlayer.ideos.PrimaryIdeo.memes.Remove(added);
                    Check(!recipe.AvailableNow, "после удаления мема " + ids[0] + " " + ids[1]);
                }
            }
        }

        Lines("fabricated", entries);
        S("Контрольное изготовление " + entries.Count + " требуют проверки " + entries.Count(x => x.Contains("\tПроверить\t")));
    }
}
