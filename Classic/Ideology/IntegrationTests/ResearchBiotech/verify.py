"""Сверка контрольной игры, варианта Biotech и исходных таблиц ComponentBalanceQA."""

from __future__ import annotations

import argparse
import csv
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2] / "HSK_ResearchProgression"
START = {"Food_00", "Food_0", "Craft_0", "HSK_BasicWeapons"}
RANGED = ("Militor Pikeman Scorcher Lancer CentipedeGunner CentipedeBurner Diabolus "
          "CentipedeBlaster Legionary Tesseron Centurion Warqueen").split()
SIMPLE = ("CreateArtificialNose CreateSimpleProstheticHand CreateSimpleProstheticArm "
          "CreateSimpleProstheticFoot CreateSimpleProstheticLeg Make_GlassEye").split()
PROJECTS = {
    "BasicAnatomy": ("", "Medicine_A1"),
    "BasicFirstAid": ("", "Medicine_A2"),
    "EmergencyMedicine": ("", "Clinical_B1"),
    "Neurosurgery": ("Fabrication", "VitalsMonitor"),
    "Prosthesis_making_E5": ("", "Prosthesis_making_E1"),
    "BasicMechtech": ("Machining,SolarPanels", "Metals_C1"),
    "Archogenetics": ("Fabrication", "Research_table_D2"),
    "UltraMechtech": ("Fabrication,Components_D3", "Research_table_D2,Components_E1"),
    "Mechs_E2": ("", "Mechs_E1"),
}
EXTRA = {
    "Machining": RANGED,
    "Apparel_D1": ["Make_Apparel_" + n for n in
                   "ArmorHelmetMechCommander ArmorHelmetMechlordHelmet MechlordSuit IntegratorHeadset".split()],
    "Prosthesis_making_D3": ["Make_" + n for n in
                            "ControlSublink ControlSublinkHigh RemoteRepairer MechFormfeeder RemoteShielder RepairProbe".split()],
    "Prosthesis_making_E1": ["Make_CONN_Lionheart", "Make_CONN_FlashLight"],
    "DrugProduction": ["Make_PEMC_Tool_Medbag"],
    "AntyMachining": ["Make_AT_ExoProstheticArm", "Make_AT_ExoProstheticLeg"],
    "MedicineProduction,Chemistry_C2": [
        "Make_" + n + "Serum" for n in "Voidsight Metalblood Juggernaut MindNumb GhoulResurrection".split()],
    "BasicAnatomy": ["SplintFracture"],
    "Stones_C1": ["Make_Defibrillator", "Make_Thoracoscope", "Make_SuctionDevice"],
    "Chemistry_C2": ["Make_HemostatFive", "Make_SalineBag", "Make_SalineBagFive"] + [
        "Make_" + n + bulk for n in ("Epinephrine Ketamine Morphine Chloroform Antypheromone_Charge_Fix "
                                     "Antypheromone_Shooting Antypheromone_Suicide").split() for bulk in ("", "Bulk")],
}
# Эти изделия сохраняют прежние рецепты. Оборудование остаётся самостоятельным условием.
REASONS = {
    "makemedicine": "Медикаменты V плюс медицинский стол DrugProduction",
    "makeadvmedicine": "Медикаменты VI плюс медицинский стол DrugProduction",
    "MakeBandageKit": "Три альтернативы. Первый ручной стол Apparel_B1",
    "MakeBandageKitBulk": "Как у одиночной повязки. Medicine_A2 для обеих партий",
    "MakeHerbmedicine": "Любой из трёх столов, ранний на Prosthesis_making_B1. Алоэ и перевязочный набор",
    "MakeHerbmedicineMix": "Те же три стола и Medicine_B2. Вместо мяты допустимо алоэ",
    "MakeAntidoteSimple": "Четыре альтернативы, в том числе разделочный стол Pemmican",
    "MakeTinctureBulk": "Партия требует Medicine_A2 и разделочный стол либо кухню, одиночная остаётся у Medicine_A1",
    "Make_lifesupport": "Допустим как стол C2, так и медицинский стол DrugProduction",
    "Make_PEMC_Tool_Scalpel": "Электрокузня либо станок Components_D1. Сохранены Медикаменты V",
}
for organ in "AdrenalHeart CorrosiveHeart MetalbloodHeart GhoulPlating GhoulBarbs RevenantVertebrae SK_GhoulClaw".split():
    REASONS["Make_" + organ] = "Промышленное формование на BioferriteShaper с Metals_C1 и MicroelectronicsBasics"


def read(base, name):
    with (base / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as stream:
        return {r["id"]: r for r in csv.DictReader(stream, delimiter="\t")}


def ids(names):
    return set(names.split(",")) - {""}


def changed(old, remove="", add=""):
    assert ids(remove) <= ids(old), (old, remove)
    assert not ids(old) & ids(add), (old, add)
    return ",".join(sorted(ids(old) - ids(remove) | ids(add)))


class Registry:
    def __init__(self, path, legacy=False):
        self.stations = read(path, "things" if legacy else "stations")
        self.recipes = read(path, "recipes")
        self.projects = read(path, "research" if legacy else "projects")
        self.dependencies = {}
        for name, row in self.projects.items():
            parents = ids(row["prereqs"]) | ids(row["hidden"])
            for station in ids(row["facilities"]) | ids(row["bench"]):
                parents.update(ids(self.stations[station]["tech"]))
            self.dependencies[name] = parents

    def closure(self, projects):
        done = set()

        def walk(name, route):
            if name in route:
                raise ValueError("Цикл " + " -> ".join(route + [name]))
            if name not in done:
                for parent in self.dependencies[name]:
                    walk(parent, route + [name])
                done.add(name)

        for project in ids(projects):
            walk(project, [])
        return done - START

    def price(self, names):
        return sum(int(float(self.projects[n]["cost"])) for n in names)

    def gaps(self):
        count = 0
        results = {}
        for name, row in self.recipes.items():
            if not row["products"] or not row["tech"]:
                continue
            users = [s for s in ids(row["users"]) if s in self.stations
                     and self.stations[s].get("category", "Building") == "Building"]
            if not users:
                continue
            count += 1
            base = self.closure(row["tech"])
            options = []
            for station in users:
                missing = self.closure(self.stations[station]["tech"]) - base
                options.append((self.price(missing), station, ",".join(sorted(missing))))
            best = min(options)
            if best[0]:
                results[name] = best
        return count, results


def compare(before, after):
    for key in ("projects", "recipes", "stations"):
        left = getattr(before, key)
        right = getattr(after, key)
        assert left.keys() == right.keys(), left.keys() ^ right.keys()
        for name, row in left.items():
            expected = row.copy()
            if key == "projects" and name in PROJECTS:
                expected["prereqs"] = changed(row["prereqs"], *PROJECTS[name])
            if key == "stations" and name == "TablePrimitiveProsthetic":
                expected["recipes"] = changed(row["recipes"], add=",".join(SIMPLE))
            if key == "recipes":
                if name in SIMPLE:
                    expected["users"] = changed(row["users"], add="TablePrimitiveProsthetic")
                if name == "CreateArtificialPelvis":
                    expected["tech"] = changed(row["tech"], "Prosthesis_making_C1", "Prosthesis_making_C2")
                for extra, group in EXTRA.items():
                    if name in group:
                        expected["tech"] = changed(row["tech"], add=extra)
            for field, value in expected.items():
                assert value == right[name][field], (name, field, value[:180], right[name][field][:180])
    for name in PROJECTS:
        assert name in after.projects, name
    for name in SIMPLE + sum(EXTRA.values(), []) + ["CreateArtificialPelvis"]:
        assert name in after.recipes, name
    for name in after.projects:
        after.closure(name)
    for name in ["Neurosurgery", "AdvancedThoracicSurgery", "Archogenetics", "UltraMechtech", "BasicMechtech", "Mechs_E2"]:
        path = after.closure(name)
        assert "Fabrication" not in path and not any(p.startswith("Apparel_") for p in path), name
        if name == "BasicMechtech":
            assert not path & {"SolarPanels", "Machining"}, path
        print(name, before.price(before.closure(name)), "->", after.price(path))


def check_routes(db, injuries=True):
    # Строим путь только из известных гражданских технологий. Заготовки и издержки
    # доставки не входят в цену исследований. У каждого узла есть конкретный исполнитель.
    available = db.closure("BasicMechtech") | START
    for recipe, station in (
        ("MakeSilicon_Electric", "ElectricSmelter"), ("MakeElectronicComponents", "TableElectronics"),
        ("MakeIntegratedCircuits", "TableElectronics"), ("Make_ComponentIndustrial", "FabricationBench"),
        ("MakeSimpleMechanism_Hand", "FabricationBench"), ("MakeCarbon", "TableChemlab"),
        ("Make_SubcoreBasic", "SubcoreEncoder"), ("Agrihand", "MechGestator"),
    ):
        row = db.recipes[recipe]
        assert station in ids(row["users"]), recipe
        assert ids(row["tech"]) | ids(db.stations[station]["tech"]) <= available, recipe
    assert ids(db.stations["BasicRecharger"]["tech"]) <= available
    assert "Mechs_E1" not in db.closure("UltraMechtech")
    assert {"Components_D3", "Components_E1"} <= db.closure("UltraMechtech")
    assert "Components_D1" not in db.closure("Archogenetics")
    assert db.recipes["Make_ComponentAdvanced"]["tech"] == "Components_D1"
    assert db.stations["TableOrganvat"]["tech"] == "Prosthesis_making_D1"
    assert "ExtractBiomatterCorpse" in ids(db.stations["TableOrganvat"]["recipes"])
    for name in ("BasicMechtech", "StandardMechtech", "HighMechtech", "UltraMechtech", "Mechs_E1", "Mechs_E2"):
        assert db.projects[name]["mechanitor"] == "True", name
    for part, gate in (("ArtificialPelvis", "Prosthesis_install_C2"), ("CochlearImplant", "Prosthetics"),
                       ("SimpleProstheticHeart", "Prosthesis_install_C1"), ("EyePatch", ""), ("ClothTail", "Prosthetics")):
        assert db.recipes["Install" + part]["tech"] == gate, part
        assert db.recipes["Create" + part]["users"] == "TableBasicProsthetic", part
    for item, gate in (("Herbmedicine", "Medicine_B2"), ("HerbMedicine", "Medicine_B1"),
                       ("MedicineIndustrial", "MedicineProduction"), ("MedicineUltratech", "Medicine_D1"),
                       ("Bandagekitcrude", "Medicine_A1"), ("Bandagekit", "Medicine_A2"),
                       ("Kiiro_MixMedicineHerbal", "Kiiro_MixedMedicineHerbal,Medicine_B1"),
                       ("Penoxycyline", "Drugs_C2"), ("AntidoteSafe", "DrugProduction")):
        routes = [r for r in db.recipes.values() if r["products"].startswith(item + "=")]
        assert routes and all(ids(gate) <= ids(r["tech"]) for r in routes), item
    if injuries:
        assert sum(p["pack"] == "th3fr3d.extendedinjuries" for p in db.projects.values()) == 12
        assert db.projects["Cpr"]["prereqs"] == "BasicAnatomy"
        for name in ("AdvancedFirstAid", "MorphineSynthesis", "ChloroformSynthesis",
                     "EpinephrineSynthesis", "KetamineSynthesis"):
            assert "DrugProduction" in db.closure(name), name
    else:
        assert all(r["pack"] != "th3fr3d.extendedinjuries" for r in db.recipes.values())
        for row in db.recipes.values():
            assert ids(row["tech"]) <= db.projects.keys(), row["id"]


def evidence(path, mode):
    proof = (path / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    assert proof[0] == "START " + mode and proof[-1] == "DONE 0", path
    assert not any(line.startswith("FAIL ") for line in proof), path
    if mode != "control":
        log = (path / "stdout.log").read_text(encoding="utf-8-sig", errors="replace")
        assert "has both researchPrerequisite and researchPrerequisites" not in log, path
        assert "Could not resolve reference to object" not in log, path
        assert "Could not resolve cross-reference" not in log, path
    good = [line for line in proof if line.startswith("OK ")]
    products = {}
    pending = set()
    for line in proof:
        if line.startswith("OK ") and " @ " in line:
            _, name, _, station, *_ = line.split()
            products.setdefault(name, set()).add(station)
        if line.startswith("SYSTEMS ShouldDoNow "):
            pending.update(ids(line.split(" ", 2)[2]))
    if mode in ("candidate", "without"):
        for name in SIMPLE:
            assert products[name] == {"TableBasicProsthetic", "TablePrimitiveProsthetic"}
        assert "Make_PEMC_Tool_Medbag" in products and "makeadvmedicine" in products
    if mode == "candidate":
        assert {"Make_SubcoreBasic", "Make_ComponentUltra", "Make_MorphineBulk"} <= products.keys()
        for prefix in ("гестатор израсходовал", "заряд ", "капсула израсходована", "E2 без E1",
                       "персональный заказ без механитора", "RemoveHemorrhagicStroke_Ultratech"):
            assert any(line.startswith("OK " + prefix) for line in good), prefix
    elif mode == "reload":
        assert "OK загрузка E2 без E1" in good
        assert "OK после загрузки навыки 16,16,16,16" in good
        assert "OK последующее исследование E1 навыки 16,16,16,16" in good
    print(mode, "проверок", len(good), "различных рецептов", len(products), "ожидают Systems", len(pending))
    return products, pending


def report(legacy, before, after, out, products, pending):
    snapshots = []
    for registry in (legacy, before, after):
        size, rows = registry.gaps()
        print("Разрывы", len(rows), "из", size)
        snapshots.append(rows)
    assert len(snapshots[0]) == 225
    scope = set(SIMPLE) | set(sum(EXTRA.values(), [])) | set(REASONS) | {"CreateArtificialPelvis"}
    scope.update(n for n, r in before.recipes.items() if "Prosthesis_making_E5" in ids(r["tech"]))
    relevant = set.union(*(set(s) for s in snapshots)) & scope
    assert (set(snapshots[-1]) & relevant) == set(REASONS)
    assert relevant <= products.keys(), relevant - products.keys()
    large = {n for n in relevant if max(s.get(n, (0,))[0] for s in snapshots[:2]) >= 10000}
    assert large.isdisjoint(snapshots[-1])
    print("От 10000 очков", len(large), "осталось", len(large.intersection(snapshots[-1])))
    with out.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n")
        writer.writerow(["Рецепт", "Пакет", "Станки", "Условия до", "Условия после", "Из 225", "Контроль", "Biotech",
                         "Ближайший станок до", "Недостающие знания до", "Решение", "Проверено в игре",
                         "Повтор при снятии допуска"])
        for name in sorted(relevant):
            old = before.recipes[name]
            new = after.recipes[name]
            data = [s.get(name, (0, "", "")) for s in snapshots]
            reason = REASONS.get(name, "Совместный допуск изделия и станка")
            if name in SIMPLE:
                reason = "Добавлен примитивный стол без отмены старшего"
            if "Prosthesis_making_E5" in ids(old["tech"]):
                reason = "E5 теперь требует E1 для UpgradingStation"
            if name == "CreateArtificialPelvis":
                reason = "Изготовление на C2. Установка по прежним правилам"
            writer.writerow([name, old["pack"], new["users"], old["tech"], new["tech"], *[v[0] for v in data],
                             data[1][1], data[1][2], reason, ",".join(sorted(products[name])),
                             "Нужен Systems" if name in pending else "Приостановлен"])
    print("Справочник Biotech", len(relevant), "из них сохранено", len(REASONS))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--legacy", type=Path, help="Снимок ComponentBalanceQA/Final")
    parser.add_argument("--report", type=Path)
    parser.add_argument("--without", type=Path)
    parser.add_argument("--reload", type=Path)
    args = parser.parse_args()
    for xml in (ROOT / "Patches" / "Biotech").glob("*.xml"):
        ET.parse(xml)
    old, new = Registry(args.control), Registry(args.candidate)
    compare(old, new)
    check_routes(new)
    evidence(args.control, "control")
    products, pending = evidence(args.candidate, "candidate")
    if args.reload:
        evidence(args.reload, "reload")
    if args.without:
        evidence(args.without, "without")
        base = Registry(args.without)
        check_routes(base, injuries=False)
        for project in new.projects:
            assert (project in base.projects) == (new.projects[project]["pack"] != "th3fr3d.extendedinjuries")
        for project in base.projects:
            base.closure(project)
        for name in SIMPLE + ["CreateArtificialPelvis", "makeadvmedicine", "makemedicine", "MakeHerbmedicine",
                              "MakeHerbmedicineMix", "Make_PEMC_Tool_Medbag", "CreateCochlearImplant",
                              "Make_Kiiro_ArtificialTail", "Make_GlassEye"]:
            assert base.recipes[name] == new.recipes[name], name
    if args.legacy and args.report:
        report(Registry(args.legacy, True), old, new, args.report, products, pending)
    print("OK")
