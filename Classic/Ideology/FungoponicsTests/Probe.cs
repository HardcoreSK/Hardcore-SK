using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UniversalFermenterSK;
using Verse;
using Verse.AI;

namespace RackTest;

[StaticConstructorOnStartup]
public static class Probe
{
    internal static readonly string Root=GenFilePaths.SaveDataFolderPath;
    internal static string Tag;
    static int frames;
    internal static void S(string m) => File.AppendAllText(Path.Combine(Root,"proof.txt"),m+"\n");
    static Probe()
    {
        if(!Root.StartsWith(@"G:\MyPrograms\HSK-Integration17\RackLab\",StringComparison.OrdinalIgnoreCase) ||
           !File.Exists(Path.Combine(Root,"probe.txt")))return;
        Tag=File.ReadAllText(Path.Combine(Root,"probe.txt")).Trim();
        S("boot "+Tag);
        new Harmony("local.rack.lab").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
    }
    static void Menu()
    {
        if(!LongEventHandler.ShouldWaitForEvent && ++frames==12)GameDataSaveLoader.LoadGame("Benchmark");
    }
}
public sealed partial class Trial : GameComponent
{
    public Trial(Game game) {}
    static bool reload;
    int frames;
    bool done;
    Map map;
    IntVec3 origin;
    static bool Base => Probe.Tag.StartsWith("Base");
    static void S(string msg) => Probe.S(msg);
    static void Check(bool success,string detail)
    {
        if(!success)throw new Exception(detail);
        S("OK "+detail);
    }
    IntVec3 C(int x,int z=0) => origin+new IntVec3(x,0,z);
    static ThingDef D(string id)=>ThingDef.Named(id);
    static RecipeDef_UF R(string id)=>(RecipeDef_UF)DefDatabase<RecipeDef>.GetNamed(id);
    static Thing Make(string id,int n=1)
    {
        var def=D(id);
        var t=ThingMaker.MakeThing(def,def.MadeFromStuff?GenStuff.DefaultStuffFor(def):null);
        t.stackCount=n;
        return t;
    }
    T Spawn<T>(string id,int x,int z) where T:Thing
    {
        var t=(T)Make(id);
        if(t.def.CanHaveFaction)t.SetFactionDirect(Faction.OfPlayer);
        GenSpawn.Spawn(t,C(x,z),map);
        return t;
    }
    void Hashes<T>() where T:Def,new()
    {
        var ids=DefDatabase<T>.AllDefs.ToDictionary(d=>d.defName,d=>d.shortHash);
        var file=typeof(T).Name+".tsv";
        File.WriteAllLines(Path.Combine(Probe.Root,file),ids.Select(p=>p.Key+"\t"+p.Value));
        if(Base)return;
        var diff=File.ReadLines(Path.Combine(Probe.Root,"..","Base4",file)).Select(l=>l.Split('\t'))
            .Where(a=>!ids.TryGetValue(a[0],out ushort id)||id!=ushort.Parse(a[1])).Select(a=>a[0]).ToList();
        Check(diff.Count==0,"HASH "+typeof(T).Name+" "+ids.Count+" changes="+diff.Count+" "+string.Join(",",diff.Take(12)));
    }
    void Setup()
    {
        bool Clear(IntVec3 c)=>c.Standable(map)&&!c.Roofed(map)&&!c.Fogged(map)&&c.GetZone(map)==null&&
            !c.GetTerrain(map).layerable && c.GetThingList(map).All(t=>t is Plant || t.def.category==ThingCategory.Filth);
        origin=map.AllCells.OrderBy(c=>c.DistanceToSquared(map.Center)).First(c=>!c.CloseToEdge(map,12)&&CellRect.CenteredOn(c,13,9).All(Clear));
        File.WriteAllText(Path.Combine(Probe.Root,"origin.txt"),origin.x+" "+origin.z);
        var rect=CellRect.CenteredOn(origin,13,9);
        foreach(var c in rect)
        {
            c.GetPlant(map)?.Destroy();
            map.terrainGrid.SetTerrain(c,TerrainDefOf.Soil);
            map.snowGrid.SetDepth(c,0);
        }
        foreach(var c in rect.EdgeCells) Spawn<Building>("Wall",c.x-origin.x,c.z-origin.z);
        foreach(var c in rect)map.roofGrid.SetRoof(c,RoofDefOf.RoofConstructed);
        var old=Spawn<Building_PlantGrower>("FungiponicsBasin",-4,2);
        old.SetPlantDefToGrow(D("Glowstool"));
        var fungus=Spawn<Plant>("Glowstool",-4,2);
        fungus.sown=true;fungus.Growth=.42f;
        map.terrainGrid.SetTerrain(C(-4,-2),TerrainDef.Named("HSK_FungalSubstrate"));
        var crop=Spawn<Plant>("Plant_Mushroom",-4,-2);
        crop.sown=true;crop.Growth=.52f;
        var uf=Spawn<Building_UF>("CompostBarrel",-2,2);
        var bill=new Bill_Production(R("Make_Fertilizer_x5"));
        uf.BillStack.AddBill(bill);
        bill.suspended=true;
        var batch=Make("Compost",5);
        Check(uf.TryAddProgress(new List<Thing>{batch},batch,R("Make_Fertilizer_x5")),"legacy fertilizer");
        uf.progresses.Single().ProgressTicks=16000;
        S("SITE "+origin+" "+old.ThingID+" "+uf.ThingID);
    }
    void Legacy()
    {
        var coords=File.ReadAllText(Path.Combine(Probe.Root,"..","Base4","origin.txt")).Split(' ');
        origin=new IntVec3(int.Parse(coords[0]),0,int.Parse(coords[1]));
        var old=C(-4,2).GetEdifice(map) as Building_PlantGrower;
        Check(old?.def==D("FungiponicsBasin") && old.def.size==new IntVec2(3,3) && old.GetPlantDefToGrow()==D("Glowstool") && C(-4,2).GetPlant(map)?.sown==true,"existing basin 3x3 with crop");
        S("BED "+C(-4,-2)+" terrain="+C(-4,-2).GetTerrain(map).defName+" top="+map.terrainGrid.TopTerrainAt(C(-4,-2))+" plants="+string.Join(",",C(-4,-2).GetThingList(map).Select(t=>t.ThingID))+" live beds="+map.terrainGrid.topGrid.Count(d=>d?.defName=="HSK_FungalSubstrate"));
        Check(C(-4,-2).GetTerrain(map).defName=="HSK_FungalSubstrate" && C(-4,-2).GetPlant(map)?.def==D("Plant_Mushroom"),"substrate with mushroom");
        var b=(Building_UF)C(-2,2).GetEdifice(map);
        Check(b.BillStack.Bills.Single().suspended && b.progresses.Single().Process==R("Make_Fertilizer_x5")&&b.innerContainer.Single().stackCount==5 && b.progresses[0].ProgressTicks>=16000,"legacy barrel and suspended order");
    }
    partial void RunTests();
    public override void GameComponentUpdate()
    {
        if(done||Probe.Tag==null||Current.ProgramState!=ProgramState.Playing||LongEventHandler.ShouldWaitForEvent||Find.CurrentMap==null)return;
        Find.TickManager.Pause();
        if(++frames<12)return;
        done=true; map=Find.CurrentMap;
        try
        {
            Hashes<ThingDef>();Hashes<TerrainDef>();Hashes<RecipeDef>();
            if(Base&&!reload)Setup(); Legacy();
            if(!Base)RunTests();
            if(reload){S("DONE verified");return;}
            reload=true;
            GameDataSaveLoader.SaveGame("After");
            GameDataSaveLoader.LoadGame("After");
        }
        catch(Exception ex){S("FAIL "+ex);S("DONE failed");}
    }
}
