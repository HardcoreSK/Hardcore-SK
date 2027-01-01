"""Read-only comparison of weapons against ammo, stations, filters and technology paths."""
from collections import defaultdict, Counter
from pathlib import Path
from argparse import ArgumentParser
from Review import table

def split(s):
    return set(s.split(","))-{""}

def inspect(d):
    links=table(d,'ammo')
    weapons=table(d,'weapons')
    units=table(d,'users')
    proj={row['project']:split(row['allAncestors']) for row in table(d,"research")}
    stations={row['building']:row for row in table(d,'buildings')}
    recipes={p['recipe']:p for p in table(d,'recipes')}
    materials={p['material']:p for p in table(d,'materials')}
    gates=defaultdict(list)
    paths=defaultdict(list)
    slots=defaultdict(list)
    variants=defaultdict(list)
    for u in units:
        if u["usable"]!="True":continue
        tech=split(u['allAncestors'])
        gates[u['recipe']].append((u['station'],tech))
        for p in split(recipes[u['recipe']]['products']):
            paths[p.split("*")[0]].append((u['recipe'],u['station'],tech))
    for item in table(d,'ingredients'):slots[item['recipe']].append(item)
    for r in links:variants[r['weapon'],r['mode']].append(r)
    def essential(values):
        return sorted(values-set().union(*(proj.get(t,set()) for t in values)))
    print('package','weapon','mode','ammoSet','magazine','linked','compatible','fixtureReady','extraTech','unconfirmedMaterial','issues',sep='\t')
    for w in weapons:
        if w['kind']=='melee':continue
        name=w['weapon']
        pairs=variants[name,w['mode']]
        sources=[]
        for t in split(w['turrets']):
            if stations.get(t,{}).get('menu'):
                sources.append(('construct',t,split(stations[t]['allAncestors'])))
        sources+=paths[name]
        issues=set()
        ok=0; tested=0;ammoPaths=[]
        if w['ceVerb']!='True':issues.add('non-CE')
        if not w['ammoSet']:issues.add('no-ammo-set')
        if w['ammoSet'] and float(w['magazine'] or 0)<=0:issues.add('manual-load')
        if w['ammoSet'] and not pairs:issues.add('empty-ammo-set')
        if not sources:issues.add('no-direct-craft')
        unconfirmed=set()
        for a in pairs:
            if a['issues']:issues.update(split(a['issues']));continue
            valid=False
            for key in split(a['structuralRecipes']):
                recipe=recipes[key]
                if not recipe['HARworkers']:issues.add('no-HAR-worker')
                if not gates[key]:issues.add('no-station');continue
                if any(not x['changeableTo'] for x in slots[key]):issues.add('empty-hard-filter');continue
                if any(not x['allowedByBill'] for x in slots[key]):issues.add('edit-bill')
                for i in slots[key]:
                    if not i['possibleStock']:
                        opts=split(i['changeableTo'])
                        if len(opts)==1:unconfirmed.update(opts)
                        else:unconfirmed.add('choice-'+str(len(opts)))
                valid=True
                ammoPaths.extend(tech for _,tech in gates[key])
            if valid:ok+=1
            if valid and a['fixtureOpenRecipes'] not in ('not-run',''):tested+=1
        pending=set()
        if ammoPaths:
            for _,_,tech in sources:
                extra=min((p-tech for p in ammoPaths),key=lambda p:(len(p),sorted(p)))
                pending.update(essential(extra))
        print(w['pack'],name,w['mode'],w['ammoSet'],w['magazine'],len(pairs),ok,tested,
              ','.join(sorted(pending)),','.join(sorted(unconfirmed)),','.join(sorted(issues)),sep='\t')
if __name__=="__main__":
    parser=ArgumentParser()
    parser.add_argument("result",type=Path)
    inspect(parser.parse_args().result)
