"""Validate the Kurin patrol belt and measured reserves in one HSK trial.

Run on the directory with Unified.xml, proof.txt and the AIAMMO probe fields.
Pass --no-sample if only checking inherited definitions on a save reload.
"""
import argparse
import csv
from pathlib import Path
import xml.etree.ElementTree as ET

args=argparse.ArgumentParser(description=__doc__)
args.add_argument('trial',type=Path)
args.add_argument('--no-sample',action='store_true')
args=args.parse_args()
expected={
    'Kurin_Commander_ranged','Kurin_ELite_Scout','Kurin_EliteSniper_H',
    'Kurin_EliteSoldier','Kurin_EliteTrooper','Kurin_Initiate','Kurin_Recruit',
    'Kurin_Scout','Kurin_Sniper','Kurin_Sniper_H','Kurin_Soldier',
    'Kurin_Trooper','Kurin_Veteran','Kurin_Vigilante','Kurin_Warlord1'}
root=ET.parse(args.trial/'Unified.xml').getroot()
roles={e.findtext('defName'):e for e in root.findall('PawnKindDef') if e.findtext('race')=='Kurin_Race' and e.findtext('defName')}
errors=[]
def check(flag,desc):
    if not flag:errors.append(desc)
check(expected<=roles.keys(),f'missing roles {expected-roles.keys()}')
equipped=set()
for k,e in roles.items():
    required=[x.text for x in e.findall('apparelRequired/li')]
    belts=required.count('Apparel_Ammobelt')
    if belts:equipped.add(k)
    check(belts==int(k in expected),f'{k} has {belts} required belts')
    if k in expected:
        check(required.count('Kurin_Underwear')==1,k+' changed inherited apparel')
        check(e.findtext('isFighter')=='true',k+' not a fighter')
print('Kurin roles',len(roles),'with belt',len(equipped))
if not args.no_sample:
    with (args.trial/'proof.txt').open(encoding='utf-8-sig',newline='') as f:
        rows=[r for r in csv.reader(f,delimiter='\t') if r]
    gear={r[1]:r for r in rows if r[0]=='GEAR' and r[2]=='Kurin_Race' and r[3] in expected and r[6]}
    ammo={r[1]:r for r in rows if r[0]=='AIAMMO' and r[1] in gear}
    check(bool(gear),'no Kurin firearms sampled')
    print('sample',len(gear),'ammo records',len(ammo),'kinds',sorted({x[3] for x in gear.values()}))
    for k,g in gear.items():
        check('Apparel_Ammobelt' in g[8].split(','),k+' not wearing belt')
        if k not in ammo:
            errors.append(k+' missing reserve measurement')
            continue
        r=ammo[k]
        check(int(r[4])>0,k+' empty magazine')
        check(int(r[5])>0,k+' no matching reserve')
        if len(r)>=10:
            mass,limit,bulk,space=map(float,r[6:10])
            check(mass<=limit+1e-4,f'{k} overweight {mass}/{limit}')
            check(bulk<=space+1e-4,f'{k} too bulky {bulk}/{space}')
    if ammo:
        print('reserve range',min(int(r[5]) for r in ammo.values()),max(int(r[5]) for r in ammo.values()))
for item in errors:print('FAIL',item)
print('problems',len(errors))
raise SystemExit(int(bool(errors)))
