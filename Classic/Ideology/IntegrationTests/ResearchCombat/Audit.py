"""Проверка итоговых игровых таблиц CombatCheck. Внешних зависимостей нет."""
from __future__ import annotations

import argparse
import csv
import re
import xml.etree.ElementTree as ET
from collections import defaultdict
from pathlib import Path

START = {"Food_00", "Food_0", "Craft_0", "HSK_BasicWeapons"}
HEAVY = "TableHeavyAmmunition"
COUNT = re.compile(r"(?:\((\d+)\s*шт\.?\)|(?:^|\s|\()[×xх]\s*(\d+)\)?)\s*$", re.I)


def table(folder, name):
    with (folder / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        return list(csv.DictReader(src, delimiter="\t"))


def write(folder, name, columns, rows):
    with (folder / (name + ".tsv")).open("w", encoding="utf-8-sig", newline="") as dest:
        writer = csv.writer(dest, delimiter="\t", lineterminator="\n")
        writer.writerow(columns.split())
        writer.writerows(rows)


def names(field):
    return set(filter(None, field.split(",")))


class Data:
    def __init__(self, folder, historical=None):
        self.folder = folder
        self.recipes = {r["id"]: r for r in table(folder, "recipes")}
        self.research = {r["id"]: r for r in table(folder, "research")}
        self.stations = {r["id"]: r for r in table(folder, "buildings" if historical else "things")
                         if r.get("category", "Building") == "Building"}
        self.benches = historical or self.research
        self.products = defaultdict(list)
        for r in self.recipes.values():
            if r["users"]:
                for product in r["products"].split(","):
                    self.products[product.partition("=")[0]].append(r)
        self.costs = {k: float(v["cost"]) for k, v in self.research.items()}

    def path(self, tech, equipment=True):
        known = set(START)
        todo = names(tech)
        while todo:
            key = todo.pop()
            if key in known:
                continue
            p = self.research[key]
            known.add(key)
            todo.update(names(p["prereqs"]) | names(p["hidden"]))
            if equipment:
                b = self.benches.get(key, {})
                for station in names(b.get("bench", "")) | names(b.get("facilities", "")):
                    todo.update(names(self.stations[station]["tech"]))
        return known

    def cost(self, tech):
        return int(sum(self.costs[k] for k in self.path(tech) - START))

    def gap(self, r):
        return not any(names(self.stations[user]["tech"]) <= self.path(r["tech"])
                       for user in names(r["users"]) if user in self.stations)

    def gaps(self):
        rows = [r for r in self.recipes.values() if r["tech"] and r["products"] and r["users"]
                and names(r["users"]) <= self.stations.keys()]
        return len(rows), [r for r in rows if self.gap(r)]

    def batches(self):
        for r in self.recipes.values():
            match = COUNT.search(r["label"])
            if not (match and r["id"].startswith(("MakeAmmo_", "MakeShell_")) and r["users"]):
                continue
            actual = int(r["products"].split("=")[-1])
            stated = int(match[1] or match[2])
            if actual != stated:
                yield r["id"], stated, actual, r["label"], r.get("description", "").split("Продукты:")[0].strip()

    def routes(self):
        buildings = {r["gun"]: r for r in self.stations.values() if r["gun"] and r["tech"]}
        guns = table(self.folder, "weapons")
        # Действующие встроенные установки VVE и сменные модули из деревьев улучшений.
        root = ET.parse(self.folder / "MissileGirl" / "Cache" / "Unified.xml").getroot()
        mounts = defaultdict(list)
        for item in root:
            if len(item) and item[0].tag == "Vehicles.VehicleDef":
                bp = self.stations.get(item[0].findtext("defName") + "_Blueprint")
                if bp:
                    for turret in item[0].findall(".//turretDef"):
                        mounts[turret.text].append((bp["id"], bp["tech"]))
            if len(item) and item[0].tag.endswith("UpgradeTreeDef"):
                for node in item[0].findall(".//li[researchPrerequisites]"):
                    for turret in node.findall(".//turretDef"):
                        tech = ",".join(x.text for x in node.findall("researchPrerequisites/li"))
                        mounts[turret.text].append((item[0].findtext("defName"), tech))
        for item in root:
            if not len(item) or not item[0].tag.endswith("VehicleTurretDef"):
                continue
            turret = item[0]
            key = turret.findtext("defName")
            ammo_set = turret.findtext(".//ammoSet")
            if not ammo_set:
                continue
            source = next((w for w in guns if w["set"] == ammo_set), None)
            if source and key in mounts:
                guns.append(dict(source, gun=key, pack="VCEO"))
        proof = (self.folder / "proof.txt").read_text(encoding="utf-8-sig")
        for w in guns:
            gun = w["gun"]
            ways = [(r["id"], r["tech"]) for r in self.products[gun]]
            if gun.startswith("KiiroTurretGun_Auto"):
                pack = gun.replace("KiiroTurretGun_", "Kiiro_") + "Pack"
                ways.extend((r["id"], r["tech"]) for r in self.products[pack])
            if gun in buildings:
                ways.append((buildings[gun]["id"], buildings[gun]["tech"]))
            if w["pack"] == "VCEO":
                ways.extend(mounts[gun])

            for model, tech in ways or [("", "")]:
                ready = self.path(tech)
                choices = []
                for i, ammo in enumerate(w["ammo"].split(",")):
                    for r in self.products[ammo]:
                        cases = sorted(set(re.findall(r"CartridgeCase_\w+", r["inputs"])))
                        for user in names(r["users"]) & self.stations.keys():
                            required = self.path(r["tech"]) | self.path(self.stations[user]["tech"])
                            for case in cases:
                                c = self.recipes["Make" + case]
                                required.update(self.path(c["tech"]))
                            missing = required - ready
                            order = (bool(missing), not ammo.endswith(("_FMJ", "_HE")), i, len(missing), r["id"].startswith("Cast"), user)
                            choices.append((order, (ammo, r["id"], ",".join(cases), user, r["tech"], ",".join(sorted(missing)))))
                data = min(choices)[1] if choices else ("", "", "", "", "", "-")
                if not model:
                    status = "нет прямого заказа или постройки"
                elif gun == "Gun_FireExtinguisher":
                    status = "огнетушитель, отдельное производство ПАВ"
                elif gun.startswith("Turret_Autoloader"):
                    status = "устройство подачи"
                elif data[-1]:
                    status = "дополнительное условие"
                else:
                    status = "доступно"
                shot = next((line.split()[4] for line in proof.splitlines()
                             if line.startswith(("OK shot " + gun + " ", "OK shot " + model + " "))
                             or (line.startswith("OK VCEO ") and " " + gun + " " in line)), "")
                benches = names(self.recipes.get(model, {}).get("users", "")) & self.stations.keys()
                available = sorted(b for b in benches if names(self.stations[b]["tech"]) <= ready)
                if benches and not available and status == "доступно":
                    raise ValueError(f"{model} без доступного исполнителя")
                cases = [self.recipes["Make" + case] for case in sorted(names(data[2]))]
                yield (w["set"], gun, model, tech, self.cost(tech) if model else "", *data, status,
                       ",".join(c["users"] for c in cases), ",".join(c["tech"] for c in cases), ",".join(available), shot, w["pack"])


def evidence(after, output, disabled):
    lines = (after.folder / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    orders, shots = [], []
    for line in lines:
        if line.startswith("OK craft "):
            name, bench, ingredients, _, produced = line.split()[2:]
            r = after.recipes[name]
            assert produced.replace("*", "=") == r["products"] and bench in names(r["users"]), name
            orders.append((name, r["tech"], bench, after.stations[bench]["tech"], r["skills"], ingredients, produced))
        if line.startswith(("OK shot ", "OK VCEO ")):
            shots.append((line.split()[1], *line.split()[2:5], " ".join(line.split()[5:])))
    write(output, "Orders", "Заказ Проекты Станок Проекты_станка Навыки Выбранные_ингредиенты Выход", orders)
    write(output, "Shots", "Проверка Модель Набор_или_башня Заряд Результат", shots)
    assert "DONE reload" in lines and "OK reload rifle ammunition" in lines
    assert len(shots) == 21 and len(orders) == 85
    for bench in ("FabricationBench", "AmmoBench"):
        assert any(line.startswith("OK manual " + bench + " ") and "powered=False" in line for line in lines), bench
    assert len([line for line in lines if line.startswith("OK before ")]) == 6
    for mount in ("MG", "TankGun", "Rockets", "Autocannon", "Mortar"):
        assert any(row[0] == "HSKV_Make_Mount_" + mount for row in orders), mount
    assert {"RK_Rifle", "RK_Weapon_SawedOff", "RB_F_HG", "Kiiro_TRWeapon_SMG",
            "Gun_MilkorMGL", "Gun_Revolver"} <= {r[1] for r in shots}
    assert "OK reload rifle path" in lines and "OK BFR AP -> HE" in lines
    assert not any(line.startswith("FAIL") for line in lines)
    assert {"Gun_Charleville", "Gun_SharpsCarbine", "Gun_Winchester", "RF_Gun_VektorCP",
            "Gun_PumpShotgun", "Gun_SCAR_H", "RK_Weapon_BFR", "Turret_AGSThirty", "Gun_M79GL",
            "Turret_Mortar", "Turret_Flak", "Turret_Cannon", "HowitzerTurretGun", "VVE_Bulldog",
            "VVE_Roadkill"} <= {r[1] for r in shots}
    assert {r[2] for r in orders if r[0] == "VCEO_MakeAPSCharge"} == {HEAVY, "AdvWeaponCraftingWorkTable"}
    if disabled:
        lines = (disabled / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
        assert {"DONE off", "OK CE enabled=False", "OK CE free shot mode", "OK CE FMJ hidden"} <= set(lines)
        assert not any(line.startswith("FAIL") for line in lines)
    print("Изготовлено партий", len(orders), "выстрелы", len(shots))


def check(before, after, old, output):
    output.mkdir(parents=True, exist_ok=True)
    total, gaps = old.gaps()
    heavy = {r["id"] for r in gaps if r["users"] == HEAVY}
    assert (total, len(gaps), sum("," not in r["users"] for r in gaps), len(heavy)) == (1851, 225, 172, 50)
    assert len(list(old.batches())) == 22
    batches = list(after.batches())
    write(output, "Batches", "Рецепт Подпись Выпуск Меню Описание", batches)
    assert {x[:3] for x in old.batches()} == {x[:3] for x in before.batches()} == {x[:3] for x in batches}
    routes = sorted(after.routes(), key=lambda x: (x[0], x[4] or 10**9, x[1]))
    columns = "Набор Оружие Изготовление Технологии Цена Боеприпас Рецепт Гильза Станок Допуск Ещё_нужно Статус Станок_гильзы Допуск_гильзы Станки_оружия Чем_выстрелили Пакет"
    write(output, "Routes", columns, routes)
    first = {}
    for route in routes:
        if route[11] == "доступно":
            first.setdefault(route[0], route)
    write(output, "First", columns, first.values())
    write(output, "Exceptions", "Набор Оружие Причина", (
        (key, ",".join(sorted(set(r[1] for r in routes if r[0] == key))),
         ", ".join(sorted(set(r[11] for r in routes if r[0] == key))))
        for key in sorted({r[0] for r in routes} - first.keys())
    ))
    diff, tables, errors = [], [], []
    for case, tech in (("Pistol", "Gunsmithing"), ("Shotgun", "GasOperation"), ("Rifle", "Rifles_C1"),
                       ("Sniper", "Rifles_C1"), ("Heavy", "HeavyTurrets")):
        r = after.recipes["MakeCartridgeCase_" + case]
        assert r["users"] == "AmmoBench" and r["tech"] == tech and not after.gap(r), case
    for ammo, tech in (("69Musket_Lead", "Muskets_B1"), ("MinieBall", "Muskets_B2"),
                       ("44Rimfire", "Muskets_B3"), ("5070Govt", "Muskets_B3")):
        r = after.recipes["MakeAmmo_" + ammo]
        assert "FabricationBench" in names(r["users"]) and r["tech"] == tech and "CartridgeCase_" not in r["inputs"], ammo
    _, current_gaps = before.gaps()
    fresh = {r["id"] for r in current_gaps} - {r["id"] for r in gaps}
    assert len(fresh) == 14 and all(before.recipes[k]["users"] in ("DrugLab", "TableMachining") for k in fresh)
    assert not {r["id"] for r in after.gaps()[1]} - {r["id"] for r in current_gaps}
    assert not ({"Machining", "Range_C2", "Grenade_C1"} & after.path("VVE_BasicVehicles", False))
    for row in routes:
        if row[11] == "дополнительное условие":
            errors.append((row[1], row[10]))
    inactive = [key for key in after.recipes if key.startswith(("MakeAmmo_57x438mmBofors_", "MakeShell_120mmMortar_"))
                or key == "MakeAmmo_30x173mm_Sabot"]
    assert len(inactive) == 11
    for key in inactive:
        assert not after.recipes[key]["users"], key
    assert "Bow_B2" not in after.path("Rifles_C3")
    assert "GunPowderTech" not in after.path("Bow_B2")
    assert "Sniper_rifles_C1" not in after.path("Rifles_C3")
    assert {"HSKV_ArmoredVehicles2", "Artillery_C2", "Electronics_D1"} <= names(after.research["HSKV_MainBattleTank"]["prereqs"])
    assert "Range_C2" in after.path("HSKV_VehicleWeapons")
    assert "Mortars" in after.path("HSKV_TankGuns")
    assert after.stations["Turret_Gatling"]["tech"].split(",") == ["Field_Guns", "Muskets_B2"]
    assert names(after.recipes["VCEO_MakeAPSCharge"]["users"]) == {HEAVY, "AdvWeaponCraftingWorkTable"}
    assert names(after.recipes["MakeAmmo_40x46mmGrenade_Tox"]["tech"]) == {"ToxGas", "Grenade_launchers_C2"}
    assert names(after.recipes["MakeAmmo_30x29mmGrenade_EMP"]["tech"]) == {"MicroelectronicsBasics", "Grenade_launchers_C2"}
    for name, old_r in before.recipes.items():
        new = after.recipes[name]
        for field in ("products", "inputs", "skills", "work", "users", "label"):
            if new[field] != old_r[field]:
                errors.append((name, field))
        if new["tech"] != old_r["tech"]:
            diff.append((name, old_r["tech"], new["tech"], new["users"], before.cost(old_r["tech"]), after.cost(new["tech"])))
        if new["users"] == HEAVY or name in heavy:
            ok = new["users"] == HEAVY and "Grenade_C1" in after.path(new["tech"], False)
            tables.append((name, name in heavy, old_r["tech"], new["tech"], new["products"], ok))
            if not ok:
                errors.append((name, "нет тяжёлого верстака"))
    for name in ("Turret_Gatling", "VVE_Bunsen_Blueprint"):
        initial, actual = before.stations[name]["tech"], after.stations[name]["tech"]
        if initial != actual:
            diff.append((name, initial, actual, "", before.cost(initial), after.cost(actual)))
    for name, r in after.research.items():
        prior = before.research[name]
        if r["prereqs"] != prior["prereqs"]:
            diff.append((name, prior["prereqs"], r["prereqs"], "", before.cost(name), after.cost(name)))
        if r["cost"] != prior["cost"] or r["hidden"] != prior["hidden"]:
            errors.append((name, "цена или скрытые связи"))
    write(output, "Changes", "Имя До После Исполнители Цена_до Цена_после", diff)
    write(output, "Heavy", "Рецепт Исходные_50 До После Выход Верстак", tables)
    decisions = []
    for r in gaps:
        key = r["id"]
        if key in heavy:
            reason = "Тяжёлый верстак через цепочку потребителя либо совместный допуск"
        elif r["users"] == "MechWeaponCraftingWorkTable":
            reason = "Требуются также ChargedShot и его чертёж"
        elif r["users"] == "HeavyArmsBench":
            reason = "Производство турелей Turrets_31 для HeavyArmsBench"
        elif key in ("MakePowder_medieval", "MakeSulfur_medieval"):
            reason = "Stonecutting в цепочке пороха, альтернативы сохранены"
        elif key == "HSKV_Make_Mount_MG":
            reason = "Range_C2 открывает станок. Для собственной детали Heavy_Component нужен HeavyTurrets"
        elif key == "Make_Shell_Flare":
            reason = "Три исполнителя, достаточно TableHeavyAmmunition через Mortars"
        elif "RK_FueledSmithy" in r["users"] and ("Smithing" in names(r["tech"]) or "LongBlades" in names(r["tech"])):
            reason = "Расовые кузницы на выбор. К исходному допуску нужна Metallurgy_B2 либо Metals_C1 с MicroelectronicsBasics"
        elif "BioferriteShaper" in r["users"] and names(r["tech"]) & {"MutationWeaponry", "InsanityWeaponry", "DisruptorFlares", "DeadlifeDust"}:
            reason = "Станок Anomaly требует также Metals_C1 и MicroelectronicsBasics. Общие условия формования отдельно"
        else:
            continue
        actual = after.recipes[key]
        gap = after.gap(actual)
        if gap and not ("RK_FueledSmithy" in r["users"] or "BioferriteShaper" in r["users"]):
            errors.append((key, "нет подходящего станка"))
        decisions.append((key, r["pack"], r["users"], r["tech"], actual["tech"], after.cost(actual["tech"]) - before.cost(before.recipes[key]["tech"]), gap, reason))
    write(output, "Workshops", "Рецепт Пакет Станки Было Стало Изменение_цены Отдельный_станок Решение", decisions)
    assert len(set(r[0] for r in routes)) == 78
    assert len([r for r in routes if r[-1] == "VCEO"]) == 15
    assert all(not r[-2] or r[11] == "доступно" for r in routes)
    assert all(r[-2] in next(w["ammo"] for w in table(after.folder, "weapons") if w["set"] == r[0]).split(",")
               for r in routes if r[-2])
    assert "Chemistry_C2" in after.path(after.stations["VVE_Bunsen_Blueprint"]["tech"])
    assert "Bow_A1" in after.path(after.recipes["Make_blowgun"]["tech"])
    assert set(before.recipes) == set(after.recipes)
    assert table(before.folder, "weapons") == table(after.folder, "weapons")
    assert len(tables) == 55 and len({x[0] for x in tables} & heavy) == 50
    assert len(routes) == 281 and len(first) == 66
    assert len(diff) == 106 and sum(row[0] in after.recipes for row in diff) == 95
    assert len(decisions) == 82 and sum(row[-2] for row in decisions) == 20
    assert first["AmmoSet_130mmRocketMissile"][2] == "VVE_Scytheman_Blueprint"
    for r in decisions:
        key, _, users, _, tech = r[:5]
        if r[-2]:
            missing = {user: names(after.stations[user]["tech"]) - after.path(tech) for user in names(users)}
            expected = ({"BioferriteShaper": {"Metals_C1", "MicroelectronicsBasics"}}
                        if "BioferriteShaper" in users else
                        {"RK_FueledSmithy": {"Metallurgy_B2"}, "RK_ElectricSmithy": {"Metals_C1", "MicroelectronicsBasics"}})
            assert missing == expected, (key, missing)
    print("Контроль", total, len(gaps), "тяжёлые", len(heavy), "текущие", len(tables),
          "партии", len(batches), "маршруты", len(routes), "наборы", len(first), "различия", len(diff))
    assert not errors, errors


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ("historical", "control", "candidate", "output"):
        parser.add_argument(name, type=Path)
    parser.add_argument("--disabled", type=Path)
    args = parser.parse_args()
    base = Data(args.historical)
    candidate = Data(args.candidate, base.research)
    check(Data(args.control, base.research), candidate, base, args.output)
    evidence(candidate, args.output, args.disabled)
