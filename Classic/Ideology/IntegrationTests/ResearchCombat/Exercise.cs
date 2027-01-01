using System;
using System.Collections.Generic;
using System.Linq;
using CombatExtended;
using HarmonyLib;
using RimWorld;
using Verse;
using Vehicles;

namespace ResearchCombat;

public static partial class Probe
{
    static Map Map => Find.CurrentMap;
    static Pawn worker;
    static ResearchProjectDef Project(string name) => DefDatabase<ResearchProjectDef>.GetNamed(name);
    static RecipeDef Recipe(string name) => DefDatabase<RecipeDef>.GetNamed(name);
    static ThingDef Thing(string name) => ThingDef.Named(name);
    static Thing Make(ThingDef d) => ThingMaker.MakeThing(d,d.MadeFromStuff?GenStuff.DefaultStuffFor(d):null);
    static Dictionary<ResearchProjectDef,float> Progress =>
        (Dictionary<ResearchProjectDef,float>)AccessTools.Field(typeof(ResearchManager),"progress").GetValue(Find.ResearchManager);

    // Испытание на искусственных состояниях новой карты. Никаких FinishProject с побочными эффектами.
    static void Unlock(ResearchProjectDef p)
    {
        if(p==null || (Progress.TryGetValue(p,out float value) && value>=p.Cost))return;
        Progress[p]=p.Cost;
        foreach(var q in p.prerequisites??new())Unlock(q);
        foreach(var q in p.hiddenPrerequisites??new())Unlock(q);
    }
    static void Stage(params string[] projects)
    {
        Progress.Clear();
        foreach(var id in projects)Unlock(Project(id));
    }
    static void Require(bool ok,string text)
    {
        if(!ok)throw new InvalidOperationException(text);
    }
    static Thing Produce(string name,string bench, bool locked=false)
    {
        var r=Recipe(name);
        var b=Thing(bench);
        Require(b.AllRecipes.Contains(r),name+" missing from "+bench);
        var table=(Building_WorkTable)Make(b);
        var bill=new Bill_Production(r);
        table.BillStack.AddBill(bill);
        var product=r.products.Single().thingDef;
        var choices=product.MadeFromStuff?GenStuff.AllowedStuffsFor(product).ToList():new List<ThingDef>();
        var mats=new List<Thing>();
        foreach(var i in r.ingredients)
        {
            var def=i.filter.AllowedThingDefs.Where(x=>bill.IsFixedOrAllowedIngredient(x)&&!x.IsCorpse&&!x.IsBlueprint&&!x.IsFrame)
                .OrderByDescending(x=>choices.Contains(x))
                .ThenByDescending(x=>x.defName is "Steel" or "LeadBar" or "Leather_Plain" or "WoodLog" or "WoodPlank" or "Cloth" or "Powder")
                .ThenBy(x=>x.defName,StringComparer.Ordinal).First();
            var mat=Make(def);
            mat.stackCount=i.CountRequiredOfFor(def,r,bill);
            Require(mat.stackCount>0,"empty "+def);
            mats.Add(mat);
        }
        var cost=string.Join(",",mats.Select(x=>x.def.defName+"*"+x.stackCount));
        if(locked){
            Check(!r.AvailableNow,name+" locked with "+cost+" at "+bench);
            return null;
        }
        Require(b.IsResearchFinished && r.AvailableNow,name+" unavailable: "+bench+"="+b.IsResearchFinished+" menu="+r.AvailableNow);
        var main=product.MadeFromStuff?mats.First(x=>choices.Contains(x.def)):mats.FirstOrDefault();
        var result=GenRecipe.MakeRecipeProducts(r,worker,mats,main,table).Where(x=>x.def==product).ToList();
        var total=result.Sum(x=>x.stackCount);
        Check(total==r.products.Single().count && total>0,"craft "+name+" "+bench+" "+cost+" => "+product.defName+"*"+total);
        table.BillStack.Delete(bill);
        return result.First();
    }
    static IntVec3 Spot(int size=2) => GenRadial.RadialCellsAround(Map.Center,Map.Size.x/2-6,true)
        .First(p=>CellRect.CenteredOn(p,size).Cells.All(c=>c.InBounds(Map)&&c.Standable(Map)&&c.GetEdifice(Map)==null&&c.GetFirstPawn(Map)==null&&!c.GetTerrain(Map).IsWater));
    static void Toggle(ThingWithComps gun,Verb_LaunchProjectileCE shot)
    {
        var comp=gun.AllComps.Single(c=>c.GetType().Name=="Comp_BFRAmmoToggle");
        Command_Action Cmd()=>((IEnumerable<Gizmo>)AccessTools.Method(comp.GetType(),"GetToggleGizmos").Invoke(comp,null)).OfType<Command_Action>().First();
        Check(Cmd().Disabled && shot.Projectile.defName=="Bullet_BFR_AP","BFR AP locked");
        Unlock(Project("RK_Research_SeparationMechanics"));
        var cmd=Cmd();
        Require(!cmd.Disabled,"BFR disabled");
        cmd.action();
        Check(shot.Projectile.defName=="Bullet_BFR_HE","BFR AP -> HE");
    }
    static void Shoot(string name,Thing rounds,Thing made=null)
    {
        Building_TurretGunCE turret=null;
        if(made==null){
            Require(Thing(name).IsResearchFinished,"locked "+name);
            turret=(Building_TurretGunCE)Make(Thing(name));
            turret.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(turret,Spot(),Map,Rot4.North);
        }else{
            worker.equipment.DestroyAllEquipment();
            worker.equipment.AddEquipment((ThingWithComps)made);
        }
        try{
            var gun=(ThingWithComps)(made??turret.Gun);
            var shot=(Verb_LaunchProjectileCE)(turret?.AttackVerb??gun.TryGetComp<CompEquippable>().PrimaryVerb);
            var user=gun.TryGetComp<CompAmmoUser>();
            Require(user.UseAmmo && user.CurAmmoSet.ammoTypes.Any(a=>a.ammo==rounds.def),"ammo mismatch "+name+" "+rounds.def);
            if(name=="Turret_Cannon")
                Check(!user.CurAmmoSet.ammoTypes.Any(a=>a.ammo.defName.StartsWith("Shell_120mmMortar")),"tank rejects mortar 120");
            user.CurMagCount=0;
            user.SelectedAmmo=(AmmoDef)rounds.def;
            user.CurrentAmmo=(AmmoDef)rounds.def;
            int supplied=rounds.stackCount;
            if(user.HasMagazine){
                user.LoadAmmo(rounds,true);
                Require(user.CurMagCount>0 && user.CurrentAmmo==rounds.def,"load "+name);
            }else{
                Require(turret==null && worker.inventory.innerContainer.TryAdd(rounds),"inventory "+name);
            }
            worker.TryGetComp<CompInventory>()?.UpdateInventory();
            if(name=="RK_Weapon_BFR")Toggle(gun,shot);
            int Count()=>user.HasMagazine?user.CurMagCount:worker.inventory.innerContainer.TotalStackCountOfDef(rounds.def);
            var origin=turret?.Position??worker.Position;
            // На случайной карте прежняя единственная точка могла оказаться за скалой.
            // В 1.7 CE ссылается на прежнюю сборку Unity для выходного Vector3.
            var line=AccessTools.GetDeclaredMethods(typeof(Verb_LaunchProjectileCE))
                .Single(x=>x.Name=="TryFindCEShootLineFromTo" && x.GetParameters().Length==4);
            var target=CellRect.CenteredOn(origin,turret==null?10:35).EdgeCells
                .Where(c=>c.InBounds(Map)&&c.Standable(Map)&&!c.Roofed(Map))
                .OrderBy(c=>c.DistanceToSquared(origin))
                .First(c=>(bool)line.Invoke(shot,new object[]{origin,new LocalTargetInfo(c),null,null}));
            var before=Count();
            var expected=shot.Projectile;
            var prior=Map.listerThings.AllThings.OfType<ProjectileCE>().ToHashSet();
            AccessTools.Field(typeof(Verb),"currentTarget").SetValue(shot,new LocalTargetInfo(target));
            var cast=shot.TryCastShot();
            var fired=Map.listerThings.AllThings.OfType<ProjectileCE>().Except(prior).ToList();
            Check(cast && before>Count() && fired.Any(p=>p.def==expected),
                "shot "+name+" "+user.CurAmmoSet.defName+" "+rounds.def.defName+" line="+origin+"->"+target+" batch="+supplied+" rounds="+before+" -> "+Count()+" expected="+expected+" actual="+Names(fired.Select(p=>p.def)));
            foreach(var p in fired.Where(p=>p.Spawned))p.Destroy();
        }finally{
            if(turret!=null && turret.Spawned)turret.Destroy(DestroyMode.Vanish);
        }
    }
    static Pawn Gunner()
    {
        for(int i=0;i<16;i++){
            var request=new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,mustBeCapableOfViolence:true);
            var p=PawnGenerator.GeneratePawn(request);
            if(VehicleRoleHandler.CanOperateRole(p,HandlingType.Turret))return p;
            GenSpawn.Spawn(p,Spot(),Map);
        }
        throw new InvalidOperationException("No eligible gunner");
    }
    static void Vehicle(string model,string recipe)
    {
        Stage(model=="VVE_Bulldog"?"HSKV_MainBattleTank":"Mortars");
        if(model=="VVE_Roadkill")Unlock(Project("HSKV_ArmoredVehicles2"));
        Check(Thing(model+"_Blueprint").IsResearchFinished,"vehicle blueprint "+model);
        var shell=Produce(recipe,"TableHeavyAmmunition");
        var tank=VehicleSpawner.GenerateVehicle((VehicleDef)Thing(model),Faction.OfPlayer);
        // CenteredOn принимает радиус. Для корпуса 3×5 хватает площадки 5×5.
        GenSpawn.Spawn(tank,Spot(2),Map,Rot4.North);
        try{
            var turret=tank.CompVehicleTurrets.Turrets.First();
            for(int i=0;i<8 && !turret.IsManned;i++){
                var crew=Gunner();
                if(!tank.TryAddPawn(crew)){GenSpawn.Spawn(crew,Spot(),Map);break;}
                tank.CompVehicleTurrets.RecacheTurretPermissions();
            }
            Log("vehicle "+model+" crew="+tank.AllPawnsAboard.Count+" manned="+turret.IsManned+" cost="+turret.def.chargePerAmmoCount);
            Require(turret.IsManned,"unmanned "+model);
            Require(turret.ContainsAmmoDefOrShell(shell.def),"VCEO rejected "+shell.def);
            Require(tank.inventory.innerContainer.TryAdd(shell),"tank inventory");
            turret.Reload(shell.def,true);
            var before=turret.shellCount;
            Require(before>0 && turret.loadedAmmo==shell.def,"unloaded "+model+" "+turret.loadedAmmo);
            var find=AccessTools.Method(turret.GetType(),"TryFindShootLineFromTo");
            var target=GenRadial.RadialCellsAround(tank.Position,35,false)
                .Where(c=>c.InBounds(Map)&&c.Standable(Map)&&!c.Roofed(Map))
                .Where(c=>c.DistanceToSquared(tank.Position)>=100)
                .OrderBy(c=>Math.Abs(c.DistanceToSquared(tank.Position)-900))
                .First(c=>GenSight.LineOfSight(tank.Position,c,Map,true) &&
                    (bool)find.Invoke(turret,new object[]{tank.Position,new LocalTargetInfo(c),null}));
            turret.SetTarget(new LocalTargetInfo(target));
            var prior=Map.listerThings.AllThings.OfType<ProjectileCE>().ToHashSet();
            turret.FireTurret();
            var launched=Map.listerThings.AllThings.OfType<ProjectileCE>().Except(prior).ToList();
            var expected=shell.def.defName.Replace("Ammo_","Bullet_");
            Check(before>turret.shellCount && launched.Any(p=>p.def.defName==expected),"VCEO "+model+" "+turret.def.defName+" "+shell.def.defName+" line="+tank.Position+"->"+target+" "+before+" -> "+turret.shellCount+" "+Names(launched.Select(x=>x.def)));
            foreach(var p in launched.Where(p=>p.Spawned))p.Destroy();
        }finally{tank.Destroy(DestroyMode.Vanish);}
    }
    static partial void Exercise()
    {
        var enabled=CombatExtended.Controller.settings.EnableAmmoSystem;
        if(Mode=="reload"){
            Check(Project("Rifles_C3").IsFinished && !Project("Sniper_rifles_C1").IsFinished && !Project("Bow_B2").IsFinished,"reload rifle path");
            Check(Map.listerThings.ThingsOfDef(Thing("Ammo_762x51mmNATO_FMJ")).Sum(x=>x.stackCount)>=120,"reload rifle ammunition");
            return;
        }
        worker=Gunner();
        GenSpawn.Spawn(worker,Spot(),Map);
        worker.skills.GetSkill(SkillDefOf.Crafting).Level=20;
        worker.skills.GetSkill(SkillDefOf.Shooting).Level=20;
        Check(enabled==(Mode!="off"),"CE enabled="+enabled);
        Stage("VVE_BasicVehicles");
        Check(!Project("Machining").IsFinished && !Project("Range_C2").IsFinished && Thing("VVE_GarageBench").IsResearchFinished,"garage without weapons");
        Stage("HSKV_VehicleWeapons");
        Test("mount",()=>Produce("HSKV_Make_Mount_MG","AdvWeaponCraftingWorkTable"));
        Stage("HSKV_TankGuns");
        Test("tank",()=>Produce("HSKV_Make_Mount_TankGun","HeavyArmsBench"));
        foreach(var (mount,project,bench) in new[]{
            ("Rockets","Rockets_C1","AdvWeaponCraftingWorkTable"),
            ("Autocannon","Heavy_turrets_C3","HeavyArmsBench"),
            ("Mortar","Mortars","HeavyArmsBench")
        })Test(mount,()=>{
            Stage("HSKV_VehicleWeapons",project);
            Produce("HSKV_Make_Mount_"+mount,bench);
        });
        if(!enabled){
            var gun=Make(Thing("Gun_SCAR_H"));
            Check(!gun.TryGetComp<CompAmmoUser>().UseAmmo,"CE free shot mode");
            Check(!Thing("AmmoBench").AllRecipes.Contains(Recipe("MakeAmmo_762x51mmNATO_FMJ")),"CE FMJ hidden");
            return;
        }
        foreach(var (project,bench) in new[]{("Craft_B1","FabricationBench"),("Machining","AmmoBench")})
        Test(bench,()=>{
            Stage(project);
            var b=(Building_WorkTable)Make(Thing(bench));
            b.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(b,Spot(),Map,Rot4.North);
            try{
                var power=b.TryGetComp<CompPowerTrader>();
                var speed=b.def.building.unpoweredWorkTableWorkSpeedFactor;
                Check(b.def.IsResearchFinished && power!=null && !power.PowerOn && speed>0 && b.CurrentlyUsableForBills(),
                    "manual "+bench+" speed="+speed+" powered="+power?.PowerOn);
            }finally{b.Destroy(DestroyMode.Vanish);}
        });
        Test("bows",()=>{
            Stage("Food_00","Food_0","Craft_0","HSK_BasicWeapons");
            Produce("MakeAmmo_Arrow_Stone","CraftingSpot");
            Produce("Make_blowgun","CraftingSpot",true);
            Stage("Bow_A1");
            Produce("Make_blowgun","CraftingSpot");
            Produce("MakeAmmo_Dart","CraftingSpot");
            Stage("Bow_B2");
            Check(!Project("GunPowderTech").IsFinished,"crossbows independent");
            foreach(var pair in new[]{("Arbalest","Light"),("Crossbow","Metallic")}){
                var bow=Produce("Make_"+pair.Item1,"HSK_BowyerTable");
                var bolt=Produce("MakeAmmo_Bolt_"+pair.Item2,"HSK_BowyerTable");
                var set=bow.TryGetComp<CompAmmoUser>().CurAmmoSet;
                Check(set.ammoTypes.Any(a=>a.ammo==bolt.def),"bolt "+pair.Item1+" "+set.defName+" "+bolt.def);
            }
        });
        foreach(var (name,bench,old) in new[]{
            ("MakeStickBomb","CraftingSpot","RecurveBow"),("MakeMolotov","CraftingSpot","Bow_B2"),
            ("MakeAmmo_Arrow_Explosive","HSK_BowyerTable","RecurveBow"),("MakeAmmo_Bolt_Explosive","HSK_BowyerTable","Bow_B2"),
            ("MakeAmmo_BalistaBolt_Explosive","CraftingSpot","Ballista_B1"),("MakeAmmo_ExplosiveBall","CraftingSpot","Ballista_B1")
        })Test(name,()=>{
            Stage(old);
            Produce(name,bench,true);
            if(name=="MakeMolotov"){
                Stage("BiofuelRefining");
                Produce(name,bench,true);
                Stage("Glass_B1");
                Produce(name,bench,true);
                Unlock(Project("BiofuelRefining"));
            }else{
                Stage("Grenade_C1");
                if(name!="MakeStickBomb"){
                    Produce(name,bench,true);
                    Unlock(Project(old));
                }
            }
            Produce(name,bench);
        });
        Test("powder",()=>{
            Stage("GunPowderTech");
            Check(Project("Stonecutting").IsFinished,"gunpowder includes stonecutting");
            Produce("MakeSulfur_medieval","TableStonecutter");
            Produce("MakePowder_medieval","TableStonecutter");
            Check(Recipe("MakePowder_medieval").AllRecipeUsers.Any(b=>b.defName=="StampMill"),"stamp mill");
            Check(!Recipe("CastAmmo_69Musket_Lead").AvailableNow,"no early casting");
            Stage("Muskets_B1","Metallurgy_B4");
            Produce("CastAmmo_69Musket_Lead","Foundry");
        });
        Test("before unlock",()=>{
            foreach(var (prior,weapon,ammo,component) in new[]{
                ("GunPowderTech","BuildGun_Charleville","69Musket_Lead",""),
                ("Muskets_B2","BuildGun_SharpsCarbine","5070Govt",""),
                ("Muskets_B2","BuildGun_Winchester","44Rimfire",""),
                ("Machining","BuildVektorCP","9x19mmPara_FMJ","Pistol"),
                ("Machining","BuildHandGun","45ACP_FMJ","Pistol"),
                ("Rifles_C1","BuildPumpShotgun","12Gauge_Buck","Shotgun")
            }){
                Stage(prior);
                Check(!Recipe(weapon).AvailableNow && !Recipe("MakeAmmo_"+ammo).AvailableNow &&
                    (component=="" || !Recipe("MakeCartridgeCase_"+component).AvailableNow),"before "+weapon+" "+ammo+" "+component);
            }
        });
        Test("iron",()=>{
            Stage("Muskets_B2");
            Check(Project("Metallurgy_B2").IsFinished&&!Project("Bow_B2").IsFinished,"rifled muskets and iron");
            Produce("MakeAmmo_MinieBall","FabricationBench");
        });
        foreach(var (project,gun,station,cartridge,casing) in new[]{
            ("Muskets_B1","BuildGun_Charleville","FabricationBench","69Musket_Lead",""),
            ("Muskets_B3","BuildGun_SharpsCarbine","FabricationBench","5070Govt",""),
            ("Muskets_B3","BuildGun_Winchester","FabricationBench","44Rimfire",""),
            ("Gunsmithing","BuildVektorCP","WeaponCraftingWorkTable","9x19mmPara_FMJ","Pistol"),
            ("Gunsmithing","BuildHandGun","WeaponCraftingWorkTable","45ACP_FMJ","Pistol"),
            ("GasOperation","BuildPumpShotgun","WeaponCraftingWorkTable","12Gauge_Buck","Shotgun"),
            ("Rifles_C3","BuildSCAR_H","AdvWeaponCraftingWorkTable","762x51mmNATO_FMJ","Sniper"),
            ("RBFieldWeapon","Make_RB_F_HG","RB_MoonTableMachining","45ACP_FMJ","Pistol"),
            ("Kiiro_TRGun","Make_Kiiro_TRWeapon_SMG","WeaponCraftingWorkTable","45ACP_FMJ","Pistol"),
            ("Rifles_C1","Make_RK_Rifle","WeaponCraftingWorkTable","303British_FMJ","Rifle"),
            ("GasOperation","Make_RK_Weapon_SawedOff","WeaponCraftingWorkTable","12Gauge_Buck","Shotgun"),
            ("PrecisionRifling","Make_RK_Weapon_BFR","AdvWeaponCraftingWorkTable","50BMG_FMJ","Heavy"),
            ("Grenade_launchers_C1","BuildMilkorGrenadeLauncher","AdvWeaponCraftingWorkTable","40x46mmGrenade_HE","heavy"),
            ("Grenade_C1","BuildM79GL","WeaponCraftingWorkTable","40x46mmGrenade_HE","heavy")
        })Test(gun,()=>{
            Stage(project);
            if(gun=="Make_Kiiro_TRWeapon_SMG"){Unlock(Project("BlowbackOperation"));Unlock(Project("SMG_C2"));}
            if(gun=="Make_RB_F_HG")Unlock(Project("Pistols_C2"));
            if(gun=="Make_RK_Weapon_BFR")Unlock(Project("Oil_Industry_C5"));
            if(gun=="BuildM79GL")Unlock(Project("Range_C2"));
            if(casing!="" && casing!="heavy")Produce("MakeCartridgeCase_"+casing,"AmmoBench");
            var weapon=Produce(gun,station);
            var rounds=Produce("MakeAmmo_"+cartridge,casing==""?"FabricationBench":casing=="heavy"?"TableHeavyAmmunition":"AmmoBench");
            Shoot(weapon.def.defName,rounds,weapon);
        });
        Test("rifles",()=>{
            Stage("Machining");
            Check(!Recipe("MakeAmmo_762x51mmNATO_FMJ").AvailableNow&&!Recipe("MakeCartridgeCase_Sniper").AvailableNow,"FMJ closed");
            Stage("Rifles_C1");
            foreach(var name in new[]{"MakeCartridgeCase_Rifle","MakeCartridgeCase_Sniper","MakeAmmo_556x45mmNATO_FMJ","MakeAmmo_762x39mmSoviet_FMJ","MakeAmmo_303British_FMJ","MakeAmmo_762x51mmNATO_FMJ","MakeAmmo_762x51mmNATO_AP","MakeAmmo_762x51mmNATO_HP"})Produce(name,"AmmoBench");
            Stage("Rifles_C3");
            Check(!Project("Bow_B2").IsFinished&&!Project("Sniper_rifles_C1").IsFinished&&!Recipe("MakeSniper_Component").AvailableNow&&!Recipe("BuildSniperRifle").AvailableNow&&!Recipe("MakeAmmo_556x45mmNATO_SSAAP").AvailableNow,"SCAR-H without optics, SSAAP, crossbows");
        });
        foreach(var (project,name,ammo) in new[]{
            ("Grenade_launchers_C2","Turret_AGSThirty","MakeAmmo_30x29mmGrenade_HE"),
            ("Mortars","Turret_Mortar","MakeShell_HighExplosive"),
            ("Mortars","Turret_Flak","MakeAmmo_90mmCannonShell_HE"),
            ("Artillery_C2","Turret_Cannon","MakeAmmo_120mmCannonShell_HE"),
            ("Artillery_C2","HowitzerTurretGun","MakeAmmo_155mmHowitzerShell_HE")
        })Test(name,()=>{
            Stage(project);
            Shoot(name,Produce(ammo,"TableHeavyAmmunition"));
        });
        Test("VCEO Bulldog",()=>Vehicle("VVE_Bulldog","MakeAmmo_120mmCannonShell_HE"));
        Test("VCEO Roadkill",()=>Vehicle("VVE_Roadkill","MakeAmmo_90mmCannonShell_HE"));
        Stage("HSKV_MainBattleTank");
        foreach(var b in new[]{"TableHeavyAmmunition","AdvWeaponCraftingWorkTable"})Test("APS "+b,()=>Produce("VCEO_MakeAPSCharge",b));
        foreach(var (project,name) in new[]{
            ("Bow_Archotech","Bow_Archotech"),("SMG_Archotech","Gun_ArchotechSMG"),
            ("Melee_Archotech","MeleeWeapon_Archotech1H"),("Melee_Archotech","MeleeWeapon_Archotech2H"),
            ("Melee_D1","MeleeWeapon_PoweredShortsword"),("Melee_D1","MeleeWeapon_WraithBlade")
        })Test(name,()=>{
            Stage(project);
            Produce("Make_"+name,"MechWeaponCraftingWorkTable",true);
            Unlock(Project("ChargedShot"));
            Produce("Make_"+name,"MechWeaponCraftingWorkTable");
        });
        foreach(var crate in new[]{"BuildSentryBlasterTurret_Crate","BuildLaserTurret_Crate"})Test(crate,()=>{
            Stage("Autoturrets_E1");
            Produce(crate,"HeavyArmsBench",true);
            Unlock(Project("Turrets_31"));
            Produce(crate,"HeavyArmsBench");
        });
        Stage("Rifles_C3");
        var stock=Produce("MakeAmmo_762x51mmNATO_FMJ","AmmoBench");
        GenPlace.TryPlaceThing(stock,worker.Position,Map,ThingPlaceMode.Near);
        GameDataSaveLoader.SaveGame("Combat");
        reloadPending=true;
    }
}
