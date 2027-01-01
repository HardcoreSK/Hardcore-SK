using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace CoherenceComparison;

// Test assembly only. Start from the isolated menu, never install in Mods of a playable profile.
[StaticConstructorOnStartup]
public static class Probe
{
    static int frames;
    static bool boot;
    internal static readonly string root=GenFilePaths.SaveDataFolderPath;
    internal static readonly string[] races={"Human","Alien_Asari","Alien_Orassan","Alien_Dova","Alien_Nova","Norbal","ChjAndroid","ChjDroid","ChjBattleDroid"};
    internal static bool lab;
    internal static void S(string line)=>File.AppendAllText(Path.Combine(root,"proof.txt"),line+"\n");
    static Probe()
    {
        if(!root.Contains(@"\HSK-Integration17\CoherenceAudit\") || !File.Exists(Path.Combine(root,"probe.txt"))) return;
        lab=true;
        new Harmony("local.coherence.audit").Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(Probe),nameof(Menu)));
        S("BOOT");
    }
    static void Menu()
    {
        if(boot || LongEventHandler.ShouldWaitForEvent || ++frames<10) return;
        boot=true;
        try
        {
            S($"DLC biotech={ModsConfig.BiotechActive} ideoligion={ModsConfig.IdeologyActive} version={VersionControl.CurrentVersionString}");
            S("DLL "+string.Join(",",AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetName().Name)
                .Where(n=>n.StartsWith("Hsk",StringComparison.OrdinalIgnoreCase)||n=="AlienRace").OrderBy(n=>n)));
            foreach(var name in races)
            {
                var d=DefDatabase<ThingDef>.GetNamedSilentFail(name);

                if(d==null){S("MISSING "+name);continue;}
                var kinds=DefDatabase<PawnKindDef>.AllDefs.Where(k=>k.race==d).ToList();
                S($"SPECIES {d} {d.label} body={d.race.body} base={d.GetStatValueAbstract(StatDefOf.MoveSpeed)} meat={d.race.meatDef} kinds={kinds.Count}");
            }
            S("WITNESS "+string.Join(",",DefDatabase<ThoughtDef>.AllDefs.Where(t=>t.defName.StartsWith("HSK_AteHumanMeat_Know_"))));
            S("PATCH "+string.Join(",",Harmony.GetAllPatchedMethods().SelectMany(m=>Harmony.GetPatchInfo(m).Owners).Distinct().Where(id=>id.IndexOf("classic",StringComparison.OrdinalIgnoreCase)>=0)));
            foreach(var n in new[]{"ShipChunk","ShipMechChunk","ShipWreck","ShipWreckLanded","CrashedShipWreck","WoodenDebris","AncientRustedCar","AM_AncientRustedCar","AncientWheel","AM_AncientWheel"})
            {
                var d=DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if(d==null) continue;
                S($"DEBRIS {d} {d.label} action={d.building?.IsDeconstructible} work={d.GetStatValueAbstract(StatDefOf.WorkToBuild)} art={d.graphicData?.texPath} costs={string.Join(",",d.costList??new List<ThingDefCountClass>())}");
            }
            S("MENU ready");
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
    static void S(string line)=>Probe.S(line);
    static string Csv(IEnumerable<ThingDef> things)=>string.Join(",",things.Select(x=>x.defName).OrderBy(n=>n));
    static bool Accepts(Bill_Production b,ThingDef d)=>b.recipe.ingredients.Any(slot=>
        slot.filter.Allows(d) && (slot.IsFixedIngredient || b.ingredientFilter.Allows(d)));
    static void Recipes(Map map)
    {
        var recipes=DefDatabase<RecipeDef>.AllDefsListForReading;
        var chunks=DefDatabase<ThingDef>.AllDefs.Where(d=>d.thingCategories!=null && d.thingCategories.Any(c=>c.defName.Contains("StoneChunks"))).ToList();
        var names=new[]{"MakeAmmo_Arrow_Stone","Make_PrimitivePickaxe","Make_StoneBlocksAny","CutHardStoneBlocks","CutUltraHardStoneBlocks","ProcessBlocklessChunks","MakeCrushedStone_Hand_Chunk","MakeSand_Hand_Chunk","MakeHerbmedicineMix","CookMealSimple","CookMealSimpleBulk","MakeCoconutCurry","MakeCoconutCurryBulk","CookMealFine"};
        var data=new Dictionary<string,Bill_Production>();
        foreach(var n in names)
        {
            var r=recipes.FirstOrDefault(q=>q.defName==n);
            if(r==null){S("MISSING recipe "+n); continue;}
            var b=new Bill_Production(r);
            data.Add(n,b);
            var menu=chunks.Where(d=>Accepts(b,d)).ToList();
            var allowed=new[]{"aloe","MintLeaves","WildRose","RawAlgae","RawFungus","Rawmushroom"}.Select(d=>DefDatabase<ThingDef>.GetNamedSilentFail(d)).Where(d=>d!=null).ToList();
            string ui=Csv(allowed.Where(d=>Accepts(b,d)));
            string can=Csv(allowed.Where(d=>r.ingredients.Any(i=>i.filter.Allows(d) && (i.IsFixedIngredient || r.fixedIngredientFilter.Allows(d)))));
            S($"RECIPE {n} {r.label} research={r.researchPrerequisite} now={r.AvailableNow} slots={r.ingredients.Count} foodDefault=[{ui}] allowed=[{can}] rock={menu.Count} [{Csv(menu)}]");
        }
        foreach(var d in chunks.OrderBy(d=>d.defName))
            S($"CHUNK {d} {d.label} groups={string.Join(",",d.thingCategories)} products={string.Join(",",d.butcherProducts??new List<ThingDefCountClass>())} count={map.listerThings.ThingsOfDef(d).Sum(t=>t.stackCount)}");
        var chooser=AccessTools.Method(typeof(WorkGiver_DoBill),"TryFindBestBillIngredientsInSet");
        var point=map.Center;
        foreach(var n in new[]{"MakeAmmo_Arrow_Stone","Make_PrimitivePickaxe","Make_StoneBlocksAny","MakeHerbmedicineMix"})
        {
            if(!data.TryGetValue(n,out var b))continue;
            foreach(var d in (n=="MakeHerbmedicineMix" ? new[]{"aloe","MintLeaves"} : new[]{"ChunkGranite","CollapsedReinforcedConcrete","ZF_ChunkPegmatite"}))
            {
                var def=DefDatabase<ThingDef>.GetNamedSilentFail(d);
                if(def==null)continue;
                var list=new List<Thing>();
                foreach(var name in n=="MakeHerbmedicineMix" ? new[]{d,"WildRose","Hypericum","Bandagekit"} : new[]{d,"WoodLog"})
                {
                    var item=ThingMaker.MakeThing(ThingDef.Named(name));
                    item.stackCount=item.def.stackLimit;
                    list.Add(item);
                }
                var result=new List<ThingCount>();
                var ok=(bool)chooser.Invoke(null,new object[]{list,b,result,point,false,null});
                S($"CHOOSE {n} {d} success={ok} parts={string.Join(",",result)}");
            }
        }
        foreach(var pair in data.Where(k=>k.Key.StartsWith("Cut")))
            S("OVERLAP "+pair.Key+" "+Csv(chunks.Where(d=>Accepts(pair.Value,d)&&Accepts(data["Make_StoneBlocksAny"],d))));
        Cutting(map,data,chooser);
    }

    static void Cutting(Map map,Dictionary<string,Bill_Production> data,System.Reflection.MethodInfo chooser)
    {
        var worker=map.mapPawns.FreeColonistsSpawned.First(p=>!p.Downed);
        var progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
        var hard=data["CutHardStoneBlocks"].recipe.researchPrerequisite;
        var ultra=data["CutUltraHardStoneBlocks"].recipe.researchPrerequisite;
        var before=new Dictionary<ResearchProjectDef,float>(progress);
        try
        {
            progress[hard]=0;
            progress[ultra]=0;
            var common=data["Make_StoneBlocksAny"];
            var benches=DefDatabase<ThingDef>.AllDefs.Where(d=>d.IsWorkTable && d.AllRecipes.Contains(common.recipe)).ToList();
            S($"STONE research={hard.IsFinished}/{ultra.IsFinished} any={common.recipe.AvailableNow} hard={data["CutHardStoneBlocks"].recipe.AvailableNow} ultra={data["CutUltraHardStoneBlocks"].recipe.AvailableNow} tables={Csv(benches)}");
            var bench=benches.First(d=>d.defName=="TableStonecutterNeolithic");
            var building=(Building_WorkTable)ThingMaker.MakeThing(bench,GenStuff.DefaultStuffFor(bench));
            building.BillStack.AddBill(common);
            foreach(var n in new[]{"ChunkGranite","ChunkClaystone","ZF_ChunkMudstone","CollapsedReinforcedConcrete","ZF_ChunkPegmatite","ZF_ChunkDunite"})
            {
                var part=ThingMaker.MakeThing(ThingDef.Named(n));
                var list=new List<Thing>{part};
                var chosen=new List<ThingCount>();
                bool ok=common.recipe.AvailableNow && common.IsFixedOrAllowedIngredient(part) &&
                    (bool)chooser.Invoke(null,new object[]{list,common,chosen,map.Center,false,null});
                string products=ok?string.Join(",",GenRecipe.MakeRecipeProducts(common.recipe,worker,list,part,building).Select(t=>t.def.defName+"*"+t.stackCount)):"-";
                S($"RESULT {n} picked={ok} output={products}");
            }
        }
        finally
        {
            progress.Clear();
            foreach(var pair in before)progress.Add(pair.Key,pair.Value);
        }
        foreach(var n in new[]{"AncientRustedCar","AM_AncientRustedCar"})
        {
            var car=(Building)ThingMaker.MakeThing(ThingDef.Named(n));
            var job=JobMaker.MakeJob(JobDefOf.Deconstruct,car);
            var driver=new JobDriver_Deconstruct{pawn=worker,job=job};
            S("WORK "+n+" "+AccessTools.Property(typeof(JobDriver_Deconstruct),"TotalNeededWork").GetValue(driver));
        }
    }
    public override void GameComponentUpdate()
    {
        if(!Probe.lab || done || Current.ProgramState!=ProgramState.Playing || LongEventHandler.ShouldWaitForEvent || Find.CurrentMap==null)return;
        Find.TickManager.Pause();
        if(++frames<8)return;
        done=true;
        var map=Find.CurrentMap;
        S("MAP ready "+map.mapPawns.FreeColonistsSpawned.Count);
        try{Catalog.Export(); S("EXPORTED"); Recipes(map);}catch(Exception e){S("FAIL recipes "+e);}
        foreach(var n in Probe.races)
        {
            try
            {
                var d=DefDatabase<ThingDef>.GetNamedSilentFail(n);
                var colonist=DefDatabase<PawnKindDef>.AllDefs.Where(k=>k.race==d && !k.defName.Contains("Baby") && !k.defName.Contains("Child"))
                    .OrderByDescending(k=>k.defName=="Colonist" || k.defName.EndsWith("Colonist") || k.defName=="Norbalperson").First();
                // Androids.MakeDroidTemplate initializes playerSettings for a colony-owned droid.
                var pawn=PawnGenerator.GeneratePawn(colonist,Faction.OfPlayer,map.Tile);

                S($"NEW {n} {colonist} race={pawn.def}");
                if(n=="ChjDroid" || n=="ChjBattleDroid")
                {
                    var td=ThingDef.Named("TableRecycling");
                    var bench=(Building_WorkTable)ThingMaker.MakeThing(td,GenStuff.DefaultStuffFor(td));
                    var body=(Corpse)ThingMaker.MakeThing(ThingDef.Named("Corpse_"+n));
                    body.InnerPawn=pawn;
                    var worker=map.mapPawns.FreeColonistsSpawned.First(p=>!p.Downed);
                    var parts=new List<Thing>{body};
                    foreach(string id in new[]{"ButcherCorpseMechanoid","SmashCorpseMechanoid","ButcherCorpseFlesh","Make_SoylentGreen"})
                    {
                        var rec=DefDatabase<RecipeDef>.GetNamed(id);
                        var b=new Bill_Production(rec);
                        var ok=b.IsFixedOrAllowedIngredient(body) && Accepts(b,body.def);
                        string products="-";
                        if(ok && id=="ButcherCorpseMechanoid")
                        {
                            bench.BillStack.AddBill(b);
                            products=string.Join(",",GenRecipe.MakeRecipeProducts(rec,worker,parts,body,bench).Select(t=>t.def.defName+"*"+t.stackCount));
                        }
                        S($"DROID {n} {id} ok={ok} items={products}");
                    }
                }
            }catch(Exception e){S("FAIL pawn "+n+" "+e);}
        }
        S("DONE audit");
    }
}
