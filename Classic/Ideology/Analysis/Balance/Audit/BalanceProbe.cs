using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using Verse;
using RimWorld;

namespace CoherenceComparison;
internal static class Catalog
{
    static string Id(Def d)=>d?.defName??"";
    static string L<T>(IEnumerable<T> defs) where T:Def =>defs==null ? "" : string.Join(",",defs.Select(d=>Id(d)));
    static string C(List<ThingDefCountClass> items)=>items==null?"":string.Join(",",items.Select(x=>Id(x.thingDef)+"*"+x.count));
    static string F(params object[] row)=>string.Join("\t",row.Select(v=>(Convert.ToString(v,CultureInfo.InvariantCulture)??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ')));
    static StreamWriter Start(string name,string header)
    {
        var w=new StreamWriter(Path.Combine(Probe.root,name+".tsv"));
        w.WriteLine(header.Replace(' ','\t'));
        return w;
    }
    static string Mod(Def d)=>d.modContentPack?.PackageId??"";
    internal static void Export()
    {
        if(ModsConfig.BiotechActive)throw new Exception("Classic only");
        {
        var m=Find.CurrentMap;
        var b=m.listerBuildings.allBuildingsColonist.OfType<Building_WorkTable>().SelectMany(t=>t.BillStack.Bills.OfType<Bill_Production>()).ToList();
        Probe.S($"COLONY colonists={m.mapPawns.FreeColonistsSpawned.Count} bills={b.Count} missingUsers={string.Join(",",b.Where(x=>!((Thing)x.billStack.billGiver).def.AllRecipes.Contains(x.recipe)).Select(x=>x.recipe))} factions={Find.FactionManager.AllFactionsListForReading.Count}");
        Probe.S("BILLS "+string.Join(",",b.Select(x=>x.recipe.defName+"*"+x.targetCount).OrderBy(n=>n)));
        foreach(var err in LanguageDatabase.activeLanguage.loadErrors)Probe.S("RU "+err);
        if(File.ReadAllText(Path.Combine(Probe.root,"probe.txt")).Trim()=="check")
        {
            GameDataSaveLoader.SaveGame("After");
            Probe.S("SAVED Before test fixtures");
        }
        }
        using(var nodeFile=Start("Keys","tree key type"))
            foreach(var tree in DefDatabase<ThinkTreeDef>.AllDefs)
                foreach(var node in tree.thinkRoot.ThisAndChildrenRecursive)
                    nodeFile.WriteLine(F(Id(tree),node.UniqueSaveKey,node.GetType().FullName));
        using(var hashFile=Start("Hashes","type id hash"))
        {
            foreach(var d in DefDatabase<ThingDef>.AllDefs)hashFile.WriteLine(F("ThingDef",Id(d),d.shortHash));
            foreach(var d in DefDatabase<TerrainDef>.AllDefs)hashFile.WriteLine(F("TerrainDef",Id(d),d.shortHash));
        }
        using var projects=Start("Research","id label mod tech cost prereq hidden building facilities tags tab");
        using var factions=Start("Factions","id label tech tags");
        using var buildings=Start("Buildings","id label mod prereq tech category recipes");
        using var recipes=Start("Recipes","id label mod prereq tables products work skill inputs job special worker available skills");
        using var storage=Start("Storage","id label mod x z maxItems stuffCategories costStuffCount costList prereq work value material allowed protect");
        using var humanoids=Start("Humanoids","id label mod body meat leather speed classes");
        using var things=Start("Things","id label mod categories tech class");
        foreach(var d in DefDatabase<ResearchProjectDef>.AllDefs)
            projects.WriteLine(F(Id(d),d.label,Mod(d),d.techLevel,d.baseCost,L(d.prerequisites),L(d.hiddenPrerequisites),Id(d.requiredResearchBuilding),L(d.requiredResearchFacilities),L(d.tags),Id(d.tab)));
        foreach(var d in DefDatabase<FactionDef>.AllDefs)
            factions.WriteLine(F(Id(d),d.label,d.techLevel,L(d.startingResearchTags)));
        var users=new Dictionary<RecipeDef,List<ThingDef>>();
        foreach(var d in DefDatabase<ThingDef>.AllDefs)
        {
            things.WriteLine(F(Id(d),d.label,Mod(d),L(d.thingCategories),d.techLevel,d.thingClass));
            if(d.race?.Humanlike==true)
                humanoids.WriteLine(F(Id(d),d.label,Mod(d),Id(d.race.body),Id(d.race.meatDef),Id(d.race.leatherDef),d.GetStatValueAbstract(StatDefOf.MoveSpeed),L(DefDatabase<PawnKindDef>.AllDefs.Where(k=>k.race==d))));
            if(d.category!=ThingCategory.Building||d.IsBlueprint||d.IsFrame)continue;
            var list=d.AllRecipes;
            foreach(var r in list)
            {
                if(!users.ContainsKey(r))users[r]=new List<ThingDef>();
                users[r].Add(d);
            }
            buildings.WriteLine(F(Id(d),d.label,Mod(d),L(d.researchPrerequisites),d.techLevel,Id(d.designationCategory),L(list)));
            var b=d.building;
            if(b==null || (b.fixedStorageSettings==null && b.defaultStorageSettings==null && !typeof(Building_Storage).IsAssignableFrom(d.thingClass))) continue;
            var stuff=d.MadeFromStuff?GenStuff.DefaultStuffFor(d):null;
            var allowed=b.fixedStorageSettings?.filter?.AllowedThingDefs;
            storage.WriteLine(F(Id(d),d.label,Mod(d),d.size.x,d.size.z,b.maxItemsInCell,L(d.stuffCategories),d.costStuffCount,C(d.costList),L(d.researchPrerequisites),
                d.GetStatValueAbstract(StatDefOf.WorkToBuild,stuff),d.GetStatValueAbstract(StatDefOf.MarketValue,stuff),Id(stuff),allowed==null?"*":L(allowed.Where(t=>t.category==ThingCategory.Item)),b.preventDeteriorationOnTop));
        }
        foreach(var r in DefDatabase<RecipeDef>.AllDefs)
        {
            var pre=new List<ResearchProjectDef>();
            if(r.researchPrerequisite!=null)pre.Add(r.researchPrerequisite);
            if(r.researchPrerequisites!=null)pre.AddRange(r.researchPrerequisites);
            users.TryGetValue(r,out var tables);
            string input=string.Join(";",r.ingredients.Select(i=>i.GetBaseCount().ToString(CultureInfo.InvariantCulture)+"*"+L(i.filter.AllowedThingDefs.Where(t=>i.IsFixedIngredient||r.fixedIngredientFilter.Allows(t)))));
            recipes.WriteLine(F(Id(r),r.label,Mod(r),L(pre.Distinct()),L(tables),C(r.products),r.workAmount,Id(r.workSkill),input,r.jobString,
                r.specialProducts==null?"":string.Join(",",r.specialProducts),r.workerClass,r.AvailableNow,r.skillRequirements==null?"":string.Join(",",r.skillRequirements.Select(s=>Id(s.skill)+"*"+s.minLevel))));
        }
    }
}
