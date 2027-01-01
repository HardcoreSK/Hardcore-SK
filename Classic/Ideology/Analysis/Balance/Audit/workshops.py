"""Compare two BalanceProbe exports after XML inheritance and mod initialization."""
import argparse
import csv
from collections import Counter
from pathlib import Path

# Every station must have an explicit design role. Fail on new stations after an update.
roles = {}
def role(group, task, stations):
    for station in stations.split():
        assert station not in roles
        roles[station] = (group, task)


role("Ремесло", "Ручная работа, походное снаряжение и простые детали без электричества", "CraftingSpot")
role("Ремесло", "Скульптура, миниатюры и сборка найденных коллекционных наборов", "TableSculpting")
role("Ремесло", "Живопись на холсте", "RBPEaselPainting")
role("Ремесло", "Доски, растопка и деревянные детали", "TableSawmillHand TableSawmillElectric")
role("Металл", "Горячая обработка металла, оружие и инструменты", "FueledSmithy ElectricSmithy")
role("Металл", "Плавка, сплавы и термообработка сырья с расходом топлива", "Kiln TableFurnace")
role("Металл", "Массовая плавка и вторичный металл с затратами энергии", "ElectricSmelter EAF")
role("Камень", "Выделение глины, дробление и базовая резка мягкого камня", "TableStonecutterNeolithic")
role("Камень", "Каменные блоки и обработка твёрдых пород после исследования", "TableStonecutter")
role("Камень", "Моторная обработка породы, включая сверхтвёрдую после исследования", "TableMachining")
role("Камень", "Дробление породы без получения блоков", "RockCrusher")
role("Камень", "Приготовление строительных смесей", "ConcreteMixer EConcreteMixer")
role("Камень", "Стекломасса и изделия из стекла", "GlassworkTable")
role("Одежда", "Раскрой кожи и кожаные вещи", "LeatherworkerTable")
role("Одежда", "Волокна, ткани и армированные полотна", "TableLoom")
role("Одежда", "Ручной пошив, головные уборы и тканевое снаряжение", "HandTailoringBench")
role("Одежда", "Машинный пошив и многослойная защита", "ElectricTailoringBench")
role("Одежда", "Сложное снаряжение и защитные костюмы с электроникой", "HyperTailoringBench")
role("Ремонт", "Восстановление изделий вместо получения новых", "HandMendingWorkbench TableMending")
role("Ремонт", "Извлечение материалов и деталей из отслуживших изделий", "TableRecycling")
role("Ремонт", "Стирка и снятие отметок с одежды", "HolyBasin")
role("Ремонт", "Уничтожение останков и нежелательных вещей", "ElectricCrematorium BurnPit")
role("Ремонт", "Разбор находок из экспедиций", "AM_AncientDismantlingWorkbench")
role("Сборка", "Механические узлы и первая сборка компонентов", "FabricationBench")
role("Сборка", "Радиотехника, источники питания и электронные детали", "TableElectronics")
role("Сборка", "Точная сборка сложных устройств", "AdvToolBench")
role("Сборка", "Автоматизированное изготовление высокотехнологичных узлов", "RobAssem")
role("Сборка", "Позднее преобразование материи с затратами энергии", "MatterConverter Matterfab")
role("Энергетика", "Работа с топливом и ядерным оборудованием", "TableRimatomicsMachining GasCentrifuge")
role("Химия", "Нефтепродукты, полимеры, химические смеси", "TableChemlab")
role("Химия", "Перегонка органики на топливо", "BiofuelRefinery")
role("Химия", "Получение древесного угля и продуктов обжига", "CharcoalPit")
role("Химия", "Селитра из органического сырья", "Saltpeter_pit")
role("Химия", "Получение серы", "SulfurExtractor")
role("Химия", "Управление добычей ресурсов", "ResourceConsole")
role("Медицина", "Ручная подготовка лекарств и лечебных наборов", "meditable")
role("Медицина", "Синтез лекарств и реагентов", "DrugLab")
role("Медицина", "Выращивание тканей и органов", "TableOrganvat")
role("Медицина", "Доступное протезирование и ранняя помощь", "TablePrimitiveProsthetic")
role("Медицина", "Сборка и обслуживание протезов", "TableBasicProsthetic")
role("Медицина", "Искусственные органы", "TableSynthetics")
role("Медицина", "Бионические протезы", "TableBionics")
role("Медицина", "Кибернетические улучшения", "UpgradingStation")
role("Агрономия", "Отбор и извлечение семенного материала", "PlantProcessingTable")
role("Агрономия", "Получение новых сортов культур", "PEMC_GMOCentrifuge")
role("Агрономия", "Разведение пчёл", "Misc_Beehive")
role("Агрономия", "Ферментация кормов", "SilagePile")
role("Агрономия", "Переработка органики в удобрения", "CompostBarrel")
role("Кухня", "Первичная разделка и полевые заготовки", "ButcherSpot TableButcher")
role("Кухня", "Разделка продуктов, холодные блюда и полуфабрикаты", "TableKitchen")
role("Кухня", "Полевой нагрев и простая горячая пища", "Campfire OpenHearth")
role("Кухня", "Горячая пища на топливе или электричестве", "ElectricStove FueledStove")
role("Кухня", "Сложные блюда и большие партии", "ElectricStove_Pro")
role("Кухня", "Обжаривание на решётке", "TableGrill")
role("Кухня", "Выпечка", "TableOven ElectricOven")
role("Кухня", "Десерты и сладости", "CandyTable")
role("Кухня", "Приготовление напитков", "TableCoffee")
role("Заготовки", "Помол зерна и сахара", "GrindStone MillElectric SK_Windmill")
role("Заготовки", "Консервация для длительного хранения", "Canningstove")
role("Заготовки", "Получение соли", "VG_SaltMine")
role("Заготовки", "Подготовка напитков и смесей для брожения", "Brewery ElectricBrewery")
role("Заготовки", "Выдержка и брожение", "UniversalFermenter")
role("Заготовки", "Сушка для хранения или дальнейшей переработки", "JerkyRack DryingRack ElectricDryingRack")
role("Заготовки", "Переработка молока", "CheeseBasin CheeseVat")
role("Заготовки", "Переработка биомассы в сойлент", "soylenttable")
role("Оружие", "Луки, арбалеты и метательные боеприпасы", "HSK_BowyerTable")
role("Оружие", "Ручное оружие и оптические приборы", "WeaponCraftingWorkTable")
role("Оружие", "Современное оружие, прицелы и боевая автоматика", "AdvWeaponCraftingWorkTable")
role("Оружие", "Энергетическое и высокотехнологичное оружие", "MechWeaponCraftingWorkTable")
role("Оружие", "Изготовление тяжёлых систем и турелей", "HeavyArmsBench")
role("Оружие", "Патроны для стрелкового оружия", "AmmoBench")
role("Оружие", "Снаряды, гранаты и специальные заряды", "TableHeavyAmmunition")
role("Транспорт", "Сборка автомобильных узлов из готовых материалов", "VVE_GarageBench")

questions = {}
def review(keys, note):
    for key in keys.split():
        questions[key] = note


review("MakeCompost", "Защитить консервы и ценную еду в начальном фильтре. Дать отдельное место для грязных работ.")
review("make_dirt", "Перенести смешивание грунта на раннее хозяйственное место, когда у племени появится доступная замена.")
review("MakeTallow Make_Kibble", "Проверить начальный выбор мяса и отношение идеологии к плоти гуманоидов.")
review("MakeTincture MakeTinctureBulk MakeTinctureHealroot MakeHerbMedicine MakeAntidoteSimple",
       "Предложить ранний стол травника. До этого сохранить доступ без полноценной лаборатории.")
review("MakeSilage Make_Silage", "Сопоставить затраты по питательности и времени. Сырьё двух вариантов измеряется по-разному.")
review("Grind_Flour", "Согласовать помол гречихи с жерновами и электрическим измельчителем.")
review("MakeAmmo_Flamethrower_Napalm MakeAmmo_Flamethrower_Prometheum", "Рассмотреть нефтехимическую лабораторию как второй путь для горючей смеси.")
review("MakeStickBomb MakeMolotov MakeAmmo_Arrow_Explosive MakeAmmo_BalistaBolt_Explosive MakeAmmo_ExplosiveBall",
       "Проверить ранний доступ к взрывчатке через луки. Новое требование химии изменит защиту племени.")
review("Make_Apparel_Tuque Make_Hat_WoolCap Make_Hat_SimpleCap Make_Hat_Tricorn Make_Hat_Sombrero",
       "Добавление ручного пошива снимет требование электричества. Сохранить навык, ткань и компоненты.")
review("Make_Hat_Fur Make_Bottoms_LeatherPants", "Рассмотреть кожевенный верстак при прежних требованиях к ремеслу.")
review("Make_Hat_Fedora", "Фетровая шляпа зависит от высокотехнологичной пасты. Проверить замену на местное связующее.")
review("Make_Apparel_Aviators Make_Apparel_Sunshades", "Добавление стекла и стеклорезного стола изменит срок доступности очков.")
review("BasinWashApparel HSK_WashApparel", "Два вида стирки снимают разные отметки. Уточнить подписи после проверки обеих отметок на одной вещи.")
review("MakeIronWoodPlanks_Hand_HMC MakeIronWoodPlanks_Electric_HMC", "Проверить, когда племя получает сырьё для прочных досок.")
review("CookPaint CookPaintDye", "Держать красители отдельно от пищи после появления доступной замены. Проверить использование пищевых ёмкостей.")
review("MakeCoconutCurry MakeCoconutCurryBulk", "Согласовать мяту в разных размерах партии.")

stone = set("""Make_StoneBlocksAny MakeAmmo_Arrow_Stone Make_PrimitivePickaxe Make_PrimitiveHandaxe
Make_PrimitiveHammer Make_PrimitiveSickle MakeAmmo_StoneBall MakeAmmo_ExplosiveBall MakeAmmo_SlingBall_Stone""".split())
corrections = {
    **{k: "Исключены железобетон, две рыхлые и две особо твёрдые породы. Специальная обработка остаётся отдельной." for k in stone},
    "CookMealSimple": "Для новых заказов согласован начальный выбор растительной пищи с большой порцией.",
    "CookMealSimpleBulk": "Шиповник доступен и в большой порции. Водоросли сохранены.",
    "MakeHerbmedicineMix": "Исправлен общий фильтр. В третьем слоте допустимы и мята, и алоэ.",
    **{k: "Альтернативный заказ химзащиты теперь тоже требует исследования одежды Apparel_C5. Цена и навык прежние." for k in ("MakeCPS", "MakeCPH")},
    **{k: "Тела двух служебных дроидов исключены из органического сырья." for k in
       ("ButcherCorpseFlesh", "Make_SoylentGreen", "Make_Nitre_Body", "ExtractBiomatterCorpse")},
    "ButcherCorpseMechanoid": "Добавлены два служебных дроида. Примитивная разборка осталась без них.",
}


def why(key):
    if key in {"Make_Bow_Compound", "Make_Crossbow_Compound"}:
        return "Блочное оружие собирают на оружейном станке."
    if key.startswith("Make_LEGO_"):
        return "Модель собирают из найденного набора как декоративную миниатюру."
    if key.startswith("MakeAmmo_Dart"):
        return "Лучнику добавлен профильный боеприпас. Старые способы сохранены."
    if key.startswith("Make_MeleeWeapon_"):
        return "Оружие требует кузнечной технологии и теперь изготавливается в кузнице."
    if key.startswith("MakeHerbmedicine"):
        return "Медицинский стол дополняет прежние варианты раннего лечения."
    if key in {"MakeLubricant", "MakeCompaste", "Make_PEMC_Tool_DuckTape"}:
        return "Смеси и связующие отнесены к нефтехимии."
    if key in {"Make_Apparel_ShieldBelt", "Make_CE_Apparel_RadioPack", "Make_ChjAndroidBattery",
               "Make_PEMC_Tool_SolderingIron"}:
        return "Электронную часть собирают в мастерской электроники."
    if key.startswith("Make_PEMC_Tool_"):
        return "Для сложного инструмента нужны обработка металла или точная сборка."
    return {
        "VCEO_MakeAPSCharge": "Заряд активной защиты производят вместе с тяжёлыми боеприпасами либо с модулем защиты.",
        "Make_Gun_BinocularsRadio": "Оптический прибор с радиосвязью относится к оружейной мастерской.",
        "Make_BatteryGeneratorAssemblyKit": "Для комплекта аванпоста нужна сборка механических узлов.",
        "Make_ChjAndroid_ChemfuelGenerator": "Электропитание синтетика собирается из готовых компонентов.",
        "Make_Apparel_FirefoampopPack": "Корпус и устройство срабатывания требуют сборки.",
        "HSKV_Make_VVE_CarWheel": "В гараже можно собрать колесо из уже готовых резины и металла.",
    }[key]


def read(path, name):
    with (path / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as stream:
        return {r["id"]: r for r in csv.DictReader(stream, delimiter="\t")}


def write(path, fields, rows):
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream, delimiter=";")
        writer.writerow(fields.split())
        writer.writerows(rows)


def split(value):
    return value.split(",") if value else []


def tables(r):
    return set(split(r["tables"])) if r else set()


def verify(buildings, recipes):
    relations = {(t, r) for t, b in buildings.items() for r in split(b["recipes"])}
    reverse = {(t, r) for r, recipe in recipes.items() for t in tables(recipe)}
    assert relations == reverse, relations ^ reverse
    assert {t for t, r in reverse} == set(roles), {t for t, r in reverse} ^ set(roles)
    assert sum(len(split(r["tables"])) for r in recipes.values()) == len(reverse)
    return reverse


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("--out", type=Path, default=Path(__file__).resolve().parents[1])
    args = parser.parse_args()
    old, new = (read(p, "Recipes") for p in (args.before, args.after))
    buildings = read(args.after, "Buildings")
    before = verify(read(args.before, "Buildings"), old)
    after = verify(buildings, new)
    assert {k for k in old if tables(old[k]) and not tables(new.get(k))} == {"Make_Armor_SkynetCloak"}
    assert all(tables(new[k]) for k in corrections)
    assert len(split(buildings["TableMachining"]["recipes"])) == 15
    for k in stone:
        inputs = new[k]["inputs"]
        assert "ChunkGranite" in inputs and not any(x in inputs for x in
            ("CollapsedReinforcedConcrete", "ChunkClaystone", "ZF_ChunkMudstone", "ZF_ChunkPegmatite", "ZF_ChunkDunite")), k
    for k in ("Corpse_ChjDroid", "Corpse_ChjBattleDroid"):
        assert k in new["ButcherCorpseMechanoid"]["inputs"] and k in new["CremateCorpse"]["inputs"]
        assert all(k not in new[r]["inputs"] for r in ("ButcherCorpseFlesh", "Make_SoylentGreen",
            "Make_Nitre_Body", "ExtractBiomatterCorpse", "SmashCorpseMechanoid"))
    items = {k: v["label"] or k for p in (args.before, args.after) for k, v in read(p, "Things").items()}
    projects = {k: v["label"] or k for k, v in read(args.after, "Research").items()}

    def names(keys):
        return ", ".join(sorted(items[k] for k in keys))

    def tech(keys):
        return ", ".join(projects[k] for k in split(keys))

    def cost(r):
        parts = []
        for slot in r["inputs"].split(";"):
            if not slot:
                continue
            count, choices = slot.split("*", 1)
            ids = split(choices)
            opts = ", ".join(items.get(i, i) for i in ids) or "по условию"
            parts.append(f"{count} × ({opts})")
        return " + ".join(parts) or "По условиям задания"

    def products(r):
        result = []
        for item in split(r["products"]):
            key, n = item.split("*")
            result.append(f"{items.get(key, key)} × {n}")
        return ", ".join(result) or {"Butchery": "Зависит от тела", "StoneBlocks": "Зависит от породы",
            "Smelted": "Зависит от материала"}.get(r["special"], "Особое действие")

    rows = []
    removed = before - after
    for i, (t, k) in enumerate(sorted(before | after, key=lambda pair:
            (roles[pair[0]][0], items[pair[0]], (new.get(pair[1]) or old[pair[1]])["label"], pair[1])), 1):
        a, b = tables(old.get(k)), tables(new.get(k))
        r = new.get(k) or old[k]
        group, task = roles[t]
        if not b:
            verdict, note = "Удалено", "Плащ отключён вместе со Скайнетом."
        elif a != b and (t not in a or t not in b):
            verdict = "Добавлено" if t in b else "Перенесено"
            note = why(k) + " Было — " + names(a) + ". Теперь — " + names(b) + "."
            if k in corrections:
                note += " " + corrections[k]
        elif k in corrections:
            verdict, note = "Исправлено", corrections[k]
        elif t == "PlantProcessingTable":
            verdict, note = "Обсудить", "Место верное. Извлечение семян использует кулинарию. Проверить переход на растениеводство вместе с назначением работ."
        elif k in questions:
            verdict, note = "Обсудить", questions[k]
        elif a != b:
            verdict, note = "Оставить", why(k) + " Все текущие места — " + names(b) + "."
        else:
            verdict = "Оставить"
            note = task + "."
            if b - {t}:
                note += " Альтернативы — " + names(b - {t}) + "."
            if r["inputs"] != old[k]["inputs"]:
                note += " Состав фильтра изменился при отключении Скайнета."
        req = "Станок — " + (tech(buildings[t]["prereq"]) or "без прямого требования")
        req += ". Рецепт — " + (tech(r["prereq"]) or "без прямого требования") + "."
        rows.append([i, t, items[t], group, task, k, r["label"] or k, products(r), req, cost(r),
                     verdict, note, int(t in a), int(t in b)])
    write(args.out / "Workshop.csv", "id station stationName group role recipe recipeName product research inputs decision comment oldUser newUser", rows)
    extras = []
    for k, r in sorted(new.items()):
        if not tables(r):
            kind = "Особый обработчик" if r["worker"] != "Verse.RecipeWorker" else "Общий обработчик, проверить назначение"
            extras.append([k, r["label"], r["mod"], r["worker"], kind, tech(r["prereq"]), products(r)])
    write(args.out / "NonStation.csv", "id Название Мод Обработчик Проверка Исследование Продукт", extras)
    print(f"{len(roles)} stations, {len(new)-len(extras)} recipes, {len(extras)} non-station")
    print(f"Links {len(before)} -> {len(after)}, lost {len(removed)}, gained {len(after-before)}")
    print(Counter(row[10] for row in rows))
    print("Consider:", len({row[5] for row in rows if row[10] == "Обсудить"}))
    print("Changes:", len({row[5] for row in rows if row[10] in {"Исправлено", "Перенесено", "Добавлено"}}))


if __name__ == "__main__":
    main()
