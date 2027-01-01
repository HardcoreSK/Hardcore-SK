"""Сопоставление по defName. Решение проектировщика отделено от проверки в игре."""
from collections import defaultdict
from hashlib import sha256

from model import counts, split
from registry import join, read, save


def owner_pack(k, r, data):
    if r["pack"]:
        return r["pack"]
    # Пять замен через PatchOperationReplace/Add в Ammo/Patches/HSKV_Ammo_Guard.xml
    # теряют modContentPack и адрес Item в кэше MissileGirl.
    if "blakil.hsk.vehiclesbridge" in data.mods and k in {
        "MakeAmmo_90mmCannonShell_AP", "MakeAmmo_90mmCannonShell_APCR",
        "MakeAmmo_155mmHowitzerShell_Smoke", "MakeAmmo_155mmHowitzerShell_Incendiary",
        "MakeAmmo_20x102mm_Sabot"
    }:
        return "blakil.hsk.vehiclesbridge (HSKV_Ammo_Guard.xml)"
    return "без modContentPack"


def classify(k, r, stations, alternatives):
    u = set(stations)
    if u == {"HyperTailoringBench"}:
        return ("4.1 Мастерские", "Добавить Apparel_D1", "Единственная портняжная установка",
                "Сохранить электронику или мехатехнику, навык и затраты. Проверить заказ до и после Apparel_D1")
    if k == "Make_PEMC_Tool_Medbag":
        return ("4.1 Мастерские", "Добавить DrugProduction", "Медицинский стол обязателен",
                "Проверить Medicine_B2 отдельно и совместно с DrugProduction")
    if u == {"MechWeaponCraftingWorkTable"}:
        return ("4.2 Мастерские", "Показать ChargedShot и чертёж", "Специальный оружейный станок",
                "Проверить применение TechnologyBlueprint_ChargedShot и собственный допуск изделия")
    if u == {"TableBasicProsthetic"}:
        action = ("Перенести на Prosthesis_making_C2" if k == "CreateArtificialPelvis"
                  else "Добавить TablePrimitiveProsthetic")
        return ("7.2 Протезы", action, "Первая ступень не даёт старший станок",
                "Проверить изготовление на допустимых столах и отдельно допуск операции")
    if u == {"TableHeavyAmmunition"}:
        return ("5.5 Боеприпасы", "Согласовать Grenade_C1 с первой моделью", "Только тяжёлый верстак",
                "Проверить набор CE, обычный заряд, спецусловия и выстрел. Учесть транспорт")
    if k in {"MakePowder_medieval", "MakeSulfur_medieval"}:
        return ("5.1 Боеприпасы", "Добавить Stonecutting к GunPowderTech", "Требуется камнеобработка",
                "Изготовить до StampMillTech. Проверить альтернативу при наличии мельницы")
    if k == "HSKV_Make_Mount_MG":
        return ("7.7 Транспорт", "Добавить Range_C2 к HSKV_VehicleWeapons", "Установка требует оружейного станка",
                "Проверить монтаж на машине, не блокировать гражданский гараж")
    if k in {"MakeGlass", "MakeGlassBatch"}:
        return ("6.3 Материалы", "Показать плавку и раннюю шихту", "Шихту даёт также процесс в печи",
                "MakeGlassBatch_Process → MakeGlass на TableFurnace без Glass_C1")
    if k == "MakeFriedOnions":
        return ("6.5 Пища", "Перенести на Food_B4", "Гриль не исполняет заказ",
                "Проверить обе плиты, местную и купленную муку")
    if u == {"UpgradingStation"} and "Prosthesis_making_E5" in split(r["tech"]):
        return ("7.2 Протезы", "Добавить E1 к E5", "Станцию открывает E1",
                "Проверить все улучшения и повтор заказа на UpgradingStation")
    if "extendedinjuries" in r["pack"].lower():
        owner, reason = "7.1 Медицина", "Для изделия More Injuries нужно оборудование ХСК"
    elif "SerumCentrifuge" in u or "BioferriteShaper" in u:
        owner, reason = "4.2 Мастерские", "Знания Anomaly и технология промышленного оснащения независимы"
    elif u & {"UpgradingStation", "TableSynthetics", "TableBasicProsthetic", "meditable"}:
        owner, reason = "4.2 Мастерские", "Знание медицины или мехатехники не заменяет оснащение"
    elif any(x.startswith(("RK_", "RB_", "Anty", "Kiiro_", "Kurin_")) for x in u) or k.startswith("Make_RK_"):
        owner, reason = "4.4 Мастерские и HAR", "Действуют расовая специализация и технология производства"
    elif u & {"Foundry", "EAF", "Vile_CeramicKiln", "TableStonecutter", "TableButcher", "TableKitchen", "DrugLab"}:
        owner, reason = "4.3 Мастерские", "Отдельный способ обработки или размер партии"
    elif u & {"ElectricStove", "GrindStone", "CompostBarrel"}:
        owner, reason = "6.5 Хозяйство", "Требуется отдельная обработка сырья"
    else:
        owner, reason = "4.4 Мастерские", "Профиль изделия и оснащение открываются в разных ветках"
    if alternatives:
        return (owner, "Проверить параллельный выпуск и показать оба допуска", reason,
                "Сравнить фильтры, партии и ограничения альтернатив. Не засчитывать разбор вещи как первую копию")
    if len(u) > 1:
        return (owner, "Показать выбор станка", reason, "Проверить заказ на каждом по отдельности, без остальных")
    return (owner, "Показать отдельное требование станции", reason,
            "Проверить отсутствие заказа до последнего условия и исполнение на станции после него")


def inventory(sc, recipes):
    return {k: z for k, row in recipes.items() if (z := sc.workshop(row)) is not None}


def totals(cases):
    gaps = [v for v in cases.values() if v["gap"]]
    return len(cases), len(gaps), sum(len(x["stations"]) == 1 for x in gaps)


def status(k, cases, recipes):
    if k not in recipes:
        return "нет определения"
    if k not in cases:
        return "вне выборки"
    if cases[k]["delta"] is None:
        return "нет пути"
    return "разрыв" if cases[k]["gap"] else "совпало"


def identity(sc, recipes, cases, k):
    x = recipes.get(k, {})
    z = cases.get(k, {})
    return [x.get("pack", ""), x.get("products", ""), join(split(x.get("tech", ""))),
            join(split(x.get("users", ""))), join(split(x.get("skills", ""))),
            "|".join(f"{u}:{join(sc.hardware[u])}" for u in z.get("stations", [])),
            z.get("delta"), join(z.get("extra") or ())]


def fingerprint(data, k):
    """Пересмотр решения при смене партии, фильтра, состава станков или цены пути."""
    if k not in data.r:
        return ""
    recipe = data.r[k]
    stations = data.sc.stations(recipe)
    payload = (sorted(recipe.items()), [sorted(x.items()) for x in data.ingredients.get(k, ())],
               [(station, sorted(data.b[station].items())) for station in stations])
    return sha256(repr(payload).encode()).hexdigest()


def compare(out, old, baseline, current, approvals=None):
    """Фиксируем весь знаменатель и сохраняем выпавшие/удалённые определения."""
    sources = [old, (baseline.sc, baseline.r), (current.sc, current.r)]
    sets = [inventory(*src) for src in sources]
    oldset, control, fresh = sets
    products = defaultdict(set)
    for k, row in current.r.items():
        if current.sc.stations(row):
            for item in counts(row["products"]):
                products[item].add(k)
    reviewed = {}
    if approvals:
        for x in read(approvals.parent, approvals.stem):
            if x["id"] in reviewed:
                raise ValueError(f"Дубль решения {x['id']}")
            reviewed[x["id"]] = x
    review, ledger, pending, groups = [], [], [], defaultdict(list)
    for k in sorted(set().union(*sets)):
        facts = [identity(*src, group, k) for src, group in zip(sources, sets)]
        states = [status(k, group, src[1]) for src, group in zip(sources, sets)]
        before = fingerprint(baseline, k)
        after = before if current is baseline else fingerprint(current, k)
        changed = facts[1] != facts[2] or states[1] != states[2] or before != after
        reason = "изменён маршрут" if changed else "без изменения маршрута"
        if states[1] == "нет определения" and k in fresh:
            reason = "новое определение"
        if states[2] in {"нет определения", "вне выборки"}:
            reason = states[2]
        if before != after and facts[1] == facts[2] and states[1] == states[2]:
            reason = "изменены параметры рецепта, фильтра или станции"
        if not changed and states[2] == "совпало" and states[0] == "совпало":
            reason = "доступен станок " + fresh[k]["choice"] + " без доплаты за технологию"
        ledger.append([k, *states, reason, before, after, *facts[0], *facts[1], *facts[2]])
        if not (any(case.get(k, {}).get("gap") for case in sets) or changed or facts[0] != facts[1]):
            continue
        idx = next(i for i in [2, 1, 0] if k in sets[i])
        sc, recipes = sources[idx]
        z, r = sets[idx][k], recipes[k]
        other = set().union(*(products[item] for item in counts(r["products"]))) - {k}
        owner, action, why, check = classify(k, r, z["stations"], other)
        if not z["gap"]:
            action = "Подтвердить рабочий маршрут"
            why = "Станок доступен по пути рецепта"
            check = "Сверить состав, продукт и заказ на выбранной станции"
        if idx != 2:
            action, why, check = "Разобрать выпадение", states[2], "Проверить пакет и новый способ изготовления"
        path = z["path"]
        options = []
        for u in z["stations"]:
            route = z["options"][u]
            missing = sc.hardware[u] - (path or set()) - sc.gifts
            cost = sc.total(route) if route is not None else "нет пути"
            options.append(f"{u}[{join(missing)}]={cost}")
        flags = sorted({item for i in current.ingredients.get(k, ()) for item in split(i["possible"])
                        if item in counts(r["products"])})
        digest = sha256(repr([facts, states, options, sorted(other), flags, before, after]).encode()).hexdigest()
        note = reviewed.get(k)
        accepted = note and note["digest"] == digest and all(note[f].strip() for f in ("owner", "decision", "proof"))
        if not accepted:
            pending.append(k)
        pack = owner_pack(k, r, current if idx == 2 else baseline)
        review.append([k, r["label"], pack, *states, r["products"], join(split(r["tech"])), join(z["stations"]),
                       z["choice"], "|".join(options), sc.total(path) if path is not None else None, z["delta"],
                       join(z["extra"] or ()), join(other), join(flags), owner, action, why, check, digest,
                       *([note[f] for f in ("owner", "decision", "proof")] if accepted else ["", "", ""])])
        groups[(owner, pack, join(z["stations"]))].append((k, z["delta"], bool(accepted)))
    header = " ".join(f"{v}_{c}" for v in ("old", "control", "current")
                      for c in "pack products tech users skills stationTech delta extra".split())
    save(out, "ledger", "id old control current change beforeSHA afterSHA " + header, ledger)
    save(out, "decisions", "id label pack old control current products tech stations choice missingByStation "
         "cost delta extra alternatives selfInput owner action reason check digest checkedBy decision proof", review)
    save(out, "owners", "owner pack stations count maxDelta unverified ids",
         ([*group, len(items), max((x[1] for x in items if x[1] is not None), default=None),
           sum(not x[2] for x in items), join(x[0] for x in items)] for group, items in sorted(groups.items())))
    save(out, "pending", "id", ([k] for k in pending))
    return list(map(totals, sets)), len(review), len(pending)
