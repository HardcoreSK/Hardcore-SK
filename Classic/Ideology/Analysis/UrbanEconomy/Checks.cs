using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace UrbanEconomy;
[StaticConstructorOnStartup]
public static class Probe
{
    static int frames;
    static bool boot;
    internal static readonly string root = GenFilePaths.SaveDataFolderPath;
    internal static bool lab;
    internal static void S(string line) => File.AppendAllText(Path.Combine(root,"proof.txt"),line+"\n");
    static Probe()
    {
        if(!root.Contains(@"\HSK-Integration17\UrbanEconomy17\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab = true;
        new Harmony("local.urban.economy").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        S("BOOT");
    }
    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames < 10) return;
        boot=true;
        try
        {
            if(!ModsConfig.IsActive("carbineaction.ancienturbanruins.hsk") || !ModsConfig.IdeologyActive || ModsConfig.BiotechActive) throw new Exception("Profile");
            S($"OK AUR on. Ideology. {VersionControl.CurrentVersionString}");
            GameDataSaveLoader.LoadGame("Benchmark");
        }
        catch(Exception ex){S("FAIL "+ex);S("DONE menu");}
    }
}
public class Audit:GameComponent
{
    bool done;
    int frames;
    public Audit(Game g){}
    static void Need(bool b, string s) { if(!b)throw new Exception(s); }
    static string Id(Def d)=>d?.defName??"";
    static string L<T>(IEnumerable<T> defs) where T:Def=>defs==null?"":string.Join(",",defs.Select(d=>Id(d)));
    static string Mod(Def d)=>d.modContentPack?.PackageId??"";
    static string F(params object[] row)=>string.Join("\t",row.Select(v=>(v?.ToString()??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ')));
    static StreamWriter Start(string name,string header){
        var w=new StreamWriter(Path.Combine(Probe.root,name+".tsv"));
        w.WriteLine(header.Replace(' ','\t'));return w;
    }
    static void Test(){
        var type=AccessTools.TypeByName("ResearchTreeSK.ResearchUnlocks");
        var unlock=AccessTools.Method(type,"For");
        var info=AccessTools.TypeByName("ResearchTreeSK.UnlockInfo");
        var target=AccessTools.Property(info,"Def");
        var hint=AccessTools.Property(info,"Description");
        using var all=Start("All","kind id mod label description type category size menu tech requires tables products details");
        using var edges=Start("Tree","project kind id mod label hint");
        var users=new Dictionary<RecipeDef,List<ThingDef>>();
        foreach(var d in DefDatabase<ThingDef>.AllDefs){
            if (d.category==ThingCategory.Building && !d.IsBlueprint && !d.IsFrame)
                foreach(var recipe in d.AllRecipes) {
                    if(!users.ContainsKey(recipe))users[recipe]=new List<ThingDef>();
                    users[recipe].Add(d);
                }
            all.WriteLine(F("ThingDef",Id(d),Mod(d),d.label,d.description,d.thingClass,d.category,d.size,Id(d.designationCategory),d.techLevel,L(d.researchPrerequisites),"","",L(d.thingCategories)));
        }
        using var inputs=Start("Use","id available candidates");
        foreach(var d in DefDatabase<RecipeDef>.AllDefs){
            if (Id(d).StartsWith("AM_D")) {
                var possible=DefDatabase<ThingDef>.AllDefs.Where(t=>d.fixedIngredientFilter.Allows(t)&&d.ingredients.Any(i=>i.filter.Allows(t))&&d.fixedIngredientFilter.Allows(new ThingWithComps { def=t })).ToList();
                inputs.WriteLine(F(Id(d),d.AvailableNow,L(possible)));
            }
            var req=new List<ResearchProjectDef>();
            if(d.researchPrerequisite!=null)req.Add(d.researchPrerequisite);
            if(d.researchPrerequisites!=null)req.AddRange(d.researchPrerequisites);
            users.TryGetValue(d,out var tables);
            all.WriteLine(F("RecipeDef",Id(d),Mod(d),d.label,d.description,d.workerClass,d.IsSurgery?"surgery":"recipe","","","",L(req),L(tables),d.products==null?"":string.Join(",",d.products.Select(q=>Id(q.thingDef)+"*"+q.count)),d.jobString));
        }
        foreach(var d in DefDatabase<TerrainDef>.AllDefs)all.WriteLine(F("TerrainDef",Id(d),Mod(d),d.label,d.description,"","","",Id(d.designationCategory),"",L(d.researchPrerequisites),"","",""));
        foreach(var p in DefDatabase<ResearchProjectDef>.AllDefs){
            all.WriteLine(F("ResearchProjectDef",Id(p),Mod(p),p.label,p.description,"",Id(p.tab),p.baseCost,"",p.techLevel,L(p.prerequisites),Id(p.requiredResearchBuilding),L(p.hiddenPrerequisites),L(p.requiredResearchFacilities)));
            var list=(System.Collections.IEnumerable)unlock.Invoke(null,new object[]{p});
            var again=(System.Collections.IEnumerable)unlock.Invoke(null,new object[]{p});
            Need(list.Cast<object>().SequenceEqual(again.Cast<object>()), "unstable "+Id(p));
            foreach(var entry in list){
                var d=(Def)target.GetValue(entry);
                edges.WriteLine(F(p.defName,d.GetType().Name,Id(d),Mod(d),d.label,hint.GetValue(entry)));
                if(p.defName=="AM_RecyclingAssembly")Probe.S("TREE "+Id(d)+" "+d.label);
            }
        }
        TestEconomy();
        Probe.S("OK loaded "+Find.CurrentMap.mapPawns.FreeColonistsSpawned.Count+" colonists. Research "+DefDatabase<ResearchProjectDef>.DefCount+" things "+DefDatabase<ThingDef>.DefCount);
        foreach(var s in LanguageDatabase.activeLanguage.loadErrors)Probe.S("RU "+s);
    }
    static void TestEconomy()
    {
        using(var ids=Start("TerrainIDs","id hash cost fraction menu"))
            foreach(var d in DefDatabase<TerrainDef>.AllDefs)ids.WriteLine(F(Id(d),d.shortHash,Counts(d.costList),d.resourcesFractionWhenDeconstructed,Id(d.designationCategory)));
        using(var floors=Start("FloorGrid","map index terrain")){
            foreach(var map in Find.Maps)
                foreach(var cell in map.AllCells)floors.WriteLine(F(map.uniqueID,map.cellIndices.CellToIndex(cell),Id(map.terrainGrid.TerrainAt(cell))));
        }
        var test = File.ReadAllText(Path.Combine(Probe.root,"probe.txt")).Trim();
        using var cost=Start("Costs","id category menu cost killed frac leave deconstruct stuff power value");
        foreach(var d in DefDatabase<ThingDef>.AllDefs.Where(d=>!d.IsBlueprint&&!d.IsFrame && Mod(d)=="carbineaction.ancienturbanruins.hsk")){
            cost.WriteLine(F(Id(d),d.category,Id(d.designationCategory),Counts(d.costList),Counts(d.killedLeavings),d.resourcesFractionWhenDeconstructed,d.leaveResourcesWhenKilled,d.building?.IsDeconstructible,d.MadeFromStuff,d.GetCompProperties<CompProperties_Power>()?.PowerConsumption,d.BaseMarketValue));
        }
        foreach(var d in DefDatabase<TerrainDef>.AllDefs.Where(d=>Mod(d)=="carbineaction.ancienturbanruins.hsk"))
            cost.WriteLine(F(Id(d),"Floor",Id(d.designationCategory),Counts(d.costList),"",d.resourcesFractionWhenDeconstructed,false,false,false,"",""));
        using var ammo=Start("Ingredients","id inputs skill work research");
        foreach(var r in DefDatabase<RecipeDef>.AllDefs.Where(r=>Mod(r)=="carbineaction.ancienturbanruins.hsk"))
            ammo.WriteLine(F(Id(r),string.Join(",",r.ingredients.Select(i=>L(i.filter.AllowedThingDefs)+"*"+i.GetBaseCount())),r.skillRequirements==null?"":string.Join(",",r.skillRequirements.Select(s=>Id(s.skill)+"*"+s.minLevel)),r.workAmount,r.AvailableNow));
        Probe.S("OK defs");
        if(test=="audit")return;
        CheckPatch(test);
    }
    static string Counts(IEnumerable<ThingDefCountClass> xs) => xs==null?"":string.Join(",",xs.Select(x=>Id(x.thingDef)+"*"+x.count));
    static bool ran;
    static void Observed(bool __runOriginal) { ran=__runOriginal; }
    static void CheckHunt(bool reload)
    {
        var pawn=Find.CurrentMap.mapPawns.FreeColonistsSpawned.Where(p=>p.drafter!=null&&!p.Downed).OrderBy(p=>p.thingIDNumber).First();
        var handler=AccessTools.TypeByName("AllowTool.PartyHuntHandler");
        var method=AccessTools.Method(handler,"DoBehaviorForPawn");
        Need(Harmony.GetPatchInfo(method).Prefixes.Any(x=>x.owner=="hsk.custom.partyhunt"),"missing hunt patch");
        new Harmony("local.urban.economy.proof").Patch(method,postfix:new HarmonyMethod(typeof(Audit),nameof(Observed)));
        var controller=AccessTools.TypeByName("AllowTool.AllowToolController");
        var instance=AccessTools.PropertyGetter(controller,"Instance").Invoke(null,null);
        var worldSettings=AccessTools.Property(controller,"WorldSettings");
        var cached=worldSettings.GetValue(instance);
        var party=AccessTools.PropertyGetter(handler,"WorldSettings").Invoke(null,null);
        var isOn=AccessTools.Method(party.GetType(),"PawnIsPartyHunting");
        var toggle=AccessTools.Method(party.GetType(),"TogglePawnPartyHunting");
        bool Active() => (bool)isOn.Invoke(party,new object[]{pawn});
        if(reload) Need(Active(),"lost hunting party on reload");
        toggle.Invoke(party,new object[]{pawn,true});
        Need(Active(),"could not toggle hunting");
        // Use Wait, not Wait_Combat. Exercise the original handler without firing.
        var driver=Activator.CreateInstance(method.GetParameters()[0].ParameterType);
        AccessTools.Field(driver.GetType(),"pawn").SetValue(driver,pawn);
        AccessTools.Field(driver.GetType(),"job").SetValue(driver,new Verse.AI.Job { def=JobDefOf.Wait });
        try{
            worldSettings.SetValue(instance,null);
            ran=true;
            method.Invoke(null,new[]{driver});
            Need(!ran,"did not skip unbound world");
        }finally{worldSettings.SetValue(instance,cached);}
        ran=false;
        method.Invoke(null,new[]{driver});
        Need(ran&&Active(),"did not resume hunting");
        if(reload){
            AccessTools.Method(handler,"OnPawnUndrafted").Invoke(null,new object[]{pawn});
            Need(!Active(),"undraft did not clear hunting");
        }
        Probe.S("OK hunting guard, handler and saved membership. Reload="+reload);
    }
    static void CheckInWorld(object entry)
    {
        var map=Find.CurrentMap;
        IntVec3 pos=map.AllCells.First(c=>c.x>8 && c.z>8 && c.x<map.Size.x-8&&c.z<map.Size.z-8
            && map.terrainGrid.TerrainAt(c).defName=="Soil" && !c.Fogged(map)
            && CellRect.CenteredOn(c,2).All(x=>x.GetThingList(map).Count==0));
        var zone=CellRect.CenteredOn(pos,2);
        int InZone(string name)=>zone.Sum(c=>c.GetThingList(map).Where(t=>Id(t.def)==name).Sum(t=>t.stackCount));
        int count=0;
        foreach(var floor in DefDatabase<TerrainDef>.AllDefs.Where(f=>Id(f).StartsWith("HSK_AUR_Ruined_"))){
            map.terrainGrid.SetTerrain(pos,floor);
            Need(map.terrainGrid.CanRemoveTopLayerAt(pos)&&map.terrainGrid.TerrainAt(pos)==floor,"lay "+Id(floor));
            map.terrainGrid.RemoveTopLayer(pos);
            Need(map.terrainGrid.TerrainAt(pos).defName=="Soil","lift "+Id(floor));
            count++;
        }
        Need(count==44&&zone.SelectMany(x=>x.GetThingList(map)).All(t=>t.def.category!=ThingCategory.Item),"worn floors leaked");
        Probe.S("OK lifted 44 worn floors on the map");
        Func<ThingDef,bool,ThingDef> identity=(def,force)=>def;
        var chair=(Thing)AccessTools.Method(entry.GetType(),"Spawn").Invoke(entry,new object[]{map,pos,identity,null,null});
        Need(chair!=null&&chair.Spawned&&Id(chair.def)=="AM_DiningChair","spawn layout chair");
        chair.Destroy(DestroyMode.Deconstruct);
        int wood=InZone("WoodPlank");
        Probe.S("SPAWN chair wood="+wood+" invar="+InZone("SteelBar"));
        Need(wood==4&&InZone("SteelBar")==0,"dismantle");
        Probe.S("OK AUR spawn and chair dismantling");
    }
    static void CheckPatch(string test){
        bool reload=test=="reload";
        ThingDef T(string id)=>DefDatabase<ThingDef>.GetNamed(id);
        const string mod="carbineaction.ancienturbanruins.hsk";
        var chair=ThingMaker.MakeThing(T("AM_DiningChair"));
        var calculate=AccessTools.Method(typeof(GenLeaving),"GetBuildingResourcesLeaveCalculator");
        var calc=(Func<int,int>)calculate.Invoke(null,new object[]{chair,DestroyMode.Deconstruct});
        Need(calc(32)==4&&!GenLeaving.CanBuildingLeaveResources(chair,DestroyMode.KillFinalize),"chair salvage");
        Need(!GenLeaving.CanBuildingLeaveResources(ThingMaker.MakeThing(T("AM_Arrow")),DestroyMode.Deconstruct),"paint");
        Need(!Counts(T("AM_PaperBox_A").killedLeavings).Contains("SteelBar"),"box");
        var smelt=ThingMaker.MakeThing(T("AM_Makarov")).SmeltProducts(1f).ToList();
        Need(!smelt.Any(t=>Id(t.def)=="SteelBar"),"gun");
        Probe.S("OK salvage 4 planks, no paint. Smelt="+string.Join(",",smelt.Select(x=>Id(x.def)+"*"+x.stackCount)));
        int n=0;
        foreach(var r in DefDatabase<RecipeDef>.AllDefs.Where(d=>Mod(d)==mod&&Id(d).StartsWith("MakeAmmo_"))){
            int qty=Id(r).Contains("277Fury")?120:80;
            Need(r.products.Single().count==qty && r.targetCountAdjustment==qty && r.label.EndsWith("×"+qty),"qty "+Id(r));
            foreach(string k in new[]{"Powder",qty==120?"CartridgeCase_Sniper":"CartridgeCase_Rifle"}){
                Need(r.ingredients.Any(i=>i.filter.Allows(T(k))&&i.GetBaseCount()>0)&&r.fixedIngredientFilter.Allows(T(k)),k+" "+Id(r));
            }
            Need(T("AmmoBench").AllRecipes.Count(x=>x==r)==1,"bench "+Id(r));
            n++;
        }
        Need(n==19,"missing recipes");
        foreach(var id in new[]{"InstallIntegratedTorsoArmor","InstallRampageParasite"}){
            var r=DefDatabase<RecipeDef>.GetNamed(id);
            Need(Id(r.researchPrerequisite)=="Prosthesis_install_D2" && r.skillRequirements.Any(s=>Id(s.skill)=="Medicine"&&s.minLevel==10),"surgery "+id);
        }
        Probe.S("OK 19 ammo recipes and 2 implants");
        var docs=new[]{"AM_IntelMap","AM_DilapidatedMap","AM_WayBill","AM_ConfidentialIntelMapA","AM_ConfidentialIntelMapB"}.Select(T).ToList();
        Need(docs.Count(d=>d.tradeability.TraderCanSell())==2&&docs.Skip(2).All(d=>d.tradeability==Tradeability.Sellable),"tradeability");
        var gens=DefDatabase<TraderKindDef>.AllDefs.SelectMany(g=>g.stockGenerators).OfType<StockGenerator_Tag>().Where(g=>g.HandlesThingDef(docs[0])).ToList();
        int rolls=0, offered=0;
        Rand.PushState(1244);
        try{
            foreach(var gen in gens)for(int i=0;i<32;i++){
                var stock=gen.GenerateThings(Find.CurrentMap.Tile).ToList();
                Need(stock.Sum(t=>t.stackCount)<=1 && stock.All(t=>docs.Take(2).Contains(t.def)),"unexpected trade stock");
                rolls++; offered+=stock.Count;
            }
        }finally{Rand.PopState();}
        Probe.S("TRADE generators="+gens.Count+" draws="+rolls+" leads="+offered);
        Need(gens.Count==12&&offered>0,"traders");
        object seat=null;
        int layouts=0, worn=0, wrong=0;
        var template=AccessTools.TypeByName("AncientMarket_Libraray.CustomMapDataDef");
        var defs=AccessTools.PropertyGetter(typeof(DefDatabase<>).MakeGenericType(template),"AllDefs").Invoke(null,null);
        using(var rec=Start("Layouts","layout id stuff count valid")){
            foreach(Def map in (System.Collections.IEnumerable)defs){
                if(Mod(map)!=mod)continue;
                layouts++;
                var cells=(Dictionary<string,List<IntVec3>>)AccessTools.Field(template,"terrains").GetValue(map);
                foreach(var pair in cells){
                    var ground=DefDatabase<TerrainDef>.GetNamedSilentFail(pair.Key);
                    Need(ground!=null,"missing surface "+pair.Key);
                    if(pair.Key.StartsWith("HSK_AUR_Ruined_")){
                        Need(ground.designationCategory==null && ground.resourcesFractionWhenDeconstructed==0 && string.IsNullOrEmpty(Counts(ground.costList)),"salvage "+pair.Key);
                        worn+=pair.Value.Count;
                    }
                    rec.WriteLine(F(Id(map),pair.Key,"FLOOR",pair.Value.Count,true));
                }
                var stuff=(System.Collections.IEnumerable)AccessTools.Field(template,"thingDatas").GetValue(map);
                foreach(object entry in stuff){
                    var row=Traverse.Create(entry);
                    string name=row.Field("def").GetValue<string>(), material=row.Field("stuff").GetValue<string>();
                    var positions=row.Field("allPositions").GetValue<List<IntVec3>>();
                    int count=row.Field("count").GetValue<int>()*Math.Max(1,positions?.Count??0);
                    var thing=DefDatabase<ThingDef>.GetNamedSilentFail(name);
                    var made=string.IsNullOrEmpty(material)?null:DefDatabase<ThingDef>.GetNamedSilentFail(material);
                    bool valid=thing!=null && (thing.MadeFromStuff ? made?.stuffProps?.CanMake(thing)==true : string.IsNullOrEmpty(material));
                    if(name=="AM_DiningChair")seat=entry;
                    if(!valid)wrong++;
                    rec.WriteLine(F(Id(map),name,material,count,valid));
                }
            }
        }
        Probe.S("OK layouts="+layouts+" worn tiles="+worn);
        Need(layouts==42 && worn>120000,"layout count");
        Need(wrong==0,"wrong materials "+wrong);
        CheckHunt(reload);
        if(!reload){
            GameDataSaveLoader.SaveGame("EconCopy");
            Probe.S("OK saved EconCopy");
        }else{
            CheckInWorld(seat);
            Probe.S("OK reload economy");
        }
    }
    public override void GameComponentUpdate()
    {
        if(!Probe.lab || done || Find.CurrentMap==null || LongEventHandler.ShouldWaitForEvent) return;
        Find.TickManager.Pause();
        if(++frames<15)return;
        done=true;
        try{Test();}
        catch(Exception ex){Probe.S("FAIL "+ex);}
        Probe.S("DONE load");
    }
}
