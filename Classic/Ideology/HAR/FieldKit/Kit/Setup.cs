using System;
using System.IO;
using System.Xml;
using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;
using HarmonyLib;

namespace HskWorkshop;
public class Workshop : Mod {
  static XmlDocument pending;
  static readonly HashSet<string> disabled=new(StringComparer.Ordinal){
    "Kiiro_WinterHats","Kiiro_Hood","Kiiro_CounterScarf","KiiroCoveredByCloak","Kiiro_OxygenTank","Kiiro_ProblemCauser",
    "Kiiro_MechClusterForceNoConditionCauser","Ancot_CaravanMoveSpeedFactor","Kiiro_VacsuitHelmet","Kiiro_Vacsuit","Kiiro_FishingRod"
  };
  public Workshop(ModContentPack mod):base(mod){
    var h=new Harmony("hsk.local.fieldkit");
    Profile.Init(h);ResearchCarry.Init(h);Coating.Init(h);Quivers.Init(h);
    h.Patch(AccessTools.Method(typeof(DefInjectionPackage),"InjectIntoDefs"),prefix:new HarmonyMethod(typeof(Workshop),nameof(Localize)));
    h.Patch(AccessTools.Method(typeof(LoadedModManager),"ParseAndProcessXML"),prefix:new HarmonyMethod(typeof(Workshop),nameof(Record)),finalizer:new HarmonyMethod(typeof(Workshop),nameof(Reset)));
    h.Patch(AccessTools.Method(typeof(XmlInheritance),"Resolve"),postfix:new HarmonyMethod(typeof(Workshop),nameof(Apply)));
  }
  static void Localize(DefInjectionPackage __instance,bool errorOnDefNotFound) {
    var map=__instance.injections;
    foreach(var key in map.Keys.Where(k=>k.StartsWith("Kiiro",StringComparison.Ordinal)||k.StartsWith("Ancot_",StringComparison.Ordinal)).ToArray()){
      var id=key.Split('.')[0];
      if(id.StartsWith("KiiroTurret_")&&key.Contains(".comps.CompRefuelable.")&&errorOnDefNotFound&&GenDefDatabase.GetDefSilentFail(__instance.defType,id) is ThingDef turret && !turret.comps.Any(c=>c is CompProperties_Refuelable)){
          map.Remove(key);continue;
      }
      if(!disabled.Contains(id)&&!key.EndsWith(".comps.CompReloadable.chargeNoun",StringComparison.Ordinal))continue;
      var def=GenDefDatabase.GetDefSilentFail(__instance.defType,id);
      if(def==null){
        if(errorOnDefNotFound&&disabled.Contains(id))map.Remove(key);
        continue;
      }
      if(def is ThingDef t && key.EndsWith(".comps.CompReloadable.chargeNoun",StringComparison.Ordinal)){
        int i=t.comps.FindIndex(c=>c is CompProperties_ApparelReloadable);
        if(i<0)continue;
        string fixedKey=id+".comps."+i+".chargeNoun";
        var value=map[key]; map.Remove(key);
        value.path=fixedKey; map.TryAdd(fixedKey,value);
      }
    }
  }
  static void Record(XmlDocument xmlDoc){Profile.Configure(xmlDoc); pending=xmlDoc;}
  static void Reset(){pending=null;}
  static void Apply(){
    if(pending==null)return;
    var doc=pending; pending=null;
    var defs=new Dictionary<string,XmlNode>();
    foreach(XmlNode n in doc.DocumentElement.ChildNodes){
      var id=n["defName"]?.InnerText;
      if(id==null||n.Attributes["Abstract"]?.Value.Equals("true",StringComparison.OrdinalIgnoreCase)==true)continue;
      if(n.Attributes["MayRequire"] is XmlAttribute req&&!ModLister.AllModsActiveNoSuffix(req.Value.ToLowerInvariant().Split(',')))continue;
      if(n.Attributes["MayRequireAnyOf"] is XmlAttribute any&&!ModLister.AnyModActiveNoSuffix(any.Value.ToLowerInvariant().Split(',')))continue;
      if(n.Name=="SeedsPlease.SeedDef"||n.Name=="ThingDef"||n.Name=="AlienRace.ThingDef_AlienRace"||n.Name=="PawnKindDef"||n.Name=="ResearchProjectDef"||n.Name=="TraderKindDef"||n.Name=="RecipeDef"||n.Name=="FactionDef"||n.Name=="ScenarioDef")defs[n.Name+"."+id]=n; else if(n.Name=="AncotLibrary.ThingDef_Custom"&&id.StartsWith("Kiiro_"))defs["ThingDef."+id]=n;
    }
    XmlNode At(string id,string type="ThingDef")=>defs.TryGetValue(type+"."+id,out var n)?XmlInheritance.GetResolvedNodeFor(n):null;
    // Gagarin persists resolved XML. The component on a deployed turret is unique
    // to this module and survives that round-trip. Do not scale or inject twice.
    if(At("KiiroTurret_PT_HMG")?.SelectSingleNode("comps/li/compClass[text()='HskWorkshop.FactoryLoad']")!=null){
        int magazines=defs.Keys.Where(k=>k.StartsWith("ThingDef.Kiiro",StringComparison.Ordinal)).Sum(k=>At(k.Substring(9))?.SelectNodes("comps/li[@Class='CombatExtended.CompProperties_AmmoUser']")?.Count??0);
        if(magazines!=22)throw new InvalidOperationException("Stale HSK equipment cache, expected 22 magazines, got "+magazines);
        new Progression(doc,defs,At).Apply();
        Log.Message("[HSK FieldKit] Reused CE profiles from cached XML, 22 ammo users");
        return;
    }
    foreach(var pair in new Dictionary<string,string>{{"Kiiro_GuerrillaSniper","850~2000"},{"Kiiro_SCS","1650~3000"},{"Kiiro_SCSSmokeMaker","3900~4500"},{"Kiiro_SCSSniper","3600~4500"}})
       if(At(pair.Key,"PawnKindDef")?["weaponMoney"] is XmlNode budget)budget.InnerText=pair.Value;
    foreach(var node in new[]{At("KiiroTurret_PT_HMG")?["damageMultipliers"],At("Kiiro_Race","AlienRace.ThingDef_AlienRace")?["comps"]}){
      if(node==null) continue;
      var used=new HashSet<string>();
      foreach(XmlNode n in node.ChildNodes.Cast<XmlNode>().Reverse().ToArray()){
        var key=n["damageDef"]?.InnerText??n.Attributes?["Class"]?.Value??n.InnerText;
        if((key=="Arrow"||key=="Bullet"||key.StartsWith("CombatExtended.",StringComparison.Ordinal))&&!used.Add(key))node.RemoveChild(n);
      }
    }
    var merchant=At("Caravan_Kiiro_Nomadism","TraderKindDef")?["stockGenerators"];
    if(merchant!=null){
      var pack=doc.CreateElement("li");pack.SetAttribute("Class","StockGenerator_SingleDef");
      pack.InnerXml="<thingDef>Seed_Kiiro_Schizonepeta</thingDef><countRange>8~18</countRange>";merchant.AppendChild(pack);
    }
    FieldEquipment.Apply(defs,At);
    new Progression(doc,defs,At).Apply();
    var alien=At("Kiiro_Race","AlienRace.ThingDef_AlienRace");
    if(alien!=null) {
      foreach(XmlElement tool in alien.SelectNodes("tools/li")){
         tool.SetAttribute("Class","CombatExtended.ToolCE");
         tool.InnerXml+="<armorPenetrationBlunt>0.6</armorPenetrationBlunt><armorPenetrationSharp>0.08</armorPenetrationSharp>";
      }
      if(alien.SelectSingleNode("comps/li[@Class='CombatExtended.CompProperties_Suppressable']")==null)
         alien["comps"].InnerXml+="<li Class=\"CombatExtended.CompProperties_Suppressable\"/>";
    }
    if(alien!=null&&alien.SelectSingleNode("modExtensions/li[@Class='CombatExtended.RacePropertiesExtensionCE']")==null){
       var root=alien["modExtensions"]??alien.AppendChild(doc.CreateElement("modExtensions"));
       var shape=doc.CreateElement("li");shape.SetAttribute("Class","CombatExtended.RacePropertiesExtensionCE");
       shape.InnerXml="<bodyShape>Humanoid</bodyShape>";root.AppendChild(shape);
    }
  }
}









