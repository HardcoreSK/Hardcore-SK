using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace ResearchIndustry;

public partial class Probe
{
    static Pawn worker;
    static readonly Dictionary<string, Building> benches = new();
    static readonly Dictionary<string, ThingDef> buildStuff = new();
    static readonly Dictionary<string, int> stock = new();
    static readonly HashSet<string> inputs = new(("WoodLog Copper Tin Silver Gold Iron Coal ChunkGranite Milk RawPotatoes Rawonion Rawwheat Meat_Muffalo").Split(' '));
    static int index;
    static bool Candidate => Start.Mode == "candidate";

    static void Case(string name, Action test)
    {
        Log("TEST " + name);
        try { test(); }
        catch (Exception ex) { Log("FAIL " + name + " " + ex.GetBaseException()); }
    }

    static void Learn(params string[] projects)
    {
        foreach (var id in projects)
            if (!P(id).IsFinished) Find.ResearchManager.FinishProject(P(id), false, null, false);
    }

    static void Reset(params string[] extra)
    {
        Find.ResearchManager.ResetAllProgress();
        Learn("Craft_0", "Food_0", "Food_00", "HSK_BasicWeapons");
        Learn(extra);
    }

    static object Get(object obj, string name) => Traverse.Create(obj).Field(name).GetValue();
    static object Prop(object obj, string name) => Traverse.Create(obj).Property(name).GetValue();
    static object Call(object obj, string name, params object[] args) =>
        AccessTools.Method(obj.GetType(), name).Invoke(obj, args);

    static Building Place(string id, int x, int z)
    {
        var def = T(id);
        var stuff = buildStuff.TryGetValue(id, out var paid) ? paid : def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null;
        var b = (Building)ThingMaker.MakeThing(def, stuff);
        if (def.CanHaveFaction) b.SetFactionDirect(Faction.OfPlayer);
        var pos = new IntVec3(x, 0, z);
        foreach (var cell in GenAdj.OccupiedRect(pos, Rot4.North, def.size))
        {
            Map.roofGrid.SetRoof(cell, null);
            foreach (var item in cell.GetThingList(Map).ToList())
                if (item is Plant || item is Building && item.def.building.isNaturalRock) item.Destroy();
        }
        GenSpawn.Spawn(b, pos, Map, Rot4.North, WipeMode.Vanish);
        var fuel = b.AllComps.FirstOrDefault(c => c.GetType().Name == "CompFueled");
        if (fuel != null)
        {
            var filter = (ThingFilter)Prop(fuel, "FuelFilter");
            var kind = new[] {"Coal", "Charcoal", "WoodLog", "Kindling"}.Select(T).First(filter.Allows);
            Call(fuel, "RefuelWithThing", kind, 25f);
        }
        return b;
    }

    static Building Bench(string id)
    {
        if (!T(id).IsResearchFinished) throw new Exception("Станок закрыт " + id + " " + Ids(T(id).researchPrerequisites));
        if (!benches.TryGetValue(id, out var b))
        {
            int n = index++;
            b = benches[id] = Place(id, 16 + n % 10 * 10, 14 + n / 10 * 9);
        }
        return b;
    }

    static void Add(string id, int count) => stock[id] = stock.GetValueOrDefault(id) + count;
    static void Spend(string id, int count)
    {
        if (inputs.Contains(id)) return;
        if (stock.GetValueOrDefault(id) < count)
            throw new Exception("Дефицит " + id + " нужно " + count + ", есть " + stock.GetValueOrDefault(id));
        Add(id, -count);
    }

    // Строительные материалы списываем по итоговым def. Доставку и время стройки пропускаем.
    static void Pay(string id, string stuff)
    {
        var def = T(id);
        if (!def.IsResearchFinished) throw new Exception(id + " закрыто");
        if (def.costStuffCount > 0)
        {
            if (!GenStuff.AllowedStuffsFor(def).Contains(T(stuff))) throw new Exception(id + " не допускает " + stuff);
            Spend(stuff, def.costStuffCount);
            buildStuff[id] = T(stuff);
        }
        foreach (var need in def.costList ?? new List<ThingDefCountClass>()) Spend(need.thingDef.defName, need.count);
        Log("BUILD " + id + " " + stuff + "=" + def.costStuffCount + " " + Counts(def.costList));
    }

    // Обработка по правилам Universal Fermenter. Ускоряется только выдержка.
    static List<Thing> Ferment(Building b, RecipeDef recipe, List<Thing> parts)
    {
        Call(b, "TryAddProgress", parts, parts.First(), recipe);
        var progress = ((IList)Get(b, "progresses")).Cast<object>().Single();
        Traverse.Create(progress).Property("ProgressTicks").SetValue(3600000L);
        if (!(bool)Prop(progress, "Finished")) throw new Exception("Процесс не завершён " + recipe.defName);
        return ((IEnumerable)Call(b, "TakeOutProduct", progress, worker)).Cast<Thing>().ToList();
    }

    static void Make(string station, string recipe, int batches, params string[] chosen)
    {
        var b = Bench(station);
        var r = R(recipe);
        if (!r.AvailableNow || !r.AvailableOnNow(b) || !b.def.AllRecipes.Contains(r))
            throw new Exception("Рецепт недоступен " + recipe + " " + station + " " + Req(r));
        if (r.skillRequirements?.Any(req => worker.skills.GetSkill(req.skill).Level < req.minLevel) == true)
            throw new Exception("Недостаточный навык " + recipe);
        var giver = (IBillGiver)b;
        var bill = r.MakeNewBill();
        giver.BillStack.AddBill(bill);
        var used = new Dictionary<string,int>();
        var output = new Dictionary<string,int>();
        if (chosen.Length != r.ingredients.Count) throw new Exception("Ингредиенты " + recipe);
        for (int j = 0; j < batches; ++j)
        {
            var parts = new List<Thing>();
            for (int i = 0; i < chosen.Length; ++i)
            {
                var need = r.ingredients[i];
                var def = T(chosen[i]);
                if (!need.filter.Allows(def) || !bill.IsFixedOrAllowedIngredient(def))
                    throw new Exception(recipe + " не допускает " + def);
                int count = need.CountRequiredOfFor(def, r, bill);
                Spend(def.defName, count);
                used[def.defName] = used.GetValueOrDefault(def.defName) + count;
                while (count > 0)
                {
                    var item = ThingMaker.MakeThing(def);
                    item.stackCount = Math.Min(count, def.stackLimit);
                    parts.Add(item);
                    count -= item.stackCount;
                }
            }
            List<Thing> made;
            if (r.GetType().Name == "RecipeDef_UF") made = Ferment(b, r, parts);
            else
            {
                made = GenRecipe.MakeRecipeProducts(r, worker, parts, parts.First(), giver, null, null, null).ToList();
                foreach (var item in parts.Where(t => !t.Destroyed)) r.Worker.ConsumeIngredient(item, r, Map);
            }
            if (made.Count == 0) throw new Exception("Пустая партия " + recipe);
            foreach (var product in made)
            {
                var key = product.def.defName;
                output[key] = output.GetValueOrDefault(key) + product.stackCount;
                Add(key, product.stackCount);
            }
        }
        giver.BillStack.Delete(bill);
        Log($"MAKE {station} {recipe} x{batches} {string.Join(" ", used)} => {string.Join(" ",output)}");
        foreach (var product in r.products)
            if (output.GetValueOrDefault(product.thingDef.defName) != product.count * batches)
                throw new Exception("Выход партии " + recipe);
    }

    static void Ticks(int count)
    {
        for (int i = 0; i < count; i++) Find.TickManager.DoSingleTick();
    }
}
