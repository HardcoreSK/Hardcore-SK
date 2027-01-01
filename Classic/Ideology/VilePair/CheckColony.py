"""Verify the in-game audit against the same colony in the preceding profile."""
from pathlib import Path
import collections
import sys
import re
import graphlib

old, new = map(Path, sys.argv[1:3])
def lines(directory, name):
    return (directory/name).read_text(encoding="utf-8-sig",errors="replace").splitlines()

def hashes(path):
    return {(t,k):int(v) for t,k,v in (l.split("\t") for l in lines(path,"hashes.tsv"))}

def title(value):
    print(value, flush=True)

for folder in [old,new]:
    assert "DONE load" in lines(folder, "proof.txt")
    assert (folder/"Saves"/"Reopened.rws").stat().st_size>1000000
    assert (folder/"Saves"/"After.rws").stat().st_size>1000000
    for name in ["loaderrors.txt","invalid-bills.txt"]:
        assert not lines(folder,name), lines(folder,name)[:3]
    assert not [s for s in lines(folder,"Run.txt") if re.match(r'\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b',s)]
    assert not [s for s in lines(folder,"proof.txt") if "FAIL" in s]
    assert not [s for s in lines(folder,"Run.txt") if "burst fire shot count" in s or "Translation data for language" in s]

assert "ARSENAL reloaded 25 with new bills" in lines(new,"proof.txt")
assert not lines(new,"after-loaderrors.txt") and not lines(new,"after-invalid-bills.txt")

for name in ["colony","pawns","bills","tileids","pots","research-status","jobs","shortids","gates"]:
    expected=lines(old,name+".txt")
    for prefix in ([""] if name=="jobs" else ["","after-"]):
        current=lines(new,prefix+name+".txt")
        if expected!=current:
            title((name, prefix, len(expected), len(current), list(set(current)^set(expected))[:4]))
        assert current==expected,name
    title(f"{name}: {len(expected)} identical")
a=hashes(old)
b=hashes(new)
assert all(b.get(k)==v for k,v in a.items()),[(k,v,b.get(k)) for k,v in a.items() if b.get(k)!=v]
title(f"Existing IDs {len(a)}, added {len(b)-len(a)}")
assert {name for t,name in b.keys()-a.keys() if t=='T'}==set((Path(__file__).parent/"HMC Vile's Pre-Industrial/Source/NewThings.txt").read_text().splitlines())

def research(p):
    tech={}
    for s in lines(p,"research.txt"):
        k,_,_,need,hidden=s.split(" | ")
        tech[k]=set((need+","+hidden).split(","))-{"","-"}
    list(graphlib.TopologicalSorter(tech).static_order())
    return tech

ra,rb=research(old),research(new)
assert not ra.keys()-rb.keys()
title("New research: "+str(len(rb.keys()-ra.keys())))
assert "Craft_B1" in rb["Armor_IronAge"]
assert "Muskets_B3" in rb["Machining"]
assert "Metallurgy_B5" in rb["Metals_C1"]
assert not [s for s in lines(new,"gates.txt") if "available=False" in s]
for s in lines(new, "strings.tsv"):
    fields=s.split('\t')
    for f in fields[2:]:
        assert not(re.search(r'[a-zA-Z]{3}',f) and not re.search(r'[А-Яа-яЁё]',f)), s[:160]
title(f"RU entries {len(lines(new,'strings.tsv'))}")
for name in ("MakeAmmo_Bolt_Light","MakeAmmo_Bolt_Metallic","Make_Bow_Compound","Make_Crossbow_Compound","Make_Bow_Short","Make_NorbalBow_Grape"):
    def get_archery(folder):
        return next(s for s in lines(folder, "archery.txt") if s.startswith(name+" | ")).split(" | ")
    s,t=get_archery(old),get_archery(new)
    assert s[:4]+s[5:]==t[:4]+t[5:],name
    if "Bolt" in name:
        assert t[2]=="HSK_BowyerTable" and t[3].endswith("=50") and t[4].split(" + ")[1].startswith("5*" if name.endswith("Light") else "10*")
    if "Compound" in name: assert t[2]=="WeaponCraftingWorkTable"
for row in lines(new,"ammo.txt"):
    _,label,ammo,items,_=row.split(" | ")
    assert ammo and items and "?" not in items and re.search("[А-Яа-я]",label)
title(f"CE ammo sets {len(lines(new,'ammo.txt'))}")
for r in lines(new,"recipes.txt"):
    cells=r.split(' | ')
    if cells[0].startswith('CastAmmo_'):
        assert "Metallurgy_B4" in cells[5] and "," in cells[5], r
    if cells[0].startswith("MakeAmmo_") and "TableMachining" in cells[2]:
        raise AssertionError(cells[0])
    if cells[0] in ["Make_Vile_RimascusScimitar","Make_Vile_HeavyArbalest","Make_Vile_RepeatingCrossbow"]:
        assert cells[2]
assert not [l for l in lines(new,'smoke.txt') if l.startswith(('FAIL','NOT ASSIGNED'))]
smoke=collections.Counter(l.split()[0] for l in lines(new,"smoke.txt"))
assert smoke=={"spawn":25,"bill":14},smoke
title(smoke)
title('OK')
