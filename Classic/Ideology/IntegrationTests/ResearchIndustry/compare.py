"""Сверка итоговых игровых выгрузок, запуск из README.md. Python 3.10+."""

import argparse
import csv
import re
from collections import Counter
from functools import lru_cache
from pathlib import Path

START = {"Food_0", "Food_00", "Craft_0", "HSK_BasicWeapons"}
MACHINES = {"ElectricSmithy", "ElectricSmelter", "TableSawmillElectric", "ElectricCrematorium"}


def ids(text):
    return set(text.split(",")) - {""}


def read(folder, name):
    with (folder / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f, delimiter="\t"))
        index = {row["id"]: row for row in rows}
        assert len(rows) == len(index) and "" not in index, (folder, name)
        return index


class Registry:
    def __init__(self, path):
        self.p, self.t, self.r = (read(path, k) for k in ("research", "things", "recipes"))
        self.sample = {}
        self.gaps = {}
        for key, row in self.r.items():
            users = ids(row["users"])
            if not (row["products"] and row["tech"] and users):
                continue
            if any(u not in self.t or self.t[u]["category"] != "Building" for u in users):
                continue
            self.sample[key] = row
            known = self.need(ids(row["tech"]))
            missing = {u: ids(self.t[u]["tech"]) - known for u in users}
            if all(missing.values()):
                delta = min(self.cost(self.need(tags) - known) for tags in missing.values())
                self.gaps[key] = (delta, " | ".join(
                    f"{u} + {','.join(sorted(missing[u]))}" for u in sorted(users)))

    @lru_cache(None)
    def closure(self, project):
        p = self.p[project]
        prior = ids(p["prereqs"]) | ids(p["hidden"])
        # Для сопоставимости с контрольными 225 берём минимальный стол из выгрузки.
        # Возможность использовать старший стол проверяет сама игра.
        for item in ids(p["bench"]) | ids(p["facilities"]):
            prior |= ids(self.t[item]["tech"])
        return {project}.union(*(self.closure(k) for k in prior))

    def need(self, projects):
        return START.union(*(self.closure(k) for k in projects))

    def cost(self, projects):
        return int(sum(float(self.p[k]["cost"]) for k in projects - START))

    def counts(self):
        return len(self.sample), len(self.gaps), sum("," not in self.r[k]["users"] for k in self.gaps)


def owner(key, rec):
    users = ids(rec["users"])
    if (key.startswith(("Make_RK_", "MakeAmmo_", "MakeShell_", "Make_Gun_", "Make_MeleeWeapon_",
                        "Make_Bow_", "BuildSentry", "BuildLaser", "HSKV_Make_"))
            and not key.startswith(("Make_RK_Plate", "Make_RK_HeavyShield", "Make_RK_Bullet",
                                    "Make_RK_Mask", "Make_RK_RoyalCrown", "Make_RK_WoodenShield", "Make_RK_BattleSuit"))):
        return "Combat"
    if users & {"TableHeavyAmmunition", "MechWeaponCraftingWorkTable"} or key in {"MakePowder_medieval", "MakeSulfur_medieval"}:
        return "Combat"
    if (rec["pack"].lower() in {"th3fr3d.extendedinjuries", "ludeon.rimworld.anomaly"}
            or users & {"TableSynthetics", "SerumCentrifuge", "BioferriteShaper", "UpgradingStation", "meditable",
                        "TableBasicProsthetic", "TablePrimitiveProsthetic"}
            or key.startswith(("Make_CONN_", "Make_AT_ExoProsthetic", "Make_Antypheromone_", "MakeTincture"))
            or key in {"Make_PEMC_Tool_Scalpel", "MakeActivatedCarbon_Process_Medical"}
            or "Mechtech" in rec["tech"]):
        return "Biotech"
    return "Industry"


def reason(key, row, before, after):
    who = owner(key, row)
    if who != "Industry":
        return who, "Смежная проверка владельца. Патч Industry не меняет этот рецепт."
    if key not in after.gaps:
        if key == "MakeFriedOnions":
            return who, "Первая топливная плита. Допускается покупная мука."
        if key == "MakeCheeseGrilled":
            return who, "Выпечка даёт хлеб и включает гриль. Картофель с сыром остаётся на Food_B3."
        if key == "MakeCheeseGrilledBulk":
            return who, "Массовый заказ требует выпечку и сохраняет PackagedSurvivalMeal для ElectricStove_Pro."
        added = ids(row["tech"]) - ids(before.r[key]["tech"])
        if added:
            return who, "Сохранён исходный допуск. Добавлено условие первой подходящей станции " + ", ".join(sorted(added)) + "."
        return who, "После исправления железного века доступна топливная кузня раткинов. Электрокузня необязательна."
    if key == "MakeGlass":
        return who, "Доменная плавка до терминала, стеклорезный стол после. Шихта из печи обжига или из запаса."
    if key.startswith("MakeSurfactant"):
        return who, "Несколько независимых отраслей. Достаточно пивоварни либо лаборатории. Не навязывать обе."
    if key.startswith("Make_Kurin_"):
        return who, "Два пути пошива. На столе курин нужна их одежда II, альтернатива через Apparel_D1."
    if key == "Make_Kiiro_FirefoamPopPack":
        return who, "Общий станок через Stones_C1 или станок кииро с электричеством."
    for prefix, route in [
        ("Make_RB_", "Мастерская рабби требует Lunarmachining независимо от пошива EFClothing."),
        ("Make_AT_", "Очки Anty требуют AntyClothing и мастерскую AntyMachining."),
        ("AntyCorpsesqueeze", "Разделка Anty требует Mediumcolony и стол AntyMassiveButchering."),
        ("Make_RK_", "Для экипировки раткинов требуется общий TableMachining через Stones_C1."),
        ("Make_Kiiro_RainHat", "Топливная кузня кииро требует Kiiro_Smithing. Электрокузня необязательна."),
        ("Make_Kiiro_", "Станок кииро требует Kiiro_Machining и Electricity."),
    ]:
        if key.startswith(prefix):
            return who, route + " Сохранена отдельная специализация HAR. Показать условие станка в интерфейсе."
    return who, "РАЗОБРАТЬ"


def expected_recipes(old):
    additions = {
        "MicroelectronicsBasics": (
            "MakeBambooPlanks_Electric MakeBronze_Electric MakeCharcoal_Electric MakeCopperBars_Electric "
            "MakeGoldBars_Electric MakeKindling_Electric MakeLeadBars_Electric MakeMetalCan MakeRedWoodPlanks_Electric "
            "MakeSilicon_Electric MakeSilverBars_Electric MakeSteelBars_Electric MakeTinBars_Electric MakeWoodPlanks_Electric"
        ),
        "Metals_C1": (
            "MakeCPH MakeCPS Make_CE_Apparel_BallisticShield Make_Tool_Multitool "
            "Make_PEMC_Tool_Agriculture Make_PEMC_Tool_LeafBlower Make_PEMC_Tool_ToolBox"
        ),
        "Metals_C3": "MakeCupronickelAlloy MakeSilicon_Set",
        "Craft_B1": "Make_PEMC_Tool_Trowel",
        "Metallurgy_B4": "Make_ComponentMedievalBronze MakeBronze_Foundry MakeLeadBars_Foundry MakeTinBars_Foundry",
        "Food_B4": "CookPaint CookPaintDye",
        "Chemistry_C2": "MakeSurfactant_Polymers",
        "Glass_C1": "MakeGlassBatch",
        "Pemmican": "MinceLimbs MinceOrgans CookCatFood MakeSilage",
        "Food_B2": "MakeFruitYogurt_Bulk",
        "Bakery_B1": "GrindingCoffeeBeans MakeCheeseGrilledBulk",
        "Ceramics_A1": "coke_process wootz_process MakeActivatedCarbon_Process Vile_KilnClayBricks Vile_KilnSandstone",
        "Stonecutting": "RoughMakeLivingFirePowder RoughMakeLivingFrostPowder",
        "SewageSludgeComposting": " ".join("HSK_MycPrepare" + k for k in ("Button", "Gleam", "Glow", "Nutri", "Shimmer")),
        "Fabrication": "Make_Apparel_Beret Make_Apparel_Earmuff Make_Apparel_Sunshades Make_Hat_BanditScarf",
        "Apparel_D1": "Make_CE_Apparel_ExoFrame",
        "Apparel_B1": (
            "Make_Apparel_WandererPlate Make_Apparel_HuskerHood Make_Slag_Plate_Improved Make_MedievalArmor_Gambeson "
            "Make_MedievalTimes_PaddedJacket Make_MedievalTimes_Shirt_Tunic Make_Apparel_FSDesertRobe Make_Apparel_RagDressB"
        ),
    }
    expected = {"MakeCheeseGrilled": {"Bakery_B1"}, "MakeFriedOnions": {"Food_B4"}}
    for tech, keys in additions.items():
        for key in keys.split():
            prior = ids(old.r[key]["tech"])
            assert tech not in prior and key not in expected, key
            expected[key] = prior | {tech}
    return expected


def verify_changes(before, after, key, expected):
    assert before.keys() == after.keys()
    changed = {}
    for name, row in before.items():
        other = after[name]
        for field in row.keys() - {key}:
            assert row[field] == other[field], (name, field)
        if ids(row[key]) != ids(other[key]):
            changed[name] = ids(other[key])
    assert changed.keys() == expected.keys(), changed.keys() ^ expected.keys()
    for name, actual in changed.items():
        assert actual == expected[name], (name, actual, expected[name])
    print("Сверены строки и изменения", len(before), len(changed))


def verify(old, new):
    verify_changes(old.p, new.p, "prereqs", {"Armor_IronAge": {"Metallurgy_B2", "Apparel_A1"},
                                            "Electricity": {"SteamEngineTech"}})
    verify_changes(old.t, new.t, "tech", {**{k: {"Metals_C1", "MicroelectronicsBasics"} for k in MACHINES},
                                        "Hopper": {"Food_C2"}, "NutrientPasteDispenser": {"Food_C2"}})
    verify_changes(old.r, new.r, "tech", expected_recipes(old))
    for k in ("TableCoffee", "ElectricBrewery"):
        assert ids(new.t[k]["tech"]) == {"Food_C3"}
    assert ids(new.p["Armor_IronAge"]["prereqs"]) == {"Metallurgy_B2", "Apparel_A1"}
    assert ids(new.p["Electricity"]["prereqs"]) == {"SteamEngineTech"}
    assert "Glass_C1" not in new.closure("Research_table_C1")
    assert "Glass_B1" not in new.closure("Research_table_C1")
    assert {"SteamEngineTech", "Metallurgy_B3", "Metallurgy_B2", "Craft_B1"} <= new.closure("Electricity")
    assert {"Oil_Industry_C5", "Oil_Industry_C2"} <= new.closure("Oil_Industry_C6")
    assert {"Oil_Industry_C3", "Oil_Industry_C2"} <= new.closure("Oil_Industry_C4")
    assert "Oil_Industry_C3" not in new.closure("Oil_Industry_C6")
    assert "Oil_Industry_C4" not in new.closure("Oil_Industry_C6")
    assert "Oil_Industry_C5" not in new.closure("Oil_Industry_C4")
    assert "Bakery_B1" not in new.closure("Food_B3")
    assert "Food_B3" in new.closure("Bakery_B1")
    assert "Food_C2" not in new.closure("Fish_C1")
    assert {"Food_C1", "MicroelectronicsBasics"} <= new.closure("Food_C2")
    assert "Food_C3" not in new.closure("Food_C2")
    assert "Food_C2" not in new.closure("Food_C3")
    assert not (new.gaps.keys() - old.gaps.keys()), new.gaps.keys() - old.gaps.keys()
    assert ids(new.r["Make_CE_Apparel_ExoFrame"]["users"]) == {"HyperTailoringBench"}
    assert new.r["Make_CE_Apparel_ExoFrame"]["skills"] == "Crafting=15"
    assert [row["id"] for row in new.r.values() if "CE_Apparel_ExoFrame=" in row["products"]] == [
        "Make_CE_Apparel_ExoFrame"
    ]
    for k, expected in {
        "MakeFriedOnions": "Food_B4", "MakeCheeseGrilled": "Bakery_B1",
        "MakeCheeseGrilledBulk": "Bakery_B1,PackagedSurvivalMeal", "MakePotatoesCheese": "Food_B3",
        "Make_CE_Apparel_ExoFrame": "MicroelectronicsBasics,Apparel_D1",
        "MakeGlass": "Glass_B1", "MakeGlassBatch_Process": "Glass_B1",
    }.items():
        assert ids(new.r[k]["tech"]) == ids(expected), (k, new.r[k]["tech"])
    for k in ("Electricity", "Research_table_C1", "Research_table_C2", "Apparel_D1"):
        print(k, *(reg.cost(reg.closure(k)) for reg in (old, new)))
    for k, row in old.p.items():
        assert row["cost"] == new.p[k]["cost"], k
        new.closure(k)


def verify_run(folder, mode):
    proof = (folder / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    assert proof[0] == "BOOT " + mode and proof[-1] == "DONE " + mode
    failed = [line for line in proof if line.startswith("FAIL")]
    assert not failed, failed
    assert {line[5:] for line in proof if line.startswith("TEST ")} == {
        "gates", "early", "glass", "power", "research", "food", "equipment",
        "oil branches", "fish", "alternatives", "apparel", "HAR",
    }
    for line in ("PASS purchased terminal 70 glass", "PASS local terminal 70 glass", "PASS bill reload",
                 "PASS installed hopper retained", "PASS exo after", "PASS five inherited recipes",
                 "PASS laboratory disconnected", "PASS paraffin without laboratory", "PASS laboratory without paraffin"):
        assert line in proof, (mode, line)
    for start, n in {"PASS mask=": 16, "PASS powered ": 4, "PASS net fuel consumed ": 1,
                     "PASS fish fed from hopper ": 1, "REFINE ": 2, "BALANCE ": 1}.items():
        assert sum(line.startswith(start) for line in proof) == n, (mode, start)
    log = (folder / "Run.txt").read_text(encoding="utf-8-sig", errors="replace")
    errors = re.findall(r"^.*(?:\b(?:ERROR|FATAL|EXCEPTION)\b|PatchOperation.*failed|has both researchPrerequisite).*$",
                        log, re.M)
    assert not errors, errors[:5]
    warnings = Counter(re.findall(r"^\d\d:\d\d:\d\d\s+WARN (.+)$", log, re.M))
    print(mode, "PASS", sum(line.startswith("PASS ") for line in proof), "WARN", sum(warnings.values()))
    return proof, warnings


def main():
    parser = argparse.ArgumentParser()
    for name in ("baseline", "control", "candidate", "result"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--check-runs", action="store_true", help="проверить парные игровые журналы")
    args = parser.parse_args()
    base, old, new = (Registry(path) for path in (args.baseline, args.control, args.candidate))
    print("Контрольный срез, реальная игра и кандидат", base.counts(), old.counts(), new.counts())
    if not __debug__:
        raise RuntimeError("Для сверки необходимы включённые assert")
    verify(old, new)
    assert base.counts() == (1851, 225, 172)
    if args.check_runs:
        prev, warnings = verify_run(args.control, "control")
        current, others = verify_run(args.candidate, "candidate")
        assert prev[1].startswith("MODS 256 ") and current[1].startswith("MODS 257 ")
        assert prev[1].split(" MAP ")[1] == current[1].split(" MAP ")[1]
        assert [x for x in prev if x.startswith(("BUILD ", "MAKE "))] == [
            x for x in current if x.startswith(("BUILD ", "MAKE "))
        ]
        for message, count in (others - warnings).items():
            print("Дополнительное предупреждение", count, message)
        for key in new.gaps:
            if owner(key, new.r[key]) == "Industry" and key not in {
                "MakeGlass", "MakeSurfactant", "MakeSurfactant_CoconutSubstitute"
            }:
                assert any(x.startswith("PASS " + key + " ") for x in current), key
    pending = []
    with args.result.open("w", encoding="utf-8-sig", newline="") as f:
        out = csv.writer(f, delimiter="\t", lineterminator="\n")
        out.writerow(["id", "пакет", "группа", "станки", "исходные знания", "итоговые знания",
                      "разрыв 248", "разрыв 256", "разрыв кандидат", "не хватало", "ещё требуется", "решение"])
        changed = expected_recipes(old).keys()
        for key in sorted(base.gaps.keys() | old.gaps.keys() | new.gaps.keys() | changed):
            row = new.r[key]
            who, comment = reason(key, row, old, new)
            if comment == "РАЗОБРАТЬ":
                pending.append(key)
            out.writerow([key, row["pack"], who, row["users"], old.r[key]["tech"], row["tech"],
                          *(r.gaps.get(key, (0, ""))[0] for r in (base, old, new)),
                          old.gaps.get(key, (0, ""))[1], new.gaps.get(key, (0, ""))[1], comment])
    assert not pending, pending


if __name__ == "__main__":
    main()
