"""Static, offline assistant for one snapshot. Export item quantities, not save data or pawn identifiers."""
from pathlib import Path
import xml.etree.ElementTree as ET
import csv
import json
import re
import sys

lab = Path(sys.argv[1]) if len(sys.argv)>1 else Path(r'G:\MyPrograms\HSK-Integration17\StorageLab')
types = lab.parent / 'CoherenceAudit/installed/Things.tsv'
out = Path(__file__).resolve().parents[1]
with types.open(encoding='utf-8-sig') as file:
    names = {r['id']:r['label'] or r['id'] for r in csv.DictReader(file,delimiter='\t')}


def pos(t):
    x, _, z = map(int,re.findall(r'-?\d+',t.findtext('pos')))
    return x,z


things = ET.parse(lab/'snapshot.rws').findall('.//maps/li/things/thing')
items = {"ThingWithComps","SeedsPlease.Seed","CombatExtended.AmmoThing","SK.Item_PL",
         "Apparel","SurvivalToolsLite.SurvivalTool","MinifiedThing","Corpse",
         "Medicine","UnfinishedThing","CombatExtended.Apparel_Shield"}
boxes = {}
for t in things:
    key = t.findtext("def")
    if key in {"JDS_Wooden_Crate","JDS_Wooden_Crate_B"}:
        x,z = pos(t)
        boxes[x,z] = dict(x=x,z=z,kind="B" if key.endswith("_B") else "A",cargo=[],seeds=[])
for t in things:
    if t.get('Class') not in items or pos(t) not in boxes:
        continue
    label=names.get(t.findtext('def'), t.findtext('def'))
    boxes[pos(t)]["seeds" if t.get("Class")=="SeedsPlease.Seed" else "cargo"].append([label,int(t.findtext("stackCount","1"))])

data = sorted(boxes.values(),key=lambda b:(-b["z"],b["x"]))
seeds = [s for b in data for s in b['seeds']]
assert len(data)==82 and len(seeds)==95 and sum(x[1] for x in seeds)==1136
assert sum(len(b["cargo"])+len(b["seeds"]) for b in data)==538
assert sum(bool(b["seeds"]) for b in data)==42 and len(set(x[0] for x in seeds))==29
source=(out/'Bench/Map.template').read_text(encoding="utf-8")
(out/'SeedMap.html').write_text(source.replace('@@BOXES@@',json.dumps(data,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')),encoding="utf-8")
print("OK",len(data),"boxes",len(seeds),"seed stacks")
