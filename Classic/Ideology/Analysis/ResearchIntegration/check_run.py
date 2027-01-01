"""Проверка отдельного запуска совместного стенда по результатам игровой пробы."""
import argparse
import csv
import graphlib
from pathlib import Path
import xml.etree.ElementTree as ET


def rows(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.reader(stream, delimiter="\t", quoting=csv.QUOTE_NONE))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def edges(value):
    return set(value.split(",")) if value else set()


def load_graph(directory):
    data = rows(directory / "graph.tsv")
    graph = {row[0]: row for row in data}
    require(len(graph) == len(data) and len(data) > 200, "Неполный граф или повторён defName")
    equipment = {r[0]: edges(r[1]) for r in rows(directory / "equipment.tsv")}
    direct = {n: edges(r[3]) | edges(r[4]) for n, r in graph.items()}
    complete = {n: set(v) for n, v in direct.items()}
    for n, row in graph.items():
        for building in edges(row[5]) | edges(row[6]):
            complete[n].update(equipment.get(building, ()))
    for name, adjacency in (("Связи", direct), ("С оборудованием", complete)):
        missing = {n: sorted(v - graph.keys()) for n, v in adjacency.items() if v - graph.keys()}
        require(not missing, f"{name}, пропуски {missing}")
        list(graphlib.TopologicalSorter(adjacency).static_order())
    return graph, direct, complete, equipment


def ancestors(name, graph):
    seen = set()
    todo = [name]
    while todo:
        k = todo.pop()
        if k not in seen:
            seen.add(k)
            todo.extend(graph[k])
    return seen


def check_candidate(directory, graph, direct, complete, equipment):
    epochs = "SniperTurret Heavy_turrets_C2 Artillery_C2 Rockets_C2 Neurosurgery AdvancedThoracicSurgery"
    for k in epochs.split():
        require(graph[k][1] == "Spacer" and "MultiAnalyzer" in ancestors(k, complete), k)
    simple = ("VVE_BasicVehicles VVE_ComplexVehicles VVE_AerialVehicles VVE_CombatVehicles "
              "HSKV_Ships HSKV_Trucks HSKV_VehicleArmor HSKV_VehicleWeapons HSKV_ArmoredVehicles2 "
              "HSKV_CompositeArmor HSKV_TankGuns AM_RecyclingAssembly")
    for k in simple.split():
        require(graph[k][5] == "SimpleResearchBench", k)
    for k in "HSKV_Aviation2 HSKV_OrbitalPods HSKV_OrbitalAssault HSKV_MainBattleTank".split():
        require(graph[k][5] == "HiTechResearchBench", k)
    for k in ("HSKV_OrbitalPods", "HSKV_OrbitalAssault"):
        require({"MultiAnalyzer", "LabStation"} <= edges(graph[k][6]), k)
    tank = {"HSKV_ArmoredVehicles2", "Artillery_C2", "Electronics_D1"}
    require(tank <= direct["HSKV_MainBattleTank"], "Танк")
    ship = {"ShipCryptosleep", "ShipReactor", "ShipEngine", "ShipComputerCore", "ShipSensorCluster"}
    require(ship <= direct["Stargate_F1"], "Врата")
    require(all("ShipBasics" in direct[k] for k in ship), "Корабельные системы")
    require("HSKV_MainBattleTank" not in ancestors("Stargate_F1", complete), "Танк перед вратами")
    require(not {"Machining", "VVE_CombatVehicles"} & ancestors("VVE_BasicVehicles", complete),
            "Военная моторизация")
    require("AdvancedFabrication" in direct["NanoBreeder"] if "NanoBreeder" in graph else True,
            "Лунные наномашины")
    if "Kurin_Flower" in graph:
        require({"Hydroponics", "AdvancedFabrication"} <= direct["Kurin_Flower"], "Конваллария")
    skylight = equipment["SolarWeb-Stratum-SolarSkylight_Buildable"]
    require({"SolarPanels", "Oil_Industry_C6"} <= skylight and "AdvancedFabrication" not in skylight,
            "Световой люк")
    flags = rows(directory / "restrictions.tsv")
    require({int(row[0]) for row in flags} == set(range(8)), "Неполная проверка ограничений")
    for mask, hidden in flags:
        for target in ("ThickStoneRoofRemoval", "Roof_D2", "Roof_D3", "VVE_BasicVehicles",
                       "Stargate_F1", "AM_RecyclingAssembly"):
            unavailable = ancestors(target, complete) & edges(hidden)
            require(not unavailable, f"{mask} {target} скрыт через {unavailable}")
        if int(mask) & 2:
            require({"GunTurrets", "SniperTurret"} <= edges(hidden), "Турели")
        if int(mask) & 4:
            require("Mortars" in edges(hidden), "Миномёты")


def verify(directory):
    requested = [x.text.lower() for x in ET.parse(directory / "ModsConfig.xml").findall("activeMods/li")]
    loaded = (directory / "mods.txt").read_text(encoding="utf-8-sig").splitlines()
    require(requested == loaded and len(loaded) == len(set(loaded)),
            f"Порядок {len(requested)} / {len(loaded)}, разница {set(requested) ^ set(loaded)}")
    proof = (directory / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    require(proof[-1].startswith("DONE ") and not any(s.startswith("FAIL") for s in proof), proof[-1])
    mode = proof[-1].split()[1]
    require(mode != "menu" and any(s.startswith("map\t") for s in proof), "Нет колонии")
    graph, direct, complete, equipment = load_graph(directory)
    if "hsk.local.researchprogression" in loaded:
        check_candidate(directory, graph, direct, complete, equipment)
    if mode in {"Bowl", "Matrix", "Trial"}:
        learned = {r[0] for r in rows(directory / "progress0.tsv") if r[4] == "True"}
        require(learned == {"Food_00", "Food_0", "Craft_0", "HSK_BasicWeapons"}, learned)
    print(directory.name, len(loaded), "пакетов,", len(graph), "проектов,",
          sum(map(len, direct.values())), "прямых связей, циклов и пропусков нет")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    verify(parser.parse_args().directory)
