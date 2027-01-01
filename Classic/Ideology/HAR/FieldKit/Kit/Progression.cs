using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Globalization;
using Verse;
using RimWorld;
using RimWorld.Planet;

namespace HskWorkshop;

// Apply only to local or Kiiro definitions. Every assignment is safe on the XML
// cache produced by the previous FieldKit or by this build.
internal sealed class Progression {
    readonly Func<string,string,XmlNode> at;
    readonly XmlDocument doc;
    readonly Dictionary<string,XmlNode> index;
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    internal Progression(XmlDocument doc,Dictionary<string,XmlNode> index,Func<string,string,XmlNode> at){
        this.doc=doc; this.index=index; this.at=at;
    }
    XmlNode T(string n)=>at("Kiiro_"+n,"ThingDef")??throw new InvalidOperationException("Missing item "+n);
    XmlNode R(string n)=>at(n,"RecipeDef")??throw new InvalidOperationException("Missing recipe "+n);
    static XmlElement Field(XmlNode n,string field)=>n[field]??(XmlElement)n.AppendChild(n.OwnerDocument.CreateElement(field));
    static void Set(XmlNode n,string field,object value)=>Field(n,field).InnerText=Convert.ToString(value,Inv);
    static void Delete(XmlNode n,string field){if(n[field]!=null)n.RemoveChild(n[field]);}
    static void Stat(XmlNode n,string key,object value)=>Set(Field(n,"statBases"),key,value);
    static string[] Words(string v)=>v.Split(' ',StringSplitOptions.RemoveEmptyEntries);
    static void List(XmlNode node,string field,string ids){
        var target=Field(node,field);target.RemoveAll();
        foreach(string value in Words(ids).Distinct())target.AppendChild(node.OwnerDocument.CreateElement("li")).InnerText=value;
    }
    static string Old(XmlNode n,string field)=>string.Join(" ",n.SelectNodes(field+"/li").Cast<XmlNode>().Select(i=>i.InnerText));
    static void Append(XmlNode n,string field,string ids)=>List(n,field,Old(n,field)+" "+ids);
    static void Gate(XmlNode n,string more){
        var ids=Old(n,"researchPrerequisites")+" "+n["researchPrerequisite"]?.InnerText+" "+more;
        Delete(n,"researchPrerequisite");Delete(n,"researchPrerequisites");
        var names=Words(ids).Distinct().ToArray();
        if(names.Length==1)Set(n,"researchPrerequisite",names[0]);
        else if(names.Length>1)List(n,"researchPrerequisites",string.Join(" ",names));
    }
    static void Costs(XmlNode n,string items){
        var costs=Field(n,"costList");costs.RemoveAll();
        foreach(var item in Words(items)){
            var a=item.Split('*');Set(costs,a[0],a.Length==1?"1":a[1]);
        }
    }
    static void Skill(XmlNode maker,int required,string skill="Crafting"){
        if(required<=0)return;
        var list=Field(maker,"skillRequirements");
        var value=int.TryParse(list[skill]?.InnerText,out int min)?min:0;
        Set(list,skill,Math.Max(value,required));
        if(maker["workSkill"]==null)Set(maker,"workSkill",skill);
    }
    static void Restricted(XmlNode n){
        if(n["tradeability"]?.InnerText!="None")Set(n,"tradeability","Sellable");
        Set(n,"genericMarketSellable","false");
        Set(n,"smeltable","false");Delete(n,"smeltProducts");
    }
    void Project(string id,int cost,string needs,int desk,int x,int y){
        var n=at("Kiiro_"+id,"ResearchProjectDef");
        if(n==null)throw new InvalidOperationException("Kiiro research missing "+id);
        List(n,"prerequisites",needs);Delete(n,"hiddenPrerequisites");
        Set(n,"baseCost",cost);
        Set(n,"requiredResearchBuilding",new[]{"PrimitiveResearchBench","SimpleResearchBench","HiTechResearchBench"}[desk]);
        Set(n,"tab","Kiiro_ResearchTab");
        Set(n,"researchViewX",x);Set(n,"researchViewY",y*.72);
    }
    void Research(){
        Project("Apparel_I",220,"Apparel_B1",1,0,0);
        Project("Apparel_II",350,"Kiiro_Apparel_I ComplexClothing",1,1,0);
        Project("Apparel_III",460,"Kiiro_Apparel_II Apparel_B3",1,2,0);
        Project("Apparel_Maid",400,"Kiiro_Apparel_II Apparel_B3",1,2,1);
        Project("Apparel_CosSuit",300,"Kiiro_Apparel_II",1,2,2);
        Project("Apparel_IV",950,"Kiiro_Apparel_III Kiiro_Process Armor_C1 Apparel_C2",2,4,0);
        Project("Food",160,"Food_B1",1,0,1);
        Project("Smithing",320,"Smithing Steel_B1",1,0,3);
        Project("BaseMedievalWeapon",240,"Kiiro_Smithing RecurveBow",1,1,3);
        Project("ImprovedMedievalWeapon",420,"Kiiro_BaseMedievalWeapon Greatbow",1,2,3);
        Project("ConcealedWeapon",360,"Kiiro_BaseMedievalWeapon",1,2,4);
        Project("Process",420,"Kiiro_Smithing Steel_B2",1,1,2);
        Project("Amamech",560,"Kiiro_Process Kiiro_ImprovedMedievalWeapon Bow_B2",1,3,2);
        Project("EnvenomTech",480,"Kiiro_BaseMedievalWeapon Kiiro_MixedMedicineHerbal Kiiro_NepetalactoneExtract",1,3,5);
        Project("Machining",640,"Kiiro_Process Machining",1,3,3);
        Project("Grenades",620,"Kiiro_Machining Grenade_C2",1,4,2);
        Project("AutoLauncher",1200,"Kiiro_Grenades Kiiro_Amamech Grenade_launchers_C1 Range_C2",2,5,2);
        Project("TRGun",740,"Kiiro_Machining Rifles_C1",1,4,3);
        Project("PrototypeGun",1400,"Kiiro_TRGun Rifles_C2 Components_D1",2,5,3);
        Project("SchizonepetaPlanting",180,"Medical_Plants_A1",0,0,5);
        Project("NepetalactoneExtract",560,"Kiiro_SchizonepetaPlanting Chemistry_C2",1,1,5);
        Project("MixedMedicineHerbal",380,"Kiiro_SchizonepetaPlanting Medicine_B1",1,1,6);
        Project("PaperMaking",220,"Craft_B1",1,0,7);
        Project("PaperFolding",220,"Kiiro_PaperMaking",1,1,7);
        Project("BookWriting",480,"Kiiro_PaperMaking ComplexFurniture",1,1,8);
    }
    void Bench(string id,string needs,string materials,int stuff,int work,int level,int watts=0){
        var n=T(id);
        List(n,"researchPrerequisites",needs);
        Costs(n,materials);if(stuff>0)Set(n,"costStuffCount",stuff);
        Stat(n,"WorkToBuild",work);Set(n,"constructionSkillPrerequisite",level);
        if(watts>0)foreach(XmlNode power in n.SelectNodes("comps/li/basePowerConsumption"))power.InnerText=watts.ToString();
    }
    void Buildings(){
        Bench("HandleTailoringBench","Kiiro_Apparel_I","ComponentMedieval*10 Mechanism*5",115,2400,6);
        Bench("TailoringBench","Kiiro_Apparel_II Fabrication Electricity","ComponentIndustrial*15 Electronics*4 Mechanism*5",140,5950,8,300);
        Bench("FueledSmithy","Kiiro_Smithing","ComponentMedieval*12 Mechanism*8 Steel*24",150,2650,6);
        var forge=T("FueledSmithy");
        List(forge,"stuffCategories","RuggedMetallic Bricks Stony");
        var fuel=forge.SelectSingleNode("comps/li[@Class='CompProperties_Refuelable']");
        List(Field(fuel,"fuelFilter"),"thingDefs","Charcoal Coal");
        Set(fuel,"fuelCapacity",30);Set(fuel,"fuelConsumptionRate",30);
        Set(fuel,"consumeFuelOnlyWhenUsed","true");
        Bench("ElectricSmithy","Kiiro_Smithing Metals_C1 Electricity","ComponentIndustrial*12 ElectronicComponents*5 Mechanism*5",150,3900,11,800);
        List(T("ElectricSmithy"),"stuffCategories","RuggedMetallic");
        Bench("MachiningBench","Kiiro_Machining Electricity","Steel*145 ComponentIndustrial*15 ElectronicComponents*6 Mechanism*8",0,4700,9,600);
        Bench("PaperMakingBench","Kiiro_PaperMaking","ComponentMedieval*6 Mechanism*2",100,2250,4);
        Bench("PaperArtBench","Kiiro_PaperFolding","ComponentMedieval*4",65,1700,3);
        Bench("CatmintCenser","Kiiro_NepetalactoneExtract","Steel*20 Kiiro_Nepetalactone*8 Glass*4",60,2200,5);
        var hmg=at("KiiroTurret_PT_HMG","ThingDef");
        List(hmg,"researchPrerequisites","Kiiro_PrototypeGun Heavy_turrets_C2 Range_C2");
        Costs(hmg,"MGTurret_Crate Steel*110 Plasteel*24 Mechanism*6 ComponentIndustrial*10 Electronics*3 Kiiro_PT_HMGAmmo");
        Stat(hmg,"WorkToBuild",13200);Set(hmg,"constructionSkillPrerequisite",14);
    }
    void Make(string id,int work,int level,string gates="",string stations="",string costs=null,int price=0,double mass=0,bool guarded=false,string skill="Crafting"){
        var n=T(id);
        var maker=n["recipeMaker"]??throw new InvalidOperationException("No maker for "+id);
        if(work>0)Stat(n,"WorkToMake",work);
        if(price>0)Stat(n,"MarketValue",price);
        if(mass>0){
            Stat(n,"Mass",mass);
            if(n["apparel"]!=null){
                Stat(n,"Bulk",Math.Round(mass*1.6,2));Stat(n,"WornBulk",Math.Round(mass*.55,2));
            }
        }
        if(costs!=null)Costs(n,costs);
        if(gates.Length>0)Gate(maker,gates);
        if(stations.Length>0)Append(maker,"recipeUsers",stations);
        Skill(maker,level,skill);
        if(guarded)Restricted(n);
    }
    void Armory(){
        var shell=at("Shell_Flare","ThingDef");
        if(shell!=null){
            var maker=Field(shell,"recipeMaker");
            Skill(maker,7);Gate(maker,"Pistols_C2");Append(maker,"recipeUsers","TableHeavyAmmunition");Restricted(shell);
        }
        const string bows="HSK_BowyerTable";
        const string early="WeaponCraftingWorkTable AdvWeaponCraftingWorkTable";
        const string late="AdvWeaponCraftingWorkTable";
        const string forge="FueledSmithy ElectricSmithy";
        const string explosives="TableHeavyAmmunition";
        Make("HunterBow",4400,2,"Bow_A1",bows,"WoodLog*54 ComponentMedieval*2",124,1.8);
        Make("RecurveBow",5400,4,"RecurveBow",bows,"WoodLog*55 ComponentMedieval*4",149,2.1);
        Make("LongBow",6200,5,"Greatbow",bows,"WoodLog*62 ComponentMedieval*6",186,2.9);
        Make("CrossBow",8000,6,"Greatbow",bows,"WoodLog*50 Steel*12 ComponentMedieval*8 ComponentIndustrial*2",305,3.3);
        Make("RepeatingCrossbow",13200,8,"Bow_B2 Kiiro_Process",bows,"WoodLog*60 Steel*16 ComponentMedieval*8 ComponentIndustrial*4 Mechanism",595,4.1);
        Make("BlowGun",3700,5,"Bow_A1",bows,"WoodLog*32 Steel*4 ComponentMedieval*2",132,.9);
        foreach(var id in new[]{"Spear","DaggerAxe","LongHandledBlade","TwoHandSword"}){
            var n=T(id);Set(Field(n,"costList"),"ComponentMedieval",id=="TwoHandSword"?6:4);
            Make(id,id=="Spear"?6400:id=="TwoHandSword"?10400:8150,id=="TwoHandSword"?7:5,"Smithing",forge);
        }
        foreach(var (id,refId,work,level,units) in new[]{
            ("Pickaxe","Tool_Mining_Pickaxe",7800,5,38),("Axe","Tool_Woodcutting_Handaxe",7600,5,32),
            ("Hoe","Tool_Hoe",5600,4,30),("Hammer","Tool_Building_Hammer",3100,4,24),
            ("KitchenKnife","MeleeWeapon_Cleaver",4900,5,19),("Slice","Tool_ChefKnife",5250,6,16)}){
            bool knife=id is "KitchenKnife" or "Slice";
            Make(id,work,level,knife?"Smithing LongBlades":"Smithing",forge,
                knife?"WoodLog*4 ComponentMedieval*3":"WoodLog*14 ComponentMedieval*3");
            var item=T(id);Set(item,"costStuffCount",units);
            var template=at(refId,"ThingDef");
            var properties=template.SelectSingleNode("modExtensions/li[@Class='SurvivalToolsLite.SurvivalToolProperties']");
            var extensions=Field(item,"modExtensions");
            if(extensions.SelectSingleNode("li[@Class='SurvivalToolsLite.SurvivalToolProperties']")==null)
                extensions.AppendChild(doc.ImportNode(properties,true));
            Set(item,"thingClass","SurvivalToolsLite.SurvivalTool");
            Stat(item,"ToolEffectivenessFactor",id=="Hammer"?1.04:id=="Pickaxe"?1.03:1);
            // Work factors are now selected by the HSK job, never granted twice.
            Delete(item,"equippedStatOffsets");
            if(id=="Slice")Set(Field(item,"equippedStatOffsets"),"FoodPoisonChance",-.015);
            if(id=="Hoe")Set(Field(item,"equippedStatOffsets"),"PlantHarvestYield",.025);
        }
        Make("ThrowingKnife",820,4,"",forge,"Steel*4",17,.25,true);
        Make("ThrowingCrossKnives",1000,4,"",forge,"Steel*5",20,.28,true);
        Make("Apparel_ThrowingKnives",2100,5,"",forge,"Kiiro_ThrowingKnife*4 Cloth*12 ComponentMedieval*2",122,1.1,true);
        Make("Apparel_ThrowingCrossKnives",2400,5,"",forge,"Kiiro_ThrowingCrossKnives*4 Cloth*12 ComponentMedieval*2",136,1.2,true);
        Make("Apparel_DorsalCrossbow",10600,7,"",bows,"Steel*26 WoodLog*44 ComponentMedieval*8 ComponentIndustrial*3 Mechanism Ammo_Bolt_Metallic*5",560,3.8,true);
        Make("Apparel_ChainAttacker",13400,8,"Bow_B2",bows,"Steel*32 Cloth*30 ComponentIndustrial*5 Mechanism*2 Ammo_Bolt_Metallic*7",825,4.2,true);
        Make("TRWeapon_Rifle",13700,8,"",early,"Rifle_Component Weapon_Parts ComponentIndustrial*6 Steel*22 WoodLog*16",790,4.2,true);
        Make("TRWeapon_RifleII",16200,9,"",early,"Rifle_Component Weapon_Parts*2 ComponentIndustrial*6 Steel*22 WoodLog*14 Glass*2",920,4.45,true);
        Make("TRWeapon_ShotGun",14800,8,"GasOperation",early,"Shotgun_Component Weapon_Parts*2 ComponentIndustrial*5 Steel*18 WoodLog*15",810,3.6,true);
        Make("TRWeapon_SMG",14900,9,"BlowbackOperation",early,"SMG_Component Weapon_Parts*2 ComponentIndustrial*6 Steel*18 WoodLog*10",850,3.3,true);
        Make("TRWeapon_LMG",20500,14,"HeavyTurrets",late,"Heavy_Component Weapon_Parts*5 ComponentIndustrial*7 Steel*24 WoodLog*18",1910,8.2,true);
        Make("PTWeapon_SMG",18900,11,"BlowbackOperation",late,"SMG_Component Weapon_Parts*3 ComponentIndustrial*7 Steel*15 Plastic*12 ComponentAdvanced*2",1280,2.8,true);
        Make("PTWeapon_PrecisionRifle",23400,13,"",late,"AdvRifle_Component Weapon_Parts*5 ComponentIndustrial*6 Plasteel*12 Glass*4 ComponentAdvanced*2",1980,4.2,true);
        Make("PTWeapon_SniperRifle",28800,15,"",late,"Sniper_Component Weapon_Parts*9 ComponentIndustrial*9 Plastic*18 Plasteel*18 Glass*6 ComponentAdvanced*3",2550,6.8,true);
        Make("PTWeapon_LMG",26500,14,"HeavyTurrets",late,"Heavy_Component Weapon_Parts*7 ComponentIndustrial*9 Plasteel*22 Plastic*15 ComponentAdvanced*3",2650,8.5,true);
        Make("PTWeapon_GrenadeLauncher",25200,14,"HeavyTurrets Range_C2",late,"Heavy_Component Weapon_Parts*7 ComponentIndustrial*7 Steel*28 Plastic*22 ComponentAdvanced*2",2580,4.5,true);
        Make("Apparel_PT_RPG",27100,14,"Rockets_C1 Range_C2",late,"Launcher_Component Weapon_Parts*7 Steel*32 Plasteel*18 ComponentIndustrial*8 Plastic*25 Ammo_RPG7Grenade_Frag*2",3100,7.5,true);
        Make("GrenadeFrag",1050,7,"Grenade_C2",explosives,"Steel*6 FSX*2 ComponentIndustrial",86,.62,true);
        Make("GrenadeSmoke",1350,9,"Grenade_C2",explosives,"Steel*8 Plastic*2 ComponentIndustrial",90,.54,true);
        Make("GrenadeFlash",1380,9,"Grenade_C2",explosives,"Steel*5 Powder*2 ComponentIndustrial",112,.33,true);
        foreach(string variant in new[]{"Frag","Smoke","Flash"})
            Make("Apparel_Grenade"+variant,2600,8,"Grenade_C2",explosives,"Kiiro_Grenade"+variant+"*3 Cloth*16 ComponentMedieval*2",variant=="Frag"?320:variant=="Smoke"?340:395,2.1,true);
        Make("AutoCrossBowPack",14300,9,"Greatbow",bows,"WoodLog*65 Steel*22 ComponentIndustrial*4 Mechanism*2 Ammo_Bolt_Metallic*12",860,6,true);
        Make("AutoCrossBowIIPack",18400,10,"Bow_B2",bows,"WoodLog*75 Steel*26 ComponentIndustrial*6 Mechanism*3 Ammo_Bolt_Metallic*18",1190,7.5,true);
        foreach(var (id,round) in new[]{("EMP","EMP"),("Smoke","Smoke"),("HE_FRAG","HE")}){
            bool emp=id=="EMP";
            Make("Auto"+id+"LauncherPack",emp?26500:22300,emp?14:13,emp?"Grenade_launchers_C2 MicroelectronicsBasics HeavyTurrets":"Range_C2 HeavyTurrets Grenade_launchers_C2",late,
                "Steel*45 Heavy_Component Weapon_Parts*4 ComponentIndustrial*8 Mechanism*3 ElectronicComponents*4 Ammo_40x46mmGrenade_"+round+"*6",emp?3150:3000,9.5,true);
        }
        Make("PT_HMGAmmo",1800,8,"Range_C2","AmmoBench","Steel*12 Ammo_50BMG_FMJ*100",390,14,true);
        Make("PhantomDagger",21400,16,"Melee_C2",late,"Plasteel*20 ComponentAdvanced*2 Weapon_Parts*3",1960,1.5,true);
        Make("Claw",23600,13,"Melee_C2",late,"Plasteel*26 ComponentAdvanced*2 Weapon_Parts*4",2020,2.2,true);
        foreach(string id in Words("TRWeapon_Rifle TRWeapon_RifleII TRWeapon_SMG TRWeapon_ShotGun TRWeapon_LMG PTWeapon_SMG PTWeapon_LMG PTWeapon_SniperRifle PTWeapon_PrecisionRifle PTWeapon_GrenadeLauncher Claw PhantomDagger ValorSabre")){
            var n=T(id);
            if(n.SelectSingleNode("comps/li[@Class='CompProperties_Biocodable' or compClass='CompBiocodable']")==null){
                var c=doc.CreateElement("li");c.SetAttribute("Class","CompProperties_Biocodable");Field(n,"comps").AppendChild(c);
            }
        }
        foreach(var (id,budget) in new[]{("Guerrilla","790~1550"),("WoundedSoldier","790~1350"),("GuerrillaMedic","790~1550"),("GuerrillaGrenadier","90~280"),("GuerrillaCaptain","900~2200"),("SCS","1750~3200"),("SCSSmokeMaker","2800~3900"),("SCSSniper","2800~4100")}){
            Set(at("Kiiro_"+id,"PawnKindDef"),"weaponMoney",budget);
        }
        foreach(var id in Words("SCS SCSSmokeMaker SCSSniper SCSAssassin Valor"))
            Set(at("Kiiro_"+id,"PawnKindDef"),"biocodeWeaponChance","1");
    }
    void Outfit(){
        const string electronics="TableElectronics";
        foreach(string key in index.Keys.Where(x=>x.StartsWith("ThingDef.Kiiro_")||x.StartsWith("ThingDef.KiiroKid_"))){
            var n=at(key.Substring(9),"ThingDef");
            var maker=n?["recipeMaker"];
            if(maker==null||n["apparel"]==null)continue;
            var users=Old(maker,"recipeUsers");
            if(!users.Contains("TailoringBench"))continue;
            var stage=Old(maker,"researchPrerequisites")+" "+maker["researchPrerequisite"]?.InnerText;
            int grade=stage.Contains("Apparel_IV")?10:stage.Contains("Apparel_III")||stage.Contains("Apparel_Maid")?7:stage.Contains("Apparel_II")||stage.Contains("CosSuit")?5:3;
            Skill(maker,grade);
            Append(maker,"recipeUsers",grade>=10?"ElectricTailoringBench":"HandTailoringBench ElectricTailoringBench");
            if(grade>=10)Restricted(n);
        }
        Make("SimpleLeatherArmor",5900,5,"Armor_IronAge","","ComponentMedieval*4",0,2.4);
        Make("ChestPlate",8100,8,"Armor_B2","FueledSmithy ElectricSmithy","Steel*12 Cloth*15 ComponentMedieval*6",0,3.8);
        Make("GuerrillaUniform",10600,10,"Armor_C1","","Cloth*25 ComponentIndustrial*3 Compaste*6",0,2.8,true);
        Make("DressUniform",10200,9,"Armor_C1","","Cloth*28 ComponentIndustrial*2 Compaste*4",0,2.4,true);
        foreach(string id in Words("MilitaryHelmet MilitaryHelmetII MilitaryHelmetMedic")){
            Make(id,7800,9,"Armor_B2","FueledSmithy ElectricSmithy","Cloth*14 ComponentMedieval*5",0,1.8,true);
            if(id.EndsWith("Medic"))Set(Field(T(id),"costList"),"MedicineHerbal",2);
        }
        Make("LoadCarrier",11800,10,"Apparel_C2","","SyntheticFibers*20 ComponentIndustrial*4",0,2.6,true);
        foreach(var id in Words("Stealth StealthII PhantomHood PhantomCloak")){
            var n=T(id);
            Make(id,id=="PhantomHood"?15500:id=="PhantomCloak"?23500:31500,13,"Apparel_D1 Electronics_C2","","SyntheticFibers*22 ElectronicComponents*6 ComponentAdvanced*2",0,id=="PhantomHood"?1.5:id=="PhantomCloak"?3:4.8,true);
            Set(Field(n,"costList"),"DevilstrandCloth",id=="PhantomHood"?18:40);
        }
        foreach(string id in Words("Goggle GoggleII Glasses SingleGlass")){
            var n=T(id);Set(Field(n,"costList"),"Glass",id=="SingleGlass"?2:4);
            Make(id,0,6,"Glass_B1");
        }
        Make("GasMask",7100,9,"Chemistry_C2 Fabrication","","Cloth*24 Charcoal*4 Glass*3 Kiiro_BlackMask Compaste*6 ComponentIndustrial*2",0,.85,true);
        Make("PaperArt",12400,6,"Kiiro_PaperFolding","","Kiiro_Paper*4",0,0,false,"Artistic");
        Make("Paper",620,4,"","","WoodLog*4",7);
        foreach(var name in Words("Cross Heart Star"))Make("PaperFoldingPendant"+name,2300,4,"","","Kiiro_Paper*2",0,0,false,"Artistic");
        Make("RainHat",7200,6,"Armor_IronAge","","Cloth*14 ComponentMedieval*2",0,1.3);
        Set(T("RainHat"),"costStuffCount",30);
        Make("MinerHat",7100,7,"Armor_B2","","Cloth*15 ComponentMedieval*3 Glass*3",0,1.5,true);
        Set(T("MinerHat"),"costStuffCount",35);
        Make("CatmintPerfume",4800,6,"Glass_B1","DrugLab","Glass*4 Kiiro_Nepetalactone*10",116,.35,true);
        Restricted(T("ChestPlate"));
        Restricted(T("RepeatingCrossbow"));
        Restricted(T("CrossBow"));
        Make("ArtificialTail",7300,7,"Prosthesis_making_B1","TablePrimitiveProsthetic","Steel*10 Cloth*18 ComponentMedieval*4 Mechanism",0,0,true);
        Make("BionicTail",16400,15,"Components_D1","TableBionics","ComponentAdvanced*4 Biomatter*15 SyntheticFibers*12 ArtificialBone*3 Microchips",0,0,true);
        Make("AirwireHeadset",4900,8,"MicroelectronicsBasics",electronics,"Steel*24 ComponentIndustrial*4 ElectronicComponents*3",0,0,true);
        Make("ArrayHeadset",6900,10,"Electronics_C2",electronics,"Steel*32 ComponentIndustrial*6 Electronics",0,0,true);
        Make("IntegratorHeadset",16100,13,"Electronics_D1",electronics,"Plasteel*28 ComponentAdvanced*4 Microchips PowerfocusChip",0,0,true);
        Make("PackControl",6100,9,"MicroelectronicsBasics",electronics,"Steel*44 ComponentIndustrial*8 ElectronicComponents*4",0,0,true);
        Make("PackBandwidth",9600,14,"Electronics_C2",electronics,"Steel*40 SignalChip*2 Electronics*2 ComponentIndustrial*6 ElectronicComponents*3",0,0,true);
        Make("SmokePopBelt",3200,7,"Grenade_C2","TableMachining","Kiiro_GrenadeSmoke*2 ComponentIndustrial Cloth*16",0,0,true);
        Make("FirefoamPopPack",3600,7,"","TableMachining","ComponentIndustrial*3 Steel*18 Chemfuel*24 Mechanism",0,0,true);
        Make("PackJump",12800,10,"","TableMachining","Plasteel*22 ComponentIndustrial*6 Chemfuel*50 Mechanism*3",0,0,true);
        Make("LowShieldPack",14400,9,"Fortification_E1",electronics,"BroadshieldCore ComponentIndustrial*3",0,0,true);
        Make("ShieldBelt",15900,13,"Electronics_C2",electronics,"Steel*35 Plastic*12 Electronics*2",0,0,true);
        Make("ArcShieldBelt",24300,15,"Fortification_E1",electronics,"Kiiro_LowShieldPack ComponentAdvanced*4 Plasteel*35 Electronics*2",0,0,true);
        var turn=R("Kiiro_Turn_LowShieldPack");
        Gate(turn,"Kiiro_Machining ShieldBelt Fortification_E1");Skill(turn,9);Set(turn,"workAmount",2800);
        Append(turn,"recipeUsers",electronics);
        foreach(var id in Words("ValorArmor ValorTiara ValorSabre"))Restricted(T(id));
    }
    void Ingredient(XmlNode recipe,string name,int count){
        var ingredients=Field(recipe,"ingredients");
        var target=ingredients.SelectSingleNode("li[filter/thingDefs/li='"+name+"']");
        if(target==null){
            target=ingredients.AppendChild(doc.CreateElement("li"));
            List(Field(target,"filter"),"thingDefs",name);
        }
        Set(target,"count",count);
        Append(Field(recipe,"fixedIngredientFilter"),"thingDefs",name);
    }
    void Kitchen(){
        foreach(bool bulk in new[]{false,true}){
            int factor=bulk?4:1;
            var suffix=bulk?"Bulk":"";
            var baby=R("Kiiro_Make_BabyCatTreat"+suffix);
            Skill(baby,3,"Cooking");Append(baby,"recipeUsers","TableKitchen");
            Set(baby["ingredients"]["li"],"count",.25*factor);
            Append(Field(baby,"fixedIngredientFilter"),"specialFiltersToDisallow","AllowRotten HumanlikeMeat InsectMeat");
            List(Field(baby,"defaultIngredientFilter"),"categories","PlantFoodRaw AnimalProductRaw");
            var canned=R("Kiiro_CookCannedCatFood"+suffix);
            Gate(canned,"Food_C7 Metals_C1");
            Append(canned,"recipeUsers","Canningstove");
            Skill(canned,10,"Cooking");Set(canned,"workAmount",bulk?3560:970);
            // Count raw pieces and one can per portion. Use the same unit for
            // all ingredients, otherwise Nutrition would charge food for the can.
            Delete(canned,"ingredientValueGetterClass");
            var parts=canned.SelectNodes("ingredients/li");
            Set(parts[0],"count",9*factor);Set(parts[1],"count",7*factor);
            List(Field(parts[0],"filter"),"categories","MeatRaw");
            Delete(canned,"defaultIngredientFilter");Delete(canned,"fixedIngredientFilter");
            List(Field(canned,"fixedIngredientFilter"),"categories","MeatRaw PlantFoodRaw");
            Ingredient(canned,"MetalCan",factor);
            List(Field(canned,"fixedIngredientFilter"),"specialFiltersToDisallow","AllowRotten HumanlikeMeat InsectMeat");
            List(Field(canned,"defaultIngredientFilter"),"categories","MeatRaw PlantFoodRaw");
            List(Field(canned,"defaultIngredientFilter"),"thingDefs","MetalCan");
            List(Field(canned,"defaultIngredientFilter"),"disallowedThingDefs","Meat_Human Meat_Megaspider Meat_Twisted");
            var mint=R("Kiiro_CookCannedCatMintedFood"+suffix);
            Gate(mint,"Food_C7 Kiiro_SchizonepetaPlanting");
            Append(mint,"recipeUsers","Canningstove");Skill(mint,10,"Cooking");
            Set(mint,"workAmount",bulk?960:260);
            var drug=R("Kiiro_Make_"+suffix+"Penoxycyline");
            Gate(drug,"Drugs_C2 Chemistry_C2");
            Skill(drug,8,"Medicine");Set(drug,"workAmount",factor*940);
            Ingredient(drug,"Kiiro_SchizonepetaLeaf",factor*10);
            Ingredient(drug,"Neutroamine",factor);
        }
        foreach(string id in Words("CannedCatFood CannedMintedCatFood"))Restricted(T(id));
        Stat(T("CannedCatFood"),"MarketValue",19);
        Stat(T("CannedMintedCatFood"),"MarketValue",21);
        var seed=R("HSKF_ExtractCatmint");
        Skill(seed,6,"Plants");Set(seed,"workSkill","Plants");Set(seed,"workSpeedStat","GeneralLaborSpeed");Set(seed,"workAmount",530);
        Ingredient(seed,"Kiiro_SchizonepetaLeaf",6);
        Stat(at("Seed_Kiiro_Schizonepeta","SeedsPlease.SeedDef"),"MarketValue",1);
        var plant=Field(T("Schizonepeta"),"plant");
        Set(plant,"harvestYield",8);Set(plant,"growDays",6);Set(plant,"sowWork",180);Set(plant,"harvestWork",240);
        Make("SchizonepetaMedicalPill",780,7,"Chemistry_C2","","Kiiro_SchizonepetaLeaf*12 MedicineHerbal",26,0,true,"Medicine");
        Make("MixMedicineHerbal",520,5,"Medicine_B1","PlantProcessingTable","MedicineHerbal Kiiro_SchizonepetaLeaf*8",23,0,true,"Medicine");
        Make("Nepetalactone",460,7,"Chemistry_C2","","Kiiro_SchizonepetaLeaf*10",6,0,true,"Medicine");
        Make("Woundplast",1700,5,"Medicine_B1","","Cloth*7 Kiiro_MixMedicineHerbal",0,0,true);
        foreach(string suffix in Words("Paralytic Deadly")){
            var id="Apparel_PoisonBottle"+suffix;
            bool lethal=suffix=="Deadly";
            Make(id,lethal?6800:5600,lethal?9:7,lethal?"Drugs_C2":"Medicine_B2","DrugLab",
                "Steel*6 Glass*3 MedicineHerbal*2 Kiiro_Nepetalactone*10"+(lethal?" Neutroamine*2":""),lethal?155:129,.45,true,"Medicine");
            var comp=T(id).SelectSingleNode("comps/li[@Class='AncotLibrary.CompProperties_ApparelReloadable_Custom']");
            Set(comp,"maxCharges",10);Set(comp,"initialCharges",10);Set(comp,"maxReloadConfigurable","false");Set(comp,"ammoDef","Kiiro_Nepetalactone");
            Set(comp,"ammoCountPerCharge",1);Set(comp,"baseReloadTicks",120);
        }
    }
    void Access(){
        var pawn=at("Kiiro_Race","AlienRace.ThingDef_AlienRace");
        Stat(pawn,"MeleeDodgeChance",.30);Stat(pawn,"MeleeHitChance",.57);
        Stat(pawn,"ShootingAccuracyPawn",.10);Delete(pawn["statBases"],"TradePriceImprovement");
        Stat(pawn,"WorkSpeedGlobal",1.07);Stat(pawn,"MeatAmount",34);Stat(pawn,"LeatherAmount",12);
        var faction=at("Kiiro_PlayerFaction","FactionDef");
        List(faction,"startingResearchTags","");
        var colonist=at("Kiiro_Colonist","PawnKindDef");
        Set(colonist,"invNutrition",0);
        Delete(colonist,"inventoryOptions");
        Set(colonist,"apparelMoney","260~480");
        Delete(faction,"startingTechprintsResearchTags");
        var parts=at("Kiiro_Scenarios","ScenarioDef")["scenario"]["parts"];
        foreach(var intro in Words("Craft_0 Food_00 Food_0")){
            if(parts.SelectSingleNode("li[project='"+intro+"']")!=null)continue;
            var study=doc.CreateElement("li");study.SetAttribute("Class","ScenPart_StartingResearch");
            Set(study,"def","StartingResearch");Set(study,"project",intro);parts.AppendChild(study);
        }
        foreach(XmlNode part in parts.ChildNodes.Cast<XmlNode>().ToList()){
            var id=part["thingDef"]?.InnerText;
            if(id is "Steel" or "ShipChunk"){parts.RemoveChild(part);continue;}
            if(id=="WoodLog")Set(part,"count",180);
            if(id=="Silver")Set(part,"count",75);
            if(id=="Kiiro_CannedCatFood"){Set(part,"thingDef","Pemmican");Set(part,"count",140);}
            if(id=="Kiiro_MixMedicineHerbal"){Set(part,"thingDef","Seed_Kiiro_Schizonepeta");Set(part,"count",8);}
            if(id=="MedicineHerbal")Set(part,"count",8);
        }
        foreach(string name in Words("Nomadism Clothing HousekeepingGroup")){
            var stock=at("Caravan_Kiiro_"+name,"TraderKindDef")["stockGenerators"];
            foreach(XmlNode g in stock.ChildNodes.Cast<XmlNode>().ToArray()){
                if(g["thingDef"]?.InnerText is "Kiiro_MixMedicineHerbal" or "Kiiro_CannedCatFood" or "Kiiro_CannedMintedCatFood" or "Kiiro_SchizonepetaMedicalPill" or "Kiiro_Nepetalactone" or "Kiiro_CatmintPerfume" or "Kiiro_Woundplast" or "MedicineIndustrial")stock.RemoveChild(g);
            }
            if(stock.SelectSingleNode("li[thingDef='Seed_Kiiro_Schizonepeta']")==null){
                var seeds=doc.CreateElement("li");seeds.SetAttribute("Class","StockGenerator_SingleDef");
                Set(seeds,"thingDef","Seed_Kiiro_Schizonepeta");Set(seeds,"countRange","6~12");stock.AppendChild(seeds);
            }
            if(stock.SelectSingleNode("li[@Class='HskWorkshop.Schematics']")==null){
                var plans=doc.CreateElement("li");plans.SetAttribute("Class","HskWorkshop.Schematics");stock.AppendChild(plans);
            }
        }
        foreach(var id in Words("Guerrilla GuerrillaMedic GuerrillaSniper GuerrillaCaptain WoundedSoldier"))
            Set(at("Kiiro_"+id,"PawnKindDef"),"biocodeWeaponChance","1");
        foreach(var (id,points) in new[]{
            ("Towner",110),("MilitiaII",175),("MilitiaIII",115),("MilitiaIV",110),("MilitiaV",160),
            ("WoundedSoldier",145),("Guerrilla",195),("GuerrillaMedic",180),("GuerrillaSniper",210),
            ("GuerrillaCaptain",235),("GuerrillaGrenadier",190),
            ("SCS",260),("SCSSmokeMaker",255),("SCSSniper",280),("SCSAssassin",260)})
            Set(at("Kiiro_"+id,"PawnKindDef"),"combatPower",points);
        // The ordinary militia had random turrets and the 105-point melee guard
        // always carried a 12/18-shot pack. Keep that duty on one costed role.
        var regular=at("Kiiro_Militia","PawnKindDef");
        List(regular,"apparelTags",string.Join(" ",Words(Old(regular,"apparelTags")).Where(t=>t!="Kiiro_AutoCrossBowPack")));
        foreach(var id in Words("SCS SCSSmokeMaker SCSSniper SCSAssassin GuerrillaGrenadier MilitiaII MilitiaV"))
            Set(at("Kiiro_"+id,"PawnKindDef"),"destroyGearOnDrop","true");
    }
    internal void Apply(){
        Research();Buildings();Armory();Outfit();Kitchen();Access();
        Log.Message("[HSK FieldKit] Kiiro production routes 2.0");
    }
}
public sealed class Schematics:StockGenerator {
    static readonly string[] Projects={"Kiiro_Apparel_Maid","Kiiro_PrototypeGun","Kiiro_Apparel_IV","Kiiro_AutoLauncher"};
    public override bool HandlesThingDef(ThingDef t)=>Projects.Any(k=>t.defName=="Techprint_"+k);
    public override IEnumerable<Thing> GenerateThings(PlanetTile forTile,Faction faction=null){
        if(Current.Game==null||Find.ResearchManager==null)yield break;
        foreach(string id in Projects){
            var project=DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id);
            if(project?.Techprint!=null&&!project.IsFinished&&!project.TechprintRequirementMet&&project.prerequisites.All(t=>t.IsFinished))
                yield return ThingMaker.MakeThing(project.Techprint);
        }
    }
}



