"""Build the scoped HSK Combat Extended patches from the pinned 1.7 Workshop data and historical HSK overrides."""
from pathlib import Path
from copy import deepcopy as clone
import xml.etree.ElementTree as ET
import argparse
# In the source tree the script lives at Classic/Ideology/HSK_RatkinBridge/Tools.
# Use the untouched Workshop mod (1578693166) as the input. Supply explicit
# legacy/output directories to build against a stand outside the repository.
bridge=Path(__file__).resolve().parent.parent
repo=bridge.parents[2]
ap=argparse.ArgumentParser(description=__doc__)
ap.add_argument('ratkin',type=Path,help='Path to NewRatkinPlus (1578693166)')
ap.add_argument('legacy',type=Path,nargs='?',default=repo/'Mods'/'RatkinRaceHSK')
ap.add_argument('out',type=Path,nargs='?',default=bridge/'Patches')
args=ap.parse_args()
source=args.ratkin/'1.6'/'Defs'
old=args.legacy/'1.6'/'Patches'/'HSK_Generated'
compat=args.legacy/'1.6'/'Compat'/'CombatExtended'/'Patches'
output=args.out
for folder in (source,old,compat):
    if not folder.is_dir():
        ap.error(f'Missing expected definitions: {folder}')
output.mkdir(exist_ok=True,parents=True)
E,sub,xml=ET.Element,ET.SubElement,ET.fromstring
def data(e):
    return e.findtext('defName', '@'+str(e.get('Name')))
def field(e,k,v):
    c=e.find(k)
    if c is None: c=sub(e,k)
    c.text=str(v)
    return c
def item(name,attrs=None,**kw):
    e=E(name,attrs or {})
    for k,v in kw.items(): field(e,k,v)
    return e
def current(folder):
    return {data(e): e for f in sorted((source/folder).rglob('*.xml')) for e in ET.parse(f).getroot()}
def legacy(folder):
    result={}
    for f in sorted((old/'Defs'/folder).rglob('*.xml')):
        for o in ET.parse(f).getroot():
            xp=o.findtext('xpath','')
            if o.get('Class')=='SK.PatchOperationReplaceExtended' and xp.endswith('"]'):
                result[('@' if '@Name' in xp else '')+xp.split('"')[1]]=o.find('value')
            if o.get('Class') in ('PatchOperationReplace','PatchOperationAdd'):
                for e in o.findall('value/*'):
                    if data(e)!='@None': result[data(e)]=e
    return result
def patch(op,xpath,*items,optional=False):
    base=root
    tag='Operation'
    if optional:
        base=item('Operation',{'Class':'PatchOperationConditional'},xpath=xpath)
        root.append(base)
        tag='match'
    el=item(tag,{'Class':'PatchOperation'+op},xpath=xpath)
    base.append(el)
    if items: sub(el,'value').extend(clone(t) for t in items)
def path(name,typ='ThingDef'):
    key='@Name' if name.startswith('@') else 'defName'
    return f'Defs/{typ}[{key}="{name.lstrip("@")}"]'
def save(filename):
    ET.indent(root,space='  ')
    ET.ElementTree(root).write(output/('20_'+filename+'.xml'),encoding='utf-8',xml_declaration=True)
    print(filename,len(root))
    root.clear()
def update_values(where,e,values):
    if not values:return
    tags=' or '.join(f'self::{k}' for k in values)
    patch('Remove',f'{where}/*[{tags}]',optional=True)
    patch('Add',where,*(xml(f'<{k}>{v}</{k}>') for k,v in values.items()))
def stats(name,e,values):
    if e.find('statBases') is not None:update_values(path(name)+'/statBases',e,values)
    elif values:patch('Add',path(name),item('statBases',**values))
def add_comps(name,e,*li):
    if e.find('comps') is not None:patch('Add',path(name)+'/comps',*li)
    else:
        comps=E('comps')
        comps.extend(li)
        patch('Add',path(name),comps)
def ce_tools(e):
    tools=clone(e.find('tools'))
    tools.set('Inherit','False')
    for t in tools.findall('li'):
        t.set('Class','CombatExtended.ToolCE')
        if t.find('armorPenetration') is not None:t.remove(t.find('armorPenetration'))
        power=float(t.findtext('power','5'))
        if t.find('armorPenetrationBlunt') is None:field(t,'armorPenetrationBlunt',round(power*.45,2))
        if t.findtext('capacities/li')!='Blunt' and t.find('armorPenetrationSharp') is None:
            field(t,'armorPenetrationSharp',round(power*.18,2))
    return tools
root=E('Patch')
cur=current('ThingsDefs')
leg=legacy('ThingsDefs')
races=current('ThingDefs_Races')
oldr=legacy('ThingDefs_Races')
def select(e,names,p='statBases'):
    return {x.tag:x.text for x in e.findall(p+'/*') if x.tag in names.split()}
def gun_stats(e):
    return select(e,'Mass Bulk SightsEfficiency ShotSpread SwayFactor RangedWeapon_Cooldown')
rat=ce_tools(oldr['Ratkin'])
rat[3].find('linkedBodyPartsGroup').text='RightHand'
rat[-1].find('linkedBodyPartsGroup').text='HeadAttackTool'
patch('Replace',path('Ratkin','AlienRace.ThingDef_AlienRace')+'/tools',rat)
patch('Replace',path('RK_KingHamster')+'/tools',ce_tools(races['RK_KingHamster']))
patch('AddModExtension',path('RK_KingHamster'),xml('<li Class="CombatExtended.RacePropertiesExtensionCE"><bodyShape>Quadruped</bodyShape></li>'))
body=path('RK_Body_Ratkin','BodyDef')
patch('Add',body+'//groups[not(li="CoveredByNaturalArmor") and (../def="Torso" or ../def="Head" or ../def="Neck" or ../def="Eye" or ../def="Ear" or ../def="Nose" or ../def="Arm" or ../def="Leg" or ../def="Shoulder" or ../def="Hand" or ../def="Foot" or ../def="RK_BodyPart_Tail")]',xml('<li>CoveredByNaturalArmor</li>'))
for side in ('Left','Right'):
    for part in ('Shoulder','Arm'):
        group=side+part
        matched=f'{body}//li[def="{part}" and (woundAnchorTag="{group}" or contains(customLabel,"{side.lower()} "))]/groups[not(li="{group}")]'
        patch('Add',matched,xml(f'<li>{group}</li>'),optional=True)
save('CE_Races')
special=ET.parse(compat/'SpecialVerbs.xml').getroot()
for o in special:
    xp=o.findtext('xpath')
    if 'RK_PrototypePulseRifle"]/comps' in xp or 'RK_Weapon_BFR"]/comps' in xp or 'RK_Weapon_BFR"]/statBases' in xp:continue
    root.append(o)
patch('Replace',path('RK_Maneuver_PickaxeStab','ManeuverDef')+'/verb/verbClass',xml('<verbClass>CombatExtended.Verb_MeleeAttackCE</verbClass>'))
pulse=special.find('.//comps[@Inherit="false"]')
rh=ET.parse(compat/'RatHolicGun.xml').getroot().find('Operation/value')
for k,e in cur.items():
    if e.tag!='ThingDef' or k.startswith('@'):continue
    h=leg.get(k,E('none'))
    if e.find('verbs/li/defaultProjectile') is not None:
        if k=='RK_Weapon_Arbalest':h=leg['RK_EnhanceCrossBow']
        elif k=='RK_Weapon_BFR':h=leg['RK_BFR']
        elif k=='RK_Weapon_RatHolicGun':h=rh
        elif k=='RK_Weapon_Bolter':
            h=clone(leg['RK_Rifle'])
            for tag,v in dict(range=23.9,warmupTime=0.6,burstShotCount=1,defaultProjectile='RK_Bullet_Bolter',
                              verbClass='NewRatkin.CombatExtended.Verb_BolterShootCE',soundCast='RK_Sound_BolterFire').items():
                field(h.find('verbs/li'),tag,v)
            comp=h.find('comps/li[ammoSet]')
            field(comp,'magazineSize',7)
            field(comp,'ammoSet','AmmoSet_45ACP')
            for tag,value in dict(Mass=2.4,Bulk=4,RangedWeapon_Cooldown=1.6,ShotSpread=.12).items():
                field(h.find('statBases'),tag,value)
            proj=clone(cur['RK_Bullet_Bolter'].find('projectile'))
            proj.set('Class','NewRatkin.CombatExtended.ProjectileProperties_BolterCE')
            proj.remove(proj.find('armorPenetrationBase'))
            for tag,value in dict(damageAmountBase=15,armorPenetrationSharp=7.5,armorPenetrationBlunt=14).items():
                field(proj,tag,value)
            patch('Replace',path('RK_Bullet_Bolter')+'/projectile',proj)
            patch('Replace',path('RK_Bullet_Bolter')+'/thingClass',xml('<thingClass>NewRatkin.CombatExtended.Bullet_BolterCE</thingClass>'))
        values=gun_stats(h)
        if k=='RK_Weapon_BFR':values.update(SightsEfficiency=1.2,ShotSpread=0.08,SwayFactor=1.4,Bulk=12)
        stats(k,e,values)
        if k not in ('RK_PrototypePulseRifle','RK_Weapon_BFR'):
            verbs=clone(h.find('verbs'))
            verbs.set('Inherit','False')
            patch('Replace',path(k)+'/verbs',verbs)
        if k!='RK_Weapon_BFR':patch('Replace',path(k)+'/tools',ce_tools(h if h.find('tools') is not None else e))
        comps=[x for x in h.findall('comps/li') if x.get('Class','').startswith('CombatExtended.')]
        if k=='RK_PrototypePulseRifle':comps=[pulse.find('li[ammoSet]')]
        assert any(c.find('ammoSet') is not None for c in comps),k
        add_comps(k,e,*comps)
        print(k,next(c.findtext('ammoSet') for c in comps if c.findtext('ammoSet')))
    elif e.find('tools') is not None:
        patch('Replace',path(k)+'/tools',ce_tools(h if h.find('tools') is not None else e))
        mass=e.findtext('statBases/Mass','2')
        values=select(h,'Mass Bulk')
        values.setdefault('Bulk',max(1,round(float(mass)*1.5,1)))
        stats(k,e,values)
# Preserve the drug, ingestible and melee fields. A thrown bottle is single-use.
drinks=current('Things_ItemDefs')
beer=drinks['RK_StrawberryBeer']
stats('RK_StrawberryBeer',beer,dict(Bulk=.5,SightsEfficiency=1,RangedWeapon_Cooldown=1))
throw=clone(beer.find('verbs/li'))
throw.set('Class','CombatExtended.VerbPropertiesCE')
field(throw,'verbClass','CombatExtended.Verb_ShootCEOneUse')
field(throw,'ignorePartialLoSBlocker','true')
for tag in ('soundCastTail','muzzleFlashScale','forcedMissRadius'):throw.remove(throw.find(tag))
patch('Replace',path('RK_StrawberryBeer')+'/verbs/li',throw)
bottle=clone(drinks['RK_StrawberryBeer_Bullet'].find('projectile'))
bottle.set('Class','CombatExtended.ProjectilePropertiesCE')
field(bottle,'speed',9)
field(bottle,'flyOverhead','false')
field(bottle,'suppressionFactor',0)
field(bottle,'dangerFactor',0)
patch('Replace',path('RK_StrawberryBeer_Bullet')+'/projectile',bottle)
patch('Replace',path('RK_StrawberryBeer_Bullet')+'/thingClass',xml('<thingClass>NewRatkin.CombatExtended.Projectile_StrawberryBeerCE</thingClass>'))
save('CE_Weapons')
for suffix in ('','_Cannon'):
    b=path('@RK_BaseArtilleryBuilding'+suffix)
    patch('Replace',b+'/thingClass',xml('<thingClass>CombatExtended.Building_TurretGunCE</thingClass>'))
    patch('Remove',b+'/inspectorTabs')
    g=path('@RK_BaseArtilleryWeapon'+suffix)
    patch('Remove',g+'/comps')
    patch('Remove',g+'/building')
art=current('ThingDefs_Building')
for k,projectile,ammo,warmup,reach,mag,reload,sound in [
    ('RK_Weapon_Ballista','Projectile_MetallicBolt','AmmoSet_Bolt',1.27,44,4,4.25,'BallistaShot'),
    ('RK_Building_CannonTurret','Stone_Ball','AmmoSet_Catapult',4.4,32,1,8.5,'RKCannonShot')]:
    e=art[k]
    stats(k,e,dict(SightsEfficiency=1.15,ShotSpread=.44,SwayFactor=1.22,RangedWeapon_Cooldown=1.25))
    v=xml('<verbs Inherit="False"/>')
    v.append(item('li',{'Class':'CombatExtended.VerbPropertiesCE'},verbClass='CombatExtended.Verb_ShootCE',hasStandardCommand='true',defaultProjectile=projectile,warmupTime=warmup,range=reach,minRange=4,burstShotCount=mag,ticksBetweenBurstShots=5,soundCast=sound,recoilAmount=1.2))
    sub(sub(v[0],'targetParams'),'canTargetLocations').text='true'
    patch('Replace',path(k)+'/verbs',v)
    ammo_comps=[item('li',{'Class':'CombatExtended.CompProperties_AmmoUser'},magazineSize=mag,reloadTime=reload,ammoSet=ammo)]
    if ammo=='AmmoSet_Catapult':
        # HSK Stone_Ball and Explosive_Ball read velocity from the launcher.
        ammo_comps.append(xml('<li Class="CombatExtended.CompProperties_Charges"><chargeSpeeds><li>30</li><li>50</li><li>70</li><li>90</li><li>120</li></chargeSpeeds></li>'))
    add_comps(k,e,*ammo_comps)
patch('Remove',path('Make_RK_Ammo_CannonBall','RecipeDef'))
for k in ('RK_Ammo_CannonBall','RK_Ammo_BallistaBoltNormal','RK_Ammo_BallistaBoltAP'):patch('Remove',path(k))
save('CE_Turrets')

# Preserve the 1.7 art, material costs, layers, race restrictions and shield mechanisms.
# Select only CE armour and carry stats from the historical HSK templates.
child={
    'RK_ApronSkirtChildren':'RK_ApronSkirt','RK_Apparel_ChildrenWinterRobe':'RK_WinterRobe',
    'RK_Apparel_ChildrenSummerDress':'RK_SummerDress','RK_Apparel_ChildrenCardigan':'RK_Cardigan'}
bases={'RK_OrderUniform':'@RK_OrderBase','RK_BattleSuit':'@RK_BattleSuitBase',
       'RK_Mask':'@RK_MaskBase','RK_MaskB':'@RK_MaskBase'}
packs={'RK_CrossBack':(10,15),'RK_Backpack':(20,25),'RK_OutdoorBackpack':(25,30),
       'RK_SantaSack':(20,25),'RK_Sack':(12,15)}
shields={'RK_WoodenShield':(5,2),'RK_HeavyShield':(7,3),'RK_TowerShield':(11,5),'RK_EnergyShield':(4,1)}
for k,e in cur.items():
    if k.startswith('@') or e.tag!='ThingDef':continue
    h=leg.get(bases.get(k,child.get(k,k)),E('none'))
    if e.find('apparel') is None and k not in shields:continue
    values=select(h,'ArmorRating_Sharp ArmorRating_Blunt ArmorRating_Heat Bulk WornBulk Mass')
    if k in shields:
        values=dict(zip(('Bulk','WornBulk'),shields[k]))
    elif k in child:
        for t in ('Mass','Bulk','WornBulk'):
            if t in values:values[t]=round(float(values[t])*.65,2)
    if k in ('RK_Apparel_SpaceArmor','RK_Apparel_SpaceArmorHelmet'):
        values.update(ArmorRating_Sharp=17,ArmorRating_Blunt=28)
    if k.startswith('RK_Apparel_Vacsuit'):
        values.update(ArmorRating_Sharp=3.0,ArmorRating_Blunt=6.0)
    if k=='RK_Apparel_Banner':values.update(Bulk=6,WornBulk=3)
    if values:
        mass=float(values.get('Mass',e.findtext('statBases/Mass','0.25')))
        values.setdefault('Bulk',round(max(.25,mass*1.6),2))
        values.setdefault('WornBulk',round(max(.1,mass*.35),2))
        stats(k,e,values)
    if k in packs:
        offsets={'CarryWeight':packs[k][0],'CarryBulk':packs[k][1]}
        if e.find('equippedStatOffsets') is not None:update_values(path(k)+'/equippedStatOffsets',e,offsets)
        else:patch('Add',path(k),item('equippedStatOffsets',**offsets))
for k,e in cur.items():
    if e.find('apparel/layers/li[.="BackPack"]') is not None:
        patch('Replace',path(k)+'/apparel/layers/li[.="BackPack"]',xml('<li>Backpack</li>'),optional=True)
patch('Add','Defs/ThingDef[starts-with(@Name,"RK_ApparelAttr_ShieldDeflect_")]/comps/li[@Class="NewRatkin.CompProperties_ShieldDeflect"]',
      xml('<compClass>NewRatkin.CombatExtended.CompShieldDeflectCE</compClass>'))
patch('Add',path('RK_EnergyShield')+'/comps/li[@Class="NewRatkin.CompProperties_ShieldDeflectEnergy"]',
      xml('<compClass>NewRatkin.CombatExtended.CompShieldDeflectEnergyCE</compClass>'))
save('CE_Apparel')
kinds=current('PawnKindDef_Ratkin')
for folder in ('WanderingTrader','UniquePawn'):
    kinds.update({k:v for k,v in current(folder).items() if v.tag=='PawnKindDef' and v.find('weaponTags/li') is not None})
patch('Replace',path('RK_Unique_Kira','PawnKindDef')+'/weaponTags/li[.="RK_MeleeWeapon"]',xml('<li>RK_MeleeWeapon_Short</li>'))
oldk=legacy('PawnKindDef_Ratkin')
for name,e in kinds.items():
    if name.startswith('@') and name!='@RKBasePawnKind':continue
    h=oldk.get(name,E('none'))
    p=path(name,'PawnKindDef')
    replacements=[]
    if h.find('combatPower') is not None:
        replacements.append(h.find('combatPower'))
    elif name=='RK_PawnKind_StandardBearer':
        replacements.append(xml('<combatPower>205</combatPower>'))
    if e.find('weaponMoney') is not None and e.find('weaponTags') is not None:
        money=clone(e.find('weaponMoney'))
        if money.find('min') is not None:
            minbudget=max(float(money.findtext('min')),float(h.findtext('weaponMoney/min','0')))
            if name in ('RatkinMerchant','RatkinSoldier','RatkinEliteGuardener','RatkinVagabond'):
                minbudget=max(minbudget,1100)
            field(money,'min',int(minbudget))
            field(money,'max',max( int(minbudget),int(float(money.findtext('max')))))
            replacements.append(money)
        count=clone(h.find('modExtensions/li/primaryMagazineCount'))
        if count is None:count=xml('<primaryMagazineCount>2~3</primaryMagazineCount>')
        li=E('li',{'Class':'CombatExtended.LoadoutPropertiesExtension'})
        li.append(count)
        patch('AddModExtension',p,li)
    for v in replacements:
        exists=e.find(v.tag) is not None
        patch('Replace' if exists else 'Add',p+'/'+v.tag if exists else p,v)
save('CE_Roles')
