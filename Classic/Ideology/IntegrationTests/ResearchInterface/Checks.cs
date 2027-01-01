using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace InterfaceLab;

public sealed partial class Probe
{
    static Type Hints => AccessTools.TypeByName("HSK.ResearchUI.Details");
    static string Read(Def d, bool reset = true)
    {
        if (reset) AccessTools.Method(Hints, "Refresh").Invoke(null, null);
        return (string)AccessTools.Method(Hints, "Get").Invoke(null, new object[]{d,false});
    }

    static Building Place(string name, IntVec3 cell)
    {
        var def = ThingType(name);
        var b = (Building)ThingMaker.MakeThing(def, GenStuff.DefaultStuffFor(def));
        b.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(b, cell, Find.CurrentMap, Rot4.North, WipeMode.Vanish);
        return b;
    }

    static void Power(Building b, bool value)
    {
        if (b.TryGetComp<CompPowerTrader>() is { } power)
            AccessTools.Field(typeof(CompPowerTrader), "powerOnInt").SetValue(power, value);
    }

    static void Finish(ResearchProjectDef p)
    {
        if (p != null && !p.IsFinished) Find.ResearchManager.FinishProject(p, false, null, false);
    }

    static void CheckHints()
    {
        var map = Find.CurrentMap;
        var centre = map.mapPawns.FreeColonistsSpawned.First().Position;
        var glass = Recipe("MakeGlass");
        var exo = Recipe("Make_CE_Apparel_ExoFrame");
        var arm = Recipe("CreateSimpleProstheticArm");
        foreach (var target in new Def[]{glass,ThingType("LabTerminal"),arm,exo,Project("ChargedShot"), Project("Research_table_C2"),
            Project("BasicMechtech"),Project("Mechs_E2"),Project("Bioregeneration"),Project("RK_Research_SeparationMechanics"),Project("ResearchInfinite")})
            Note($"[{target.defName}] {target.label}\n{Read(target)}");
        foreach (var target in new Def[]{glass,ThingType("LabTerminal"),arm,exo})
            Captures.Add((target.LabelCap.ToString(),Read(target)));
        Verify(Read(exo).Contains(ThingType("Hexcell").LabelCap.ToString()), "Модуль питания экзокаркаса");
        var text = Read(glass);
        Verify(text.Contains("не изучено") && text.Contains("нет станка") && text.Contains("нет материала")
            && text.Contains(ThingType("Vile_CeramicKiln").LabelCap.ToString())
            && text.Contains(ThingType("TableFurnace").LabelCap.ToString()) && text.Contains(ThingType("GlassworkTable").LabelCap.ToString()),
            "Стекло, шихта и два исполнителя");
        Verify(Read(arm).Contains("доступность не определена"), "Неизвестны материалы под фильтром");
        Verify(Read(Project("ChargedShot")).Contains("чертёж", StringComparison.OrdinalIgnoreCase), "Внешний допуск");
        Verify((Project("Mechs_E2").description + Read(Project("Mechs_E2"))).Contains("16") && (Project("Mechs_E1").description + Read(Project("Mechs_E1"))).Contains("12"), "Эффекты ИИ");
        Verify(!Unlocks(Project("Storage_B4")).Any(d => d.defName == "JDS_8ResourcesCrate")
            && Unlocks(Project("Storage_B4")).Any(d => d.defName == "JDS_2ResourcesCrate"), "Ящики");
        var all = DefDatabase<ResearchProjectDef>.AllDefs.Select(p => Unlocks(p).ToList()).ToList();
        Verify(!all.Any(group => group.Any(d => d.defName == "AncientBridge")), "Древний мост");
        Verify(!all.Any(group => group.OfType<ThingDef>().Any(d => d.thingClass?.FullName == "Hospitality.Building_GuestBed"
            && d.defName.EndsWith("Guest") && group.Any(x => x.defName + "Guest" == d.defName))), "Гостевые кровати");
        Finish(Project("Glass_B1"));
        var batch = ThingMaker.MakeThing(ThingType("GlassBatch"));
        batch.stackCount = glass.ingredients[0].CountRequiredOfFor(batch.def, glass, null);
        GenPlace.TryPlaceThing(batch, centre, map, ThingPlaceMode.Near);
        text = Read(glass);
        Note("Шихта в наличии\n" + text);
        Verify(text.Contains("есть на карте") && !text.Contains(ThingType("Vile_CeramicKiln").LabelCap.ToString()), "Имеющаяся шихта");
        var hyper = Place("HyperTailoringBench", centre + new IntVec3(10,0,0));
        Power(hyper, false);
        Verify(Read(exo).Contains("нет питания"), "Обесточенная портняжная установка");
        var p = Project("Research_table_C2");
        var pos = centre + new IntVec3(-10,0,0);
        var hi = (Building_ResearchBench)Place("HiTechResearchBench", pos);
        Power(hi,true);
        var device = Place("LabTerminal", pos + new IntVec3(0,0,10));
        Power(device,true);
        Verify(Read(p).Contains("нет действующего подключения"), "Отдельный прибор");
        device.DeSpawn();
        GenSpawn.Spawn(device,pos + new IntVec3(0,0,3),map);
        Power(hi,true);
        Power(device,true);
        var linked = Read(p);
        Note("Связь\n" + linked);
        Verify(p.CanBeResearchedAt(hi,false) && linked.Contains(hi.def.LabelCap.ToString()+" ✓"), "Альтернативный старший стол и прибор");
        Power(device,false);
        Verify(Read(p).Contains("нет действующего подключения"), "Отключение прибора");
        Power(device,true);
        try
        {
            var home = (Settlement)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Settlement);
            home.Tile = TileFinder.RandomStartingTile();
            home.SetFaction(Faction.OfPlayer);
            home.Name = "Северный пост";
            Find.WorldObjects.Add(home);
            var next = GetOrGenerateMapUtility.GetOrGenerateMap(home.Tile,new IntVec3(175,1,175),WorldObjectDefOf.Settlement);
            Current.Game.CurrentMap = next;
            Verify(next != map && !Read(glass,false).Contains("есть на карте"), "Другая карта");
        }
        finally { Current.Game.CurrentMap = map; }
        Verify(Read(glass,false).Contains("есть на карте"), "Возврат на исходную карту");
    }

    static readonly Regex Family = new(@"^MakeAmmo_(40x46mmGrenade|145x114mm|50BMG|762x51mmNATO|20x102mm|30x173mm)_");
    static bool Original(RecipeDef r) => Family.IsMatch(r.defName) && r.defName != "MakeAmmo_20x102mm_Sabot"
        && r.defName != "MakeAmmo_30x173mm_Sabot";
    static List<FloatMenuOption> Menu(Building_WorkTable b)
    {
        Find.Selector.ClearSelection();
        Find.Selector.Select(b, false, false);
        var tab = new ITab_Bills();
        var method = typeof(ITab_Bills).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
            .Single(m => m.Name.Contains("g__OptionsMaker"));
        return (List<FloatMenuOption>)method.Invoke(tab,null);
    }

    static readonly List<(string name,string text)> Captures = new();
    static void Ammunition()
    {
        var pawn = Find.CurrentMap.mapPawns.FreeColonistsSpawned.First();
        var wanted = DefDatabase<RecipeDef>.AllDefs.Where(Original).ToArray();
        Verify(wanted.Length == 22, $"Исходная выборка {wanted.Length}");
        foreach (var r in wanted)
        {
            Finish(r.researchPrerequisite);
            if (r.researchPrerequisites != null) foreach (var p in r.researchPrerequisites) Finish(p);
        }
        var entries = new Dictionary<Def, string>();
        foreach (var p in DefDatabase<ResearchProjectDef>.AllDefs)
            foreach (var item in (IEnumerable)Tree.GetMethod("For").Invoke(null,new object[]{p}))
            {
                var def = (Def)item.GetType().GetProperty("Def").GetValue(item);
                if (def is RecipeDef r && Original(r))
                    entries[r] = (string)item.GetType().GetProperty("Description").GetValue(item);
            }
        var rows = new List<string>();
        int x = 0;
        foreach (string station in new[]{"AmmoBench","TableHeavyAmmunition"})
        {
            var b = (Building_WorkTable)Place(station,pawn.Position + new IntVec3(x,0,9));
            x += 8;
            Power(b,true);
            var menu = Menu(b);
            foreach (var r in wanted.Where(r => b.def.AllRecipes.Contains(r)))
            {
                var inputs = new List<Thing>();
                foreach (var ingredient in r.ingredients)
                {
                    var d = ingredient.filter.AllowedThingDefs.First(t => r.fixedIngredientFilter.Allows(t));
                    var input = ThingMaker.MakeThing(d,GenStuff.DefaultStuffFor(d));
                    input.stackCount = ingredient.CountRequiredOfFor(d,r,null);
                    inputs.Add(input);
                }
                var product = r.products.Single();
                var result = GenRecipe.MakeRecipeProducts(r,pawn,inputs,inputs.FirstOrDefault(),b).ToList();
                int actual = result.Where(t => t.def == product.thingDef).Sum(t => t.stackCount);
                var label = menu.FirstOrDefault(m => m.Label.Contains(r.label,StringComparison.OrdinalIgnoreCase))?.Label;
                entries.TryGetValue(r, out var tree);
                rows.Add(Tsv(r.defName,station,product.count,actual,r.label,tree,label,r.description));
                if (r.defName is "MakeAmmo_762x51mmNATO_FMJ" or "MakeAmmo_20x102mm_HE" or "MakeAmmo_40x46mmGrenade_HE")
                    Captures.Add((r.LabelCap.ToString(), "Открытие\n" + tree + "\n\nМеню заказов\n" + label
                        + "\n\nОписание\n" + r.description + "\n\nПолучено через GenRecipe.MakeRecipeProducts\n"
                        + product.thingDef.LabelCap + " ×" + actual + "\n\n" + Read(r)));
                string count = actual + " шт.";
                Verify(label?.Contains(count) == true && tree?.Contains(count) == true && product.count == actual,
                    $"{r.defName} меню={label} дерево={tree} выдача={actual}");
            }
        }
        Verify(rows.Count == wanted.Length, $"Проверено заказов {rows.Count}");
        File.WriteAllLines(Path.Combine(Dir,"output.tsv"), rows);
        // Только в памяти тестового процесса. После проверки возвращаем исходный выход.
        var example = Recipe("MakeAmmo_762x51mmNATO_FMJ");
        var amount = example.products.Single();
        int old = amount.count;
        var apply = AccessTools.Method(AccessTools.TypeByName("HSK.RussianResearch.ResearchLabels"), "Apply");
        try
        {
            amount.count = old + 7;
            apply.Invoke(null,null);
            Verify(example.LabelCap.ToString().Contains(amount.count + " шт.") && example.description.Contains(amount.count + " шт."),
                "Изменение размера после патча " + amount.count);
        }
        finally
        {
            amount.count = old;
            apply.Invoke(null,null);
        }
        Find.Selector.ClearSelection();
    }
    static partial void Details()
    {
        if (Tree == null) return;
        Captures.Add(("Дерево", ""));
        try { CheckHints(); } catch(Exception e) { Note("FAIL условия " + e); }
        try { Ammunition(); } catch(Exception e) { Note("FAIL боеприпасы " + e); }
    }
}
