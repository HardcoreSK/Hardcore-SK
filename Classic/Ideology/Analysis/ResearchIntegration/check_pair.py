"""Сравнение двух игровых выгрузок. Каждый каталог должен принадлежать одному запуску."""
import argparse
from collections import Counter
from pathlib import Path
import re

from check_run import ancestors, edges, load_graph, require, rows, verify


MODULE = "hsk.local.researchprogression"
ERAS = {"SniperTurret", "Heavy_turrets_C2", "Artillery_C2", "Rockets_C2",
        "Neurosurgery", "AdvancedThoracicSurgery"}


def read_log(directory):
    # Перенаправленный stdout Waylith на русской Windows использует кодовую страницу 1251.
    data = (directory / "Run.txt").read_bytes()
    try:
        return data.decode("utf-8-sig")
    except UnicodeDecodeError:
        return data.decode("cp1251")


def log(directory):
    events = Counter()
    pattern = re.compile(r"^\d\d:\d\d:\d\d\s+(WARN|ERROR|FATAL|EXCEPTION)\s+(.*)")
    for line in read_log(directory).splitlines():
        match = pattern.match(line)
        if match:
            severity, event = match.groups()
            event = event.replace(str(directory), "<run>").replace(str(directory.parent.parent), "<root>")
            if event.startswith("[MapDebugLog] Map loaded:"):
                event = event.partition("Tile=")[0]
            events[severity, event] += 1
    return events


def branches(graph, complete, equipment, mods):
    def includes(name, *parents):
        require(set(parents) <= ancestors(name, complete), (name, parents))

    def projects(package, *names):
        for name in names:
            require((name in graph) == (package in mods), (name, package))
        return package in mods

    if projects("ludeon.rimworld.anomaly", "BioferriteExtraction", "BioferriteShaping"):
        require(not complete["BioferriteExtraction"] and float(graph["BioferriteExtraction"][9]) > 0,
                "Раннее извлечение биоферрита")
        includes("BioferriteShaping", "Electricity", "BioferriteExtraction")
        require({"BioferriteShaping", "Metals_C1", "MicroelectronicsBasics"} <= equipment["BioferriteShaper"],
                "Промышленная формовка")
    if projects("ludeon.rimworld.royalty", "NobleApparel", "RoyalApparel", "CataphractArmor"):
        includes("RoyalApparel", "NobleApparel", "Apparel_B1")
        includes("CataphractArmor", "Armor_E3")
    if projects("ludeon.rimworld.ideology", "Biosculpting", "Bioregeneration", "NeuralSupercharger"):
        includes("Bioregeneration", "Biosculpting", "MultiAnalyzer", "Prosthesis_making_D1")
    if projects("ludeon.rimworld.biotech", "BasicMechtech", "HighMechtech", "Archogenetics"):
        includes("HighMechtech", "BasicMechtech", "MultiAnalyzer")
        if MODULE in mods:
            includes("BasicMechtech", "Metals_C1", "Oil_Industry_C6")
            require(not ({"Machining", "SolarPanels"} & ancestors("BasicMechtech", complete)), "Механитор")
            for name in ("Archogenetics", "UltraMechtech"):
                require("Fabrication" not in ancestors(name, complete), name)
    if projects("seioch.kurin.har", "Kurin_Flower", "Kurin_ApparelT3"):
        includes("Kurin_Flower", "Hydroponics", "AdvancedFabrication")
        if "Kurin_Mechtech" in graph:
            includes("Kurin_Mechtech", "Kurin_ApparelT3", "HighMechtech")
    if projects("roo.antyracemod", "AntyClothing", "AntyMachining"):
        includes("AntyClothing", "Fabrication")
        includes("AntyMachining", "Machining")
    if projects("runnelatki.rabbieracemod", "NanoBreeder", "RBLuminousCore"):
        includes("RBLuminousCore", "NanoBreeder", "AdvancedFabrication", "MultiAnalyzer")
    if projects("ancot.kiirorace", "Kiiro_Machining", "Kiiro_PrototypeGun"):
        includes("Kiiro_Machining", "Machining")
        includes("Kiiro_PrototypeGun", "Rifles_C2")
    if projects("solaris.ratkinracemod", "Ratkin_Armor_D1"):
        includes("Ratkin_Armor_D1", "Armor_D1", "Components_D3")
    includes("Droids_D1", "Electronics_D1")


def compare(control, candidate):
    for directory in (control, candidate):
        verify(directory)
    a, _, _, _ = load_graph(control)
    b, direct, complete, equipment = load_graph(candidate)
    require(a.keys() == b.keys(), a.keys() ^ b.keys())
    old, new = [[r[0] for r in rows(d / "mods.txt")] for d in (control, candidate)]
    require([k for k in new if k != MODULE] == old, "Изменение других модов или порядка")
    require(new.index("hsk.local.componentbalance") + 1 == new.index(MODULE) == new.index("hsk.logistics") - 1,
            "Позиция HSK Research Progression")
    require("hsk.local.ratkinbridge" not in new or new[-1] == "hsk.local.ratkinbridge", "Позиция Ratkin")
    branches(b, complete, equipment, new)
    for key in a:
        tags = edges(a[key][10])
        require(a[key][2] == b[key][2] and a[key][9] == b[key][9] and tags == edges(b[key][10]),
                "Цена, знания или теги " + key)
    changed = {k for k in a if a[k][1] != b[k][1]}
    print("Смена эпохи", sorted(changed))
    require(changed <= ERAS, "Дополнительное изменение эпохи")
    if (candidate / "proof.txt").read_text(encoding="utf-8-sig").splitlines()[-1] == "DONE Ordinary":
        initial = {k for k, row in a.items() if "ClassicStart" in edges(row[10])}
        before, after = [{r[0] for r in rows(d / "progress0.tsv") if r[4] == "True"}
                         for d in (control, candidate)]
        require(initial <= before <= after and "HSK_BasicWeapons" not in after, "Выдача Crashlanded")
        require(after - before == {"SteamEngineTech", "Metallurgy_B2", "Metallurgy_B3"}
                and after - before <= ancestors("Electricity", direct), "Непредвиденная выдача предков")
        print("ClassicStart", len(initial), "завершено", len(before), len(after))
        for directory in (control, candidate):
            events = rows(directory / "proof.txt")
            require(any(row[0] == "map" and int(row[3]) == 3 for row in events), "Не завершена высадка")
    errors = log(candidate) - log(control)
    for (severity, message), count in sorted(errors.items()):
        print(severity, count, message)
    require(not any(k[0] != "WARN" for k in errors), "Есть новые ошибки")
    return len(new), len(b), sum(map(len, direct.values())), sum(errors.values())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("candidate", type=Path)
    pair = parser.parse_args()
    print(compare(pair.control, pair.candidate))
