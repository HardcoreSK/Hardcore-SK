"""Build the HSK 1.7 profile of Roo's Anty. No network or installation needed."""
from pathlib import Path
import xml.etree.ElementTree as ET
import re, shutil, hashlib, sys, os, zipfile, uuid
from collections import defaultdict, Counter
base=Path(__file__).resolve().parent.parent
os.chdir(base)
src=base/'Sources'/'2297729625'
release=base/'Release'/'Mods'/'Anty17'
stage=base/'Temp'/str(uuid.uuid4())/'Anty17'
if not (src/'About/About.xml').is_file() or release.exists():
 raise SystemExit("Use a new private build directory with pinned Sources and no previous Anty17")
if release.resolve()!=release or stage.resolve()!=stage:
 raise SystemExit("Refusing linked staging or output directory")
stage.mkdir(parents=True)
reports=base/'Reports'
reports.mkdir(exist_ok=True)
def xmlsave(node,p):
 p.parent.mkdir(parents=True,exist_ok=True)
 ET.indent(node,space="  ")
 ET.ElementTree(node).write(p,encoding='utf-8',xml_declaration=True)
def setval(node,field,val):
 x=node.find(field)
 if x is None:x=ET.SubElement(node,field)
 x.text=str(val)
 return x
def replaceList(node,field,items):
 x=node.find(field)
 if x is None:x=ET.SubElement(node,field)
 x.clear()
 x.set("Inherit","False")
 for v in items:ET.SubElement(x,'li').text=v
def copy(d,out):
 shutil.copytree(d,out,ignore=shutil.ignore_patterns('*.pdb','*.cs','*.bak','*Songs_Gameplay*','Korean*','Changelog.txt','*.psd'))
folders=['1.7','Cont','Compatibility/DLC/Bio1.6','Compatibility/DLC/Royal1.6']
for folder in [*folders,'About']:copy(src/folder,stage/folder)
load=ET.fromstring('<loadFolders><v1.7/></loadFolders>')
for name in [*folders,'HSK']: ET.SubElement(load[0],'li').text=name
xmlsave(load,stage/'LoadFolders.xml')
about=ET.parse(src/'About/About.xml').getroot()
setval(about,'name','Anty the war ant race · ХСК')
about.find('supportedVersions').clear()
ET.SubElement(about.find('supportedVersions'),'li').text='1.7'
for package,title in [('Ludeon.RimWorld.Biotech','Biotech'),('Ludeon.RimWorld.Royalty','Royalty'),('CETeam.CombatExtended','Combat Extended'),('skyarkhangel.hsk','Hardcore SK'),('hsk.local.bowyer','HSK Bowyer')]:
 node=ET.SubElement(about.find('modDependencies'),'li')
 setval(node,'packageId',package)
 setval(node,'displayName',title)
 if not package.startswith("Ludeon."):setval(node,"downloadUrl","file:///G:/Games/HSK/Mods/HSK_Bowyer/" if "bowyer" in package else "https://github.com/skyarkhangel/Hardcore-SK")
 if 'bowyer' not in package:ET.SubElement(about.find('loadAfter'),'li').text=package
ET.SubElement(ET.SubElement(about,'loadBefore'),'li').text='skyarkhangel.hsk.core'
about.find('description').text='Русская адаптация для ХСК 1.7. Исходный мод — Roo. Перевод — Hellest и FarTresh, дополнен для ХСК. Совместимость с CE основана на работе команды Combat Extended.\n\n'+about.findtext('description')
xmlsave(about,stage/'About/About.xml')
# Resource pack is Waylith's baked copy. XML palettes and sizes are runtime HAR inputs.
copy(base/'Sources'/'CE',stage/'HSK')
shutil.copy2(base/'Project/FirstBatch.xml',stage/'HSK/Defs/FirstBatch.xml')
db=defaultdict(dict)
defs={}
for path in sorted(stage.rglob('*.xml')):
 if 'Defs' not in path.parts and 'HSK' not in path.parts:continue
 text=path.read_text(encoding="utf-8-sig")
 for old,new in {'Base25x40mmGrenadeBullet':'Base40x46mmGrenadeBullet','AmmoCrossbowBoltBase':'AmmoBoltBase','BaseCrossbowBoltProjectile':'BaseBoltProjectile','Things/Ammo/Medieval/Bolt/Steel':'Things/Ammo/Neolithic/Bolt/Steel'}.items():text=text.replace(old,new)
 root=ET.fromstring(text)
 if root.tag=='Patch':
  if path.name=="Buildings_Turrets.xml":
   for op in root.findall('Operation'):
    if op.findtext('defName')=='Gun_RecycleTurretB':
     setval(op.find('Properties'),'defaultProjectile','Bullet_AntyAcidGlue')
    if op.findtext('defName')=='Gun_RecycleTurretC':
     setval(op.find('Properties'),'defaultProjectile','Bullet_AntyGlueLauncher')
     setval(op.find('Properties'),'ammoConsumedPerShotCount',1)
     setval(op.find('AmmoUser'),'ammoSet','AmmoSet_AntyGlueLauncher')
     setval(op.find('AmmoUser'),'magazineSize',8)
  if path.name=="AlienRace_Anty.xml":
   # HSK BasePawn already provides CE inventory and gizmo. Suppression belongs on the HAR base.
   for op in list(root):
    if op.findtext("xpath","").endswith("]/comps") and op.get("Class")=="PatchOperationAdd":
     value=op.find("value")
     for comp in list(value):
      if comp.get("Class","")!="CombatExtended.CompProperties_Suppressable": value.remove(comp)
     if not len(value):root.remove(op)
    q=op.find("xpath")
    if q is not None and 'AT_Lacerator' in q.text and op.find('value/li[@Class="CombatExtended.RacePropertiesExtensionCE"]') is not None:q.text=q.text.replace('defName="AT_Lacerator"', 'defName="AT_TriJaw" or defName="AT_Lacerator"')
  for op in root.findall('.//Operation[@Class="CombatExtended.PatchOperationMakeGunCECompatible"]'):
   if op.find('costList') is not None:op.remove(op.find('costList'))
  xmlsave(root,path)
  continue
 defs[path]=root
 for d in root:
  n=d.findtext('defName',d.get("Name",""))
  if d.find('defName') is not None and 'rjw.' not in d.tag:db[d.tag][n]=d
  if d.tag=='BodyPartDef' and d.findtext('hitPoints')=='1.4':setval(d,'hitPoints',2)
  if d.tag=='PawnKindDef':
   # Reflect CE gear and keep large attacks closer to HSK personnel counts.
   cp=d.find('combatPower')
   if cp is not None and n.startswith('AT_'):
    floor=0
    if n.startswith(('AT_Raid_','AT_Charge_')):floor=130
    elif n.startswith(('AT_Rifle_','AT_Launcher_')):floor=150
    elif n in ('AT_TriJaw_A','AT_Dreadnought_A','AT_Hiveguard_A','AT_Lacerator_A','AT_Oppressor_A'):floor=320
    if floor:cp.text=str(max(floor,int(cp.text)))
   budget=d.find('weaponMoney/min')
   if budget is not None:
    budget.text={'106':'190','580':'950','645':'1050'}.get(budget.text,budget.text)
  if d.tag=='FactionDef' and n in ('AntyFactionBase','AntyHive_C','ProtyHive'):
   points={'AntyFactionBase':[(0,0),(500,0),(1200,.055),(3500,.10),(8000,.13)],'AntyHive_C':[(0,0),(3500,0),(8000,.035)],'ProtyHive':[(0,0),(1000,0),(4500,.025)]}[n]
   curve=d.find('raidCommonalityFromPointsCurve')
   curve.clear();curve.set('Inherit','False')
   plist=ET.SubElement(curve,'points')
   for k,v in points:ET.SubElement(plist,'li').text=f'({k}, {v})'
   setval(d,'settlementGenerationWeight',.18 if n=='AntyFactionBase' else .06)
  if d.tag=='FactionDef' and n=='AntyHive_B':setval(d,'settlementGenerationWeight',.12)
  if d.tag=='ResearchProjectDef':
   gates={'Earlycolony':['Food_B3','Smithing'],'AntyMachining':['Earlycolony','Metals_C1','Electricity'],'AntyAcidweapon_B':['Mediumcolony','Rifles_C1'],'AntyAcidweapon_C':['AntyAcidweapon_B','Rifles_C2','MicroelectronicsBasics'],'AntyAcidweapon_D':['AntyAcidweapon_C','Rifles_C3','MultiAnalyzer'],'Largecolony':['AntyAcidweapon_D','Electronics_D1'],'Anty_Gene_Biotech':['AntyNutritionaljelly','GeneProcessor','Mediumcolony']}
   if n in gates: replaceList(d,'prerequisites',gates[n])
  if n in ('CookEraser_jelly','CookNutritional_jelly','CookBattlestimulation_jelly'):
   replaceList(d,'recipeUsers',['FueledStove','ElectricStove','ElectricStove_Pro'])
  if n=='Antypheromone_Suicide' and d.find('recipeMaker') is not None:
   d.find('recipeMaker').remove(d.find('recipeMaker/researchPrerequisite'))
   replaceList(d.find('recipeMaker'),'researchPrerequisites',['Antypheromonestim','Largecolony'])
  if n=='AT_hydroheliumion_B':
   v=d.find('verbs/li')
   v.attrib.clear()
   setval(v,'verbClass','Verb_Shoot')
   v.remove(v.find('pelletCount'))
  if n=='AT_hydroheliumion_D':
   # Inherit the original rifle dimensions and tech, never a second ammo user.
   import copy as pycopy
   parent=db['ThingDef']['AT_hydroheliumion_A']
   d.set('ParentName',parent.get('ParentName'))
   for attr in parent:
    if d.find(attr.tag) is None:d.append(pycopy.deepcopy(attr))
   for stat in parent.find('statBases'):
    if d.find('statBases/'+stat.tag) is None:d.find('statBases').append(pycopy.deepcopy(stat))
  if n=='AT_TriJaw' and d.tag=='AlienRace.ThingDef_AlienRace':
   tool=d.find('tools/li')
   tool.set('Class','CombatExtended.ToolCE')
   setval(tool,'armorPenetrationBlunt',4)
   setval(tool,'armorPenetrationSharp',1.8)
   setval(d.find('statBases'),'ArmorRating_Sharp',10)
   setval(d.find('statBases'),'ArmorRating_Blunt',15)
   setval(d.find('statBases'),'Suppressability',0)
   setval(d.find('statBases'),'SmokeSensitivity',0)
  if n=='AT_AcidCross' and d.tag=='ThingDef':
   maker=d.find('recipeMaker')
   setval(maker,'researchPrerequisite','Greatbow')
   replaceList(maker,'recipeUsers',['HSK_BowyerTable'])
  if n=='MakeAmmo_CrossbowBolt_AntyAcid':
   for items in d.iter('thingDefs'):
    if items.find("li[.='AntyExoskeleton']") is not None:ET.SubElement(items,'li').text='Chitin'
   setval(d,'researchPrerequisite','Greatbow')
   replaceList(d,'recipeUsers',['HSK_BowyerTable'])
  if n.startswith('Ammo_') and d.tag=='ThingDef':
   station='HSK_BowyerTable' if n.startswith('Ammo_Crossbow') else 'AntyCopyTableMachining'
   tags=d.find('tradeTags')
   if tags is None:tags=ET.SubElement(d,'tradeTags')
   ET.SubElement(tags,'li').text='CE_AutoEnableCrafting_'+station
   if n=='Ammo_AntyAcidRifle':setval(d.find('graphicData'),'color','(170,198,150)')
   if n=='Ammo_AntyAcidRed':setval(d.find('graphicData'),'color','(210,133,109)')
  # Keep original silhouette and matching race apparel offsets. Treat hair and feelers as chitin.
  if d.tag=='AlienRace.ThingDef_AlienRace':
   for channel in d.findall('.//colorChannels/li'):
    if channel.findtext('name')!='hair': continue
    for tint in channel.findall('first/options/li/only'):
     rgb=[int(v) for v in re.findall(r'\d+',tint.text)]
     if len(rgb)!=4 or max(rgb)<10:continue
     r,g,b,a=rgb
     gray=.30*r+.57*g+.13*b
     toned=[round(.55*v+.31*gray+bias) for v,bias in zip((r,g,b),(10,8,5))]
     tint.text=f'RGBA({toned[0]},{toned[1]},{toned[2]},{a})'
    if channel.find('second/color') is not None: channel.find('second/color').text='(61,56,52)'
   if n=='Anty':
    for head in d.findall('.//alienPartGenerator/customHeadDrawSize'):head.text='(0.94,0.94)'
  if d.tag=='ThingDef' and d.find('graphicData') is not None:
   g=d.find('graphicData')
   if n in ('AT_AcidRifle','AT_AcidAssaultRifle','AT_AcidLineRifle','AT_Combatglue','AT_AcidLauncher','AT_LMG','AT_AcidCross') or n.startswith('AT_hydroheliumion_'):
    setval(g,'color','(229,224,208)' if n.startswith('AT_hydro') else '(219,222,210)')
    setval(g,'drawSize',1.04 if n in ('AT_LMG','AT_AcidLauncher','AT_AcidCross') else .94)
   if n=='EggAnty_Base':
    setval(g,'drawSize',.9)
    setval(g,'color','(223,208,177)')
   if n=='Anty_breeding_Spot':setval(g,'color','(198,166,115)')
# The stock CE package has no projectile conversion for two organic weapons.
# Adapt the corresponding definitions from Workshop 3766345327, without its patch stack.
extra=ET.parse(base/'Sources/3766345327/Defs/Ammo/AntyCE_ExtraProjectiles.xml').getroot()
organic=ET.Element('Defs')
for name,kind,delay,scatter in [('AT_AcidRifle_swarmy','SwarmyAcid',4,.12),('AT_SuperAcidEjector','RedburstWeb',7,.18)]:
 d=db['ThingDef'][name]
 bullet='AntyCE_Bullet_'+kind
 projectile=extra.find(f"ThingDef[defName='{bullet}']")
 organic.append(projectile)
 db['ThingDef'][bullet]=projectile
 verb=d.find('verbs/li')
 verb.set("Class","CombatExtended.VerbPropertiesCE")
 for field in ('pelletCount','forcedMissRadius','defaultCooldownTime'):
  if verb.find(field) is not None:verb.remove(verb.find(field))
 for prop,val in dict(verbClass='CombatExtended.Verb_ShootCE',defaultProjectile=bullet,hasStandardCommand="true").items():
  setval(verb,prop,val)
 for stat,val in dict(SightsEfficiency=.7,ShotSpread=scatter,SwayFactor=1.3,Bulk=4.5 if delay==4 else 8,RangedWeapon_Cooldown=delay,RangedWeapon_DamageMultiplier=1).items():
  setval(d.find('statBases'),stat,val)
defs[stage/'HSK'/'Defs'/'AntyOrganic.xml']=organic
for path,root in defs.items():xmlsave(root,path)
exec((base/'Project/translate.py').read_text(encoding='utf-8'))
import subprocess
subprocess.run(['pwsh','-NoProfile','-File',str(base/'Project/Art/Build.ps1'),'-GamePath',str(Path(os.getenv('ANTY_GAME',base/'lab')).resolve())],check=True)
shutil.copy2(base/'Project/Art/Assemblies/HSKAntyArt.dll',stage/'1.7/Assemblies/HSKAntyArt.dll')
subprocess.run(['pwsh','-NoProfile','-File',str(base/'Project/Combat/Build.ps1'),'-GamePath',str(Path(os.getenv('ANTY_GAME',base/'lab')).resolve())],check=True)
shutil.copy2(base/'Project/Combat/Assemblies/HSK.AntyExplosion.dll',stage/'1.7/Assemblies/HSK.AntyExplosion.dll')
for path in stage.rglob('*.xml'):ET.parse(path)
for path in stage.rglob('*.zip'):
 with zipfile.ZipFile(path) as z:assert not z.testzip()
release.parent.mkdir(parents=True,exist_ok=True)
if release.exists() or stage.resolve()!=stage or release.resolve()!=release:
 raise SystemExit("Unexpected staging path")
stage.rename(release)
files=sorted(p for p in release.rglob('*') if p.is_file())
(base/'Release/SHA256SUMS').write_text(''.join(f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.relative_to(base/"Release").as_posix()}\n' for p in files),encoding='utf8',newline='\n')
print('Released',len(files),'files')
