using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace HskLogisticsLab;

public partial class Trial
{
    Pawn subject;
    IntVec3 origin;
    StreamWriter trials;
    static readonly IntVec3 East = new IntVec3(1,0,0);
    partial void CheckMenu();

    bool Clear(IntVec3 c)
    {
        if(!c.InBounds(map)||c.Fogged(map)||!c.Standable(map)||c.GetTerrain(map).passability==Traversability.Impassable ||
            map.zoneManager.ZoneAt(c)!=null || c.GetRoof(map)!=null)return false;
        return !c.GetThingList(map).Any(t=>t is Building || t is Pawn || t.def.category==ThingCategory.Item ||
            t is Frame || t is Blueprint);
    }

    partial void RunControlled()
    {
        if(Probe.mode=="menu" || Probe.mode=="seedroute" || Probe.mode=="roundtrip"){CheckMenu();return;}
        origin=map.AllCells.OrderBy(c=>c.DistanceToSquared(new IntVec3(159,0,142))).First(c=>c.x>=16 && c.z>16 && c.z<map.Size.z-16 &&
            c.x+28<map.Size.x && CellRect.CenteredOn(c+East*8,12,1).All(Clear));
        var terrain=TerrainDef.Named("Soil");
        foreach(var c in CellRect.CenteredOn(origin+East*8,12,1))
        {
            foreach(var p in c.GetThingList(map).OfType<Plant>().ToList()) p.Destroy(DestroyMode.Vanish);
            map.terrainGrid.SetTerrain(c,terrain);
            map.snowGrid.SetDepth(c,0);
        }
        Find.TickManager.DoSingleTick();
        subject=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer,map.Tile);
        GenSpawn.Spawn(subject,origin,map);
        subject.drafter.Drafted=true;
        S($"LANE {origin} race={subject.def} speed={subject.GetStatValue(StatDefOf.MoveSpeed)}");
        if (Probe.mode=="logistics"){VerifyAll();return;}
        using var output=new StreamWriter(Path.Combine(Probe.root,"controlled.tsv"));
        trials=output;
        trials.WriteLine("trial\tstore\titem\tdistance\tfill\tamount\treceived\tpickup\ttouch\tdrop\tend\tsteps\tspeed\tstate\ttrace");
        var wood=new[]{"Floor","ShelfSmall","Shelf","PalletSmall","SK_Pallet","JDS_Wooden_Crate_B","JDS_1ResourcesCrate"};
        for(int rep=0;rep<3;rep++)
        {
            foreach(var name in rep%2==0?wood:wood.Reverse())
            {
                foreach(var dist in new[]{2,12})Single(rep,name,"WoodLog",dist,0,5);
                if(name=="Shelf"||name=="ShelfSmall"||name=="JDS_Wooden_Crate_B")
                    Single(rep,name,"WoodLog",12,2,5);
            }
            foreach(var fill in new[]{0,8,19})Single(rep,"JDS_11ResourcesCrate","ChunkGranite",12,fill,1);
            foreach(var name in new[]{"ShelfSmall","Shelf","JDS_Wooden_Crate_B"})
                Single(rep,name,"MedicineHerbal",12,0,1);
            S($"SERIES completed {rep} tick={Tick}");
        }
    }

    void Single(int rep,string name,string itemName,int dist,int fill,int amount)
    {
        var def=DefDatabase<ThingDef>.GetNamedSilentFail(itemName);
        if(def==null){S("MISSING "+itemName);return;}
        var src=origin-East;
        var dst=origin+East*dist;
        Building_Storage building=null;
        Zone_Stockpile floor=null;
        subject.jobs.StopAll();
        subject.Position=origin;
        subject.Notify_Teleported(false);
        var ids=new List<Thing>();
        try
        {
            StorageSettings settings;
            if(name=="Floor")
            {
                floor=new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile,map.zoneManager);
                map.zoneManager.RegisterZone(floor);
                floor.AddCell(dst);
                settings=floor.GetStoreSettings();
            }
            else
            {
                var store=ThingDef.Named(name);
                building=(Building_Storage)ThingMaker.MakeThing(store,GenStuff.DefaultStuffFor(store));
                building.SetFactionDirect(Faction.OfPlayer);
                GenSpawn.Spawn(building,dst,map);
                settings=building.GetStoreSettings();
            }
            settings.filter.SetDisallowAll();
            settings.filter.SetAllow(def,true);
            settings.Priority=StoragePriority.Critical;
            for(int i=0;i<fill;i++)
            {
                var part=ThingMaker.MakeThing(ThingDef.Named(itemName=="ChunkGranite"?"ChunkLimestone":i==0?"Steel":"ComponentIndustrial"));
                ids.Add(part);
                settings.filter.SetAllow(part.def,true);
                if(!GenPlace.TryPlaceThing(part,dst,map,ThingPlaceMode.Direct)){S($"SKIP fill {name} {i}");return;}
            }
            var thing=ThingMaker.MakeThing(def);
            thing.stackCount=amount;
            GenSpawn.Spawn(thing,src,map);
            ids.Add(thing);
            Find.TickManager.DoSingleTick();
            if(!StoreUtility.IsGoodStoreCell(dst,map,thing,subject,Faction.OfPlayer))
            {S($"SKIP target {name} {itemName} fill={fill}");return;}
            Job job=HaulAIUtility.HaulToCellStorageJob(subject,thing,dst,true);
            job.count=amount;
            job.playerForced=true;
            job.haulOpportunisticDuplicates=false;
            int id=job.loadID;
            int start=Tick, touch=-1,pickup=-1,drop=-1,steps=0,received=0;
            var at=subject.Position;
            var trace=new List<string>();
            string phase="";
            float speed=subject.GetStatValue(StatDefOf.MoveSpeed);
            subject.jobs.StartJob(job,JobCondition.InterruptForced,tag:JobTag.Misc);
            for(;;)
            {
                int t=Tick-start;
                if(at!=subject.Position){steps++;at=subject.Position;}
                if(pickup<0 && subject.carryTracker.CarriedThing!=null)pickup=t;
                if(touch<0 && subject.Position.AdjacentTo8WayOrInside(dst))touch=t;
                received=dst.GetThingList(map).Where(x=>x.def==def).Sum(x=>x.stackCount);
                if(drop<0 && received>0)drop=t;
                if(subject.CurJob?.loadID!=id || t>=500)break;
                var cur=subject.jobs.curDriver?.CurToilString;
                if(cur!=phase){trace.Add(t+":"+cur);phase=cur;}
                Find.TickManager.DoSingleTick();
            }
            trials.WriteLine(string.Join("\t",rep,name,itemName,dist,fill,amount,received,pickup,touch,drop,Tick-start,steps,
                speed.ToString(System.Globalization.CultureInfo.InvariantCulture),received==amount?"ok":"failed",string.Join(";",trace)));
            trials.Flush();
        }
        finally
        {
            subject.jobs.StopAll();
            if(subject.carryTracker.CarriedThing is Thing held)held.Destroy(DestroyMode.Vanish);
            foreach(var t in ids)if(t.Spawned)t.Destroy(DestroyMode.Vanish);
            if(building?.Spawned==true)building.Destroy(DestroyMode.Vanish);
            floor?.Delete(false);
        }
    }
}
