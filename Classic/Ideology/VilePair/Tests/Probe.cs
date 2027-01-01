using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace FloorCheck;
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
        if(!root.Contains(@"\HSK-Integration17\VilePair17\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab = true;
        new Harmony("local.vilepair17.audit").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        S("BOOT");
    }
    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames < 10) return;
        boot=true;
        try
        {
            if(!ModsConfig.IsActive("carbineaction.ancienturbanruins.hsk") || !ModsConfig.IdeologyActive || !ModsConfig.BiotechActive) throw new Exception("Profile");
            S($"OK Ideology + Biotech. {VersionControl.CurrentVersionString}");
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
    static bool IsVile(Def d) => d.modContentPack?.PackageId?.StartsWith("vitech.",StringComparison.OrdinalIgnoreCase)==true;
    static string Join<T>(IEnumerable<T> defs) where T:Def => defs==null?"-":string.Join(",",defs.Select(t=>t?.defName??"?").OrderBy(t=>t));
    static string Ingredient(IngredientCount x)=>x.GetBaseCount()+"*"+Join(x.filter.AllowedThingDefs);
    static string Recipe(RecipeDef r)=>r.defName+" | "+r.label+" | "+Join(r.AllRecipeUsers)+" | "+string.Join(" ",r.products?.Select(p=>p.thingDef.defName+"="+p.count)??Array.Empty<string>())+" | "+string.Join(" + ",r.ingredients.Select(Ingredient))+" | "+r.researchPrerequisite?.defName+" "+Join(r.researchPrerequisites)+" | "+r.workAmount;
    static void Write(string file, IEnumerable<string> lines)=>File.WriteAllLines(Path.Combine(Probe.root,file),lines);
    static string Info(ThingDef d)=>d.defName+" | "+d.label+" | "+d.thingClass+" | "+d.techLevel+" | "+Join(d.researchPrerequisites)+" | "+(d.graphicData?.texPath??"-");
    static readonly string[] archery={"Bow_Short","Bow_Great","Bow_Recurve","NorbalBow_Grape","Crossbow","Arbalest","Norbal_Scorpion","Bow_Compound","Crossbow_Compound","Ammo_Bolt_Light","Ammo_Bolt_Metallic","Ammo_Bolt_Venom","Ammo_Bolt_Explosive","Ammo_Arrow_Steel","Ammo_Arrow_Flame","Ammo_Arrow_Explosive","Ammo_Arrow_Venom"};
    static void Dump() {
        var defs=DefDatabase<ThingDef>.AllDefsListForReading;
        var recipes=DefDatabase<RecipeDef>.AllDefsListForReading;
        var tech=DefDatabase<ResearchProjectDef>.AllDefsListForReading;
        var items=archery.Select(k=>DefDatabase<ThingDef>.GetNamedSilentFail(k)).Where(t=>t!=null).ToArray();
        Write("hashes.tsv",defs.Select(d=>"T\t"+d.defName+"\t"+d.shortHash).Concat(DefDatabase<TerrainDef>.AllDefs.Select(d=>"F\t"+d.defName+"\t"+d.shortHash)));
        Write("defs.txt",defs.Where(d=>IsVile(d) || items.Contains(d)).Select(Info));
        Write("research.txt",tech.Select(d=>d.defName+" | "+d.label+" | "+d.techLevel+" | "+Join(d.prerequisites)+" | "+Join(d.hiddenPrerequisites)));
        Write("recipes.txt",recipes.Where(r=>IsVile(r) || (r.products!=null && r.products.Any(p=>p.thingDef!=null && (IsVile(p.thingDef) || archery.Contains(p.thingDef.defName)))) || r.defName.Contains("Bar") || r.defName.Contains("ComponentMedieval") || r.defName.Contains("Ammo_Bolt")).Select(Recipe));
        Write("archery.txt",items.OrderBy(d=>d.defName).Select(d=>Info(d)+" | "+d.GetCompProperties<CombatExtended.CompProperties_AmmoUser>()?.ammoSet?.defName+" | "+Join(d.GetCompProperties<CombatExtended.CompProperties_AmmoUser>()?.ammoSet?.ammoTypes?.Select(a=>a.ammo))+" | "+d.Verbs.FirstOrDefault()?.range).Concat(recipes.Where(r=>r.products!=null && r.products.Any(p=>p.thingDef!=null && archery.Contains(p.thingDef.defName))).OrderBy(d=>d.defName).Select(Recipe)));
        Write("allrecipes.txt",recipes.Where(r=>r.products!=null&&r.products.Count>0).Select(r=>r.defName+"|"+Join(r.AllRecipeUsers)+"|"+Join(r.products.Select(p=>p.thingDef))+"|"+r.ingredients.Count));
        Write("jobs.txt",DefDatabase<ThinkTreeDef>.AllDefs.Where(d=>d.thinkRoot!=null).SelectMany(d=>d.thinkRoot.ThisAndChildrenRecursive.Select(n=>d.defName+"\t"+n.UniqueSaveKey+"\t"+n.GetType().FullName)));
        Write("strings.tsv",defs.Where(IsVile).Cast<Def>().Concat(recipes.Where(IsVile)).Concat(tech.Where(IsVile)).Select(d=>d.GetType().Name+"\t"+d.defName+"\t"+d.label+"\t"+d.description?.Replace('\n',' ')+"\t"+(d as RecipeDef)?.jobString));
        Probe.S("OK defs="+defs.Count+" vItems="+defs.Count(IsVile)+" vRecipes="+recipes.Count(IsVile)+" vTech="+tech.Count(IsVile));
    }
    static void Extra(string prefix) {
        void Record(string n,IEnumerable<string> text)=>Write(prefix+n,text);
        var map=Find.CurrentMap;
        Record("loaderrors.txt",(IEnumerable<string>)AccessTools.Field(typeof(LoadedLanguage),"loadErrors").GetValue(LanguageDatabase.activeLanguage) ?? Array.Empty<string>());
        Record("research-status.txt",DefDatabase<ResearchProjectDef>.AllDefs.Where(d=>d.IsFinished).Select(d=>d.defName).OrderBy(n=>n));
        Record("invalid-bills.txt",Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<Building_WorkTable>().SelectMany(t=>t.BillStack.Bills.Where(b=>b.recipe==null || !t.def.AllRecipes.Contains(b.recipe)).Select(b=>t.ThingID+" "+b.GetUniqueLoadID())));
        Record("lang.txt", typeof(LoadedLanguage).GetFields(AccessTools.all).Select(f=>f.Name+" "+f.FieldType).Concat(typeof(LoadedLanguage).GetMethods(AccessTools.all).Select(m=>m.ToString())));
        Record("ammo.txt",DefDatabase<ThingDef>.AllDefs.Where(d=>IsVile(d) && d.GetCompProperties<CombatExtended.CompProperties_AmmoUser>()?.ammoSet!=null).Select(d=>d.defName+" | "+d.label+" | "+d.GetCompProperties<CombatExtended.CompProperties_AmmoUser>().ammoSet.defName+" | "+Join(d.GetCompProperties<CombatExtended.CompProperties_AmmoUser>().ammoSet.ammoTypes?.Select(a=>a.ammo))+" | "+d.Verbs.FirstOrDefault()?.range));
        Record("shortids.txt",DefDatabase<ThingDef>.AllDefs.Where(t=>DefDatabase<ThingDef>.GetByShortHash(t.shortHash)!=t).Select(d=>d.defName));
        Record("tileids.txt",map.AllCells.Select(c=>c.GetTerrain(map).defName+" "+c.GetEdifice(map)?.def.defName));
        Record("pots.txt",map.listerThings.AllThings.Where(t=>t.def.defName=="Pot").Select(t=>t.ThingID+" "+t.Stuff?.defName+" "+t.Position+" "+string.Join(",",t.Position.GetThingList(map).Where(x=>x.def.category==ThingCategory.Item).Select(x=>x.ThingID+":"+x.stackCount).OrderBy(n=>n))).OrderBy(x=>x));
        Record("processes.txt",DefDatabase<ThingDef>.AllDefs.Where(t=>t.defName=="Vile_CeramicKiln"||t.defName=="Kiln"||t.defName=="HSK_BowyerTable"||t.defName=="Bloomery"||t.defName=="PotteryStation"||t.defName=="ElectricSmelter").Select(t=>t.defName+" "+t.thingClass+" "+Join(t.AllRecipes)));
        Record("gates.txt",map.listerThings.AllThings.OfType<Building_WorkTable>().SelectMany(t=>t.BillStack.Bills.OfType<Bill_Production>().Select(b=>t.ThingID+" "+b.recipe.defName+" available="+b.recipe.AvailableNow+" filters="+Join(b.ingredientFilter.AllowedThingDefs))).OrderBy(x=>x));
    }

    static void Smoke() {
        var map=Find.CurrentMap;
        var ids = new[]{"Vile_HeavyArbalest","Vile_RepeatingCrossbow","Gun_Charleville","Gun_Winchester","Vile_RimascusScimitar","Ammo_Bolt_Light_Venom","Ammo_Bolt_Bodkin","Ammo_Bolt_Broadhead","Ammo_69Musket_Lead","Ammo_Grapeshot","Ammo_38mmCannonball","Turret_Culverin","Turret_TsarCannon","Turret_Gatling","Turret_3inOrdinanceRifle","Turret_200Pounder","Building_ClayPotAsh","Building_ClayPotUnglazed","Vile_CeramicKiln","PotteryStation","FirePit","Foundry","Bloomery","CementationFurnace","HSK_BowyerTable"};
        var log=new List<string>();var spawned=new List<string>();
        var recipes=new HashSet<string>{"Make_Vile_HeavyArbalest","Make_Vile_RepeatingCrossbow","MakeAmmo_Bolt_Broadhead","MakeAmmo_Bolt_Bodkin","MakeAmmo_Bolt_Light_Venom","MakeIronBloom_Bloomery","Vile_KilnClayBricks","Vile_KilnSandstone","ClayPot_process","MakeClayPotWet","MakeCopperBars_Hand","MakeCastIron","blisterSteel_process","CastAmmo_69Musket_Lead"};
        foreach(string id in ids){
            try {
                var d=DefDatabase<ThingDef>.GetNamed(id);
                var stuff=d.MadeFromStuff?GenStuff.DefaultStuffFor(d):null;
                var t=ThingMaker.MakeThing(d,stuff);
                var cell=map.AllCells.First(c=>!c.Fogged(map)&& c.InNoBuildEdgeArea(map)==false && GenAdj.OccupiedRect(c,Rot4.North,d.size).ExpandedBy(1).All(p=>p.InBounds(map)&&p.Standable(map)&&p.GetThingList(map).Count==0&&p.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy)));
                if(t.def.CanHaveFaction)t.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(t,cell,map,Rot4.North);
                Need(t.Spawned,id+" spawning");
                spawned.Add(t.ThingID+" "+id);
                log.Add("spawn "+id+" "+t.Label+" "+t.Position+" "+t.Graphic.GetType().Name);
                if (t is Building_WorkTable w)
                {
                    foreach (var r in d.AllRecipes.Where(r=>recipes.Contains(r.defName))) {
                        var bill=BillUtility.MakeNewBill(r);
                        w.BillStack.AddBill(bill);
                        log.Add("bill "+id+" "+r.defName+" "+bill.LabelCap);
                        recipes.Remove(r.defName);
                    }
                }
            }catch(Exception e){log.Add("FAIL "+id+" "+e);}
        }
        foreach(var r in recipes)log.Add("NOT ASSIGNED "+r);
        Write("smoke.txt",log);
        Write("arsenal.txt",spawned);
        Probe.S("SMOKE "+string.Join(" ",log.Where(l=>l.StartsWith("FAIL")||l.StartsWith("NOT ASSIGNED"))));
    }

    static void Test(){
        var map=Find.CurrentMap;
        if (File.Exists(Path.Combine(Probe.root,"Saves","Arsenal.rws"))) {
            var spawned=File.ReadAllLines(Path.Combine(Probe.root,"arsenal.txt"));
            var expected=File.ReadAllLines(Path.Combine(Probe.root,"smoke.txt")).Where(l=>l.StartsWith("bill ")).Select(l=>l.Split(' ')[2]).ToHashSet();
            foreach (var spec in spawned) {
                var parts=spec.Split(' ');
                var thing=map.listerThings.AllThings.Single(x=>x.ThingID==parts[0]);
                Need(thing.def.defName==parts[1],"reloaded "+spec);
                if (thing is Building_WorkTable w)
                    foreach (var bill in w.BillStack.Bills)expected.Remove(bill.recipe.defName);
            }
            Need(expected.Count==0,string.Join(",",expected));
            Probe.S("ARSENAL reloaded "+spawned.Length+" with new bills");
            Probe.S("OK end test");return;
        }
        bool again=File.Exists(Path.Combine(Probe.root,"Saves","After.rws"));
        Probe.S("COLONY "+map.uniqueID+" colonists="+map.mapPawns.FreeColonistsSpawned.Count+" maps="+Find.Maps.Count+" quests="+Find.QuestManager.QuestsListForReading.Count+" reload="+again);
        string prefix=again?"after-":"";
        Write(prefix+"bills.txt",Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<Building_WorkTable>().SelectMany(t=>t.BillStack.Bills.Select(b=>t.ThingID+" "+b.GetUniqueLoadID()+" "+b.recipe?.defName+" "+b.suspended+" "+(b as Bill_Production)?.targetCount)).OrderBy(x=>x));
        Write(prefix+"colony.txt",map.listerThings.AllThings.Where(t=>t.def.category==ThingCategory.Item || t.def.category==ThingCategory.Building).GroupBy(t=>t.def.defName).Select(g=>g.Key+"\t"+g.Sum(t=>t.stackCount)).OrderBy(x=>x));
        Write(prefix+"pawns.txt",map.mapPawns.FreeColonistsSpawned.Select(p=>p.ThingID+" "+p.equipment?.Primary?.def.defName+" "+Join(p.apparel.WornApparel.Select(t=>t.def))).OrderBy(x=>x));
        if(!again){
            Dump(); Extra("");
            GameDataSaveLoader.SaveGame("After");
            GameDataSaveLoader.LoadGame("After");return;
        }
        Extra("after-");
        GameDataSaveLoader.SaveGame("Reopened");
        if(ModsConfig.IsActive("vitech.metallurgy")) {
            Smoke();
            GameDataSaveLoader.SaveGame("Arsenal");
            GameDataSaveLoader.LoadGame("Arsenal");return;
        }
        Probe.S("OK end test");
    }
    public override void GameComponentUpdate()
    {
        if(!Probe.lab || done || Find.CurrentMap==null || LongEventHandler.ShouldWaitForEvent) return;
        Find.TickManager.Pause();
        if(++frames<15)return;
        done=true;
        try{Test();}
        catch(Exception ex){Probe.S("FAIL "+ex);}
        if(File.ReadAllText(Path.Combine(Probe.root,"proof.txt")).Contains("OK end test") || File.ReadAllText(Path.Combine(Probe.root,"proof.txt")).Contains("FAIL "))Probe.S("DONE load");
    }
}