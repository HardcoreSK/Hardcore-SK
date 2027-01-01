"""Build the two private-use packages from pinned Workshop files and local HSK combat data."""
import xml.etree.ElementTree as ET
import hashlib,sys,shutil
from pathlib import Path
from copy import deepcopy as clone
here=Path(__file__).resolve().parent
root=here.parent
source=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else root/'Sources'
out=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else root/'Release'
new=out/'Mods'
r=new/'Rabbie17'
b=new/'HSK_RabbieBridge'
if new.exists() and any(new.iterdir()):raise SystemExit('Build into a clean output folder')
src=source/'1837246563'
ru=source/'3614461220'/'1.6'
def sha(f): return hashlib.sha256(f.read_bytes()).hexdigest()
listed={}
for mod,manifest in ((src,'806856452937588719'),(ru.parent,'3135471093263611716')):
    listed[mod]=set()
    if (mod/'.DepotDownloader').exists() and not (mod/'.DepotDownloader'/('294100_'+manifest+'.manifest')).is_file():raise ValueError('Wrong Workshop manifest for '+mod.name)
    listing=here/(mod.name+'.sha256')
    if not listing.exists():raise ValueError('Missing source checksums')
    for line in listing.read_text(encoding='utf8').splitlines():
        h,f=line.split('  ',1)
        if sha(mod/f)!=h:raise ValueError(f)
        listed[mod].add(f)
def save(x,path):
    path.parent.mkdir(parents=True,exist_ok=True)
    ET.indent(x,space='  ')
    ET.ElementTree(x).write(path,'utf-8',xml_declaration=True)
def add(x,k,v=None,**a):
    t=ET.SubElement(x,k,a)
    if v!=None:t.text=str(v)
    return t
def drop(x,*keys):
    for k in keys:
        for i in x.findall(k):x.remove(i)
def put(x,k,v=None,**a):
    drop(x,k)
    return add(x,k,v,**a)
def putlist(x,k,values):
    t=put(x,k,Inherit='False')
    for v in values:add(t,'li',v)
def get(x,k):
    t=x.find(k)
    if t is None:t=add(x,k)
    return t
for rel in sorted(listed[src]):
    if Path(rel).suffix.lower() not in ('.xml','.txt','.wav','.mp3','.png'):continue
    (r/rel).parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(src/rel,r/rel)
meta=ET.parse(r/'About/About.xml').getroot()
putlist(meta,'supportedVersions',['1.7'])
meta.find('supportedVersions').attrib.clear()
drop(meta,'modDependenciesByVersion')
meta.find('description').text='Лунные кролики и их империя. Личная сборка для ХСК 1.7 с Combat Extended, Biotech, Ideology, Anomaly и Royalty. Включите также HSK_RabbieBridge. Авторы оригинала — Runne и Latki. Пользовательская адаптация, без права распространения.'
for mid,name in [('skyarkhangel.hsk','Hardcore SK'),('ceteam.combatextended','Combat Extended'),('ludeon.rimworld.biotech','Biotech'),('ludeon.rimworld.royalty','Royalty'),('ludeon.rimworld.ideology','Ideology'),('ludeon.rimworld.anomaly','Anomaly')]:
    li=add(meta.find('modDependencies'),'li')
    add(li,'packageId',mid);add(li,'displayName',name)
    if not mid.startswith('ludeon.'):add(li,'downloadUrl','https://github.com/skyarkhangel/Hardcore-SK')
add(add(meta,'loadBefore'),'li','skyarkhangel.hsk.core')
save(meta,r/'About/About.xml')
save(ET.fromstring('''<ModMetaData><name>ХСК · Лунная империя</name><author>HSK local</author>
<packageId>hsk.local.rabbiebridge</packageId><supportedVersions><li>1.7</li></supportedVersions>
<modDependencies><li><packageId>RunneLatki.RabbieRaceMod</packageId><displayName>Rabbie The Moonrabbit race</displayName><steamWorkshopUrl>https://steamcommunity.com/sharedfiles/filedetails/?id=1837246563</steamWorkshopUrl></li>
<li><packageId>skyarkhangel.hsk.core</packageId><displayName>HSK Core</displayName><downloadUrl>https://github.com/skyarkhangel/Hardcore-SK</downloadUrl></li>
<li><packageId>hsk.custom.integration17</packageId><displayName>HSK Integration 1.7</displayName><downloadUrl>file:///G:/Games/HSK/Mods/HSK_Custom_Compatibility/</downloadUrl></li></modDependencies>
<loadBefore><li>hsk.local.ratkinbridge</li></loadBefore>
<description>Русская версия лунных рабби для ХСК. Имена, предыстории и перевод на основе работы Hugrid (3614461220), адаптация для 1.7. Прогрессия, фильтрация планетариума, медицина, боеприпасы и оформление. Только для личной игры.</description></ModMetaData>'''),b/'About/About.xml')
sources={f:ET.parse(f).getroot() for f in (r/'1.7/Defs').rglob('*.xml')}
defs={(x.tag,x.findtext('defName',x.get('Name'))):x for xml in sources.values() for x in xml}
thing=lambda n:defs['ThingDef',n]
research=lambda n:defs['ResearchProjectDef',n]
ext=ET.Element('Defs')
refs={x.findtext('defName'):x for x in ET.parse(here/'Combat.xml').getroot()}
race=defs['AlienRace.ThingDef_AlienRace','Rabbie']
stats=race.find('statBases')
put(race.find('alienRace/generalSettings/alienPartGenerator'),'customPortraitDrawSize','(0.76, 0.76)')
for k,v in dict(MeleeDodgeChance=.225,MeleeCritChance=.1,MeleeParryChance=.17,CarryWeight=33,CarryBulk=18).items():put(stats,k,v)
for tool in race.findall('tools/li'):
    tool.set('Class','CombatExtended.ToolCE')
    put(tool,'armorPenetrationBlunt','1.6')
    if tool.findtext('capacities/li')=='Bite':put(tool,'armorPenetrationSharp',1)
    drop(tool,'surpriseAttack')
for q in refs['Human'].findall('comps/li'):get(race,'comps').append(clone(q))
add(race.find('race/hediffGiverSets'),'li','Human')
for q in defs['BodyDef','Rabbie'].findall('.//parts/li'):
    label=q.findtext('customLabel','')
    part=q.findtext('def')
    group=None
    if part in ('Arm','Shoulder','Ear') and label:group=('HSK_' if part=='Ear' else '')+label.split()[0].title()+part
    if 'middle finger' in label:group='MiddleFingers'
    if part=='RB_RabbitTail':group='HSK_Tail'
    if group:add(get(q,'groups'),'li',group)
for n in ('InstallBionicTail',):
    rec=defs['RecipeDef','RB_'+n];put(rec,'researchPrerequisite','Prosthesis_install_D3')
    put(rec.find('skillRequirements'),'Medicine',10)
putlist(thing('RB_BionicTail').find('recipeMaker') if thing('RB_BionicTail').find('recipeMaker') is not None else add(thing('RB_BionicTail'),'recipeMaker'),'recipeUsers',['RB_MoonTableMachining'])
put(thing('RB_BionicTail').find('recipeMaker'),'researchPrerequisite','Bionics')
# All armed kinds get a private role tag. CE generates reserves using this extension.
byRole={'RB_RGunner':'RB_ChargedBoltActionRifle','RB_Wanderer':'RBPDW'}
for (typ,n),x in defs.items():
    if typ!='PawnKindDef' or x.find('weaponTags') is None:continue
    tag=byRole.get(n,x.findtext('weaponTags/li'))
    putlist(x,'weaponTags',[tag])
    put(x,'weaponMoney','4500~5500',Inherit='False')
    if n.startswith('RB_F') or n=='RB_RGunner':put(x,'apparelMoney','4000~6400',Inherit='False')
    ex=add(get(x,'modExtensions'),'li',Class='CombatExtended.LoadoutPropertiesExtension')
    add(ex,'primaryMagazineCount','3~5' if n!='RB_FMachinegunner' else '2~3')
    if n in ('RB_FSniper','RB_FMachinegunner','RB_FRifle','RB_FRifleGL','RB_FSapper','RB_RGunner'):
        add(add(put(x,'skills'),'li'),'skill','Shooting')
        add(x.find('skills/li'),'range','12~18' if n=='RB_FSniper' else '10~16' if n=='RB_RGunner' else '7~14')
    opt=get(get(x,'inventoryOptions'),'subOptionsTakeAll')
    if not x.findall('.//thingDef[.="RefinedPlanetarium"]'):
        li=add(opt,'li');add(li,'thingDef','RefinedPlanetarium');add(li,'countRange','1~2')
    if n in ('RB_FSniper','RB_FMachinegunner'):
        li=add(opt,'li');add(li,'thingDef','Ammo_762x51mmNATO_FMJ' if n=='RB_FSniper' else 'Ammo_556x45mmNATO_FMJ');add(li,'countRange','20~25' if n=='RB_FSniper' else '120~120')
    if n=='RB_FRifleGL':
        li=add(opt,'li');add(li,'thingDef','Ammo_40x46mmGrenade_HE');add(li,'countRange','2~3')
# Restrict every weapon to its own production chain and preserve original weapon sounds.
weaponMap={'PDW':'MP5Gun','AR':'AssaultRifle','DMR':'SniperRifle','HG':'Autopistol','MG':'HHMG','SG':'PumpShotgun','AT':'RPG','CH':'ChargeRifle'}
weaponNames={'PDW':'пистолет-пулемёт рабби','AR':'штурмовая винтовка рабби','DMR':'снайперская винтовка рабби','HG':'пистолет рабби','MG':'ручной пулемёт рабби','SG':'дробовик рабби','AT':'гранатомёт рабби','CH':'импульсная винтовка рабби'}
calibers=['9×19 мм','5,56×45 мм','7,62×51 мм','.45 ACP','5,56×45 мм','12 калибр','РПГ-7','6×24 мм']
labels={}
for kind,gun in weaponMap.items():
    base='RB_ChargedBoltActionRifle' if kind=='CH' else 'RB_F_'+kind
    ref=refs['Gun_'+gun]
    for ec in ([False,True] if kind in ('AR','DMR','HG','MG','SG') else [False]):
        n=base+('EC' if ec else '')
        x=thing(n)
        sound=x.findtext('verbs/li/soundCast')
        cost=x.find('statBases/WorkToMake').text
        drop(x,'comps','tools','verbs','weaponClasses','statBases','researchPrerequisites','equippedStatOffsets')
        for k in ['comps','tools','verbs','weaponClasses','statBases']:
            if ref.find(k) is not None:
                t=clone(ref.find(k));t.set('Inherit','False');x.append(t)
        st=x.find('statBases');put(st,'WorkToMake',max(int(cost),12000))
        put(st,'MarketValue',int(float(st.findtext('MarketValue'))*(1.34 if ec else 1.10)))
        v=x.find('verbs/li')
        if sound and kind!='AT':put(v,'soundCast',sound)
        if kind=='CH':
            put(v,'range',63);put(v,'warmupTime',1.8);put(v,'burstShotCount',1)
            put(st,'RangedWeapon_Cooldown',1.8);put(st,'ShotSpread',.045)
            put(x.find('comps/li[@Class="CombatExtended.CompProperties_AmmoUser"]'),'magazineSize',8)
            put(x.find('comps/li[@Class="CombatExtended.CompProperties_FireModes"]'),'aimedBurstShotCount',1)
        if ec:
            put(v,'warmupTime',round(float(v.findtext('warmupTime'))*.88,3))
            put(st,'ShotSpread',round(float(st.findtext('ShotSpread'))*.82,4))
            put(st,'Mass',round(float(st.findtext('Mass'))+.35,2))
            if kind in ('HG','DMR'):put(x.find('graphicData'),'texPath','Things/Weapons/'+n)
        if n=='RB_F_AREC':
            x.find('comps').append(ET.fromstring('''<li Class="CombatExtended.CompProperties_UnderBarrel">
              <standardLabel>Переключить на винтовку</standardLabel><underBarrelLabel>Переключить на гранатомёт</underBarrelLabel>
              <propsUnderBarrel><magazineSize>1</magazineSize><reloadTime>2.7</reloadTime><ammoSet>AmmoSet_40x46mmGrenade</ammoSet></propsUnderBarrel>
              <verbPropsUnderBarrel><verbClass>CombatExtended.Verb_ShootCE</verbClass><hasStandardCommand>true</hasStandardCommand>
              <defaultProjectile>Bullet_40x46mmGrenade_HE</defaultProjectile><ai_AvoidFriendlyFireRadius>4</ai_AvoidFriendlyFireRadius>
              <warmupTime>1.4</warmupTime><range>35</range><minRange>5</minRange><burstShotCount>1</burstShotCount>
              <soundCast>Mortar_LaunchA</soundCast><targetParams><canTargetLocations>true</canTargetLocations></targetParams></verbPropsUnderBarrel>
              <propsFireModesUnderBarrel><aiUseBurstMode>false</aiUseBurstMode><aiAimMode>AimedShot</aiAimMode><aimedBurstShotCount>1</aimedBurstShotCount></propsFireModesUnderBarrel></li>'''))
        mk=x.find('recipeMaker')
        putlist(mk,'recipeUsers',['RB_MoonTableMachining'])
        if kind=='PDW':
            mk.set('Inherit','False')
            add(mk,'workSpeedStat','GeneralLaborSpeed');add(mk,'workSkill','Crafting')
            add(mk,'effectWorking','Smith');add(mk,'soundWorking','Recipe_Smith')
            add(mk,'unfinishedThingDef','UnfinishedGun')
        if ec:
            tech=next(q for q in refs.values() if q.find('products/Gun_'+gun)!=None).findtext('researchPrerequisite')
            drop(mk,'researchPrerequisite')
            putlist(mk,'researchPrerequisites',['ElectrothermalChemical',tech])
        if not ec:
            recipe=next(q for q in refs.values() if q.find('products/Gun_'+gun)!=None)
            lunar=mk.findtext('researchPrerequisite')
            drop(mk,'researchPrerequisite')
            putlist(mk,'researchPrerequisites',list(dict.fromkeys([lunar,recipe.findtext('researchPrerequisite')]))+(['ChargedShot'] if kind=='CH' else ['Range_C2'] if kind=='AT' else []))
            ingredients=put(x,'costList')
            for item in recipe.findall('ingredients/li'):
                material=item.findtext('.//thingDefs/li',item.findtext('.//categories/li'))
                add(ingredients,{'Metallic':'Steel','Leathers':'Cloth','USLDBar':'Titanium'}.get(material,material),item.findtext('count'))
        labels[n]=weaponNames[kind]+(' ЭТХ' if ec else '')+' ('+calibers[list(weaponMap).index(kind)]+')'
drop(defs['ThingDef','RB_baseFieldWeaponEC'],'comps')
# The launcher uses CE's underbarrel component. No obsolete vanilla ability or projectiles.
for file,items in sources.items():
    if file.name=='RB_Weapons_Ability.xml':items.clear()
    if file.parent.name=='WeaponDefs':
        for item in list(items):
            if item.find('projectile') is not None:items.remove(item)
# HSK armour and carrying volume.
def armor(x,sharp,blunt,weight,bulk,worn):
    st=get(x,'statBases')
    for k,v in zip(('ArmorRating_Sharp','ArmorRating_Blunt','Mass','Bulk','WornBulk'),(sharp,blunt,weight,bulk,worn)):put(st,k,v)
for x in next(xml for f,xml in sources.items() if f.name=='Apparel.xml'):
    if x.tag!='ThingDef' or x.find('defName') is None:continue
    n=x.findtext('defName');st=get(x,'statBases')
    weight=float(st.findtext('Mass','0.35'))
    put(st,'Bulk',max(0.35,round(weight*1.6,2)));put(st,'WornBulk',round(weight*.18,2))
    if n in ('RB_Infantryuniform','RB_Infantrynewuniform'):armor(x,1.4,4.2,1.6,3,1)
    if n=='RB_Infantryvest':armor(x,7.2,16,4.8,10,3);put(get(x,'equippedStatOffsets'),'CarryBulk',18)
    if n=='RB_Infantryhelmet':armor(x,6.45,15.2,1.1,3,0)
    if n=='RB_RegularInfantrySuit':
        armor(x,10.5,30,9,47,16)
        put(get(x,'equippedStatOffsets'),'CarryBulk',20);put(get(x,'equippedStatOffsets'),'CarryWeight',15)
    if n=='RB_RegularInfantryhelmet':armor(x,14,30,1.2,3,0)
    if n=='RB_Safehelmet':armor(x,2,7,.6,3,0)
    if n=='RB_Metalpot':armor(x,1,4,1.0,3,0)
# Progression, no empty research projects.
for n,required in {'Lunarmachining':['Electricity','Machining'],'RBFieldWeapon':['Lunarmachining','Rifles_C2'],'ElectrothermalChemical':['RBFieldWeapon','MicroelectronicsBasics','Range_C2'],'RBEnergyweapon':['RBFieldWeapon','Charge_weapons_D','ChargedShot'],'RBPDW':['Lunarmachining','SMG_C2','Gunsmithing'],'RBpowerarmor':['NanoBreeder','PoweredArmor','RBFieldGear'],'NanoBreeder':['MicroelectronicsBasics','AdvancedFabrication'],'RefinePlanetarium':['Electricity','Medicine_B1'],'Planettea':['Medicine_A1'],'Planetcocktail':['Planettea','Brewing'],'RBheavyindustry':['MicroelectronicsBasics','Lunarmachining'],'Massrefinery':['RBheavyindustry','RefinePlanetarium','GeothermalPower'],'Specialclothing':['RBMoonsilk','officiaryclothing']}.items():
    putlist(research(n),'prerequisites',required)
put(research('RBheavyindustry'),'baseCost',1800)
for n in ('RBArmoredweapon','RBsuperaccel','RBregularweapon'):
    parent=next(xml for xml in sources.values() if research(n) in xml)
    parent.remove(research(n))
for n in ('RB_Energygown','RB_Inteligown'):
    put(thing(n).find('recipeMaker'),'researchPrerequisite','Specialclothing')
    cost=thing(n).find('costList/Moonthread')
    if cost!=None:cost.tag='Moonsilk'
for n in ('Make_Moonthread','Make_Moonsilk'):
    rec=defs['RecipeDef',n]
    filt=get(get(rec,'fixedIngredientFilter'),'thingDefs')
    for mat in rec.findall('ingredients/li/filter/thingDefs/li'):
        if mat.text not in [q.text for q in filt]:add(filt,'li',mat.text)
# Early manual collection and actual processing of spice.
def recipe(name,label,job,users,ingredients,product,count,work,skill,level,tech=None):
    x=add(ext,'RecipeDef');add(x,'defName',name);add(x,'label',label);add(x,'jobString',job)
    add(x,'workAmount',work);add(x,'workSkill',skill);add(add(x,'skillRequirements'),skill,level)
    if tech:add(x,'researchPrerequisite',tech)
    putlist(x,'recipeUsers',users)
    for k,v in ingredients.items():
        li=add(get(x,'ingredients'),'li')
        add(add(add(li,'filter'),'thingDefs'),'li',k);add(li,'count',v)
    putlist(add(x,'fixedIngredientFilter'),'thingDefs',ingredients)
    add(add(x,'products'),product,count)
    return x
stoves=['Campfire','OpenHearth','FueledStove','ElectricStove']
x=recipe('HSK_RB_Collect','Собрать планетариум на угольном фильтре','Выпаривает планетариум.',stoves,dict(Charcoal=15,MedicineHerbal=2,WoodLog=15),'RefinedPlanetarium',1,5600,'Cooking',3)
add(x,'description','Уголь задерживает минеральную пыль из воздуха. Промыть фильтр отваром трав и выпарить одну дозу. Для постоянного снабжения исследуйте атмосферную фильтрацию.')
recipe('HSK_RB_Purify','Очистить мозговой кристалл','Очищает кристалл.',['meditable','DrugLab'],dict(RB_Braincrystal=1,Charcoal=3),'RefinedPlanetarium',2,1700,'Medicine',5,'Medicine_B1')
recipe('HSK_RB_Core','Спрессовать лунное энергоядро','Прессует энергоядро.',['RB_MoonTableMachining'],dict(RefinedPlanetarium=100,ComponentSpacer=2,Plasteel=10),'RBLuminousCore',1,36000,'Crafting',12,'RBLuminousCore')
add(thing('RB_RegularInfantrySuit').find('costList'),'RBLuminousCore',1)
add(research('RBpowerarmor').find('prerequisites'),'li','RBLuminousCore')
putlist(thing('PlanetariumTea').find('recipeMaker'),'recipeUsers',stoves+['TableCoffee'])
add(thing('PlanetariumTea').find('costList'),'RawTea',2)
cocktail=clone(thing('PlanetariumTea'));ext.append(cocktail)
put(cocktail,'defName','HSK_RB_Cocktail');put(cocktail,'label','лунный коктейль')
put(cocktail,'description','Охлаждённый пряный напиток на основе солода. Одна порция восполняет потребность рабби в планетариуме.')
put(cocktail.find('recipeMaker'),'researchPrerequisite','Planetcocktail')
drop(cocktail.find('costList'),'RawTea');add(cocktail.find('costList'),'Beer',1)
put(cocktail.find('graphicData'),'texPath','HSK_Rabbie/Cocktail')
put(cocktail.find('ingestible'),'ingestCommandString','Выпить {0}')
put(cocktail.find('ingestible'),'ingestReportString','Пьёт {0}.')
put(cocktail.find('ingestible'),'joy',.30);put(cocktail.find('statBases'),'MarketValue',64)
put(cocktail.find('comps/li'),'listOrder',1030);put(cocktail.find('statBases'),'Bulk',.15)
for n in ('PlanetariumTea','RefinedPlanetarium','RB_Braincrystal'):
    put(thing(n).find('statBases'),'Bulk',.03 if n!='PlanetariumTea' else .12)
# Load the Russian name generators and filter only obsolete translation fields.
for rel in sorted(listed[ru.parent]):
    if not rel.startswith(('1.6/Patches/','1.6/Languages/Russian/DefInjected/')):continue
    dest=b/rel[4:]
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(ru.parent/rel,dest)
lang=b/'Languages/Russian/DefInjected'
replace={('ThingDef',n+'.label'):v for n,v in labels.items()}
for n,v in labels.items():
    replace['RecipeDef','Make_'+n+'.label']='Собрать '+v.replace('штурмовая винтовка','штурмовую винтовку').replace('снайперская винтовка','снайперскую винтовку').replace('импульсная винтовка','импульсную винтовку')
replace.update({('ResearchProjectDef','RefinePlanetarium.label'):'Атмосферная фильтрация планетариума',('ResearchProjectDef','Planettea.label'):'Пряный чай рабби',('ResearchProjectDef','RBFieldWeapon.label'):'Стрелковое оружие рабби',('ResearchProjectDef','RBLuminousCore.description'):'Спрессовать сто доз планетариума с ферротитаном и компонентами на лунном станке. Ядро питает силовую броню.',('ThingDef','Planetariumrefinery.description'):'Атмосферный фильтр. За семь суток выдаёт три дозы очищенного планетариума. Требует 500 Вт и открытого неба.',('ThingDef','RBMassRefinery.description'):'Промышленная установка на гейзере. За семь суток выдаёт 28 доз очищенного планетариума.',('ThingDef','RB_F_AT.description'):'Многоразовый гранатомёт лунного десанта. Использует выстрелы РПГ-7.',('ThingDef','RB_F_AREC.description'):'Штурмовая винтовка с электротермическим модулем и подствольным гранатомётом. Нужны патроны 5,56×45 мм и выстрелы 40×46 мм.',('ScenarioDef','RB_Scenario.scenario.summary'):'Три рабби после крушения. Пока нет электричества, собирайте планетариум на угольном фильтре у костра.',('ScenarioDef','RB_Scenario.scenario.parts.ConfigurePawnsXenotypes.customSummary'):'Выберите трёх выживших рабби.'})
for n in labels:
    replace['RecipeDef','Make_'+n+'.jobString']=replace['RecipeDef','Make_'+n+'.label'].replace('Собрать','Собирает')+'.'
for n,desc in {
 'Planetcocktail':'Смешайте одну дозу планетариума с пивом у костра, на плите или за кофемашиной. Одна порция полностью восполняет потребность рабби.',
 'Planettea':'Листья чая и доза планетариума дают ароматный напиток. Он полностью восполняет потребность рабби в пряности.',
 'RBFieldWeapon':'Собирайте оружие полевой армии рабби на лунном станке. У каждого образца есть собственные требования к исследованиям и оружейным деталям.',
 'RBheavyindustry':'Изучите оборудование лунной добывающей промышленности для строительства крупной установки на гейзере.',
 'Specialclothing':'Шейте из лунного шёлка халаты учёных и сотрудников энергетической службы.',
 'RBPDW':'Освойте компактный пистолет-пулемёт лунного тыла под патрон 9×19 мм.',
 'ElectrothermalChemical':'Улучшите полевое оружие с помощью электротермического модуля. Он сокращает время прицеливания и уменьшает разброс. На штурмовой винтовке также появится подствольный гранатомёт.',
 'NanoBreeder':'Освойте работу с наноматериалами для производства лунного шёлка, энергоядер и силовой брони.',
 'RefinePlanetarium':'Собирайте планетариум из воздуха. Фильтр потребляет 500 Вт и за семь суток даёт три дозы. Пока нет электричества, используйте угольный фильтр у костра.',
 'Massrefinery':'Постройте установку на гейзере. За семь суток она выделяет 28 доз очищенного планетариума и отдаёт в сеть 400 Вт.'
}.items():replace['ResearchProjectDef',n+'.description']=desc
for n,desc in {
 'RB_F_AR':'Штатная винтовка полевой армии. Магазин на 30 патронов 5,56×45 мм НАТО.',
 'RB_F_DMR':'Винтовка лунных снайперов с оптическим прицелом и продольно-скользящим затвором. Магазин на 5 патронов 7,62×51 мм НАТО.',
 'RB_F_HG':'Офицерский пистолет полевой армии. Вместительный двухрядный магазин на 14 патронов .45 ACP.',
 'RB_F_SG':'Помповый дробовик сапёрных групп. Подствольный магазин на 6 патронов 12-го калибра.',
 'RB_F_MG':'Ручной пулемёт лунной пехоты. Питается из коробки на 120 патронов 5,56×45 мм НАТО.',
 'RB_F_PDW':'Компактный пистолет-пулемёт службы снабжения. Вместимость магазина — 30 патронов 9×19 мм.',
 'RB_ChargedBoltActionRifle':'Импульсная винтовка регулярной армии. Ведёт одиночный огонь на дальних дистанциях. Магазин на 8 патронов 6×24 мм.',
 'RB_ECbox':'Электротермический модуль для модернизации штатного оружия полевой армии рабби.'
}.items():
    replace['ThingDef',n+'.description']=desc
    if n+'EC' in labels and n!='RB_F_AR':replace['ThingDef',n+'EC.description']=desc+' Электротермический модуль сокращает время прицеливания и уменьшает разброс.'
replace['ThingDef','RB_ECbox.label']='электротермический модуль рабби'
replace['ResearchProjectDef','ElectrothermalChemical.label']='Электротермическая модернизация'
replace['ResearchProjectDef','Planetcocktail.label']='Лунный коктейль'
replace['ResearchProjectDef','Massrefinery.label']='Геотермальная добыча планетариума'
replace['ThingDef','RefinedPlanetarium.description']='Минеральная пряность, необходимая рабби. Одной дозы хватает примерно на семь суток. Собирайте её на угольном фильтре у костра, в атмосферном фильтре или на геотермальной установке. Больному можно назначить дозу через меню операций. Приём вызывает зависимость.'
replace['ThingDef','PlanetariumTea.description']='Пряный чай лунных городов. Одной чашки достаточно для полного восполнения потребности в планетариуме. Вызывает зависимость.'
for f in lang.rglob('*.xml'):
    x=ET.parse(f).getroot()
    for q in list(x):
        if q.tag.startswith(('Bullet_RB','Bullet_F_','Shell_RB','RB_Syouen_GL.')) or '.verbs.Verb_Shoot' in q.tag or '.comps.CompEquippableAbilityReloadable.' in q.tag or q.tag in {n+'.tools.stock.label' for n in ('RB_F_HG','RB_F_HGEC','RB_F_MG','RB_F_MGEC')}:
            x.remove(q);continue
        if '_GG2_' in q.tag or q.tag.startswith(('NamerDeityRB.rulesStrings.','RBExtremeHeater.','RBLuminousCorechamber.','RBArmoredweapon.','RBsuperaccel.','RBregularweapon.','RB_Grenade_launcher.','RB_LauncherGrenade.')):x.remove(q);continue
        k=(f.parent.name,q.tag)
        if k in replace:q.text=replace.pop(k)
    save(x,f)
for typ in sorted(set(k[0] for k in replace)):
    x=ET.Element('LanguageData')
    for (t,k),v in replace.items():
        if typ==t:add(x,k,v)
    save(x,lang/typ/'HSK_Rabbie.xml')
# Give the workstations a consistent industrial palette and keep distinct hair options.
palette=['b88871','873d44','ad95ba','7597ad','dedad2','47444a','aa795b','855338','c79e65','dbc097','978a85']
for q,tint in zip((t for t in defs.values() if t.tag=='GeneDef'),palette):
    put(q,'hairColorOverride','('+', '.join(str(int(tint[i:i+2],16)) for i in [0,2,4])+')')
for q,tint in zip(race.findall('.//colorChannels/li/first/options/li/only'),palette):
    q.text='RGBA('+', '.join(str(int(tint[i:i+2],16)) for i in [0,2,4])+', 255)'
# Restore CE ammo in the original dedicated scenario.
parts=defs['ScenarioDef','RB_Scenario'].find('scenario/parts')
for name,count in {'Ammo_303British_FMJ':60,'Ammo_45ACP_FMJ':60,'Ammo_9x19mmPara_FMJ':120}.items():
    li=add(parts,'li',Class='ScenPart_StartingThing_Defined')
    add(li,'def','StartingThing_Defined');add(li,'thingDef',name);add(li,'count',count)
for li in parts:
    if li.findtext('thingDef')=='Apparel_AdvancedHelmet':put(li,'stuff','Plasteel')
    if li.findtext('thingDef')=='Apparel_FlakVest':put(li,'stuff','DevilstrandCloth')
for f,x in sources.items():save(x,f)
save(ext,b/'Defs/HSK_Rabbie.xml')
styles=list((here/'Style').rglob('*.png'))
if len(styles)!=102:raise ValueError('Expected 102 original sprites. Run Draw.ps1.')
for path in styles:
    dest=b/'Textures'/path.relative_to(here/'Style')
    dest.parent.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(path,dest)
for f in new.rglob('*.xml'):ET.parse(f)
files=sorted(f for f in new.rglob('*') if f.is_file())
(out/'SHA256SUMS').write_text(''.join(f'{sha(f)}  {f.relative_to(out).as_posix()}\n' for f in files),encoding='utf8',newline='\n')
print(len(files),'game files',sha(out/'SHA256SUMS'))


