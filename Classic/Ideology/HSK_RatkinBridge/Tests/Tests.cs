using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using SurvivalToolsLite;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace RatkinProbe;

// Only ever called by the isolated launcher after its path and mode checks.
internal static class Tests
{
    static Map Map => Find.CurrentMap;
    static IEnumerable<Pawn> Rats => Find.Maps.SelectMany(m => m.mapPawns.FreeColonistsSpawned)
        .Where(p => p.def.defName == "Ratkin").OrderBy(p => p.thingIDNumber);
    static void Check(bool ok,string detail) => Probe.S((ok ? "OK " : "FAIL ") + detail);
    static void Try(string test, Action a)
    {
        try { a(); } catch (Exception e) { Probe.S("FAIL " + test + " " + e); }
    }
    static string Names<T>(IEnumerable<T> defs) where T:Def =>
        string.Join(",", defs.Select(d=>d?.defName ?? "null").OrderBy(v=>v, StringComparer.Ordinal));
    static T Get<T>(string n) where T:Def,new() =>
        DefDatabase<T>.GetNamedSilentFail(n) ?? throw new InvalidOperationException("No " + typeof(T).Name + " " + n);
    static Thing Make(ThingDef d) => ThingMaker.MakeThing(d, d.MadeFromStuff ? GenStuff.DefaultStuffFor(d) : null);
    static string State(Pawn p)
    {
        var gun=p.equipment?.Primary;
        var ammo=gun?.TryGetComp<CompAmmoUser>();
        return string.Join("\t", p.ThingID,p.kindDef.defName,p.ageTracker.AgeBiologicalYears,
            p.DevelopmentalStage,p.gender,p.story?.bodyType?.defName,p.genes?.Xenotype?.defName,
            Names(p.genes.GenesListForReading.Select(g=>g.def)), Names(p.apparel.WornApparel.Select(a=>a.def)),
            gun?.def.defName, ammo?.CurrentAmmo?.defName, ammo?.CurMagCount,
            p.RaceProps.body.defName, string.Join(",",p.health.hediffSet.hediffs.Select(h=>h.def.defName+"/"+h.Part?.def.defName)
                .OrderBy(v=>v,StringComparer.Ordinal)));
    }
    // The light sensor can refresh during the first game tick. Retain the raw
    // health records, but compare injuries and implants independently of light.
    static bool SamePawns(string[] saved, string[] loaded)
    {
        if (saved.SequenceEqual(loaded)) return true;
        string Persistent(string row)
        {
            var fields = row.Split('\t');
            fields[13] = string.Join(",", fields[13].Split(',').Where(
                effect => effect != "Enlighten_Dark/" && effect != "Enlighten_Bright/"));
            return string.Join("\t", fields);
        }
        bool same = saved.Select(Persistent).SequenceEqual(loaded.Select(Persistent));
        if (same) Probe.S("LIGHT only the temporary HSK illumination state changed since the saved tick");
        return same;
    }

    static void Snapshot()
    {
        var prior=Find.Maps.SelectMany(m=>m.mapPawns.FreeColonists).Where(p=>p.def.defName!="Ratkin")
           .Select(p=>Row(p.ThingID,p.def.defName,p.Name,p.RaceProps.body.defName,p.genes?.Xenotype?.defName,
               Names(p.apparel.WornApparel.Select(a=>a.def)),p.equipment.Primary?.def.defName))
           .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        Probe.Lines("founders",prior);
        var state=Rats.Select(State).ToArray();
        Probe.Lines("ratkin",state);
        foreach (var s in state) Probe.S("RAT " + s);
        Check(state.Length>=2 && Rats.Any(p=>p.DevelopmentalStage.Child()) && Rats.Any(p=>p.DevelopmentalStage.Adult()),"adult and child in colony");
        foreach(var p in Rats)
        {
            p.Drawer.renderer.EnsureGraphicsInitialized();
            var genes=p.genes.GenesListForReading;
            var special=genes.Where(g=>g.def.defName.StartsWith("RK_")).ToArray();
            Check(special.Length>0 && special.Select(g=>g.def).Distinct().Count()==special.Length,
                p.ThingID+" ratkin genes="+special.Length+" total="+genes.Count);
            Check(p.apparel.WornApparel.Count>0 && p.apparel.WornApparel.All(a=>ApparelUtility.HasPartsToWear(p,a.def)),p.ThingID+" dressed and drawable");
            Probe.S("STATS "+p.ThingID+" Harvest="+p.GetStatValue(StatDefOf.PlantHarvestYield)+" Capacity="+p.GetStatValue(StatDefOf.CarryingCapacity)+" Aim="+p.GetStatValue(StatDefOf.AimingDelayFactor));
        }
        if(Probe.Reload)
        {
            var name=Probe.Names[0];
            if(!name.StartsWith("Check_") || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new InvalidOperationException("Use Check_<tag> for reload");
            var baseline=Path.Combine(Probe.Output,"..",name.Substring(6),"ratkin.txt");
            var founderFile=Path.Combine(Probe.Output,"..",name.Substring(6),"founders.txt");
            if(File.Exists(founderFile))Check(File.ReadAllLines(founderFile).SequenceEqual(prior),"original colonists, names, apparel, weapon and body "+prior.Length);
            Check(File.Exists(baseline) && SamePawns(File.ReadAllLines(baseline),state),"saved Ratkin identity, age, body, genes, apparel, weapon, magazine, health excluding live light");
            Check(Find.FactionManager.FirstFactionOfDef(Get<FactionDef>("Rakinia"))!=null,"Rakinia exists after reload");
        }
    }

    static Faction Kingdom()
    {
        var def=Get<FactionDef>("Rakinia");
        var f=Find.FactionManager.FirstFactionOfDef(def);
        bool original=f!=null;
        if(Probe.Quick) Check(original,"Rakinia present at world creation");
        if(!original)
        {
            f=FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(def,new IdeoGenerationParms(def)));
            Find.FactionManager.Add(f);
        }
        Check(f?.leader?.def.defName=="Ratkin","Rakinia "+(original?"world generation":"explicit test fixture")+" leader="+f?.leader?.kindDef.defName);
        return f;
    }
    static void Group(Faction f,PawnGroupKindDef kind,float points)
    {
        var trader=kind==PawnGroupKindDefOf.Trader;
        var parms=new PawnGroupMakerParms{groupKind=kind, faction=f, tile=Map.Tile,
            points=points, ideo=f.ideos?.PrimaryIdeo, traderKind=trader?f.def.caravanTraderKinds.First():null,
            raidStrategy=kind==PawnGroupKindDefOf.Combat?RaidStrategyDefOf.ImmediateAttack:null};
        var pawns=PawnGroupMakerUtility.GeneratePawns(parms).ToList();
        var rats=pawns.Where(p=>p.def.defName=="Ratkin").ToList();
        Check(rats.Any() && (!trader || rats.Any(p=>p.TraderKind!=null)),kind.defName+" points="+points+" rats="+rats.Count+" total="+pawns.Count+" trader="+parms.traderKind?.defName);
        foreach(var p in rats)
        {
            var w=p.equipment?.Primary;
            var ammo=w?.TryGetComp<CompAmmoUser>();
            var verb=w?.TryGetComp<CompEquippable>()?.PrimaryVerb;
            Probe.S("GROUP "+kind.defName+" "+p.kindDef.defName+" "+w?.def.defName+" "+verb?.GetType().Name+" ammo="+ammo?.CurrentAmmo?.defName+" x"+ammo?.CurMagCount+" clothes="+Names(p.apparel.WornApparel.Select(a=>a.def)));
            if(w?.def.IsRangedWeapon==true && w.def.defName.StartsWith("RK_"))
                Check(verb is Verb_LaunchProjectileCE,"CE on generated "+w.def.defName);
        }
        foreach(var pawn in pawns.Where(p=>!p.Spawned && !p.IsWorldPawn()))
            Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.Decide);
    }

    static Pawn Spawn(int age, IntVec3 cell)
    {
        var child=age<13;
        var req=new PawnGenerationRequest(Get<PawnKindDef>("RatkinColonist"),Faction.OfPlayer,
            PawnGenerationContext.PlayerStarter,Map.Tile,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
            mustBeCapableOfViolence:!child, fixedBiologicalAge:age, fixedChronologicalAge:age,
            developmentalStages:child?DevelopmentalStage.Child:DevelopmentalStage.Adult,
            forceNoGear:child);
        var p=PawnGenerator.GeneratePawn(req);
        GenSpawn.Spawn(p,cell,Map);
        Check(p.def.defName=="Ratkin" && p.ageTracker.AgeBiologicalYears==age && !p.Dead && !p.Downed,
            p.ThingID+" generated "+age+" body="+p.RaceProps.body.defName+" label="+p.def.label+" apparel="+Names(p.apparel.WornApparel.Select(a=>a.def)));
        if(child)
        {
            foreach(var n in new[]{"RK_ApronSkirtChildren","Apparel_KidTribal","Apparel_KidParka"})
            {
                var d=DefDatabase<ThingDef>.GetNamedSilentFail(n);
                if(d==null) continue;
                var a=(Apparel)Make(d);
                var allowed=EquipmentUtility.CanEquip(a,p);
                Probe.S("CHILD "+n+" allowed="+allowed+" parts="+ApparelUtility.HasPartsToWear(p,d)+" label="+d.label);
                if(allowed && ApparelUtility.HasPartsToWear(p,d) && (p.apparel.WornApparel.Count==0 || p.apparel.CanWearWithoutDroppingAnything(d))) p.apparel.Wear(a);
            }
        }
        return p;
    }
    static void Surgery(Pawn p)
    {
        var recipes=p.def.AllRecipes;
        Probe.Lines("surgeries",recipes.Select(r=>r.defName+"\t"+r.label).OrderBy(n=>n,StringComparer.Ordinal));
        var tail=Get<RecipeDef>("RK_Recipe_InstallBionicTail");
        var parts=tail.Worker.GetPartsToApplyOn(p,tail).ToList();
        Check(recipes.Contains(tail) && parts.Any(part=>part.def.defName=="RK_BodyPart_Tail" && tail.Worker.AvailableOnNow(p,part)),
            "bionic tail operation "+tail.label+" parts="+Names(parts.Select(q=>q.def)));
        Check(recipes.Any(r=>r.defName=="InstallBionicArm"), "bionic arm available among "+recipes.Count+" operations");
        Probe.S("SURGERY "+Names(recipes.Where(r=>r.defName.Contains("MuscleStimulator")||r.defName.Contains("FarmerCore"))));
    }
    static Thing Produce(string product,Pawn worker,string station=null,string recipeName=null)
    {
        var d=Get<ThingDef>(product);
        var recipe=DefDatabase<RecipeDef>.AllDefs.First(r=>(recipeName==null || r.defName==recipeName) && r.products?.Any(p=>p.thingDef==d)==true && r.AllRecipeUsers.Any(t=>(station==null || t.defName==station) && typeof(Building_WorkTable).IsAssignableFrom(t.thingClass)));
        var bench=recipe.AllRecipeUsers.OrderByDescending(t=>t.defName=="RK_FueledSmithy").First(t=>(station==null || t.defName==station) && typeof(Building_WorkTable).IsAssignableFrom(t.thingClass));
        var lockedInitially=!recipe.AvailableNow || !bench.IsResearchFinished;
        using var tech=new ResearchFixture();
        tech.Unlock(recipe,bench);
        Check(recipe.AvailableNow && bench.IsResearchFinished,recipe.defName+" station and recipe open after research, initially locked="+lockedInitially);
        var table=(Building_WorkTable)Make(bench);
        var bill=new Bill_Production(recipe);
        table.BillStack.AddBill(bill);
        var choices=d.MadeFromStuff?GenStuff.AllowedStuffsFor(d).ToList():new List<ThingDef>();
        var mats=new List<Thing>();
        foreach(var ingredient in recipe.ingredients)
        {
            var allowed=ingredient.filter.AllowedThingDefs.Where(t=>bill.IsFixedOrAllowedIngredient(t) && !t.IsCorpse && !t.IsBlueprint && !t.IsFrame)
                .OrderByDescending(t=>choices.Contains(t)).ThenByDescending(t=>t.defName=="Cloth" || t.defName=="Steel" || t.defName=="WoodLog").ThenBy(t=>t.defName,StringComparer.Ordinal);
            var material=allowed.FirstOrDefault() ?? throw new InvalidOperationException("empty ingredient in "+recipe.defName+" using "+bench.defName);
            var thing=Make(material);
            thing.stackCount=ingredient.CountRequiredOfFor(material,recipe,bill);
            mats.Add(thing);
        }
        var dominant=d.MadeFromStuff?mats.First(t=>choices.Contains(t.def)):mats.FirstOrDefault();
        var made=GenRecipe.MakeRecipeProducts(recipe,worker,mats,dominant,table).First(t=>t.def==d);
        Check(made.stackCount>0 && bench.AllRecipes.Contains(recipe) && mats.All(t=>t.stackCount>0),
            "recipe "+recipe.defName+" label="+recipe.label+" station="+bench.defName+" availableNow="+recipe.AvailableNow+" cost="+string.Join(",",mats.Select(t=>t.def.defName+"*"+t.stackCount))+" result="+made.def.defName+" x"+made.stackCount);
        table.BillStack.Delete(bill);
        return made;
    }

    static readonly string[] GunList=new[]{"RK_Rifle","RK_Crossbow","RK_AutoCrossBow","RK_Weapon_Arbalest","RK_SniperRifle",
            "RK_Weapon_SawedOff","RK_Weapon_Bolter","RK_PrototypePulseRifle","RK_Weapon_BFR","RK_Weapon_RatHolicGun",
            "RK_Weapon_Ballista","RK_Building_CannonTurret"};
    // Synthetic research progress is strictly local to one recipe check.
    // Avoid FinishProject and its permanent unlock side effects.
    sealed class ResearchFixture : IDisposable
    {
        readonly Dictionary<ResearchProjectDef,float> progress;
        readonly Dictionary<ResearchProjectDef,float> original;
        readonly HashSet<ResearchProjectDef> touched=new();
        public ResearchFixture()
        {
            progress=(Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);
            original=new(progress);
        }
        public void Unlock(ResearchProjectDef r)
        {
            if(r==null || !touched.Add(r))return;
            foreach(var p in r.prerequisites??new())Unlock(p);
            foreach(var p in r.hiddenPrerequisites??new())Unlock(p);
            progress[r]=r.Cost;
        }
        public void Unlock(RecipeDef r,ThingDef b)
        {
            Unlock(r.researchPrerequisite);
            foreach(var p in r.researchPrerequisites??new())Unlock(p);
            foreach(var p in b.researchPrerequisites??new())Unlock(p);
        }
        public void Dispose()
        {
            progress.Clear();
            foreach(var pair in original)progress.Add(pair.Key,pair.Value);
        }
    }
    static void Munitions()
    {
        var ammoRows=new List<string>{"weapon\tset\tammo\tprojectile\tspeed\tsharp\tblunt\trecipe\tstation\ttechnology\tfilters\tunlocked"};
        var firearms=new List<string>{"weapon\tmass\tbulk\tsights\tspread\tsway\trange\twarmup\tmagazine"};
        var recipes=DefDatabase<RecipeDef>.AllDefs.Where(r=>r.products!=null).SelectMany(r=>r.products.Select(p=>(p.thingDef,r))).ToLookup(x=>x.thingDef,x=>x.r);

        foreach(var n in GunList)
            Try("ammo "+n,()=>{
                var d=Get<ThingDef>(n);
                var w=(ThingWithComps)Make(d);
                var ammo=w.TryGetComp<CompAmmoUser>();
                var verb=d.Verbs.First(v=>typeof(Verb_LaunchProjectileCE).IsAssignableFrom(v.verbClass));
                var mass=w.GetStatValue(StatDefOf.Mass);
                var bulk=w.GetStatValue(CE_StatDefOf.Bulk);
                var sight=w.GetStatValue(CE_StatDefOf.SightsEfficiency);
                var spread=w.GetStatValue(CE_StatDefOf.ShotSpread);
                var sway=w.GetStatValue(CE_StatDefOf.SwayFactor);
                firearms.Add(Row(n,mass,bulk,sight,spread,sway,verb.range,verb.warmupTime,ammo?.MagSize));
                var turret=n=="RK_Weapon_Ballista" || n=="RK_Building_CannonTurret";
                Check((turret || mass>0 && bulk>0) && sight>0 && spread>0 && sway>0 && verb.range>0 && ammo?.MagSize>0,n+" gun stats mass="+mass+" bulk="+bulk+" range="+verb.range);
                var ready=new HashSet<string>();
                foreach(var link in ammo.CurAmmoSet.ammoTypes)
                {
                    if(link.ammo==null) continue;
                    var ce=link.projectile?.projectile as ProjectilePropertiesCE;
                    string Describe(params object[] o)=>Row(n,ammo.CurAmmoSet.defName,link.ammo.defName,link.projectile?.defName,ce?.speed,ce?.armorPenetrationSharp,ce?.armorPenetrationBlunt)+"\t"+Row(o);
                    if(ce!=null && ce.speed<=0)
                    {
                        var charges=w.TryGetComp<CompCharges>();
                        object[] args={verb.range,1f,ce.GravityPerWidth,null};
                        bool bracket=charges!=null && (bool)AccessTools.Method(typeof(CompCharges),"GetChargeBracket").Invoke(charges,args);
                        UnityEngine.Vector2 speed=bracket?(UnityEngine.Vector2)args[3]:default;
                        Check(bracket && speed.x>0,n+" "+link.projectile.defName+" CE charge speed="+speed.x+" maxRange="+speed.y);
                    }
                    if(!recipes[link.ammo].Any())ammoRows.Add(Describe("no direct recipe"));
                    foreach(var recipe in recipes[link.ammo])
                    {
                        if(!recipe.AllRecipeUsers.Any())ammoRows.Add(Describe(recipe.defName,"no station"));
                        foreach(var bench in recipe.AllRecipeUsers.Where(t=>t.IsWorkTable).Distinct())
                        {
                            var bill=new Bill_Production(recipe);
                            var possible=recipe.ingredients.All(i=>i.filter.AllowedThingDefs.Any(a=>bill.IsFixedOrAllowedIngredient(a)));
                            using var tech=new ResearchFixture();
                            tech.Unlock(recipe,bench);
                            var unlocked=bench.IsResearchFinished && recipe.AvailableNow && bench.AllRecipes.Contains(recipe);
                            var needed=Names((recipe.researchPrerequisites??new()).Concat(bench.researchPrerequisites??new()).Append(recipe.researchPrerequisite).Where(x=>x!=null).Distinct());
                            ammoRows.Add(Describe(recipe.defName,bench.defName,needed,possible,unlocked));
                            if(possible && unlocked)
                            {
                                ready.Add(link.ammo.defName);

                            }
                        }
                    }
                }
                Check(ready.Count>0 && ready.Count==ammo.CurAmmoSet.ammoTypes.Count,n+" craftable ammunition="+ready.Count+" of "+ammo.CurAmmoSet.ammoTypes.Count);
            });
        Probe.Lines("ratkin-ammunition",ammoRows);
        Probe.Lines("ratkin-gun-stats",firearms);
    }

    static void Weapons()
    {
        foreach(var n in GunList)
            Try(n,()=>{
                var d=Get<ThingDef>(n);
                var w=(ThingWithComps)Make(d);
                var ammo=w.TryGetComp<CompAmmoUser>();
                var verb=w.TryGetComp<CompEquippable>()?.PrimaryVerb as Verb_LaunchProjectileCE;
                var valid=d.Verbs.Any(v=>typeof(Verb_LaunchProjectileCE).IsAssignableFrom(v.verbClass));
                var links=ammo?.CurAmmoSet?.ammoTypes;
                var projectiles=links?.All(l=>l.ammo!=null && l.projectile?.projectile is ProjectilePropertiesCE)??false;
                Check(valid && (projectiles || (links==null && d.Verbs.Any(v=>v.defaultProjectile?.projectile is ProjectilePropertiesCE))),
                    "CE "+n+" "+d.label+" "+string.Join(",",d.Verbs.Select(v=>v.verbClass?.Name))+" set="+ammo?.CurAmmoSet?.defName+" links="+links?.Count+" magazine="+ammo?.MagSize);
            });
    }
    static void Toggle(Pawn shooter,string name,string compName)
    {
        var gun=(ThingWithComps)Make(Get<ThingDef>(name));
        Check(EquipmentUtility.CanEquip(gun,shooter),gun.def.defName+" permitted for "+shooter.ThingID);
        shooter.equipment.DestroyAllEquipment();
        shooter.equipment.AddEquipment(gun);
        var comp=gun.AllComps.First(c=>c.GetType().Name==compName);
        var verb=(Verb_LaunchProjectileCE)gun.TryGetComp<CompEquippable>().PrimaryVerb;
        var cmd=((IEnumerable<Gizmo>)AccessTools.Method(comp.GetType(),"GetToggleGizmos").Invoke(comp,null)).OfType<Command_Action>().First();
        void CheckPulse()
        {
            if(name!="RK_PrototypePulseRifle")return;
            int expected=(int)AccessTools.Property(comp.GetType(),"CurrentTicksBetweenBurstShots").GetValue(comp);
            Check(verb.TicksBetweenBurstShots==expected,"pulse "+verb.Projectile.defName+" burst interval="+verb.TicksBetweenBurstShots+" expected="+expected);
        }
        CheckPulse();
        var before=verb.Projectile;
        if(!cmd.Disabled)cmd.action();
        var after=verb.Projectile;
        CheckPulse();
        Check((cmd.Disabled ? after==before : after!=before) && before.projectile is ProjectilePropertiesCE && after.projectile is ProjectilePropertiesCE,
            name+" mode "+before.defName+" -> "+after.defName+" locked="+cmd.Disabled+" research="+DefDatabase<ResearchProjectDef>.GetNamedSilentFail("RK_Research_SeparationMechanics")?.IsFinished);
    }
    static void Fire(Pawn shooter,IntVec3 target,string gunName,string ammoName,Thing made=null,bool alt=false)
    {
        var gun=(ThingWithComps)(made??Make(Get<ThingDef>(gunName)));
        Check(EquipmentUtility.CanEquip(gun,shooter),gun.def.defName+" permitted for "+shooter.ThingID);
        shooter.equipment.DestroyAllEquipment();
        shooter.equipment.AddEquipment(gun);
        var ammo=gun.TryGetComp<CompAmmoUser>();
        var shot=(Verb_LaunchProjectileCE)gun.TryGetComp<CompEquippable>().PrimaryVerb;
        if(alt)
        {
            var c=gun.AllComps.First(c=>c.GetType().Name==(gunName=="RK_Weapon_BFR"?"Comp_BFRAmmoToggle":"Comp_PulseRifleFireMode"));
            var cmd=((IEnumerable<Gizmo>)AccessTools.Method(c.GetType(),"GetToggleGizmos").Invoke(c,null)).OfType<Command_Action>().First();
            if(cmd.Disabled)throw new InvalidOperationException("mode disabled after unlock");
            cmd.action();
            Check(shot.Projectile.defName==(gunName=="RK_Weapon_BFR"?"Bullet_BFR_HE":"Bullet_RK_PrototypePulseRifleHeavy"),"selected alternative "+shot.Projectile.defName);
        }
        var bullet=ammo.CurAmmoSet.ammoTypes.First(l=>ammoName==null || l.ammo.defName==ammoName);
        ammo.ResetAmmoCount(bullet.ammo);
        if(!ammo.HasMagazine)
        {
            var stack=Make(bullet.ammo);
            stack.stackCount=3;
            shooter.inventory.innerContainer.TryAdd(stack);
        }
        shooter.TryGetComp<CompInventory>()?.UpdateInventory();
        var wall=ThingMaker.MakeThing(ThingDefOf.Wall,Get<ThingDef>("Steel"));
        GenSpawn.Spawn(wall,target,Map);
        try
        {
            var initialHP=wall.HitPoints;
            var count=ammo.HasMagazine?ammo.CurMagCount:shooter.inventory.innerContainer.TotalStackCountOfDef(bullet.ammo);
            var expected=shot.Projectile;
            var can=shot.CanHitTarget(wall,out string why);
            AccessTools.Field(typeof(Verb),"currentTarget").SetValue(shot,new LocalTargetInfo(wall));
            var cast=shot.TryCastShot();
            var shots=Map.listerThings.AllThings.OfType<ProjectileCE>().Where(s=>s.launcher==shooter).ToList();
            var after=ammo.HasMagazine?ammo.CurMagCount:shooter.inventory.innerContainer.TotalStackCountOfDef(bullet.ammo);
            var ticks=0;
            foreach(var s in shots)
                while(!s.Destroyed && s.Spawned && ticks<600){s.Tick();ticks++;}
            Check(can && cast && count>after && shots.Any(s=>s.def==expected) && shots.All(s=>s.Destroyed || !s.Spawned),
                "shot "+gunName+" crafted="+(made!=null)+" type="+shot.GetType().Name+" ammo="+bullet.ammo.defName+" rounds="+count+" -> "+after+
                " can="+can+" reason="+why+" fired="+cast+" expected="+expected?.defName+" launched="+Names(shots.Select(s=>s.def))+
                " flight="+ticks+" targetHP="+initialHP+" -> "+wall.HitPoints);
            if(gunName=="RK_Weapon_RatHolicGun")
                Check(shooter.health.hediffSet.hediffs.Any(x=>x.def.defName.Contains("RatHolicGunSpooling")), "RatHolic spooling on shot");
        }
        finally { if(!wall.Destroyed)wall.Destroy(); }
        if(gunName=="RK_Weapon_Bolter")Try("Bolter impact",()=>CheckBolterImpact(shooter,target,shot,ammo));
    }
    // Validate the game's full station matrix, including recipes attached directly to
    // worktables rather than through recipeUsers. Six original items are loot-only.
    static Dictionary<string,Thing> Production(Pawn player)
    {
        var loot=new HashSet<string>{"Make_RK_SantaRobe","Make_RK_SantaHat","Make_RK_SantaSack","Make_RK_WhiteCoat","Make_RK_Sack","Make_RK_MagicWand"};
        var made=new Dictionary<string,Thing>();
        var recipes=DefDatabase<RecipeDef>.AllDefs.Where(r=>!r.IsSurgery && r.products?.Any(p=>IsRat(p.thingDef))==true && IsRat(r)).ToList();
        var built=new HashSet<string>();
        var actualLoot=new HashSet<string>();
        int tested=0,total=0;
        var rows=new List<string>{"recipe\tstation\tproduct\tcount\tstuff"};
        foreach(var recipe in recipes)
        {
            var product=recipe.products.First(p=>IsRat(p.thingDef)).thingDef.defName;
            var stations=recipe.AllRecipeUsers.Where(t=>typeof(Building_WorkTable).IsAssignableFrom(t.thingClass)).Distinct().OrderByDescending(t=>t.defName=="RK_FueledSmithy").ToList();
            if(!stations.Any()){actualLoot.Add(recipe.defName); continue;}
            foreach(var station in stations)
            {
                total++;
                Try("produce "+recipe.defName+" at "+station.defName,()=>{
                    var obj=Produce(product,player,station.defName,recipe.defName);
                    if(!made.ContainsKey(product) || obj.stackCount<made[product].stackCount)made[product]=obj;
                    built.Add(recipe.defName);
                    tested++;
                    rows.Add(Row(recipe.defName,station.defName,obj.def.defName,obj.stackCount,obj.Stuff?.defName));
                });
            }
        }
        Check(actualLoot.SetEquals(loot),"loot-only without benches="+string.Join(",",actualLoot));
        Check(tested==total && total>0 && built.Count+actualLoot.Count==recipes.Count,"Ratkin production recipes="+built.Count+" benches tested="+tested+" of "+total);
        Probe.Lines("ratkin-production",rows);
        foreach(var name in new[]{"RK_StrawHat","RK_ApronSkirt","RK_Rifle","RK_Crossbow","RK_Plate","RK_StrawberryBeer","RK_Food_Hardtack","RK_Weapon_ProtoChainSword","RK_Weapon_ProtoFlameChainSword"})
            Check(made.ContainsKey(name),"produced "+name);
        foreach(var name in new[]{"Ammo_Bolt_Metallic","Ammo_303British_FMJ","Ammo_StoneBall"})
            Try("produce "+name,()=>Produce(name,player));
        return made;
    }
    static void CheckTools(Pawn p, Dictionary<string,Thing> made)
    {
        foreach(var n in new[]{"RK_Axe","RK_Cleaver","RK_Hockey","RK_Fork","RK_Pickaxe","RK_Weapon_Maul","RK_LongSword"})
            Try("SurvivalTools "+n,()=>{
                var d=Get<ThingDef>(n);
                var tool=(made.TryGetValue(n,out var item)?item:Make(d)) as SurvivalTool;
                if(!d.IsSurvivalTool() || tool==null){Check(false,"SurvivalTools "+n+" type="+d.thingClass.Name);return;}
                p.equipment.DestroyAllEquipment();
                p.equipment.AddEquipment(tool);
                var factors=tool.WorkStatFactors.ToList();
                var effective=factors.Where(f=>f.stat.RequiresSurvivalTool() && p.GetBestSurvivalTool(f.stat)==tool).ToList();
                Check(p.CanUseSurvivalTools() && p.CanUseSurvivalTool(d) && p.GetAllUsableSurvivalTools().Contains(tool) && effective.Count>0 && tool.WorkTicksToDegrade>0,
                    "SurvivalTools "+n+" stuff="+tool.Stuff?.defName+" factors="+string.Join(",",factors.Select(f=>f.stat.defName+"*"+f.value))+" selected="+Names(effective.Select(f=>f.stat))+" wear="+tool.WorkTicksToDegrade);
            });
    }
    static void Shield(Pawn p)
    {
        var shield=(Apparel)Make(Get<ThingDef>("RK_TowerShield"));
        var comp=shield.AllComps.Single(c=>c.GetType().Name=="CompShieldDeflectCE");
        p.equipment.DestroyAllEquipment();
        p.apparel.Wear(shield);
        p.drafter.Drafted=true;
        try
        {
            int blocks=0,pierced=0;
            int hp=shield.HitPoints;
            float chance=p.GetStatValue(Get<StatDef>("RK_Stat_ShieldBlockChance"));
            float angle=(p.Rotation.AsAngle+180f)%360f;
            // Directly exercise the worn item's real shield comp. Do not wound the wearer.
            for(int i=0;i<32 && !shield.Destroyed;i++)
            {
                var weak=new DamageInfo(DamageDefOf.Bullet,1f,1f,angle);
                comp.PostPreApplyDamage(ref weak,out bool defended);
                if(defended)blocks++;
                if(weak.ArmorPenetrationInt!=1f || weak.Amount!=1f)throw new InvalidOperationException("modified weak impact");
                var strong=new DamageInfo(DamageDefOf.Bullet,1f,20f,angle);
                comp.PostPreApplyDamage(ref strong,out bool stopped);
                if(!stopped)pierced++;
                if(strong.ArmorPenetrationInt!=20f || strong.Amount!=1f)throw new InvalidOperationException("modified strong impact");
            }
            Check(blocks>0 && pierced==32 && !shield.Destroyed,"tower shield chance="+chance+" weak blocks="+blocks+"/32 high AP passed="+pierced+"/32 hp="+hp+" -> "+shield.HitPoints+" original damage unchanged");
        }
        finally
        {
            p.drafter.Drafted=false;
            if(p.apparel.WornApparel.Contains(shield))p.apparel.Remove(shield);
        }
    }
    static void Eat(Pawn p,Thing food)
    {
        float Alcohol()=>p.health.hediffSet.GetFirstHediffOfDef(Get<HediffDef>("AlcoholHigh"))?.Severity??0f;
        bool beer=food.def.defName=="RK_StrawberryBeer";
        var before=Alcohol();
        var one=food.stackCount>1?food.SplitOff(1):food;
        var value=one.Ingested(p,1f);
        Check(one.Destroyed && value>0 && (!beer || Alcohol()>before),"ingested "+food.def.defName+" nutrition="+value+" alcohol="+before+" -> "+Alcohol());
    }
    static void ThrowBeer(Pawn p,IntVec3 target)
    {
        var bottle=(ThingWithComps)Make(Get<ThingDef>("RK_StrawberryBeer"));
        p.equipment.DestroyAllEquipment();
        p.equipment.AddEquipment(bottle);
        var shot=(Verb_LaunchProjectileCE)bottle.TryGetComp<CompEquippable>().PrimaryVerb;
        var dest=new LocalTargetInfo(target);
        var can=shot.CanHitTarget(dest,out string why);
        AccessTools.Field(typeof(Verb),"currentTarget").SetValue(shot,dest);
        var cast=shot.TryCastShot();
        var shots=Map.listerThings.AllThings.OfType<ProjectileCE>().Where(s=>s.launcher==p).ToList();
        var ticks=0;
        foreach(var s in shots)
            while(!s.Destroyed && s.Spawned && ticks<600){s.Tick();ticks++;}
        Check(can && cast && bottle.Destroyed && shots.Count==1 && shots[0].GetType().Name=="Projectile_StrawberryBeerCE" && shots[0].Destroyed,
            "beer throw consumed="+bottle.Destroyed+" can="+can+" reason="+why+" fired="+cast+" launched="+Names(shots.Select(s=>s.def))+" flight="+ticks);
    }
    // Exercise the CE impact callback on a separate generated target. Leave stun
    // and EMP probabilities unmodified, and report if this sample rolls no stun.
    static void CheckBolterImpact(Pawn shooter,IntVec3 site,Verb_LaunchProjectileCE shot,CompAmmoUser ammo)
    {
        var projectile=shot.Projectile;
        float Field(string key)=>(float)AccessTools.Field(projectile.projectile.GetType(),key).GetValue(projectile.projectile);
        Check(projectile.defName=="RK_Bullet_Bolter" && projectile.thingClass.Name=="Bullet_BolterCE" &&
            Field("stunOnHitChance")==.2f && Field("stunDurationSeconds")==1f && Field("extraEmpChance")==.3f && Field("extraEmpDamage")==6f,
            "bolter stun and EMP values "+projectile.defName);
        var dummy=PawnGenerator.GeneratePawn(new PawnGenerationRequest(Get<PawnKindDef>("Thrumbo"),null,PawnGenerationContext.NonPlayer,Map.Tile,
            forceGenerateNewPawn:true,canGeneratePawnRelations:false,developmentalStages:DevelopmentalStage.Adult));
        GenSpawn.Spawn(dummy,site,Map);
        try
        {
            int casts=0,stun=0;
            while(!dummy.Dead && dummy.Spawned && !dummy.Downed && casts<24 && stun!=60)
            {
                if(ammo.CurMagCount==0)ammo.ResetAmmoCount(ammo.CurrentAmmo);
                if(dummy.stances.stunner.Stunned)dummy.stances.stunner.StopStun();
                AccessTools.Field(typeof(Verb),"currentTarget").SetValue(shot,new LocalTargetInfo(dummy));
                if(!shot.TryCastShot())break;
                casts++;
                var bullet=Map.listerThings.AllThings.OfType<ProjectileCE>().First(s=>s.launcher==shooter && s.def==projectile);
                bullet.Impact(dummy);
                stun=dummy.stances.stunner.StunTicksLeft;
            }
            Check(casts>0,"bolter impact calls="+casts+" target="+dummy.def.defName);
            Probe.S((stun==60?"OK ":"REVIEW ")+"bolter live target stunTicks="+stun+" after impacts="+casts+" unchanged chance="+Field("stunOnHitChance"));
        }
        finally
        {
            if(dummy.Spawned)dummy.Destroy();
            if(dummy.Corpse?.Spawned==true)dummy.Corpse.Destroy();
        }
    }
    static void Turret(Pawn operatorPawn,IntVec3 site,string name)
    {
        var mount=(Building_TurretGunCE)Make(Get<ThingDef>(name));
        mount.SetFaction(Faction.OfPlayer);
        var target=site+new IntVec3(10,0,0);
        var wall=ThingMaker.MakeThing(ThingDefOf.Wall,Get<ThingDef>("Steel"));
        try
        {
            GenSpawn.Spawn(mount,site,Map,Rot4.East);
            GenSpawn.Spawn(wall,target,Map);
            mount.TryGetComp<CompMannable>()?.ManForATick(operatorPawn);
            var shot=(Verb_LaunchProjectileCE)mount.AttackVerb;
            var ammo=mount.CompAmmo;
            var bullet=ammo.CurAmmoSet.ammoTypes.First();
            ammo.ResetAmmoCount(bullet.ammo);
            int before=ammo.CurMagCount;
            var can=shot.CanHitTarget(wall,out string why);
            AccessTools.Field(typeof(Verb),"currentTarget").SetValue(shot,new LocalTargetInfo(wall));
            var cast=shot.TryCastShot();
            var shots=Map.listerThings.AllThings.OfType<ProjectileCE>().Where(s=>s.launcher==mount || s.launcher==operatorPawn).ToList();
            int ticks=0;
            foreach(var s in shots)
                while(!s.Destroyed && s.Spawned && ticks<600){s.Tick();ticks++;}
            Check(can && cast && ammo.CurMagCount<before && shots.Any(s=>s.def==bullet.projectile) && shots.All(s=>s.Destroyed || !s.Spawned),
                "turret "+name+" manned="+mount.IsMannable+" operator="+shot.Shooter?.ThingID+" gun="+mount.Gun?.def.defName+
                " source="+Names(shots.Select(s=>s.equipmentDef))+" can="+can+" reason="+why+" fired="+cast+" rounds="+before+" -> "+ammo.CurMagCount+" launched="+Names(shots.Select(s=>s.def))+" flight="+ticks);
        }
        finally
        {
            if(wall.Spawned)wall.Destroy();
            if(mount.Spawned)mount.Destroy();
        }
    }
    static void Roles(Faction kingdom)
    {
        foreach(var name in new[]{"RK_PawnKind_Wanderer","RK_PawnKind_CaravanLeader","RK_PawnKind_CaravanGuard","RK_Unique_Kira"})
            Try("role "+name,()=>{
                var kind=Get<PawnKindDef>(name);
                var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,kingdom,PawnGenerationContext.NonPlayer,Map.Tile,
                    forceGenerateNewPawn:true,canGeneratePawnRelations:false,mustBeCapableOfViolence:true));
                var w=p.equipment?.Primary;
                var ammo=w?.TryGetComp<CompAmmoUser>();
                var verb=w?.TryGetComp<CompEquippable>()?.PrimaryVerb;
                bool ranged=w?.def.IsRangedWeapon==true;
                var reserve=ammo?.CurrentAmmo!=null?p.inventory.innerContainer.TotalStackCountOfDef(ammo.CurrentAmmo):0;
                Check(p.def.defName=="Ratkin" && p.kindDef==kind && !p.Dead && w!=null && (!ranged || verb is Verb_LaunchProjectileCE && ammo?.CurMagCount>0),
                    "role "+name+" primary="+w?.def.defName+" verb="+verb?.GetType().Name+" ammo="+ammo?.CurrentAmmo?.defName+" magazine="+ammo?.CurMagCount+
                    " reserve="+reserve+" clothes="+Names(p.apparel.WornApparel.Select(a=>a.def)));
                if(!p.Spawned && !p.IsWorldPawn())Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.Decide);
            });
    }
    static void CaptureExplosions()
    {
        var pending=Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<ExplosionCE>()
            .Where(e=>e.Spawned && !e.Destroyed).OrderBy(e=>e.ThingID).ToArray();
        var rows=pending.Select(e=>Row(e.ThingID,e.weapon?.defName,e.projectile?.defName,e.instigator?.ThingID,e.radius,e.Position)).ToArray();
        foreach(var row in rows)Probe.S("ACTIVE "+row);
        Probe.Lines("explosion-active",rows);
        if(Probe.Reload)
        {
            var baseline=File.ReadAllLines(Path.Combine(Probe.Output,"..",Probe.Names[0].Substring(6),"explosion-active.txt"));
            // Scribe_References saves a destroyed projectile instigator as null.
            // Retain every other field, including the projectile and gun defs.
            string Persisted(string raw)
            {
                var fields=raw.Split('\t');
                if(fields[1]=="RK_Building_CannonTurret" && fields[2]=="Stone_Ball" &&
                    fields[3].StartsWith("Stone_Ball",StringComparison.Ordinal))fields[3]="";
                return string.Join("\t",fields);
            }
            Check(rows.All(baseline.Select(Persisted).Contains),"loaded projectile, origin and persistent instigator "+rows.Length+" of "+baseline.Length+" still active");
            FinishCombat();
            return;
        }
        foreach(var pair in new[]{("RK_StrawberryBeer","RK_StrawberryBeer_Bullet"),("RK_Weapon_BFR","Bullet_BFR_HE"),("RK_Building_CannonTurret","Stone_Ball")})
            Check(pending.Any(e=>e.weapon?.defName==pair.Item1 && e.projectile?.defName==pair.Item2),
                "active when saving "+pair.Item1+" "+pair.Item2);
    }
    static void FinishCombat()
    {
        Explosion[] Effects()=>Find.Maps.SelectMany(m=>m.listerThings.AllThings).OfType<Explosion>().Where(e=>e.Spawned && !e.Destroyed).ToArray();
        int tick=Find.TickManager.TicksGame;
        var pending=Effects();
        int started=pending.Length;
        var seen=new HashSet<string>();
        Probe.S("EXPLOSIONS before ticks="+tick+" pending="+started);
        for(int i=0;i<120 && pending.Length!=0;i++)
        {
            foreach(var e in pending)
                if(seen.Add(e.ThingID))
                    Probe.S("EXPLOSION "+e.ThingID+" type="+e.GetType().Name+" pos="+e.Position+" weapon="+e.weapon?.defName+
                        " projectile="+e.projectile?.defName+" radius="+e.radius);
            // CE schedules cells using TicksGame. Advancing Explosion.Tick alone
            // while the game is paused never reaches the later cells.
            Find.TickManager.DoSingleTick();
            pending=Effects();
        }
        Find.TickManager.Pause();
        var foam=Map.listerThings.AllThings.Count(t=>t.def.defName=="RK_Filth_BeerFoam");
        Check(pending.Length==0,"explosions before save initial="+started+" seen="+seen.Count+" remaining="+pending.Length+
            " elapsedTicks="+(Find.TickManager.TicksGame-tick)+" beerFoam="+foam);
        if(pending.Length!=0)throw new InvalidOperationException("effects remained after 120 game ticks, snapshot aborted");
    }
    // Exercise Biotech's birth routine and actual surgery outcome on an isolated
    // family. These modes never run the firing range or change an existing pawn.
    static void Clinic()
    {
        if(Probe.Mode=="clinic")
        {
            var pos=Range();
            Pawn Parent(Gender gender,IntVec3 site)
            {
                var request=new PawnGenerationRequest(Get<PawnKindDef>("RatkinColonist"),Faction.OfPlayer,
                    PawnGenerationContext.PlayerStarter,Map.Tile,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
                    fixedBiologicalAge:27,fixedChronologicalAge:27,fixedGender:gender,allowPregnant:false,
                    developmentalStages:DevelopmentalStage.Adult);
                if(gender==Gender.Male)request.ValidatorPreGear=p=>!p.skills.GetSkill(SkillDefOf.Medicine).TotallyDisabled;
                var parent=PawnGenerator.GeneratePawn(request);
                GenSpawn.Spawn(parent,site,Map);
                Check(parent.def.defName=="Ratkin" && parent.gender==gender && !parent.Dead && !parent.Downed,
                    "clinic parent "+parent.ThingID+" "+parent.gender+" xenotype="+parent.genes?.Xenotype?.defName);
                return parent;
            }
            Rand.PushState(78335);
            try
            {
                var mother=Parent(Gender.Female,pos);
                var father=Parent(Gender.Male,pos+new IntVec3(1,0,0));
                  Try("tail operation",()=>{
                      // Each attempt uses a new bill, implant and medicines. Let the
                      // game roll the outcome and keep any injuries from failures.
                      foreach(int seed in new[]{32021, 256, 91, 3790, 25})
                      {
                          if(InstallTail(father,mother,seed)) return;
                          if(mother.Dead || father.Dead) break;
                      }
                      Check(false,"tail not installed");
                  });
                Try("birth",()=>{
                    var inherited=PregnancyUtility.GetInheritedGenes(father,mother,out bool success);
                    Probe.S("INHERITED before birth valid="+success+" "+Names(inherited));
                    var child=(Pawn)PregnancyUtility.ApplyBirthOutcome(new RitualOutcomePossibility{positivityIndex=1},
                        1f,null,inherited,mother,mother,father,preventLetter:true);
                    Check(child!=null && child.Spawned && !child.Dead && child.def.defName=="Ratkin",
                        "Biotech birth newborn="+child?.ThingID+" spawned="+child?.Spawned+" ageTicks="+child?.ageTracker.AgeBiologicalTicks);
                    if(child!=null)
                    {
                        var wanted=inherited.Where(g=>g.defName.StartsWith("RK_")).ToArray();
                        var got=child.genes.GenesListForReading.Select(g=>g.def).ToArray();
                        Check(success && wanted.All(g=>got.Contains(g)),"newborn inherited Ratkin genes="+Names(wanted));
                    }
                });
            }
            finally { Rand.PopState(); }
        }
        var family=Rats.ToArray();
        var rows=family.Select(p=>State(p)+"\t"+p.GetMother()?.ThingID+"\t"+p.GetFather()?.ThingID).ToArray();
        Probe.Lines("clinic",rows);
        foreach(var row in rows)Probe.S("CLINIC "+row);
        var infant=family.FirstOrDefault(p=>p.ageTracker.AgeBiologicalYears==0);
        var mom=infant?.GetMother();
        var dad=infant?.GetFather();
        Check(infant!=null && !infant.Dead && infant.ageTracker.AgeBiologicalTicks<600 &&
            mom?.def.defName=="Ratkin" && dad?.def.defName=="Ratkin" && !mom.Dead && !dad.Dead,
            "living newborn with Ratkin parents mother="+mom?.ThingID+" father="+dad?.ThingID);
        if(infant!=null)
        {
            var genes=infant.genes.GenesListForReading.Where(g=>g.def.defName.StartsWith("RK_")).ToList();
            infant.Drawer.renderer.EnsureGraphicsInitialized();
            Check(genes.Count>0 && genes.Select(g=>g.def).Distinct().Count()==genes.Count && genes.All(g=>g.Active),
                "newborn active Ratkin genes="+genes.Count+" stage="+infant.DevelopmentalStage+" xenotype="+infant.genes.Xenotype?.defName);
        }
        Check(family.Any(p=>p.health.hediffSet.hediffs.Any(x=>x.def.defName=="RK_Hediff_BionicTail" && x.Part?.def.defName=="RK_BodyPart_Tail")),
              "bionic tail occupies Ratkin tail slot");
        if(Probe.Mode=="cliniccheck")
        {
            var name=Probe.Names[0];
            if(!name.StartsWith("Check_") || name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new InvalidOperationException("Use Check_<tag> for cliniccheck");
            var baseline=File.ReadAllLines(Path.Combine(Probe.Output,"..",name.Substring(6),"clinic.txt"));
            Check(SamePawns(baseline,rows),"family, genes and hediff locations identical after reload excluding live light");
        }
    }
    static bool InstallTail(Pawn doctor,Pawn patient,int seed)
    {
        doctor.skills.GetSkill(SkillDefOf.Medicine).Level=20;
        var recipe=Get<RecipeDef>("RK_Recipe_InstallBionicTail");
        var part=recipe.Worker.GetPartsToApplyOn(patient,recipe).Single(p=>p.def.defName=="RK_BodyPart_Tail");
        var bill=new Bill_Medical(recipe,null){Part=part};
        var implant=Produce("RK_Thing_BionicTail",doctor);
        var materials=new List<Thing>();
        foreach(var i in recipe.ingredients)
        {
            var material=i.filter.Allows(implant.def)?implant:Make(i.filter.AllowedThingDefs
                .Where(d=>d.IsMedicine).OrderByDescending(d=>d.defName=="MedicineUltratech").First());
            material.stackCount=i.CountRequiredOfFor(material.def,recipe,bill);
            materials.Add(material);
        }
        patient.BillStack.AddBill(bill);
        try
        {
            Check(patient.def.AllRecipes.Contains(recipe) && recipe.Worker.AvailableOnNow(patient,part)
                && materials.Contains(implant) && materials.All(t=>t.stackCount>0),"tail bill on "+part.def.defName+
                " surgeon="+doctor.ThingID+" medicine="+doctor.skills.GetSkill(SkillDefOf.Medicine).Level+
                " ingredients="+string.Join(",",materials.Select(t=>t.def.defName+"*"+t.stackCount)));
            float? quality=recipe.surgeryOutcomeEffect?.GetQuality(recipe,doctor,patient,materials,part,bill);
            Rand.PushState(seed);
            try { recipe.Worker.ApplyOnPawn(patient,part,doctor,materials,bill); }
            finally { Rand.PopState(); }
            var installed=patient.health.hediffSet.GetDirectlyAddedPartFor(part);
            if(installed==null)
            {
                Probe.S("SURGERY unsuccessful roll seed="+seed+" quality="+quality+" patient="+patient.ThingID);
                return false;
            }
            Check(!patient.Dead && installed?.def==recipe.addsHediff && !recipe.Worker.GetPartsToApplyOn(patient,recipe).Contains(part),
                "operation "+recipe.defName+" quality="+quality+" implanted="+installed?.def.defName+" efficiency="+installed?.def.addedPartProps?.partEfficiency);
            return true;
        }
        finally { if(patient.BillStack.Bills.Contains(bill))patient.BillStack.Delete(bill); }
    }
    static IntVec3 Range()
    {
        foreach(var c in Map.AllCells.Where(c=>c.x>8 && c.z>8 && c.x<Map.Size.x-16 && c.z<Map.Size.z-8).OrderBy(c=>c.DistanceToSquared(new IntVec3(Map.Size.x-28,0,Map.Size.z/2))))
        {
            if(Enumerable.Range(-1,4).SelectMany(dz=>Enumerable.Range(0,14).Select(dx=>c+new IntVec3(dx,0,dz))).All(p=>p.Standable(Map) && !p.Fogged(Map) && !p.GetThingList(Map).Any(t=>t is Building || t is Pawn || t is Plant plant && plant.def.plant.IsTree))
                && (c+new IntVec3(0,0,3)).Standable(Map) && (c+new IntVec3(0,0,3)).GetFirstPawn(Map)==null) return c;
        }
        throw new InvalidOperationException("No clear shooting lane");
    }
    static bool IsRat(Def d)=>d!=null && (d.modContentPack?.PackageId?.StartsWith("solaris.ratkinracemod",StringComparison.OrdinalIgnoreCase)==true ||
        d.defName.StartsWith("RK_") || d.defName.StartsWith("Ratkin") || d.defName.StartsWith("Make_RK_"));
    static string Flat(string s)=>s?.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ')??"";
    static string Row(params object[] o)=>string.Join("\t",o.Select(x=>Flat(x?.ToString())));
    internal static void Audit()
    {
        if(DefDatabase<ThingDef>.GetNamedSilentFail("Ratkin")==null) return;
        Try("translation fields",()=>{
            var lang=LanguageDatabase.activeLanguage;
            var missing=new List<string>();
            var unloaded=new List<string>();
            var labels=new List<string>();
            var keyed=new List<string>();
            Probe.S("translation label scan");
            var checkedTypes=new HashSet<Type>{typeof(ThingDef),typeof(RecipeDef),typeof(ResearchProjectDef),typeof(BodyPartDef),typeof(FactionDef),typeof(GeneDef),typeof(XenotypeDef),typeof(TraitDef),typeof(HediffDef),typeof(BackstoryDef),typeof(TraderKindDef),typeof(ScenarioDef),typeof(PawnKindDef),typeof(IncidentDef),typeof(ThoughtDef),typeof(JobDef),typeof(WorkGiverDef),typeof(AbilityDef),typeof(QuestScriptDef),typeof(RulePackDef)};
            foreach(var pack in lang.defInjections.Where(p=>checkedTypes.Contains(p.defType)))
            {
                var ours=GenDefDatabase.GetAllDefsInDatabaseForDef(pack.defType).Cast<Def>().Where(IsRat).ToList();
                if(ours.Count==0)continue;
                var names=ours.Select(d=>d.defName).ToHashSet(StringComparer.Ordinal);
                bool relevant(string key)=>key!=null && names.Contains(key.Split('.')[0]);
                foreach(var d in ours)
                {
                    labels.Add(Row(pack.defType.Name,d.defName,d.label,d.description));
                    if(d.generated)continue;
                    void TestField(string key,string content)
                    {
                        if(string.IsNullOrWhiteSpace(content))return;
                        bool nonRussian=content.Any(c=>c>='\uAC00'&&c<='\uD7A3') ||
                           (content.Any(c=>c>='a'&&c<='z') && !content.Any(c=>c>='\u0400' && c<='\u04FF'));
                        if(nonRussian)missing.Add(Row(pack.defType.Name,d.defName+"."+key,content));
                    }
                    TestField("label",d.label);
                    TestField("description",d.description);
                    if(d is RecipeDef recipe)TestField("jobString",recipe.jobString);
                    if(d is BackstoryDef story)TestField("title",story.title);
                }
                foreach(var injection in pack.injections.Values.Where(i=>relevant(i.path) && !i.injected))
                    unloaded.Add(Row(pack.defType.Name,injection.path,injection.fileSource));

            }
            foreach(var pair in LanguageDatabase.defaultLanguage.keyedReplacements)
            {
                if(!pair.Key.StartsWith("RK_") && !pair.Key.StartsWith("Ratkin"))continue;
                var translated=lang.keyedReplacements.TryGetValue(pair.Key,out var active) && !active.isPlaceholder;
                keyed.Add(Row(pair.Key,translated,active?.value,pair.Value.value));
                if(!translated)missing.Add(Row("Keyed",pair.Key));
            }
            Probe.Lines("ratkin-fields",labels.OrderBy(x=>x,StringComparer.Ordinal));
            Probe.Lines("ratkin-missing",missing.OrderBy(x=>x,StringComparer.Ordinal));
            Probe.Lines("ratkin-not-applied",unloaded.OrderBy(x=>x,StringComparer.Ordinal));
            Probe.Lines("ratkin-keyed",keyed.OrderBy(x=>x,StringComparer.Ordinal));
            Probe.S("TRANSLATION defs="+labels.Count+" keyed="+keyed.Count+" possibleMissing="+missing.Count+" notInjected="+unloaded.Count);
        });
        Try("recipe matrix",()=>{
            var stations=DefDatabase<ThingDef>.AllDefs.Where(d=>d.IsWorkTable).ToList();
            var projects=DefDatabase<ResearchProjectDef>.AllDefs.Where(IsRat).ToList();
            Probe.Lines("ratkin-research",projects.Select(p=>Row(p.defName,p.label,p.tab?.defName,p.techLevel,p.baseCost,p.ResearchViewX,p.ResearchViewY,Names(p.prerequisites??new()),Names(p.hiddenPrerequisites??new()),p.requiredResearchBuilding?.defName,p.description)));
            var duplicates=new List<string>();
            var rows=new List<string>();
            foreach(var t in stations)
            {
                var recipes=t.AllRecipes.Where(r=>IsRat(t)||IsRat(r)||r.products?.Any(p=>IsRat(p.thingDef))==true).ToArray();
                foreach(var g in recipes.GroupBy(r=>r.defName).Where(g=>g.Count()>1))duplicates.Add(Row(t.defName,g.Key,g.Count()));
                foreach(var r in recipes.Distinct())
                    rows.Add(Row(t.defName,t.label,r.defName,r.label,r.jobString,r.researchPrerequisite?.defName,Names(r.researchPrerequisites??new()),Names(r.products?.Select(p=>p.thingDef)??Enumerable.Empty<ThingDef>())));
            }
            Probe.Lines("ratkin-recipes",rows.OrderBy(x=>x,StringComparer.Ordinal));
            var orphans=DefDatabase<RecipeDef>.AllDefs.Where(r=>IsRat(r) && !r.IsSurgery && r.products?.Any()==true && !r.AllRecipeUsers.Any()).Select(r=>r.defName).ToList();
            Probe.Lines("ratkin-orphans",orphans);
            Probe.Lines("ratkin-duplicates",duplicates);
            Check(duplicates.Count==0,"duplicate Ratkin recipe bindings="+duplicates.Count+" orphans="+orphans.Count+" bindings="+rows.Count+" research="+projects.Count);
            Probe.Lines("ratkin-weapons",DefDatabase<ThingDef>.AllDefs.Where(d=>IsRat(d) && d.IsWeapon).Select(d=>Row(d.defName,d.label,d.IsRangedWeapon,d.graphicData?.texPath,d.uiIcon?.name,string.Join(",",d.Verbs.Select(v=>v.verbClass?.Name)),d.recipeMaker?.researchPrerequisite?.defName)));
        });
    }
    public static void Run()
    {
        Get<ThingDef>("Ratkin");
        if(Probe.Mode=="clinic" || Probe.Mode=="cliniccheck"){Clinic();return;}
        if(Probe.Reload)
        {
            Snapshot();
            if(File.Exists(Path.Combine(Probe.Output,"..",Probe.Names[0].Substring(6),"explosion-active.txt")))CaptureExplosions();
            return;
        }
        var pos=Range();
        var target=pos+new IntVec3(6,0,0);
        Rand.PushState(103813);
        try
        {
            var player=Spawn(26,pos);
            Try("generate child",()=>Spawn(8,pos+new IntVec3(0,0,3)));
            Try("surgery",()=>Surgery(player));
            var made=Production(player);
            Try("faction",()=>{
                var kingdom=Kingdom();
                Try("roles",()=>Roles(kingdom));
                Try("combat",()=>Group(kingdom,PawnGroupKindDefOf.Combat,1200f));
                Try("trader",()=>Group(kingdom,PawnGroupKindDefOf.Trader,800f));
            });
            Weapons();
            foreach(var name in new[]{"RK_WoodenShield","RK_HeavyShield","RK_TowerShield","RK_EnergyShield"})
                Try("shield "+name,()=>{
                    var shield=(ThingWithComps)Make(Get<ThingDef>(name));
                    var defs=shield.AllComps.Select(c=>c.GetType().FullName).Where(n=>n.Contains("ShieldDeflect")).ToArray();
                    Check(defs.Length==1 && defs[0].StartsWith("NewRatkin.CombatExtended.CompShieldDeflect"),name+" "+string.Join(",",defs));
                });
            Try("SurvivalTools",()=>CheckTools(player,made));
            Try("shield",()=>Shield(player));
            Munitions();
            Try("pulse",()=>Toggle(player,"RK_PrototypePulseRifle","Comp_PulseRifleFireMode"));
            Try("BFR",()=>{
                Toggle(player,"RK_Weapon_BFR","Comp_BFRAmmoToggle");
                var project=DefDatabase<ResearchProjectDef>.GetNamedSilentFail("RK_Research_SeparationMechanics");
                if(project!=null && !project.IsFinished)
                {
                    using var tech=new ResearchFixture();
                    tech.Unlock(project);
                    Toggle(player,"RK_Weapon_BFR","Comp_BFRAmmoToggle");
                }
            });
            Probe.S("PRIOR "+State(player));
            foreach(var name in new[]{"RK_Building_Ballista","RK_Building_Cannon"})
                Try("turret "+name,()=>Turret(player,pos+new IntVec3(2,0,0),name));
            Try("beer throw",()=>ThrowBeer(player,target));
            Try("pulse heavy",()=>Fire(player,target,"RK_PrototypePulseRifle",null,null,true));
            Try("BFR HE",()=>{
                using var tech=new ResearchFixture();
                tech.Unlock(Get<ResearchProjectDef>("RK_Research_SeparationMechanics"));
                Fire(player,pos+new IntVec3(12,0,0),"RK_Weapon_BFR",null,null,true);
            });
            foreach(var n in GunList.Take(10).OrderBy(n=>n=="RK_Rifle"))
                Try("shoot "+n,()=>Fire(player,target,n,n=="RK_Rifle"?"Ammo_303British_FMJ":n=="RK_Crossbow"?"Ammo_Bolt_Metallic":null,
                    made.TryGetValue(n,out var obj)?obj:null));
            Try("eat hardtack",()=>Eat(player,made["RK_Food_Hardtack"]));
            Try("drink",()=>Eat(player,made["RK_StrawberryBeer"]));
            if(Probe.Mode=="blast" || Probe.Mode=="quickblast")CaptureExplosions(); else FinishCombat();
            Snapshot();
        }
        finally { Rand.PopState(); }
    }
}
