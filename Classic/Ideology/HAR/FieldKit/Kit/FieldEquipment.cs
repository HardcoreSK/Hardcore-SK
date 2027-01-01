using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using Verse;

namespace HskWorkshop;
// Only the installed HSK rules supply CE tuning values. Never write game assets.
internal static class FieldEquipment {
 static XmlElement Need(XmlNode n,string tag)=>n[tag]??(XmlElement)n.AppendChild(n.OwnerDocument.CreateElement(tag));
 static void Set(XmlNode n,string name,string text){Need(n,name).InnerText=text;}
 static void Drop(XmlNode n,string tag){if(n[tag]!=null)n.RemoveChild(n[tag]);}
 static float Number(XmlNode n,string tag,float fallback=0f)=>float.TryParse(n[tag]?.InnerText,NumberStyles.Float,CultureInfo.InvariantCulture,out float f)?f:fallback;
 static void Num(XmlNode n,string tag,float f)=>Set(n,tag,f.ToString("0.###",CultureInfo.InvariantCulture));
 static void Add(XmlNode n,string id){
   if(!string.IsNullOrWhiteSpace(id)&&!n.ChildNodes.Cast<XmlNode>().Any(x=>x.InnerText==id)) n.AppendChild(n.OwnerDocument.CreateElement("li")).InnerText=id;
 }
 static void Gate(XmlNode maker,string id=null){
   if(maker==null||maker["researchPrerequisites"]==null&&id==null)return;
   var list=Need(maker,"researchPrerequisites");
   var ids=list.ChildNodes.Cast<XmlNode>().Where(n=>n.NodeType==XmlNodeType.Element).Select(n=>n.InnerText.Trim()).Where(x=>x.Length>0).ToArray();
   list.RemoveAll();
   foreach(string item in ids)Add(list,item);
   if(maker["researchPrerequisite"] is XmlNode first){Add(list,first.InnerText);Drop(maker,"researchPrerequisite");}
   if(id!=null) Add(list,id);
 }
 internal static void Apply(Dictionary<string,XmlNode> defs,Func<string,string,XmlNode> at){
   XmlNode T(string n)=>at(n,"ThingDef")??throw new InvalidOperationException("HSK equipment profile missing "+n);
   foreach(var (project,prior) in new (string,string)[]{
      ("Apparel_I","Craft_B1"),("Food","Food_B1"),("Smithing","Steel_B1"),("SchizonepetaPlanting","Medical_Plants_A1"),("PaperMaking","Craft_B1"),
      ("BaseMedievalWeapon","Bow_A1"),("ImprovedMedievalWeapon","Greatbow"),("TRGun","Rifles_C1"),("Grenades","Grenade_C1"),
      ("AutoLauncher","Grenade_launchers_C1"),("PrototypeGun","Rifles_C2"),("Apparel_IV","Armor_C1"),("MixedMedicineHerbal","Medicine_A1")
   })Add(Need(at("Kiiro_"+project,"ResearchProjectDef"),"prerequisites"),prior);
   foreach(var key in defs.Keys.Where(k=>k.StartsWith("PawnKindDef.Kiiro_",StringComparison.Ordinal))){
     var n=at(key.Substring(12),"PawnKindDef");
     if(n==null || n["weaponTags"]==null || n["weaponTags"].ChildNodes.Count==0)continue;
     var mods=Need(n,"modExtensions");
     var options=mods.SelectSingleNode("li[@Class='CombatExtended.LoadoutPropertiesExtension']") as XmlElement;
     if(options==null){options=mods.OwnerDocument.CreateElement("li");options.SetAttribute("Class","CombatExtended.LoadoutPropertiesExtension");mods.AppendChild(options);}
     Set(options,"primaryMagazineCount",key.Contains("Militia")?"1~2":"1~3");
     if(key.Contains("Militia")||key.EndsWith("_Towner"))Set(options,"minAmmoCount","12");
     if(key=="PawnKindDef.Kiiro_SCSSmokeMaker"){
         Set(options,"forcedAmmoCategory","Smoke");Set(options,"primaryMagazineCount","1");
     }
   }
   int clothing=0,arms=0;
   foreach(var key in defs.Keys.Where(s=>s.StartsWith("ThingDef.Kiiro",StringComparison.Ordinal))){
     var n=T(key.Substring(9));
     Gate(n["recipeMaker"]);
     foreach(XmlElement tool in n.SelectNodes("tools/li")){
       if(tool.GetAttribute("Class")!="")continue;
       tool.SetAttribute("Class","CombatExtended.ToolCE");
       var power=Number(tool,"power",5);
       if(tool.SelectSingleNode("capacities/li[text()='Poke']") is XmlElement tip) tip.InnerText="Stab";
       Num(tool,"armorPenetrationBlunt",power*.24f);
       if(tool.SelectSingleNode("capacities/li[text()='Stab' or text()='Cut' or text()='Scratch']")!=null)
           Num(tool,"armorPenetrationSharp",power*.065f);
       if(n["apparel"]==null)Num(Need(n,"statBases"),"Bulk",Math.Max(.6f,Number(n["statBases"],"Mass",1)*1.6f));
     }
     if(n["apparel"]==null)continue;
     var stats=Need(n,"statBases");clothing++;
     float sharp=Number(stats,"ArmorRating_Sharp"),blunt=Number(stats,"ArmorRating_Blunt");
     float weight=Number(stats,"Mass",.4f);
     if(sharp>0)Num(stats,"ArmorRating_Sharp",sharp<.15f?sharp:Math.Min(16,sharp*8));
     if(blunt>0)Num(stats,"ArmorRating_Blunt",blunt<.1f?blunt:Math.Min(22,blunt*14));
     if(sharp>=.15f && n["stuffCategories"]==null)Num(stats,"Mass",weight=Math.Max(weight,sharp*(key.Contains("Tiara")?1.8f:4.5f)));
     if(n["stuffCategories"]!=null && stats["StuffEffectMultiplierArmor"]!=null)Num(stats,"StuffEffectMultiplierArmor",Number(stats,"StuffEffectMultiplierArmor")*.55f);
     Num(stats,"Bulk",Math.Max(.15f,weight*1.6f)); Num(stats,"WornBulk",Math.Max(.04f,weight*.55f));
     if(key.EndsWith("_LoadCarrier",StringComparison.Ordinal)){
        var extra=Need(n,"equippedStatOffsets"); Set(extra,"CarryBulk","22");Set(extra,"CarryWeight","8");
     }
     if(key is "ThingDef.Kiiro_GuerrillaUniform" or "ThingDef.Kiiro_Stealth" or "ThingDef.Kiiro_StealthII"){
        var extra=Need(n,"equippedStatOffsets");Set(extra,"CarryBulk","10");
     }
   }
   void Fit(string id,string reference,string gate=null,int count=-1,string payload=null,string packAmmo=null,int charges=0){
     var n=T(id);var src=T(reference);
     bool turret=id.StartsWith("KiiroTurretGun_"), apparel=n["apparel"]!=null;
     bool contact=id=="Kiiro_Spear"||id=="Kiiro_DaggerAxe";
     bool missile=id.Contains("Throwing");
     bool single=reference=="Pila"||reference.Contains("_Grenade");
     var stats=Need(n,"statBases");
     foreach(string k in new[]{"AccuracyTouch","AccuracyShort","AccuracyMedium","AccuracyLong"})Drop(stats,k);
     foreach(var k in new[]{"Bulk","SightsEfficiency","ShotSpread","SwayFactor","RangedWeapon_Cooldown"}){
       if(src["statBases"]?[k] is XmlNode e && (!apparel||k!="Bulk"))Set(stats,k,e.InnerText);
     }
     var v=n["verbs"]["li"];
     var oldProjectile=v["defaultProjectile"].InnerText;
     var oldLabel=v["label"]?.InnerText;
     var oldRange=v["range"].InnerText;
     var originalBurst=v["burstShotCount"]?.InnerText;
     var interval=v["ticksBetweenBurstShots"]?.InnerText;
     var sound=v["soundCast"]?.InnerText;
     v.InnerXml=src["verbs"]["li"].InnerXml;
     v.SetAttribute("Class","CombatExtended.VerbPropertiesCE");
     Set(v,"verbClass",single&&!apparel&&!contact?"CombatExtended.Verb_ShootCEOneUse":"CombatExtended.Verb_ShootCE");
     if(oldLabel!=null)Set(v,"label",oldLabel);
     if(sound!=null)Set(v,"soundCast",sound);
     if(apparel||turret||contact||missile)Set(v,"range",oldRange);
     if(turret||id=="Kiiro_RepeatingCrossbow"){
        Set(v,"onlyManualCast","false");Set(v,"burstShotCount",originalBurst??"1");
        Set(v,"ticksBetweenBurstShots",interval??"12");
     }
     if(contact||missile){
       var p=T(oldProjectile);
       Set(p,"thingClass","CombatExtended.BulletCE");
       var props=Need(p,"projectile");props.SetAttribute("Class","CombatExtended.ProjectilePropertiesCE");
       props.InnerXml="<damageDef>Arrow</damageDef>";
       Set(props,"damageAmountBase",contact?(id.EndsWith("Spear")?"16":"23"):"11");
       Set(props,"speed",contact?"45":"21");Set(props,"armorPenetrationSharp",contact?"1.25":"0.85");
       Set(props,"armorPenetrationBlunt",contact?"3.8":"1.45");Set(props,"suppressionFactor","0");
       Set(v,"defaultProjectile",oldProjectile);
       if(contact){Set(v,"warmupTime","0.35");Set(stats,"RangedWeapon_Cooldown","1.6");}
     }
     if(payload!=null)Set(v,"defaultProjectile","Bullet_40x46mmGrenade_"+payload);
     if(!single&&!apparel){
        var components=Need(n,"comps");
        foreach(XmlElement c in src.SelectNodes("comps/li[@Class='CombatExtended.CompProperties_AmmoUser' or @Class='CombatExtended.CompProperties_FireModes']")){
          var copy=components.AppendChild(components.OwnerDocument.ImportNode(c,true));
          if(c.GetAttribute("Class").EndsWith("_AmmoUser")){
             if(count>=0)Set(copy,"magazineSize",count.ToString());
             if(payload!=null)Set(copy,"ammoSet","HSKF_"+payload);
          }
        }
     }
     if(turret){
        var baseDef=T(id.Replace("TurretGun_","Turret_"));
        Set(baseDef,"thingClass","CombatExtended.Building_TurretGunCE");
        if(baseDef.SelectSingleNode("comps/li[@Class='CompProperties_Refuelable']") is XmlNode fuel)fuel.ParentNode.RemoveChild(fuel);
        var give=baseDef.OwnerDocument.CreateElement("li");
        give.InnerXml="<compClass>HskWorkshop.FactoryLoad</compClass>";
        Need(baseDef,"comps").AppendChild(give);
        if(id.EndsWith("_PT_HMG")){
           var chest=Need(T("Kiiro_PT_HMGAmmo"),"costList");
           Set(chest,"Ammo_50BMG_FMJ","100");Set(chest,"Steel","12");Drop(chest,"Plasteel");
           Add(Need(baseDef,"researchPrerequisites"),"Heavy_turrets_C2");
           Set(Need(baseDef,"costList"),"Kiiro_PT_HMGAmmo","1");
        }else{
           var source=T(id.Replace("KiiroTurretGun_","Kiiro_")+"Pack");
           Set(Need(source,"costList"),payload==null?"Ammo_Bolt_Metallic":"Ammo_40x46mmGrenade_"+payload,count.ToString());
        }
     }
     if(apparel){
         var reload=n.SelectSingleNode("comps/li[@Class='CompProperties_ApparelReloadable']");
         Set(reload,"ammoDef",packAmmo);Set(reload,"maxCharges",charges.ToString());
         Drop(reload,"ammoCountToRefill");Set(reload,"ammoCountPerCharge","1");
         var costs=Need(n,"costList");
         if(packAmmo.StartsWith("Ammo_RPG")){Drop(costs,"Shell_HighExplosive");Set(v,"defaultProjectile","Bullet_RPG7Grenade_Frag");}
         Set(costs,packAmmo,charges.ToString());
     }
     Gate(n["recipeMaker"],gate);arms++;
   }
   Fit("Kiiro_TRWeapon_Rifle","Gun_BoltActionRifle",count:5);
   Fit("Kiiro_TRWeapon_RifleII","Gun_BoltActionRifle",count:5);
   Fit("Kiiro_TRWeapon_ShotGun","Gun_PumpShotgun","Shotgun_C2",2);
   Fit("Kiiro_TRWeapon_SMG","Gun_HeavySMG","SMG_C2");
   Fit("Kiiro_TRWeapon_LMG","Gun_M240B","Rifles_C2",30);
   Fit("Kiiro_PTWeapon_SMG","Gun_MachinePistol","SMG_C2",36);
   Fit("Kiiro_PTWeapon_PrecisionRifle","Gun_AssaultRifle","Rifles_C2",25);
   Fit("Kiiro_PTWeapon_SniperRifle","Gun_SniperRifle","Sniper_rifles_C1",8);
   Fit("Kiiro_PTWeapon_LMG","Gun_LMG","Rifles_C2",100);
   Fit("Kiiro_PTWeapon_GrenadeLauncher","Gun_MilkorMGL","Grenade_launchers_C1",6,"Smoke");
   Fit("Kiiro_RecurveBow","Bow_Short");Fit("Kiiro_HunterBow","Bow_Short");Fit("Kiiro_LongBow","Bow_Great");
   Fit("Kiiro_CrossBow","Crossbow");Fit("Kiiro_RepeatingCrossbow","Crossbow","Bow_B2",9);
   Fit("Kiiro_BlowGun","blowgun");
   foreach(string item in new[]{"Spear","DaggerAxe","ThrowingKnife","ThrowingCrossKnives"}) Fit("Kiiro_"+item,"Pila");
   foreach(var (tag,refId) in new[]{("Frag","Weapon_GrenadeFrag"),("Flash","CE_Weapon_GrenadeFlashbang"),("Smoke","CE_Weapon_GrenadeSmoke")}){
      var grenade="Kiiro_Grenade"+tag;
      Fit(grenade,refId);
      Fit("Kiiro_Apparel_Grenade"+tag,refId,packAmmo:grenade,charges:3);
   }
   Fit("KiiroTurretGun_PT_HMG","Gun_M2Browning",count:100);
   foreach(string suffix in new[]{"","II"})Fit("KiiroTurretGun_AutoCrossBow"+suffix,"Crossbow",count:suffix==""?12:18);
   foreach(var (model,round) in new[]{("EMP","EMP"),("Smoke","Smoke"),("HE_FRAG","HE")})
      Fit("KiiroTurretGun_Auto"+model+"Launcher","Gun_M79GL",count:6,payload:round);
   Fit("Kiiro_Apparel_DorsalCrossbow","Crossbow",packAmmo:"Ammo_Bolt_Metallic",charges:5);
   Fit("Kiiro_Apparel_ChainAttacker","Crossbow",packAmmo:"Ammo_Bolt_Metallic",charges:7);
   Fit("Kiiro_Apparel_ThrowingKnives","Pila",packAmmo:"Kiiro_ThrowingKnife",charges:4);
   Fit("Kiiro_Apparel_ThrowingCrossKnives","Pila",packAmmo:"Kiiro_ThrowingCrossKnives",charges:4);
   Fit("Kiiro_Apparel_PT_RPG","Gun_RPG","Grenade_launchers_C2",packAmmo:"Ammo_RPG7Grenade_Frag",charges:2);
   foreach(var key in defs.Keys.Where(s=>s.StartsWith("ThingDef.Kiiro",StringComparison.Ordinal))){
     var n=T(key.Substring(9));
     foreach(XmlElement list in n.SelectNodes("researchPrerequisites|recipeMaker/researchPrerequisites")){
        foreach(XmlNode child in list.ChildNodes.Cast<XmlNode>().ToArray()){
           if(child.NodeType!=XmlNodeType.Element||string.IsNullOrWhiteSpace(child.InnerText)) list.RemoveChild(child);
           else if(!defs.ContainsKey("ResearchProjectDef."+child.InnerText)) Log.Warning("[HSK FieldKit] missing "+key+" -> "+child.OuterXml);
        }
     }
   }
   Log.Message($"[HSK FieldKit] CE profiles: {arms}, apparel: {clothing}");
 }
}



