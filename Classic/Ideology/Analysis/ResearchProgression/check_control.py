"""Проверки архивной и фактической полной контрольной выборки. Только после audit.py."""
import argparse
from collections import Counter
from pathlib import Path

from milestones import POINTS
from model import BOWL, counts, split
from registry import index, read


def check(ok, label):
    if not ok:
        raise ValueError(label)
    print("OK", label)


def run(root, out):
    p, b, r = (index(root, name) for name in ("research", "things", "recipes"))
    projects = index(out, "projects")
    check({x for x in p if p[x]["finished"] == "True"} == BOWL, "четыре знания «Раскола»")
    check((len(p), sum(len(split(x["prereqs"]) | split(x["hidden"])) for x in p.values())) in {(610, 900), (601, 891)},
          f"Контрольный состав, проектов {len(p)}")
    check(all(x["tier"] == p[k]["tier"] and x["parents"] == x["xmlParents"] == x["referenceParents"]
              and x["hidden"] == x["xmlHidden"] == x["referenceHidden"] and x["xmlTier"] == x["referenceTier"]
              for k, x in projects.items()), "согласованность исходного среза, итогового XML и рёбер в игре")
    check(sum(x["xmlTier"] != x["tier"] for x in projects.values()) == 12, "12 коррекций эпох")
    check(sum(bool(x["knowledge"]) for x in p.values()) == 40, "40 проектов особых знаний")
    check("setLevelTo=16" in p["Mechs_E2"]["mods"] and "TechnologyBlueprint_ChargedShot=1" in p["ChargedShot"]["items"],
          "модификатор навыка и особый чертёж")
    for item, station, tech in (("CE_Apparel_ExoFrame", "HyperTailoringBench", "MicroelectronicsBasics"),
                                ("GlassEye", "TableBasicProsthetic", "Prosthesis_making_B1")):
        x = r["Make_" + item]
        check(counts(x["products"]) == {item: 1} and x["users"] == x["allUsers"] == b[item]["makerUsers"] == station
              and x["tech"] == b[item]["makerTech"] == tech, f"генерация {item}")
    check("Crafting=15" in r["Make_CE_Apparel_ExoFrame"]["skills"], "навык экзокаркаса")
    station = index(root, "stations")
    check(all("MakeGlass" in split(station[k]["all"]) for k in ("TableFurnace", "GlassworkTable"))
          and counts(r["MakeGlass"]["products"]) == {"Glass": 10}
          and counts(r["MakeGlassBatch_Process"]["products"]) == {"GlassBatch": 10}
          and "MakeGlassBatch_Process" in split(station["Vile_CeramicKiln"]["processes"]), "обе печи и шихта")
    check(any(x["id"] == "MakeGlass" and x["possible"] == "GlassBatch" and x["count"] == "20"
              for x in read(root, "ingredients")), "фильтр стекла")
    check(any(x["id"] == "InstallGlassEye" and "Human" in split(x["users"]) for x in read(out, "operations")),
          "операция установки глаза")
    check(any(x["set"] == "AmmoSet_762x51mmNATO" and "Gun_SCAR_H" in split(x["consumers"])
              and x["count"] == "120" for x in read(out, "loads")), "SCAR-H и партия 120")
    check(any("VVE_Bulldog/HSKV_Turret_Cannon120" in split(x["consumers"]) and x["set"] == "AmmoSet_120mmCannonShell"
              for x in read(out, "loads")), "Башня Бульдога и 120-мм танковый набор")
    ledger = read(out, "ledger")
    transitions = Counter((x["old"], x["current"]) for x in ledger)
    check(transitions == {("совпало", "совпало"): 1626, ("разрыв", "разрыв"): 225,
                          ("нет определения", "разрыв"): 14, ("нет определения", "совпало"): 6}, "все 1871 переходов")
    cases = index(out, "decisions")
    check(len(cases) == 245 and all(x["check"] and x["owner"] and x["reason"] and x["pack"] for x in cases.values()),
          "решения по 225 исходным и 20 новым")
    check(sum(x["old"] == "разрыв" and len(split(x["stations"])) == 1 for x in cases.values()) == 172,
          "172 исходных одиночных станка")
    check(sum(x["current"] == "разрыв" and len(split(x["stations"])) == 1 for x in cases.values()) == 186,
          "186 свежих одиночных станков")
    check(sum(x["stations"] == "TableHeavyAmmunition" for x in cases.values()) == 50, "50 тяжёлых боеприпасов")
    check(cases["Make_CE_Apparel_ExoFrame"]["delta"] == "32500", "разрыв экзокаркаса в базовых очках")
    refs = {(x["project"], x["consumer"]) for x in read(out, "vanilla") if x["stage"] == "игра"}
    check(all(("Fabrication", k) in refs for k in ("Neurosurgery", "Archogenetics", "UltraMechtech"))
          and all(("AdvancedFabrication", k) in refs for k in ("Kurin_Flower", "NanoBreeder")), "прямые ссылки одежды")
    milestones = index(out, "milestones")
    check(all((int(milestones[k]["control"]), int(milestones[k]["modeled"])) == point
              for k, point in POINTS.items()), "13 пар цен §9")
    check(milestones["пять систем"]["control"] == "64200" and milestones["танк и три узла"]["modeled"] == "87150",
          "пять систем корабля и проектная комплектация танка")
    reach = {x["node"]: x for x in read(out, "reach")}
    check(all(reach["P/" + k]["local"] == "True" for k in p), "условная достижимость при местном снабжении")
    check(reach["M/Glass"]["route"] == "MakeGlass" and reach["M/Glass"]["purchaseRoute"] == "источник",
          "различие собственного и купленного стекла")
    totals = {(x["target"], x["external"]): x for x in read(out, "supply")}
    check(totals["танк", ""]["route"] and not totals["корабль", ""]["route"]
          and totals["корабль", "AIPersonaCore"]["route"], "локальный танк и внешнее ядро корабля")
    ship = {x["node"]: x for x in read(out, "routes") if x["target"] == "корабль"}
    check("R/DisassembleAIPersonaCore" not in ship and "R/MakeBioelectronicDevices" in ship
          and "M/Antimatter" in ship and "B/HadronCollider" in ship and "B/Matterfab" in ship,
          "одно ядро зарезервировано под компьютер, полимеры и биомикрочипы изготовлены в модели")
    check("P/Electricity" not in split(reach["B/FabricationBench"]["requires"]),
          "возможность ручной работы на сборочном столе")
    check(not read(out, "startup"), "журнал без ERROR/EXCEPTION/FATAL")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("report", type=Path)
    args = parser.parse_args()
    run(args.control, args.report)
