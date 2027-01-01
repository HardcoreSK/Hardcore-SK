using System;
using System.Collections.Generic;
using System.Linq;
using HSK.Logistics;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLogisticsLab;

public partial class Trial
{
    partial void CheckMenu()
    {
        if(Probe.mode=="menu") ProjectMenus();
        var old=map.listerBuildings.allBuildingsColonist.OfType<Building_Storage>()
            .Where(b=>b.def.defName=="JDS_Wooden_Crate_B" || b.def.defName=="JDS_Wooden_Crate").ToList();
        var pool=old.Where(b=>b.def.defName=="JDS_Wooden_Crate_B" && b.storageGroup==null &&
                            b.GetStoreSettings().Priority==StoragePriority.Low).ToList();
        var seeds=DefDatabase<ThingCategoryDef>.GetNamed("SeedsCategory").DescendantThingDefs.ToHashSet();
        List<Thing> Contents(IEnumerable<Building_Storage> group) => group.SelectMany(b=>b.Position.GetThingList(map))
            .Where(t=>seeds.Contains(t.def)).ToList();
        var sample=Contents(pool);
        var all=Contents(old);
        S($"SEEDS {old.Count} boxes {all.Count} stacks {all.Sum(t=>t.stackCount)} items {all.Select(t=>t.def).Distinct().Count()} kinds");
        S($"LOW {pool.Count} boxes {sample.Count} stacks {sample.Sum(t=>t.stackCount)} items {sample.Select(t=>t.def).Distinct().Count()} kinds");
        var pawn=map.mapPawns.FreeColonistsSpawned.First(p=>!p.Downed && !p.InMentalState && !p.WorkTagIsDisabled(WorkTags.Hauling));
        var merger=new WorkGiver_Merge();
        void Count(string name)
        {
            int n=0;
            foreach(var t in sample)
            {
                var job=merger.JobOnThing(pawn,t,false);
                if(job!=null){n++;JobMaker.ReturnToPool(job);}
            }
            S("MERGE "+name+" "+n);
        }
        if(Probe.mode=="menu" && pool.Count>0)
        {
            bool original=LogisticsSettings.Merge;
            try
            {
                var candidates=merger.PotentialWorkThingsGlobal(pawn).ToHashSet();
                S($"MERGE scanner {sample.Count(t=>candidates.Contains(t))}/{sample.Count} radius={LogisticsSettings.MergeRadius}");
                LogisticsSettings.Merge=false;
                Count("single");
                LogisticsSettings.Merge=true;
                Consolidation.Reset(map);
                Count("logistics");
                var group=map.storageGroups.NewGroup();
                group.InitFrom(pool[0]);
                foreach(var box in pool)box.SetStorageGroup(group);
                Count("linked");
                foreach(var box in pool)box.SetStorageGroup(null);
            }
            finally {LogisticsSettings.Merge=original;}
        }
        var sd=ThingDef.Named("HSKLab_SeedBox");
        var allowed=sd.building.fixedStorageSettings.filter.AllowedThingDefs.ToHashSet();
        S($"BOX {sd.label} {sd.building.maxItemsInCell} allowed={allowed.Count} seedDefs={seeds.Count} exact={allowed.SetEquals(seeds)} priority={sd.building.defaultStorageSettings.Priority} potato={allowed.Contains(ThingDef.Named("Seed_Potato"))} crop={allowed.Contains(ThingDef.Named("RawPotatoes"))} hay={allowed.Contains(ThingDef.Named("Hay"))}");
        var shelves=new List<Building_Storage>();
        var desk=map.listerBuildings.allBuildingsColonist.First(t=>t.def.defName=="PlantProcessingTable");
        var spots=map.AllCells.Where(c=>c.x>8 && c.z>8 && c.x<map.Size.x-8 && c.z<map.Size.z-8 &&
            !c.Fogged(map)&& c.Standable(map)&&map.zoneManager.ZoneAt(c)==null && !c.GetThingList(map).Any(t=>
              t is Building || t is Pawn || t.def.category==ThingCategory.Item || t is Frame || t is Blueprint || t is Plant))
              .OrderBy(c=>c.DistanceToSquared(desk.Position)).Take(2).ToList();
        foreach(var cell in spots)
        {
            var box=(Building_Storage)ThingMaker.MakeThing(sd,GenStuff.DefaultStuffFor(sd));
            box.SetFactionDirect(Faction.OfPlayer);
            GenSpawn.Spawn(box,cell,map);
            shelves.Add(box);
            S($"BUILT {box} {cell} {box.Graphic} settings={box.GetStoreSettings().filter.AllowedThingDefs.Count()}");
        }
        if(Probe.mode=="seedroute" || Probe.mode=="roundtrip")
        {
            var pair=map.storageGroups.NewGroup("Семена");
            pair.InitFrom(shelves[0]);
            foreach(var s in shelves)s.SetStorageGroup(pair);
            LogSeeds=elapsed=>
            {
                var store=Contents(shelves);
                var prev=Contents(old);
                var placed=store.Select(s=>s.def).Distinct().Count();
                S($"STOCK tick={elapsed} stacks={store.Count} kinds={placed} items={store.Sum(t=>t.stackCount)} previous={prev.Count}/{prev.Sum(t=>t.stackCount)} per={string.Join(",",shelves.Select(s=>Contents(new[]{s}).Count))} other={shelves.Sum(s=>s.Position.GetThingList(map).Count(t=>t.def.category==ThingCategory.Item&&!seeds.Contains(t.def)))}");
            };
            LogSeeds(0);
            if(Probe.mode=="roundtrip")
            {
                foreach(var s in shelves)
                {
                    var stack=ThingMaker.MakeThing(ThingDef.Named("Seed_Potato"));
                    stack.stackCount=20;
                    if(!s.Accepts(stack) || !GenPlace.TryPlaceThing(stack,s.Position,map,ThingPlaceMode.Direct))
                        throw new Exception("Cannot place potato seeds");
                }
                LogSeeds(0);
                return;
            }
            Observe();
            if(shelves.Any(s=>Contents(new[]{s}).Count>16) || Contents(shelves).Count==0)
                throw new Exception("Invalid trial transfer");
            return;
        }
        // Repeat the quantities in separate test stacks. Leave all originals alone. Place
        // repeated crops on the same cell to measure real stacking, never force a merge.
        int places=0,failed=0;
        foreach(var crop in all.GroupBy(t=>t.def).OrderBy(g=>g.Key.defName))
        {
            int i=places++%2;
            foreach(var source in crop)
            {
                var copy=ThingMaker.MakeThing(source.def);
                copy.stackCount=source.stackCount;
                if(!shelves[i].Accepts(copy) ||
                   !GenPlace.TryPlaceThing(copy,shelves[i].Position,map,ThingPlaceMode.Direct))failed++;
            }
        }
        var packed=Contents(shelves);
        var exact=all.GroupBy(t=>t.def).All(g=>g.Sum(t=>t.stackCount)==packed.Where(t=>t.def==g.Key).Sum(t=>t.stackCount));
        S($"PACKED {packed.Count} stacks {packed.Sum(t=>t.stackCount)} items placed={places} failed={failed} exact={exact} per={string.Join(",",shelves.Select(s=>Contents(new[]{s}).Count))}");
        if(!exact || failed!=0 || !allowed.SetEquals(seeds) || sd.building.maxItemsInCell!=16)S("FAIL seed acceptance");
        var first=shelves[0];
        var overflow=seeds.Except(packed.Select(t=>t.def)).Take(2).ToList();
        foreach(var x in overflow)
        {
            var item=ThingMaker.MakeThing(x);
            bool ok=StoreUtility.IsGoodStoreCell(first.Position,map,item,pawn,pawn.Faction);
            S($"EXTRA before={Contents(new[]{first}).Count} accepted={ok}");
            if(ok)GenPlace.TryPlaceThing(item,first.Position,map,ThingPlaceMode.Direct);
        }
        foreach(var err in LanguageDatabase.activeLanguage.loadErrors) S("RU "+err);
    }
}
