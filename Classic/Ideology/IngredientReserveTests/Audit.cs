using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FaithStorageLab;

// Private lab only. Document the live orders and competing patches before installation.
public partial class Runner
{
    int step;
    void Advance() {}
    partial void RunChecks(Map map)
    {
        foreach (var m in Harmony.GetAllPatchedMethods().Where(m =>
            m.DeclaringType == typeof(WorkGiver_DoBill) || m.DeclaringType == typeof(Dialog_BillConfig) ||
            m.DeclaringType == typeof(Bill_Production) || m.DeclaringType == typeof(InspectPaneFiller)))
            S("HOOK "+m.Name+" "+string.Join(",",Harmony.GetPatchInfo(m).Owners));
        foreach (var t in map.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>())
        foreach (var b in t.BillStack.Bills.OfType<Bill_Production>())
        {
            if (b.recipe.defName != "ExtractSeedPotato" && b.recipe.defName != "MakeWoodPlanks_Hand" &&
                !b.recipe.defName.StartsWith("CookMeal")) continue;
            S("ORDER "+t.def+" "+t.Position+" "+b.recipe+" mix="+b.recipe.allowMixingIngredients+" "+b.repeatMode+
                " goal="+b.targetCount+" actual="+b.recipe.WorkerCounter.CountProducts(b)+
                " yields="+string.Join(", ",b.recipe.products)+" radius="+b.ingredientSearchRadius);
        }
        foreach(var name in new[]{"Seed_Potato","RawPotatoes","WoodLog","WoodPlank","RawTomatoes"})
        {
            var def=ThingDef.Named(name);
            var stacks=map.listerThings.ThingsOfDef(def);
            S("STACKS "+name+" "+stacks.Count+" "+string.Join(", ",stacks.Take(8).Select(t=>t.Position+" x"+t.stackCount)));
        }
        Check(map.listerBuildings.allBuildingsColonist.Any(b=>b.def.defName=="PlantProcessingTable"),"agronomist present");
    }
}
