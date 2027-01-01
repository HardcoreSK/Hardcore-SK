"""Детерминированная сборка Kurin HAR для HSK 1.7 с активными Royalty, Ideology, Biotech, Anomaly и CE."""
from pathlib import Path
from hashlib import sha256
import shutil,re,sys,xml.etree.ElementTree as ET
from Verify import ROOT
here=Path(__file__).resolve().parent
src=ROOT/'Sources'/'2326430787'
ru=ROOT/'Sources'/'3739757055'
def node(d,path):
 for part in path.split('/'):
  t=d.find(part)
  d=ET.SubElement(d,part) if t is None else t
 return d
def put(d,**kw):
 for k,v in kw.items():
  node(d,k).text=str(v)
def rm(d,*tags):
 for k in tags:
  for x in d.findall(k):d.remove(x)
def reset(d,key):
 x=node(d,key)
 x.clear()
 x.set("Inherit","False")
 return x
def li(d,key,values):
 x=reset(d,key)
 for v in values.split(): ET.SubElement(x,'li').text=v
def save(d,f):
 f.parent.mkdir(exist_ok=True,parents=True)
 ET.indent(d,space="  ")
 ET.ElementTree(d).write(f,encoding='utf-8',xml_declaration=True)
def recipe(d,gates,users,skill,speed='SmithingSpeed',unfinished='UnfinishedGun'):
 r=reset(d,'recipeMaker')
 sewing=speed=='TailoringSpeed'
 put(r,workSkill='Crafting',workSpeedStat=speed,effectWorking='Tailor' if sewing else 'Smith',
     soundWorking='Recipe_Tailor' if sewing else 'Recipe_Smith',unfinishedThingDef=unfinished)
 put(node(r,'skillRequirements'),Crafting=skill)
 li(r,'researchPrerequisites',gates)
 li(r,'recipeUsers',users)
def cost(d,**kw):
 put(reset(d,'costList'),**kw)
tech={
 'ApparelT1':'Apparel_B1',
 'ApparelT2':'Kurin_ApparelT1 ComplexClothing Apparel_B3',
 'ApparelT3':'Kurin_ApparelT2 Fabrication NobleApparel',
 'ApparelT4':'Kurin_ApparelT3 Kurin_CombatT3 Kurin_Flower PoweredArmor Metals_C3',
 'CombatT2':'Kurin_ApparelT1 Smithing LongBlades',
 'CombatT3':'Kurin_CombatT2 Machining FlakArmor',
 'CombatT4':'Kurin_CombatT3 Charge_weapons_D ChargedShot',
 'Flower':'Hydroponics AdvancedFabrication',
 'Mechtech':'Kurin_ApparelT3 StandardMechtech AdvancedFabrication',
 'Turret':'Smithing Ballista_B1 RecurveBow'}
# ammo, projectile, capacity, reload, burst, delay, range, warmup, cooldown, spread, sway, sights, recoil, mass, bulk, value, research, mechanical component
guns={
'Assault_Rifle':('556x45mmNATO','556x45mmNATO_FMJ',30,2.1,3,5,45,.65,.44,.055,1.14,1.04,1.25,3.55,10.5,1450,'Rifles_C2','Rifle'),
'Carbine':('556x45mmNATO','556x45mmNATO_FMJ',24,1.8,4,4,36,.48,.39,.072,1.27,.95,1.45,2.85,8.2,1200,'Rifles_C2','Rifle'),
'Sniper_Rifle':('762x51mmNATO','762x51mmNATO_FMJ',8,3,1,1,75,1.7,1.3,.019,.78,1.55,2.4,5.75,13.7,1850,'PrecisionRifling Sniper_rifles_C1','Sniper'),
'Shotgun':('12Gauge','12Gauge_Buck',8,3.9,1,1,25,.45,.65,.12,1.48,.86,2.7,3.65,10,1100,'Shotgun_C2','Shotgun'),
'Charge_Rifle':('6x24mmCharged','6x24mmCharged',36,2.2,4,4,51,.7,.5,.04,.96,1.15,1.1,4.2,11,2850,'','Charged'),
'Charge_Shotgun':('15x65mmDiffusingCharged','15x65mmDiffusingCharged_Buck',10,3.2,1,1,30,.62,.75,.095,1.15,1.02,2.4,4.85,11.8,2900,'','Charged'),
'Mechanic_Charge_Rifle':('6x24mmCharged','6x24mmCharged',24,2.2,2,5,40,.62,.6,.052,1,1.1,1.1,4,10,3450,'Kurin_Mechtech HighMechtech','Charged'),
'Surigum':('KurinBlade','Kurin_Bullet_Surigum',6,2.6,1,1,16,.45,.65,.2,1.3,.8,.1,.55,2,185,'',''),
'box':('Arrow','Projectile_Arrow_Flame',20,8,10,5,39,1.2,4,.28,1.8,.85,.15,18,24,0,'','')}
def tools(d,sharp=False):
 for t in d.findall('tools/li'):
  t.set('Class','CombatExtended.ToolCE')
  cut=sharp and t.findtext('capacities/li')!='Blunt'
  put(t,armorPenetrationBlunt=round(float(t.findtext('power'))*.23,2),armorPenetrationSharp=2.6 if cut else .25)
def firearm(d,name):
 a,bullet,cap,reload,burst,delay,rng,warm,cool,spread,sway,sights,recoil,mass,bulk,price,gates,part=guns[name]
 turret=name=='box'
 blade=name=='Surigum'
 energy=part=='Charged'
 b=node(d,'statBases')
 rm(b,'AccuracyTouch','AccuracyShort','AccuracyMedium','AccuracyLong')
 put(b,Mass=mass,Bulk=bulk,SightsEfficiency=sights,ShotSpread=spread,SwayFactor=sway,RangedWeapon_Cooldown=cool)
 if not turret:
  put(b,MarketValue=price,WorkToMake=5500 if blade else 36000 if energy else 21000)
  put(d,techLevel='Medieval' if blade else 'Spacer' if energy else 'Industrial')
  if blade:
   recipe(d,'Kurin_CombatT2','FueledSmithy ElectricSmithy',6,unfinished='UnfinishedWeapon')
   cost(d,WroughtIron=10,ComponentMedieval=2)
  else:
   if energy:
    recipe(d,'Kurin_CombatT4 '+gates,'MechWeaponCraftingWorkTable',16)
    cost(d,Charged_Component=1,Weapon_Parts=5,ComponentSpacer=8,Plasteel=40,Plastic=25,**({'SignalChip':2} if name.startswith('Mechanic') else {}))
   else:
    recipe(d,'Kurin_CombatT3 '+gates,'AdvWeaponCraftingWorkTable',13)
    cost(d,Weapon_Parts=4,ComponentIndustrial=5,Steel=20,Plastic=15,**{part+'_Component':1})
   put(node(d,'graphicData'),texPath='KurinHSK/'+name)
  tools(d,blade)
  tags=' '.join(s.text for s in d.findall('weaponTags/li') if s.text.startswith('Kurin_'))
  li(d,'weaponTags',tags+('' if blade else ' CE_AI_Shotgun' if 'Shotgun' in name else ' CE_AI_Rifle'))
  li(d,'tradeTags','WeaponRanged Kurin_Weapons')
 v=d.find('verbs/li')
 sound=v.findtext('soundCast')
 tail=v.findtext('soundCastTail')
 v.clear()
 v.set('Class','CombatExtended.VerbPropertiesCE')
 put(v,verbClass='CombatExtended.Verb_ShootCE',hasStandardCommand='true',recoilAmount=recoil,
     defaultProjectile=bullet if blade or turret else 'Bullet_'+bullet,warmupTime=warm,range=rng,burstShotCount=burst,ticksBetweenBurstShots=delay)
 if turret:put(v,minRange=6)
 if sound:put(v,soundCast=sound)
 if tail and not turret:put(v,soundCastTail=tail)
 if not blade and not turret:put(v,muzzleFlashScale=8)
 comps=node(d,'comps')
 if not turret:
  fire=ET.SubElement(comps,'li',Class='CombatExtended.CompProperties_FireModes')
  put(fire,aiUseBurstMode=str(burst>1).lower(),aiAimMode='AimedShot')
  if burst>2:put(fire,aimedBurstShotCount=burst-1)
 ammo=ET.SubElement(comps,'li',Class='CombatExtended.CompProperties_AmmoUser')
 put(ammo,magazineSize=cap,reloadTime=reload,ammoSet='AmmoSet_'+a)
armors={
 'Kurin_Middle_Body_Armor':(5.2,11,4.6,5.5,1.8),
 'Kurin_OnSkin_Military_Uniform':(1.7,4.1,1.2,2.3,.68),
 'Kurin_OnSkin_Armored_Gothic_Dress':(2.2,4.8,1.55,2.8,.78),
 'Kurin_OnSkin_Bikini_Armor':(2.5,6,2.1,3.1,.9),
 'Kurin_Overhead_Bikini_Armor_Headgear':(3.2,6,1.05,1.8,.52),
 'Kurin_Overhead_Military_Helmet':(6.7,13,1.6,2.5,.7),
 'Kurin_Redfox_Helmet':(15,28,2.6,3,.85),
 'Kurin_Redfox_Armor':(16,30,18,18,5),
 'Kurin_Waterfox_Armor':(3.5,7,2.8,4,.84),
 'Kurin_Overhead_Mechanic_Goggles':(2.1,4,.45,1.1,.35),
 'Kurin_OnSkin_Mechanic_Clothing':(2.8,6,2,3.3,.85)}
tailors='Kurin_Tailoring_Bench Kurin_Electric_Tailoring_Bench'
armorTech={
 'Kurin_Middle_Body_Armor':'Kurin_CombatT2 FlakArmor',
 'Kurin_Overhead_Goggles':'Kurin_ApparelT2 Metals_C1',
 'Kurin_Waterfox_Armor':'Kurin_ApparelT4',
 'Kurin_Overhead_Mechanic_Goggles':'Kurin_Mechtech',
 'Kurin_OnSkin_Mechanic_Clothing':'Kurin_Mechtech HighMechtech',
 'Kurin_Portable_Bandwidth_Node':'Kurin_Mechtech HighMechtech'}
def clothing(d,n):
 parent=d.get('ParentName','')
 overhead='Overhead' in parent
 lower='Underwear' in parent
 b=node(d,'statBases')
 if n in armors:
  sharp,blunt,mass,bulk,worn=armors[n]
  put(b,ArmorRating_Sharp=sharp,ArmorRating_Blunt=blunt,Mass=mass,Bulk=bulk,WornBulk=worn,StuffEffectMultiplierArmor=.08)
 else:put(b,Bulk=.55 if overhead or lower else 2,WornBulk=.15 if overhead or lower else .45)
 if n in ('Kurin_Overhead_Mechanic_Goggles','Kurin_Overhead_Black_Wedding_Headwear','Kurin_Overhead_White_Wedding_Headwear','Kurin_OnSkin_Hot_Pants','Kurin_OnSkin_Makeshift_Dress'):
  d.find('apparel/layers').set('Inherit','False')
 if n in armorTech:
  recipe(d,armorTech[n],tailors,12 if ('Mechanic' in n or 'Bandwidth' in n or 'Waterfox' in n) else 8,'TailoringSpeed','UnfinishedApparel')
 if n in ['Kurin_Kid_Hat','Kurin_Kid_Sweater','Kurin_OnSkin_Kid_Shirt']:
  rm(d,'recipeMaker')
 if n=='Kurin_OnSkin_Makeshift_Dress':
  recipe(d,'Apparel_A2','CraftingSpot HandTailoringBench '+tailors,2,'TailoringSpeed','UnfinishedApparel')
 if n in ('Kurin_Redfox_Helmet','Kurin_Redfox_Armor','Kurin_Waterfox_Armor','Kurin_Portable_Bandwidth_Node') or 'Mechanic' in n:
  put(d,techLevel='Spacer')
 for x in d.findall('costList/Uranium'):x.tag='DepletedUranium'
 for x in d.findall('costList/Cloth'):x.tag='Flaxcloth'
 if n=='Kurin_Overhead_Military_Helmet':
  cost(d,Flaxcloth=12,ComponentIndustrial=1)
 if n=='Kurin_OnSkin_Military_Uniform':
  cost(d,Flaxcloth=16,ComponentIndustrial=1)

def adapt(d,n,file):
 for ref in d.findall('recipeMaker/researchPrerequisite')+d.findall('recipeMaker/researchPrerequisites/li'):
  if ref.text=='Kurin_CombatT1':ref.text='Kurin_CombatT2'
 if d.tag=='ResearchProjectDef':
  key=n.removeprefix('Kurin_')
  li(d,'prerequisites',tech[key])
  put(d,techLevel='Medieval' if key in ['ApparelT1','ApparelT2','CombatT2','Turret'] else 'Spacer' if key in ['CombatT4','ApparelT4','Mechtech'] else 'Industrial')
 if d.tag=='PawnKindDef':
  tags=' '.join(k.text for k in d.findall('weaponTags/li'))
  if any(k in tags for k in ['Kurin_Rifle','Kurin_Shotgun','Kurin_Carbine','Kurin_Sniper_Rifle']):
   put(reset(d,'weaponMoney'),min=1900 if 'Sniper' in tags else 1500,max=2250)
  if n=='Kurin_Ninja':
   for i in list(d.findall('apparelRequired/li')):
    if i.text=='Apparel_ShieldBelt':d.find('apparelRequired').remove(i)
  if n in ('Kurin_Commander_ranged','Kurin_Commader_melee'):
   li(d,'weaponTags','Kurin_Rifle' if n.endswith('ranged') else 'Kurin_Ceremonial_Sword')
   put(reset(d,'weaponMoney'),min=1900,max=2550)
 if n=='InstallTailBlade' and d.tag=='RecipeDef':
  d.set('ParentName','SurgeryFlesh')
  put(d,workerClass='Recipe_InstallArtificialBodyPart',workAmount=2500)
  d.find('ingredients').set('Inherit','False')
  d.find('fixedIngredientFilter').set('Inherit','False')
 if n=='KurinTailBlade' and d.tag=='HediffDef':
  for comp in d.findall('comps/li'):
   tools(comp,True)
   for attack in comp.findall('tools/li'):rm(attack,'armorPenetration')
 if n=='Kurin_Race':
  ET.SubElement(d.find('recipes'),'li').text='InstallTailBlade'
  # HSK already supplies CE inventory via BasePawn. ToolCE prevents a second HAR autopatch.
  melee=d.find('tools')
  melee.set('Inherit','False')
  for extra in list(melee)[4:]:melee.remove(extra)
  tools(d,True)
  # Оставляем торговый талант в переговорах. Без второго множителя цены.
  rm(d.find('statBases'),'SellPriceFactor')
  put(d.find('statBases'),NegotiationAbility=1.12,SocialImpact=1.12)
  for ch in d.findall('.//colorChannels/li'):
   if ch.findtext('name')=='hair':
    for opt in ch.findall('first/options/li'):
     val=opt.find('only')
     if val is None:continue
     colors=list(map(float,re.findall(r'[\d.]+',val.text)))
     if len(colors)!=4:continue
     r,g,b,a=colors
     if max(colors)<=1:r,g,b=r*255,g*255,b*255
     y=.26*r+.62*g+.12*b
     val.text='RGBA('+','.join(str(round(.68*c+.24*y)) for c in [r,g,b])+',255)'
  if (here/'Art').exists():
   for path in ['alienRace/graphicPaths/head/path','alienRace/graphicPaths/head/headtypeGraphics/Kurin_Head']:
    d.find(path).text='KurinHSK/Head'
 if n=='Kurin_Head' and (here/'Art').exists():put(d,graphicPath='KurinHSK/Head')
 if n=='Kurin_GlitterWorldCharm':put(node(d,'statFactors'),NegotiationAbility=1.08)
 if d.tag=='FactionDef' and n.startswith('Kurin_'):
  put(d,factionIconPath='KurinHSK/'+{'Kurin_Faction':'Republic','Kurin_Faction_Hostile':'Foxes','Kurin_PlayerFaction':'Colony'}[n])
  li(d,'colorSpectrum','(151,75,47)' if n.endswith('Hostile') else '(76,118,121)')
 if d.tag!='ThingDef':return
 if 'Apparel' in file.parts:
  caps={'TradePriceImprovement':.02 if 'Hair_Pin' in n else .04,'NegotiationAbility':.08,'SocialImpact':.12,
        'WorkSpeedGlobal':.08, 'MechBandwidth':6 if 'Bandwidth' in n else 4 if 'Clothing' in n else 2,
        'ButcheryMechanoidEfficiency':.12,'WorkSpeedGlobalOffsetMech':.08,'SubcoreEncodingSpeed':.2,
        'MeleeHitChance':1,'MeleeDodgeChance':2,'ShootingAccuracyPawn':1,'MoveSpeed':.2}
  for stat in d.findall('equippedStatOffsets/*'):
   if stat.tag in caps:stat.text=str(min(float(stat.text),caps[stat.tag]))
  if 'Wedding_Headwear' in n:rm(d,'equippedStatOffsets')
  if n=='Kurin_Redfox_Helmet':
   li(d,'apparel/renderSkipFlags','Hair')
   put(node(d,'graphicData'),texPath='KurinHSK/Redfox')
   put(node(d,'apparel'),wornGraphicPath='KurinHSK/Redfox',useWornGraphicMask='false')
  if d.get('Name')=='Kurin_ApparelBase':
   put(node(d,'recipeMaker'),workSpeedStat='TailoringSpeed')
   # Оба стола работают через штатный DoBillsMakeApparel.
  if n and not d.get('Abstract'):clothing(d,n)
 if n in tailors.split():
  manual=n=='Kurin_Tailoring_Bench'
  art=d.find('graphicData')
  rm(art,'color')
  put(art,shaderType='Cutout',drawSize='(3,3)' if manual else '(2,2)',texPath='KurinHSK/'+('Manual' if manual else 'Electric'))
  if n=='Kurin_Tailoring_Bench':
   rm(d,'comps','placeWorkers')
   put(node(d,'building'),unpoweredWorkTableWorkSpeedFactor=1)
   cost(d,WoodPlank=45,WroughtIron=12,ComponentMedieval=3)
   put(node(d,'statBases'),WorkTableWorkSpeedFactor=.65)
  else:
   li(d,'researchPrerequisites','Kurin_ApparelT1 Electricity Fabrication')
   cost(d,WoodPlank=25,Steel=20,ComponentIndustrial=3)
 if n=='Kurin_FakeTail':
  recipe(d,'Kurin_ApparelT2 Prosthetics',tailors,6,'TailoringSpeed','UnfinishedApparel')
  cost(d,Flaxcloth=30,WroughtIron=8)
 if n in ('Kurin_BionicTail','Kurin_BionicEar','KurinTailBlade','Kurin_MechanitorEar'):
  recipe(d,'Bionics'+(' Kurin_Mechtech HighMechtech' if n=='Kurin_MechanitorEar' else ''),'TableBionics',12,unfinished='UnfinishedHealthItemBionic')
  for x in d.findall('costList/Cloth'):x.tag='Flaxcloth'
 if n=='DRNTF_NooseTrap':
  cost(d,Flaxcloth=5)
  li(d,'researchPrerequisites','Apparel_A2')
 if n.startswith('Kurin_MeleeWeapon_'):
  pole=n.endswith('Polearm')
  tools(d,True)
  recipe(d,'Kurin_CombatT3 ChargedShot' if pole else 'Kurin_CombatT2','ElectricSmithy' if pole else 'FueledSmithy ElectricSmithy',12 if pole else 8,unfinished='UnfinishedWeapon')
  put(d,costStuffCount=60 if pole else 35)
  cost(d,**({'Charged_Component':1,'ComponentIndustrial':4} if pole else {'ComponentMedieval':3}))
  put(node(d,'statBases'),Bulk=8 if pole else 4)
 if n.startswith('Kurin_Gun_'):firearm(d,n[10:])
 if n=='Kurin_boxlauncher':firearm(d,'box')
 if n=='Kurin_FireTurret':
  put(d,thingClass='CombatExtended.Building_TurretGunCE')
  for i in list(d.findall('comps/li')):
   if i.get('Class') in ('CompProperties_Refuelable','CompProperties_Breakdownable'):d.find('comps').remove(i)
  cost(d,WoodPlank=120,WroughtIron=40,ComponentMedieval=8)
 if n=='Kurin_Bullet_Surigum':
  d.set('ParentName','SK_BaseBullet')
  p=reset(d,'projectile')
  p.set('Class','CombatExtended.ProjectilePropertiesCE')
  put(p,damageDef='Cut',damageAmountBase=13,speed=46,armorPenetrationSharp=1.5,armorPenetrationBlunt=5,
      preExplosionSpawnThingDef='Ammo_KurinBlade',preExplosionSpawnChance=.65)
RUS={
'Kurin_Tailoring_Bench.label':'ручной швейный стол курин (3×1)',
'Kurin_Tailoring_Bench.description':'Длинный раскройный стол с механической швейной машиной. Работает без электричества со скоростью 65% от обычной.',
'Kurin_Electric_Tailoring_Bench.label':'электрический швейный стол курин (2×1)',
'Kurin_FireTurret.description':'Осадное орудие с расчётом из одного бойца. Выпускает залп из десяти стрел. Зажигательные стрелы можно изготовить в мастерской лучника.',
'Kurin_boxlauncher.label':'пусковая установка хвачхи',
'Kurin_Gun_Surigum.label':'перевязь для метательных ножей курин',
'Kurin_Gun_Surigum.description':'Перевязь с шестью гнёздами для метательных ножей. Клинки куют отдельно. После боя часть ножей можно подобрать.',
'Kurin_Gun_Assault_Rifle.description':'Штурмовая винтовка Республики под патрон 5,56×45 мм. Магазин на 30 патронов, короткая очередь по три выстрела.',
'Kurin_Gun_Carbine.description':'Облегчённый карабин курин под патрон 5,56×45 мм. Удобен в ближнем бою, уступает полноразмерной винтовке в дальности стрельбы.',
'Kurin_Gun_Sniper_Rifle.description':'Винтовка разведчиц Республики с оптическим прицелом. Использует патроны 7,62×51 мм.',
'Kurin_Gun_Shotgun.description':'Магазинный дробовик курин 12-го калибра для коротких дистанций.',
'Kurin_Gun_Charge_Shotgun.description':'Штурмовой энергетический дробовик Республики под рассеивающие заряды 15×65 мм.',
'Kurin_Gun_Charge_Rifle.description':'Энергетическая винтовка Аолары. Стреляет очередями по четыре заряда 6×24 мм.',
'Kurin_Gun_Mechanic_Charge_Rifle.description':'Короткая импульсная винтовка механитора под заряды 6×24 мм. Встроенные инструменты ускоряют сборку и ремонт механоидов.',
}
def orders(out):
 # Generated Def labels need the accusative, including nouns after modifiers.
 result=ET.Element('LanguageData')
 captions={}
 for f in out.glob('**/Languages/Russian/DefInjected/ThingDef/*.xml'):
  for field in ET.parse(f).getroot():
   if field.tag.endswith('.label'):captions[field.tag[:-6]]=field.text
 for row in (here/'Orders.txt').read_text('utf8').splitlines():
  ident,sew=row.split()
  text=captions[ident]
  for nominative,accusative in [('зимняя','зимнюю'),('летняя','летнюю'),('ая ','ую '),('рубашка','рубашку'),('футболка','футболку'),
     ('шляпа','шляпу'),('шапка','шапку'),('заколка','заколку'),('броня','броню'),('пижама','пижаму'),('одежда','одежду'),
     ('форма','форму'),('винтовка','винтовку')]:
   text=text.replace(nominative,accusative) if nominative!='ая ' else re.sub(r'(^| )([а-яё]+)ая ',r'\1\2ую ',text)
  text=text.replace('рыжую лиса','рыжая лиса')
  act,ongoing=('сшить','Шьёт') if sew=='1' else ('изготовить','Изготавливает')
  if 'Armor' in ident or 'Helmet' in ident or 'Goggles' in ident or 'Pin' in ident or 'Bandwidth' in ident:act,ongoing='изготовить','Изготавливает'
  for field,value in [('label',act+' '+text),('description',act.capitalize()+' '+text+'.'),('jobString',ongoing+' '+text+'.')]:
   ET.SubElement(result,'Make_'+ident+'.'+field).text=value
 save(result,out/'Languages/Russian/DefInjected/RecipeDef/Orders.xml')
def translate(out):
 for folder in ('Languages/Russian','Biotech/Languages/Russian'):
  for f in (ru/folder).rglob('*'):
   if not f.is_file():continue
   dst=out/f.relative_to(ru)
   dst.parent.mkdir(parents=True,exist_ok=True)
   if f.suffix!='.xml':
    shutil.copyfile(f,dst)
    continue
   d=ET.parse(f).getroot()
   for k in list(d):
    if k.tag.startswith(('Kurin_Race.tools.4.','Kurin_Race.tools.5.','Kurin_FireTurret.comps.')) or k.tag.split('.')[0] in omitted:
     d.remove(k)
    elif k.tag=='Kurin_Fertile.customEffectDescriptions':
     text=k.findtext('li')
     k.clear()
     k.tag='Kurin_Fertile.customEffectDescriptions.0'
     k.text=text
    elif '.scenario.parts.' in k.tag and k.tag.endswith('.text'):
     k.tag=re.sub(r'parts\.(\d+)\.text',lambda m:'parts.'+str(int(m[1])-1)+'.text',k.tag)
    elif k.tag in RUS:k.text=RUS[k.tag]
   if len(d):save(d,dst)
 for kind,values in {
 'CombatExtended.AmmoCategoryDef':{'KurinBlade.label':'метательный нож','KurinBlade.description':'Сбалансированный метательный нож для перевязи курин.'},
 'CombatExtended.AmmoSetDef':{'AmmoSet_KurinBlade.label':'метательные ножи курин'},
 'ThingDef':{'Ammo_KurinBlade.label':'метательный нож курин','Ammo_KurinBlade.description':'Сбалансированный железный клинок. Уцелевшие после броска ножи можно собрать и использовать снова.'},
 'RecipeDef':{'MakeAmmo_KurinBlade.label':'выковать метательные ножи курин ×12','MakeAmmo_KurinBlade.description':'Выковать двенадцать клинков для перевязи курин.','MakeAmmo_KurinBlade.jobString':'Куёт метательные ножи.'}}.items():
  root=ET.Element('LanguageData')
  put(root,**values)
  save(root,out/'Languages/Russian/DefInjected'/kind/'HSK.xml')
omitted=set()
def main(dest):
 out=dest/'Mods/Kurin17'
 if len(list((here/'Art').glob('*.png')))!=25:raise ValueError('Run Art.ps1 first')
 if out.exists():raise RuntimeError('Для сборки нужен чистый каталог назначения')
 for part in ('About','Textures','Sounds','Languages/English/Strings','1.7/Assemblies','1.7/Patches','Biotech/Patches','Biotech/Textures'):
  for f in (src/part).rglob('*'):
   if f.is_file() and f.suffix.lower() in ['.dll','.png','.xml','.wav','.mp3','.txt'] and f.name not in ['PublishedFileId.txt','Manifest.xml'] and '!' not in f.name:
    target=out/f.relative_to(src)
    if f.name=='Mechanic_Gogglesr_north.png':target=target.with_name('Mechanic_Goggles_north.png')
    target.parent.mkdir(exist_ok=True,parents=True)
    shutil.copyfile(f,target)
 for p in ('1.7','Biotech'):
  for f in sorted((src/p/'Defs').rglob('*.xml')):
   root=ET.parse(f).getroot()
   for d in list(root):
    n=d.findtext('defName','')
    if n=='kurin_hwatcha_arrow' or (n.startswith('Kurin_Bullet_') and n!='Kurin_Bullet_Surigum'):
     omitted.add(n)
     root.remove(d)
    else:adapt(d,n,f)
   save(root,out/f.relative_to(src))
 shutil.copyfile(here/'Ammo.xml',out/'1.7/Defs/Weapon/HSK_Ammo.xml')
 shutil.copytree(here/'Art',out/'Textures/KurinHSK')
 save(ET.fromstring('<loadFolders><v1.7><li>/</li><li>1.7</li><li IfModActive="Ludeon.Rimworld.Biotech">Biotech</li></v1.7></loadFolders>'),out/'LoadFolders.xml')
 about=ET.parse(src/'About/About.xml').getroot()
 reset(about,'supportedVersions').clear()
 ET.SubElement(about.find('supportedVersions'),'li').text='1.7'
 about.find('description').text='Локальная адаптация для русской HSK 1.7. Исходная раса — Seioch, MaroonToon и Ninedaylongbow (2326430787). Русский перевод — Maxwell (3739757055), с правками под HSK. Требуется профиль с Royalty, Ideology, Biotech, Anomaly, HAR и Combat Extended.'
 for mod in ['skyarkhangel.hsk','ceteam.combatextended','ludeon.rimworld.biotech']:
  ET.SubElement(about.find('loadAfter'),'li').text=mod
 ET.SubElement(node(about,'loadBefore'),'li').text='skyarkhangel.hsk.core'
 save(about,out/'About/About.xml')
 translate(out)
 orders(out)
 for f in out.rglob('*.xml'):ET.parse(f)
 files=sorted(f for f in out.rglob('*') if f.is_file())
 sums=''.join(sha256(f.read_bytes()).hexdigest()+'  '+f.relative_to(dest).as_posix()+'\n' for f in files)
 (dest/'SHA256SUMS').write_bytes(sums.encode())
 print(len(files),sha256(sums.encode()).hexdigest())
if __name__=='__main__':main(Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'Release')





