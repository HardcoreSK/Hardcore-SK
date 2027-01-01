"""Static verification for the storage menu prototype. Does not launch RimWorld."""
import argparse
import csv
import re
from collections import defaultdict
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parent
MOD = ROOT / "HSKStorageMenuLab"
AUDIT = Path(r"G:\MyPrograms\HSK-Integration17\CoherenceAudit")
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--jds", type=Path, default=Path(r"G:\Games\HSK\Mods\Simple-Storage-HSK"))
parser.add_argument("--unified", type=Path, default=AUDIT / "plain" / "Unified.xml")
parser.add_argument("--data", type=Path, default=AUDIT / "installed")
args = parser.parse_args()


def table(path, sep, key):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return {r[key]: r for r in csv.DictReader(stream, delimiter=sep)}


def gameplay(node):
    # Secondary checks below use actual runtime filter lists and material costs.
    skip = ("label", "defName", "description", "graphicData", "uiIconPath")
    return (node.tag, tuple(sorted(node.attrib.items())), (node.text or "").strip(),
            tuple(gameplay(e) for e in node if e.tag not in skip))


for path in MOD.rglob("*.xml"):
    ET.parse(path)
families = ET.parse(MOD / "Defs/Families.xml").getroot()
labels = ET.parse(MOD / "Languages/Russian/DefInjected/HSKStorageMenuLab.FamilyDef/Families.xml")
profile = table(ROOT.parents[1] / "Storage.csv", ";", "defName")
actual = table(args.data / "Storage.tsv", "\t", "id")
buildings = table(args.data / "Buildings.tsv", "\t", "id")
dupes = defaultdict(set)
for key, data in profile.items():
    if data["Совпадение"]:
        dupes[data["Совпадение"]].add(key)
defs = {node.findtext("defName"): node for f in (args.jds / "Defs/ThingDefs_Buildings").glob("*.xml")
        for node in ET.parse(f).findall("ThingDef")}
raw = args.unified.read_text(encoding="utf-16")
tag = r"ArchitectSense\.DesignationSubCategoryDef"
menus = {}
for group in re.findall(fr"<{tag}\b[^>]*>.*?</{tag}>", raw, re.S):
    obj = ET.fromstring(group)
    if obj.findtext("designationCategory") == "ASFstorage":
        menus[obj.findtext("defName")] = [c.text for c in obj.findall("defNames/li")]
seen, counts = set(), {}
for family in families:
    name = family.findtext("defName")
    category = family.findtext("category")
    fields = [el.text for el in family.findall("members/li")]
    assert len(fields) >= 2 and len(set(fields)) == len(fields)
    assert not seen.intersection(fields), name
    seen.update(fields)
    assert set(fields) == dupes[profile[fields[0]]["Совпадение"]], name
    assert [f for f in menus[category] if f in fields] == fields, name
    assert all([c for c, ids in menus.items() if f in ids] == [category] for f in fields), name
    assert len({gameplay(defs[f]) for f in fields}) == 1, name
    assert labels.findtext(name + ".label") and family.findtext("label")
    for f in fields:
        assert (args.jds / "Textures" / (defs[f].findtext("uiIconPath") + ".png")).is_file(), f
        assert buildings[f]["category"] == "ASFstorage" and buildings[f]["label"]
        assert defs[f].find("designatorDropdown") is None
        for column, value in actual[f].items():
            if column not in ("id", "label"):
                first = actual[fields[0]][column]
                assert (set(first.split(",")) == set(value.split(",")) if column == "allowed" else first == value), (name, f, column)
    counts.setdefault(category, len(menus[category]))
    counts[category] -= len(fields) - 1
    print(category, labels.findtext(name + ".label"), " / ".join(buildings[f]["label"] for f in fields))
assert seen == set.union(*dupes.values())
assert len(families) == len(labels.getroot()) == 9
assert len(seen) == 25
assert sum(len(menus[k]) for k in counts) == 60 and sum(counts.values()) == 44
for k in sorted(counts):
    print(k, len(menus[k]), "->", counts[k])
print("OK. Seven existing menus, 25 members in nine groups. Actual UI requires a game probe.")
