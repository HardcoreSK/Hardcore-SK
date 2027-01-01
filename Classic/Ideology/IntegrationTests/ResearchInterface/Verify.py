"""Статическая проверка модулей и сравнение результатов двух игровых запусков."""
import argparse
import importlib.util
import json
from pathlib import Path
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
UI = ROOT / "HSK_ResearchUI"
RU = ROOT / "HSK_RussianResearch"
TREE = "qwerty19106.researchtreesk"
COUNT = re.compile(r"(\d+)\s*шт\.|(?:^|[\s(])[хx×](\d+)(?=\)?\.?(?:\s|$))", re.I)


def check_packages():
    spec = importlib.util.spec_from_file_location("catalog", ROOT / "LocalModules/verify.py")
    catalog = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(catalog)
    rows = json.loads((ROOT / "LocalModules/modules.json").read_text(encoding="utf-8-sig"))
    for mod, names in ((UI, ["HSKResearchUI", "HSKResearchTree"]), (RU, ["HSKRussianResearch"])):
        row = next(r.copy() for r in rows if r["folder"] == mod.name)
        row["assemblies"] = names
        row["requires"] = [s for s in row["requires"] if s != TREE]
        catalog.check_package(mod, row)
        print(mod.name, "с предложенными записями каталога", names)
    folders = ET.parse(UI / "LoadFolders.xml").findall("v1.7/li")
    assert [n.text for n in folders if not n.attrib] == ["/"]
    assert [n.text for n in folders if n.get("IfModActive") == TREE] == ["Tree"]
    assert not list((UI / "Tree").rglob("BowlStudies.xml"))
    assert ET.parse(UI / "Defs/BowlStudies.xml").findtext("ScenPartDef/scenPartClass") == "HSK.ResearchUI.BowlStudies"
    assert ET.parse(UI / "Patches/BowlStudies.xml").find(".//li").get("Class") == "HSK.ResearchUI.BowlStudies"
    keys = [set(node.tag for node in ET.parse(UI / "Tree/Languages" / lang / "Keyed/PracticalResearch.xml").getroot())
            for lang in ("English", "Russian")]
    assert keys[0] == keys[1]
    for path in (UI / "Source").glob("*.cs"):
        assert not {"HSK_RU_" + key for key in re.findall(r'\bT\("(\w+)"\)', path.read_text(encoding="utf-8"))} - keys[0]
    for folder in (UI, RU, Path(__file__).parent):
        for path in folder.rglob("*.xml"):
            ET.parse(path)


def read(path):
    return [s.split("\t") for s in path.read_text(encoding="utf-8-sig").splitlines() if s]


def batches(rows):
    for row in rows:
        if row[8] != "AmmoDef" or not row[6] or "," in row[7] or "=" not in row[7]:
            continue
        yield row, int(row[7].split("=")[1])


def bad(rows):
    return {row[0] for row, count in batches(rows)
            if any(int(a or b) != count for a, b in COUNT.findall(row[1]))}


def compare(base, candidate):
    old = read(base / "recipes.tsv")
    new = read(candidate / "recipes.tsv")
    initial = bad(old)
    assert len(initial) == 22, initial
    print("Контроль", len(initial), "расхождений, кандидат", len(list(batches(new))), "заказов")
    assert not bad(new), bad(new)
    output = read(candidate / "output.tsv")
    assert len(output) == len(initial) and {r[0] for r in output} == initial
    for name, station, nominal, result, label, unlock, menu, description in output:
        assert nominal == result, name
        assert all(result + " шт." in text for text in (label, unlock, menu)), name
        assert all(int(a or b) == int(result) for a, b in COUNT.findall(description)), name
        print(name, station, result)
    projects = {p[0]: p for p in read(candidate / "projects.tsv")}
    for d in (RU / "Languages/Russian/DefInjected/ResearchProjectDef", RU / "Biotech/Languages/Russian/DefInjected/ResearchProjectDef"):
        for xml in d.glob("*.xml"):
            for node in ET.parse(xml).getroot():
                key, prop = node.tag.split(".", 1)
                if prop == "label" and key in projects:
                    assert projects[key][1] == node.text, node.tag
    assert "травян" in projects["Medicine_A1"][2]
    assert "дозатор" not in projects["Food_C3"][2].lower()
    for key, unlock in {"Food_0":"ButcherSpot", "Food_00":"GrillFishCampfire", "Food_C3":"ElectricBrewery",
                        "Oil_Industry_C2":"CrudeCracker", "Oil_Industry_C3":"PolymerRefiner",
                        "Oil_Industry_C4":"ParaffinRefiner", "Oil_Industry_C5":"TableChemlab", "Oil_Industry_C6":"MakeCarbon",
                        "Research_table_B1":"SimpleResearchBench", "Research_table_B2":"FileCabinet",
                        "Research_table_C1":"LabTerminal", "Research_table_C2":"HiTechResearchBench",
                        "MultiAnalyzer":"MultiAnalyzer", "Research_table_D2":"LabStation"}.items():
        assert unlock in projects[key][7].split(","), key
    proof = (candidate / "proof.txt").read_text(encoding="utf-8-sig")
    assert "DONE" in proof and "ошибок 0" in proof and "FAIL" not in proof
    assert len(list((candidate / "Screenshots").glob("Interface-*.png"))) >= 8


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--compare", nargs=2, type=Path, metavar=("BASE","CANDIDATE"))
    args = parser.parse_args()
    check_packages()
    if args.compare:
        compare(*args.compare)
