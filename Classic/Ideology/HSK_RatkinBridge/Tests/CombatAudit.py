"""Audit the loaded game definitions and runtime probe outputs of a Ratkin test stand."""
from collections import Counter
import csv
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

def verify(folder):
    def records(name, headings=None):
        with (folder/(name+'.txt')).open(encoding='utf-8-sig', newline='') as f:
            return list(csv.DictReader(f, fieldnames=headings, delimiter='\t'))
    errors=[]
    def check(value, context):
        if not value:
            errors.append(context)
    def defined(name):
        return name in things
    def names(e, path):
        return [x.text for x in e.findall(path)]
    def comp(e, path='comps'):
        return Counter(i.get('Class',i.findtext('compClass')) for i in e.findall(path+'/li'))
    root=ET.parse(folder/'Unified.xml').getroot()
    things={e.findtext('defName'):e for e in root if e.tag in ('ThingDef','AlienRace.ThingDef_AlienRace') and e.findtext('defName')}
    ammo_sets={e.findtext('defName'):e for e in root if e.tag=='CombatExtended.AmmoSetDef'}
    body={e.findtext('defName'):e for e in root if e.tag=='BodyDef'}
    recipes=records('ratkin-recipes','station name recipe label job tech techs product'.split())
    products={r['product'] for r in recipes}
    ammo=records('ratkin-ammunition')
    ammo_slots={(r['weapon'],r['ammo']) for r in ammo}
    ammo_working={(r['weapon'],r['ammo']) for r in ammo if r['filters']=='True' and r['unlocked']=='True' and r['station'] in things}
    guns=records('ratkin-gun-stats')
    weapons=records('ratkin-weapons', 'name label ranged tex asset verb research'.split())
    fields=records('ratkin-fields','kind name label description'.split())
    print(folder.name)
    bad_ammo=ammo_slots-ammo_working
    check(not bad_ammo, f'ammo without valid recipes {bad_ammo}')
    print(f'{len(weapons)} weapons including throwable, {len(guns)} ballistic profiles; {len(ammo_slots)} ammo links, {len(ammo)} station rows')
    check(len(guns)==12 and len(ammo_slots)==38,'incomplete ammo matrix')
    for gun in guns:
        key=gun['weapon']
        e=things[key]
        check(comp(e)['CombatExtended.CompProperties_AmmoUser']==1,key+' exactly one ammo user')
        ammo_set=e.findtext('comps/li/ammoSet')
        projectile=e.findtext('verbs/li/defaultProjectile')
        check(defined(projectile),key+' default projectile missing')
        check(defined(key),key+' weapon missing')
        check(ammo_set in ammo_sets,key+' missing ammo set')
        expected={(key,node.tag) for node in ammo_sets[ammo_set].find('ammoTypes')}
        check(expected=={x for x in ammo_slots if x[0]==key},key+' ammunition set mismatch')
        for record in [r for r in ammo if r['weapon']==key]:
            check(defined(record['projectile']) and defined(record['ammo']),key+' missing runtime ammo/projectile')
            if float(record['speed'])<=0:
                speeds=names(e,'comps/li/chargeSpeeds/li')
                check(speeds and min(map(float,speeds))>0,key+' no charge velocity')
        print(key,ammo_set,gun['magazine'],len(expected),' '.join(names(e,'comps/li/chargeSpeeds/li')))
    for w in weapons:
        key=w['name']
        e=things[key]
        check(all(t.get('Class')=='CombatExtended.ToolCE' for t in e.findall('tools/li')),key+' has non-CE tools')
        if w['ranged']=='True':
            check(w['verb'].endswith(('CE','CEOneUse')),key+' has non-CE projectile launch')
    for b,g in [('RK_Building_Ballista','RK_Weapon_Ballista'),('RK_Building_Cannon','RK_Building_CannonTurret')]:
        building=things[b]
        check(building.findtext('thingClass')=='CombatExtended.Building_TurretGunCE',b+' missing CE class')
        check(building.findtext('building/turretGunDef')==g,b+' invalid gun')
        check(comp(building)['CompProperties_Mannable']==1,b+' not mannable')
        check('CompProperties_ChangeableProjectile' not in comp(things[g]),g+' duplicate vanilla ammunition')
    for orphan in ('RK_Ammo_CannonBall','RK_Ammo_BallistaBoltNormal','RK_Ammo_BallistaBoltAP'):
        check(not defined(orphan) and not any((t.text or '').strip()==orphan for t in root.iter()),'retired ammo '+orphan)
    for key in ('RK_Bullet_Bolter','Bullet_BFR_AP','Bullet_BFR_HE','Bullet_RK_PrototypePulseRifleLight',
                'Bullet_RK_PrototypePulseRifleHeavy','RK_StrawberryBeer_Bullet'):
        check(defined(key) and 'CE' in things[key].findtext('thingClass','') and
              float(things[key].findtext('projectile/speed','0'))>0,key+' not a working CE projectile')
    check(things['RK_Weapon_Bolter'].findtext('comps/li/ammoSet')=='AmmoSet_45ACP','hand cannon ammunition')
    bolter=things['RK_Bullet_Bolter'].find('projectile')
    for field,value in {'stunOnHitChance':.2,'stunDurationSeconds':1,'extraEmpChance':.3,'extraEmpDamage':6}.items():
        check(float(bolter.findtext(field,'0'))==value,'hand cannon '+field)
    check('RK_Ammo_WyvernFire' in names(things['RK_Weapon_Gunlance'],'.//ammoDef'),'gunlance not reloadable')
    for shield in ('RK_WoodenShield','RK_TowerShield','RK_HeavyShield','RK_EnergyShield'):
        e=things[shield]
        expected='NewRatkin.CombatExtended.CompShieldDeflect'+('Energy' if shield=='RK_EnergyShield' else '')+'CE'
        check(names(e,'comps/li/compClass').count(expected)==1,shield+' missing CE class')
        check(shield in products,shield+' missing recipe')
    check('RK_Ammo_WyvernFire' in products and defined('RK_Ammo_WyvernFire'),'gunlance missing charge')
    check('RK_StrawberryBeer' in products and things['RK_StrawberryBeer'].find('ingestible') is not None,'beer not drinkable')
    for key in ('Ratkin','RK_KingHamster'):
        e=things[key]
        classes=comp(e)
        check(classes['CombatExtended.CompProperties_Inventory']==1,key+' inventory multiplicity')
        check(comp(e,'modExtensions')['CombatExtended.RacePropertiesExtensionCE']==1,key+' race extension multiplicity')
        shape=e.findtext('race/body')
        missing=set(names(e,'tools/li/linkedBodyPartsGroup'))-set(names(body[shape],'.//groups/li'))
        check(not missing,key+' missing tool anchors '+str(missing))
    armoured=[r['name'] for r in fields if r['kind']=='ThingDef' and r['name'] in things and things[r['name']].find('apparel') is not None]
    for key in armoured:
        for column in ('Bulk','WornBulk'):
            check(float(things[key].findtext('statBases/'+column,'0'))>0,key+' '+column)
    roles=[e for e in root if e.tag=='PawnKindDef' and e.findtext('race')=='Ratkin' and e.find('weaponTags/li') is not None]
    check(len(roles)==20,'incomplete armed roles')
    for role in roles:
        check(comp(role,'modExtensions')['CombatExtended.LoadoutPropertiesExtension']==1,role.findtext('defName')+' missing CE loadout')
        tags=set(names(role,'weaponTags/li'))
        candidates=[w for w in weapons if tags.intersection(names(things[w['name']],'weaponTags/li'))]
        check(candidates,role.findtext('defName')+' no candidate weapon '+str(tags))
    print(len(armoured),'apparel defs, 4 shields, 2 races,',len(roles),'armed roles')
    research=[e for e in root if e.findtext('defName')=='RK_Research_SeparationMechanics']
    check(len(research)==1 and 'PrecisionRifling' in names(research[0],'prerequisites/li'),'BFR research missing or disconnected')
    proof=(folder/'proof.txt').read_text(encoding='utf-8-sig')
    if 'RK_Weapon_BFR mode' in proof:
        for message in ('Bullet_BFR_AP -> Bullet_BFR_AP locked=True research=False','Bullet_BFR_AP -> Bullet_BFR_HE locked=False research=True'):
            check(message in proof,'BFR gating: '+message)
    for problem in errors:
        print('FAIL',problem)
    print('FAILURES',len(errors))
    return len(errors)

if __name__=='__main__':
    sys.exit(1 if verify(Path(sys.argv[1])) else 0)
