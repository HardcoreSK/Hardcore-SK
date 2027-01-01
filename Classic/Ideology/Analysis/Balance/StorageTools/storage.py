"""Build the Classic storage comparison from CoherenceAudit, without running RimWorld."""
import argparse
import csv
import re
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from pathlib import Path

HERE = Path(__file__).resolve().parents[1]
SOURCE = Path(r"G:\MyPrograms\HSK-Integration17\CoherenceAudit")
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--data", type=Path, default=SOURCE / "balance")
parser.add_argument("--xml", type=Path, default=SOURCE / "plain/Unified.xml")
parser.add_argument("--out", type=Path, default=HERE / "Storage.csv")
parser.add_argument("--after", type=Path, help="Check all buildings and append observed values from a second probe directory.")
args = parser.parse_args()
csv.field_size_limit(2_000_000)


def records(name, directory=args.data):
    with (directory / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        items = list(csv.DictReader(src, delimiter="\t"))
    byid = {r["id"]: r for r in items}
    assert len(items) == len(byid), name
    return byid


def fmt(number):
    if number is None:
        return ""
    return f"{float(number):.2f}".rstrip("0").rstrip(".").replace(".", ",")


def split(value):
    return [s for s in value.split(",") if s]


def names(el, path):
    return [node.text for node in el.findall(path + "/li") if node.text and
            "Biotech" not in node.get("MayRequire", "")]


def load_xml(ids):
    # Unified.xml has its own root and includes abstract definitions and map data.
    # Parse complete top-level ThingDefs only, to retain source line references.
    found = {}
    with args.xml.open(encoding="utf-16") as src:
        block = None
        for line_num, line in enumerate(src, 1):
            if line.startswith("  <ThingDef ") or line.startswith("  <ThingDef>"):
                start, block = line_num, [line]
            elif block is not None:
                block.append(line)
                if line.startswith("  </ThingDef>"):
                    text = "".join(block)
                    block = None
                    match = re.search(r"\n    <defName>([^<]+)</defName>", text)
                    if match and match[1] in ids:
                        node = ET.fromstring(text)
                        if node.get("Abstract", "").lower() != "true":
                            assert match[1] not in found, match[1]
                            found[match[1]] = (node, start)
    assert ids <= set(found), ids - set(found)
    return found


buildings = records("Buildings")
catalog = records("Storage")
tech = records("Research")
things = records("Things")

selected = {n for n in catalog if buildings[n]["category"] in {"Furniture", "Temperature", "ASFstorage"}}
xml = load_xml(selected)
owners = {"sbz.neatstoragefridge": "[sbz] Fridge", "jangodsoul.simplestorage": "Simple Storage HSK",
          "skyarkhangel.hsk": "Core SK", "ludeon.rimworld": "Core с правками HSK"}
tiers = {"Neolithic": "неолит", "Medieval": "средневековье", "Industrial": "индустриальный",
         "Spacer": "космический"}
assert Counter(catalog[n]["mod"] for n in selected) == Counter(dict(zip(owners, (7,81,33,4)))), "Recheck the comparison scope"
assert not any(catalog[n]["allowed"] == "*" for n in selected)
allowed = {n: frozenset(split(catalog[n]["allowed"])) for n in selected}
same_filter = defaultdict(list)
same_stats = defaultdict(list)
for n in sorted(selected):
    x = xml[n][0]
    row = catalog[n]
    same_filter[allowed[n]].append(n)
    key = tuple(row[k] for k in ("x", "z", "maxItems", "costList", "stuffCategories", "costStuffCount", "prereq",
                                 "material", "work", "value", "protect"))
    extra = tuple(x.findtext(k, "") for k in (
        "statBases/MaxHitPoints", "statBases/Beauty", "statBases/Flammability", "statBases/Mass", "pathCost",
        "constructionSkillPrerequisite", "passability", "minifiedDef", "building/ignoreStoredThingsBeauty",
        "building/defaultStorageSettings/priority", ".//basePowerConsumption", ".//rotmodifier", ".//coolingMin",
        ".//baseStowTicks"))
    same_stats[(allowed[n], key, extra)].append(n)


def groups(collection, prefix):
    return {n: prefix + str(j).zfill(2) for j,group in enumerate(sorted(collection.values()),1) for n in group}


filters = groups(same_filter,"F")
duplicates = groups({k:v for k,v in same_stats.items() if len(v)>1},"D")
niches = {}
def role(text, ids):
    for n in ids.split():
        assert n in selected and n not in niches, n
        niches[n]=text


role("Общий склад с блоками", "Shelf ShelfSmall SK_VeryBigShelf JDSShippingContainerRed JDSShippingContainerBlue JDSShippingContainerGreen")
role("Книги", "Bookcase BookcaseSmall")
role("Общий склад без блоков", """Barrel Chest IndustrialChest BinRack ClutterLockerA JDS_Wooden_Crate JDS_Wooden_Crate_B
JDS_Wooden_Crate_C JDS_Wooden_Crate_Two JDS_Wooden_Crate_Three JDS_Wooden_Crate_four JDS_Wooden_Crate_Large
JDS_Wooden_Barrel_Pile JDS_Metal_Crate JDS_Metal_Crate_Pile JDS_Metal_Crate_Small_Pile JDS_Metal_Crate_Large_Pile
JDS_Metal_Crate_Bigger_Pile JDSPallet_Box JDSIndustrial_shelf JDS_Basket JDS_Bundles_Wrap JDS_Bundles_Wrap_Big
JDS_Bundles_Wrap_Pile JDS_Large_A_Pallet JDS_Large_B_Pallet JDS_Large_C_Pallet JDS_Large_D_Pallet JDS_Large_Post_Box JDSPallet_Crate""")
role("Декор и выкладка", "DisplayCase SK_BigShelf")
role("Пассивное хранение припасов", "Basket Pot Shed Sack RootCellar")
role("Припасы, сырьё и ткани", "FabricHamperSingle")
role("Корм и сено", "HayBale SK_Hayloft FeedingBowl")
role("Готовая еда и выдача", "TrayRackSingle FoodDisplayCounter")
role("Алкоголь и напитки", "BarShelf JDSBeer_Crate JDS_Bulk_Water")
role("Медицина", "SK_Medicine_Cabinet JDS_Med_Storage")
role("Охлаждение продуктов", "sbz_Fridge sbz_LargeFridge sbz_SingleChestFridge sbz_DoubleChestFridge sbz_SingleWallFridge sbz_DoubleWallFridge JDSRefrigerator JDSMegaFridge")
role("Холодная выдача", "JDSVending_Machine JDSVending_Machine_two")
role("Туши", "SK_Meat_Hook sbz_CorpseFridge")
role("Текстиль и одежда", "TextileRack Commode ClothingRack JDSmaller_locker JDSLarge_locker JDS_3ResourcesCrate JDS_4ResourcesCrate")
role("Оружие и боеприпасы", """Storage_AmmoContainer Storage_ExplosiveContainer SK_WeaponsCabinet SK_WeaponsLocker
JDSMilitaryGradeCrateSmall JDSMilitary_Grade_Crate_Small_Pile JDSMilitary_Grade_Crate_Long JDSMilitary_Grade_crate_Large""")
role("Боеприпасы", "JDSAmmo_BoxA JDSAmmo_BoxB JDSAmmo_BoxC JDSAmmo_Crate JDSAmmo_Crate_Piles")
role("Оружие и одежда", "JDSTool_Box")
role("Сырьё и припасы", "SK_Pallet PalletSmall PalletRack JDSPallet JDS_Large_Pallet JDS_Large_E_Pallet")
role("Смешанный ассортимент", "JDSMetal_Shelf_A_Full JDSMetal_Shelf_B_Full JDSShelf_A_Full JDSShelf_A_Empty")
role("Химикаты и топливо", "JDSPallet_Container JDS_ChemfuelPump JDS_Large_Chemfuel_Storage JDS_Large_Can_Pallet JDSPallet_Can JDSSilo")
role("Ценности", "JDSSafe JDSBank_Vault")
role("Артефакты и носители", "JDS_File_Shelf")
role("Древесина", "JDS_1ResourcesCrate")
role("Сырьевые металлы и камни", "JDS_2ResourcesCrate JDS_8ResourcesCrate JDS_9ResourcesCrate")
role("Детали и электроника", "JDS_5ResourcesCrate JDS_6ResourcesCrate")
role("Обработанный металл", "JDS_10ResourcesCrate")
role("Каменные блоки", "JDS_7ResourcesCrate")
role("Камень и лом", "JDS_11ResourcesCrate JDS_12ResourcesCrate JDS_13ResourcesCrate JDS_14ResourcesCrate JDS_15ResourcesCrate")
role("Камень и блоки", "JDS_Industrial_Dumpster_Chunk")
role("Лом", "JDS_Industrial_Dumpster_Slag")
role("Крупное сырьё и отходы", "SK_DeepStorage_Skip JDSwheelbarrow")
assert set(niches)==selected, selected-set(niches)

# Only the local compatibility patch is evaluated, against the baseline export.
patch_path=HERE.parents[1] / "HSK_CompactStorage/Storage/Patches/StorageBalance.xml"
changes=defaultdict(dict)
for parent in ET.parse(patch_path).getroot().iter():
    xpath=parent.findtext("xpath")
    if not xpath or parent.get("Class")=="PatchOperationConditional":
        continue
    ids=re.findall('defName="([^"]+)"',xpath)
    val=parent.find("value")[0]
    for n in ids:
        assert n in selected and val.tag not in changes[n]
        changes[n][val.tag]=int(val.text)
assert len(changes)==35 and sum(map(len,changes.values()))==45


def ingredients(row):
    parts = []
    if int(row["costStuffCount"]):
        parts.append(f"{row['costStuffCount']} × {things[row['material']]['label']}")
    for item in split(row["costList"]):
        id_,_,count = item.partition("*")
        parts.append(f"{count} × {things[id_]['label']}")
    return " + ".join(parts)


def compare(n):
    r=catalog[n]
    node,line=xml[n]
    a=int(r["x"])*int(r["z"])
    cap=int(r["maxItems"])
    total=a*cap
    assert total>0 and int(node.findtext("building/maxItemsInCell","1"))==cap, n
    techs=list(dict.fromkeys(split(r["prereq"])))
    pwr=node.findtext(".//basePowerConsumption")
    prop="building/fixedStorageSettings/filter/"
    special=names(node,prop+"specialFiltersToDisallow")
    change=changes.get(n,{})
    work=change.get("WorkToBuild")
    note="Вариант оформления" if n in duplicates else ""
    if work:
        note="Задан труд" if node.find("statBases/WorkToBuild") is None else "Изменён труд"
    if "WoodPlank" in change:
        note="Снижение цены узкой тары"
    if "Plasteel" in change:
        note="Снижение цены тары для химикатов"
    examples=("WoodLog","WoodPlank","Steel","Iron","Gold","Seed_Potato","RawPotatoes","MealSimple","Hay",
              "MedicineHerbal","Ammo_Arrow_Stone","ComponentMedieval","ComponentIndustrial","ChunkGranite",
              "BlocksGranite","ChunkSlagSteel","ChunkMechanoidSlag","CollapsedReinforcedConcrete","Chemfuel")
    return {
        "defName":n,"Название":r["label"],"Источник":owners[r["mod"]],"Назначение":niches[n],
        "Исследование":", ".join(tech[i]["label"] for i in techs) or "нет прямого",
        "Эпоха исследования":", ".join(tiers.get(tech[i]["tech"], tech[i]["tech"]) for i in techs),
        "Размер":r["x"]+"×"+r["z"],"Клеток":a,"Стопок на клетку":cap,"Стопок всего":total,
        "Стоимость постройки по умолчанию":ingredients(r),"Материал расчёта":r["material"],
        "Труд в игре":fmt(r["work"]),"Труд на место":fmt(float(r["work"])/total),
        "Рыночная стоимость":fmt(r["value"]),"Стоимость на место":fmt(float(r["value"])/total),
        "Типов предметов":len(allowed[n]),"Фильтр":filters[n],"Совпадение":duplicates.get(n,""),
        "Погода": "защита" if r["protect"]=="True" else "без защиты",
        "Коэффициент порчи":fmt(node.findtext(".//rotmodifier")),
        "Вт":fmt(pwr),"Вт на место":fmt(float(pwr)/total) if pwr else "",
        "Мин. температура":fmt(node.findtext(".//coolingMin")),
        "Проход":node.findtext("passability",""),"Цена прохода XML":node.findtext("pathCost",""),
        "Навык строительства XML":node.findtext("constructionSkillPrerequisite",""),
        "Прочность XML":node.findtext("statBases/MaxHitPoints",""),"Красота XML":fmt(node.findtext("statBases/Beauty")),
        "Горючесть XML":fmt(node.findtext("statBases/Flammability")),
        "Труд XML":node.findtext("statBases/WorkToBuild",""),
        "Категории основы":", ".join(dict.fromkeys(split(r["stuffCategories"]))),
        "Количество основы":r["costStuffCount"],"Фиксированные затраты":r["costList"],
        "Допустимые категории":", ".join(names(node,prop+"categories")),
        "Отдельные разрешения":", ".join(names(node,prop+"thingDefs")),
        "Запреты категорий":", ".join(names(node,prop+"disallowedCategories")),
        "Отдельные запреты":", ".join(names(node,prop+"disallowedThingDefs")),
        "Особые запреты":", ".join(special),
        "Примеры из контрольного набора":", ".join(s for s in examples if s in allowed[n]),
        "Код исследования":r["prereq"],"Строка Unified.xml":line,
        "Локальный патч":note, "Новый труд XML":fmt(work),
        "Изменённые затраты":", ".join(f"{k}*{v}" for k,v in change.items() if k!="WorkToBuild")
    }


rows=[compare(n) for n in sorted(selected, key=lambda n:(catalog[n]["prereq"],niches[n],n))]
if args.after:
    observed = records("Storage", args.after)
    latest = records("Things", args.after)
    assert observed.keys() == catalog.keys(), "Storage roster changed"
    moved = {k for k in things.keys() & latest.keys() if things[k]["categories"] != latest[k]["categories"]}
    factors = {"": 1, "Steel": 1, "WoodPlank": 0.7, "Plasteel": 2.2}
    checks = Counter()
    for n, before in catalog.items():
        after = observed[n]
        fields = set(before) - {"work", "value", "costList", "allowed"}
        for field in fields:
            assert before[field] == after[field], (n, field)
        change = changes.get(n, {})
        target = float(before["work"])
        if "WorkToBuild" in change:
            target = round(change["WorkToBuild"] * factors[before["material"]], 5)
        assert float(after["work"]) == target, (n, target, after["work"])
        costs = dict(item.split("*") for item in split(before["costList"]))
        for key, quantity in change.items():
            if key != "WorkToBuild":
                assert key in costs and costs[key] != str(quantity), (n, key)
                costs[key] = str(quantity)
        assert dict(item.split("*") for item in split(after["costList"])) == costs, n
        old_set, new_set = (set(split(r["allowed"])) for r in (before, after))
        assert old_set - new_set <= (things.keys() - latest.keys()) | moved, n
        assert new_set - old_set <= (latest.keys() - things.keys()) | moved, n
        for field in ("work", "costList", "value"):
            if before[field] != after[field]:
                assert n in changes, (n, field)
                checks[field] += 1
        if old_set != new_set:
            checks["filters"] += 1
            if n in selected:
                checks["storage filters"] += 1
    assert checks["work"] == 24 and checks["costList"] == 11, checks
    print("verified", len(observed), "buildings", dict(checks))
    for row in rows:
        n = row["defName"]
        r = observed[n]
        items = set(split(r["allowed"]))
        row.update({
            "Труд после замера": fmt(r["work"]),
            "Труд на место после замера": fmt(float(r["work"])/row["Стопок всего"]),
            "Рыночная стоимость после замера": fmt(r["value"]),
            "Типов предметов после замера": len(items),
            "Выбыли из разрешённых": ", ".join(sorted(allowed[n] - items)),
            "Добавлены к разрешённым": ", ".join(sorted(items - allowed[n])),
        })
with args.out.open("w",encoding="utf-8-sig",newline="") as out:
    table=csv.DictWriter(out,fieldnames=rows[0],delimiter=";",lineterminator="\n")
    table.writeheader()
    table.writerows(rows)
print("rows",len(rows),"filter groups",len(same_filter),"coincident series",len(set(duplicates.values())))
print("excluded",sorted(set(catalog)-selected))
