"""Check the UTF-8 TSV files exported by the isolated RimWorld runs.

python -B audit.py G:/MyPrograms/HSK-Integration17/UrbanEconomy17
No saves or game files are modified.
"""
import csv
from collections import Counter
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

root = Path(sys.argv[1])
mod = Path(__file__).resolve().parents[2] / "HSK_Urban"
aur = "carbineaction.ancienturbanruins.hsk"


def table(tag, name):
    with (root / tag / (name + ".tsv")).open(encoding="utf-8-sig") as file:
        yield from csv.DictReader(file, delimiter="\t", quoting=csv.QUOTE_NONE)


def log(tag):
    return (root / tag / "Run.txt").read_text(encoding="utf-8-sig", errors="replace")


def errors(tag):
    return re.findall(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b", log(tag), re.M)


def warnings(tag):
    lines = re.findall(r"^\d\d:\d\d:\d\d\s+WARN (.*)", log(tag), re.M)
    return Counter(re.sub(r"\b[0-9.]+\b", "N", line)[:100] for line in lines)


def index(tag, name, key="id"):
    return {row[key]: row for row in table(tag, name)}


assert len(errors("before")) == 3
assert log("before").count("AllowTool.PartyHuntHandler.get_WorldSettings") == 2
original = index("sample", "TerrainIDs")
base = index("before", "Costs")
assert sum("SteelBar" in x["cost"] + x["killed"] for x in base.values()) == 199
ammo = {}
for op in ET.parse(mod / "City/Patches/UrbanAmmo.xml").iter("li"):
    if op.find("value/ingredients") is not None:
        recipe = re.search('defName="([^"]+)"', op.findtext("xpath"))[1]
        ammo[recipe] = [int(x.text) for x in op.findall("value/ingredients/li/count")]
assert len(ammo) == 19

for tag in ("changed", "reload"):
    proof = (root / tag / "proof.txt").read_text(encoding="utf-8-sig")
    assert "FAIL" not in proof and "DONE load" in proof
    assert "OK hunting guard" in proof and "TRADE generators=12 draws=384" in proof
    assert ("OK saved EconCopy" if tag == "changed" else "OK reload economy") in proof
    assert not errors(tag), tag
    print(tag, "warning changes", warnings(tag) - warnings("before"))
    actual = index(tag, "TerrainIDs")
    assert all(actual[t]["hash"] == r["hash"] for t, r in original.items())
    added = set(actual) - set(original)
    assert len(added) == 44
    assert all(actual[t]["fraction"] == "0" and not actual[t]["menu"] for t in added)
    assert (root / "sample/FloorGrid.tsv").read_bytes() == (root / tag / "FloorGrid.tsv").read_bytes()
    costs = index(tag, "Costs")
    assert costs.keys() == base.keys()
    assert {k for k, x in costs.items() if "SteelBar" in x["cost"] + x["killed"]} == {
        "AM_VirutalMiner", "AM_ElectricalBox"}
    defs = {(x["kind"], x["id"]): x for x in table(tag, "All")}
    for x in added:
        terrain = defs["TerrainDef", x]
        assert all(re.search("[а-я]", terrain[k]) for k in ("label", "description"))
    assert defs["ThingDef", "AM_VirutalMiner"]["requires"] == "Components_D2"
    assert defs["RecipeDef", "HSK_UnpackAncientCPU"]["products"] == "AM_CPU*1"
    assert sum(x["mod"] == aur and x["requires"] == "Concrete_floor_C1" for x in defs.values()) == 13
    assert sum(x["mod"] == aur and x["requires"] == "Ceramic_floor_C1" for x in defs.values()) == 3
    ingredients = index(tag, "Ingredients")
    for recipe, counts in ammo.items():
        r = defs["RecipeDef", recipe]
        batch = 120 if "277Fury" in recipe else 80
        assert r["tables"] == "AmmoBench" and r["products"] == recipe[4:] + "*" + str(batch)
        assert r["label"].endswith("×" + str(batch)) and str(batch) in r["description"]
        assert r["requires"] and float(costs[recipe[4:]]["value"]) > 0
        inputs = list(map(int, re.findall(r"\*(\d+)", ingredients[recipe]["inputs"])))
        assert inputs == [3 * n for n in counts[:-1]] + [1], (recipe, inputs)
    for recipe in ("InstallRampageParasite", "InstallIntegratedTorsoArmor"):
        assert ingredients[recipe]["skill"] == "Medicine*10"
        assert defs["RecipeDef", recipe]["requires"] == "Prosthesis_install_D2"
    layouts = list(table(tag, "Layouts"))
    assert len(set(x["layout"] for x in layouts)) == 42
    assert all(x["valid"] == "True" for x in layouts)
    assert added == {x["id"] for x in layouts if x["id"].startswith("HSK_AUR_Ruined_")}
    assert not any(x["id"] in {"PavedTile", "MetalTile", "SterileTile", "SilverTile"}
                   for x in layouts if x["stuff"] == "FLOOR")
    print(tag, "old terrain IDs", len(original), "new", len(added),
          "changed costs or values", sum(base[k] != x for k, x in costs.items()),
          "layouts, object groups", sum(x["stuff"] != "FLOOR" for x in layouts))
print("OK")
