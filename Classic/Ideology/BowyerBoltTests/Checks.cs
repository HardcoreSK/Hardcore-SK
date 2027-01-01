using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FaithStorageLab;

// Private LabProbe only. Exercise the installed economy code on a disposable
// colony copy. This file is never part of HSK_Custom_Compatibility.
public partial class Runner
{
    int step;
    void Advance() {}

    partial void RunChecks(Map map)
    {
        var table = map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>()
            .First(x => x.def.defName == "HSK_BowyerTable");
        var pawn = map.mapPawns.FreeColonistsSpawned.First();
        var defs = DefDatabase<RecipeDef>.AllDefs.Where(x => x.defName.StartsWith("MakeAmmo_")).ToList();
        var initial = defs.ToDictionary(r => r, r => r.ingredients.Select(i => i.GetBaseCount()).ToArray());
        var settingsType = AccessTools.TypeByName("HSKMoreHardcore.HardcoreSettingsDef");
        var settings = AccessTools.Property(settingsType, "Instance").GetValue(null);
        var excluded = (List<string>)AccessTools.Field(settingsType, "ammoCraftExcludedRecipes").GetValue(settings);
        var apply = AccessTools.Method(AccessTools.TypeByName("HSKMoreHardcore.AmmoCraftNerf"), "Apply");
        var ordinary = new[] { "MakeAmmo_Bolt_Metallic", "MakeAmmo_Bolt_Light" };
        Check(ordinary.All(k => excluded.Count(x => x == k) == 1), "two plain recipes excluded exactly once");
        bool Same(RecipeDef r) => initial[r].SequenceEqual(r.ingredients.Select(i => i.GetBaseCount()));
        void Verify(string name, int wood, int metal, bool make)
        {
            var recipe = defs.Single(x => x.defName == "MakeAmmo_" + name);
            var bill = new Bill_Production(recipe);
            table.BillStack.AddBill(bill);
            try
            {
                var parts = recipe.ingredients.Select(i =>
                {
                    var choices = i.filter.AllowedThingDefs.Where(d => recipe.fixedIngredientFilter.Allows(d) && bill.ingredientFilter.Allows(d));
                    var material = choices.FirstOrDefault(d => d.defName == "Steel") ?? choices.First();
                    var stack = ThingMaker.MakeThing(material);
                    stack.stackCount = i.CountRequiredOfFor(material, recipe, bill);
                    return stack;
                }).ToList();
                string details = string.Join(" ", parts.Select(t => t.def.defName + "=" + t.stackCount));
                Check(parts.Count == 2 && parts[0].stackCount == wood && parts[1].stackCount == metal,
                    name + " " + details);
                if (!make) return;
                Check(recipe.AllRecipeUsers.Single() == table.def, "bowyer only " + name);
                var products = GenRecipe.MakeRecipeProducts(recipe, pawn, parts, parts[0], table).ToList();
                Check(products.All(t => t.def.defName == "Ammo_" + name) && products.Sum(t => t.stackCount) == 50,
                    "batch 50 " + name);
            }
            finally { table.BillStack.Delete(bill); }
        }
        Verify("Arrow_Steel", 5, 5, true);
        Verify("Bolt_Light", 5, 5, true);
        Verify("Bolt_Metallic", 5, 10, true);
        apply.Invoke(null,null);
        Check(defs.All(Same),"settings reapplied without drift for " + defs.Count + " ammunition recipes");
        // Control: reproduce the original doubled costs without changing mod files.
        foreach (var key in ordinary) excluded.Remove(key);
        apply.Invoke(null,null);
        Verify("Bolt_Metallic", 10, 20, false);
        Verify("Bolt_Light", 10, 10, false);
        Check(defs.Where(r => !Same(r)).Select(r => r.defName).OrderBy(n => n).SequenceEqual(ordinary.OrderBy(n => n)),
            "only plain and light bolts changed, special ammunition intact");
        foreach (var key in ordinary) excluded.Add(key);
        foreach (var r in defs.Where(r => !Same(r)))
            for (int i = 0; i < r.ingredients.Count; i++) r.ingredients[i].SetBaseCount(initial[r][i]);
        apply.Invoke(null,null);
        Check(defs.All(Same), "restored initial lab counts");

        var heavy = (AmmoDef)ThingDef.Named("Ammo_Bolt_Metallic");
        var arrow = (AmmoDef)ThingDef.Named("Ammo_Arrow_Steel");
        var light = (AmmoDef)ThingDef.Named("Ammo_Bolt_Light");
        var heavyRecipe = defs.Single(r => r.defName == ordinary[0]);
        Check(heavy.LabelCap.ToString() == "Тяжёлый болт" && heavy.description.Contains("Тяжёлый")
            && ThingDef.Named("Projectile_MetallicBolt").label == heavy.label, "heavy item and projectile names");
        Check(heavyRecipe.label == "Изготовить тяжёлые болты (x50)" && heavyRecipe.description.Contains("тяжёлых")
            && heavyRecipe.jobString.Contains("тяжёлые") && defs.Single(r => r.defName == ordinary[1]).label
            == "Изготовить лёгкие болты (x50)", "recipe and job names");
        Check(heavy.ammoClass == arrow.ammoClass && heavy.ammoClass.defName == "MetallicArrow"
            && light.ammoClass.defName == "BoltLight", "CE categories intact");
        var buildMenu = AccessTools.DeclaredMethod(typeof(Command_Reload), "BuildAmmoOptions");
        string[] Menu(Command_Reload cmd)
        {
            var options = (List<FloatMenuOption>)buildMenu.Invoke(cmd, null);
            return options.Select(x => x.Label).ToArray();
        }
        Command_Reload Weapon(string weaponName, AmmoDef ammo, string name)
        {
            var def = ThingDef.Named(weaponName);
            var weapon = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
            var user = weapon.TryGetComp<CompAmmoUser>();
            Check(user.CurAmmoSet.ammoTypes.Any(t => t.ammo == ammo), weaponName + " accepts " + ammo.defName);
            user.CurrentAmmo = ammo;
            var status = new GizmoAmmoStatus {compAmmo = user, prefix = "A "};
            Check(status.Title == "A " + name, weaponName + " status " + status.Title);
            var cmd = new Command_Reload {compAmmo = user};
            var labels = Menu(cmd);
            Check(labels.Contains(name), weaponName + " reload " + string.Join(" / ", labels));
            return cmd;
        }
        var crossbow = Weapon("Crossbow", heavy, "Тяжёлый болт");
        var bow = Weapon("Bow_Great", arrow, "Металлическая стрела");
        Weapon("Arbalest", light, "Лёгкий болт");
        crossbow.MergeWith(bow);
        var mixed = Menu(crossbow);
        Check(mixed.Contains("(2/2) Металлическая стрела / тяжёлый болт"), "mixed reload " + string.Join(" / ", mixed));
    }
}
