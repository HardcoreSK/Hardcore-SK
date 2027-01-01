"""Сверка 16 пар запусков и восстановление каждого графа по строкам общего справочника."""
import argparse
import csv
from collections import Counter, defaultdict
from hashlib import sha256
from pathlib import Path
import xml.etree.ElementTree as ET

from check_pair import compare, log
from check_run import edges, load_graph, require, rows


FLAGS = "NONE R I B A RI RB RA IB IA BA RIB RIA RBA IBA RIBA".split()
DLC = ("royalty", "ideology", "biotech", "anomaly")
INDEPENDENT = {"erdelf.humanoidalienraces", "zal.simpleogrerace", "hsk.local.ogrebridge"}
RACE_PACK = {"solaris.ratkinracemod", "runnelatki.rabbieracemod", "roo.antyracemod",
             "seioch.kurin.har", "ancot.kiirorace", "hsk.local.harraces", "hsk.local.ratkinbridge",
             "fartresh.ancot.kiirorace", "hsk.local.rabbiebridge", "ancot.ancotlibrary", "hsk.local.fieldkit"}
HEADERS = {
    "graph": "defName tier cost prerequisites hidden bench facilities package label knowledge tags",
    "equipment": "defName research label",
    "restrictions": "mask hidden"
}


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def check_production(tables):
    """В совместном профиле проверяем и допуски, и фактический продукт."""
    stations = {(r[0], r[1]): r for r in rows(tables / "Trial-workshops.tsv")}
    made = {(r[0], r[1]): r for r in rows(tables / "Trial-fabricated.tsv")}
    for recipe, bench, tech, output in (
        ("Make_Kurin_Middle_Body_Armor", "Kurin_Electric_Tailoring_Bench", "Kurin_CombatT3", "Kurin_Middle_Body_Armor=1"),
        ("Make_AT_ExoProstheticArm", "AntyCopyTableMachining", "AntyMachining", "AT_ExoProstheticArm=1"),
        ("HSK_RB_Core", "RB_MoonTableMachining", "RBLuminousCore", "RBLuminousCore=1"),
        ("Make_Kiiro_PTWeapon_PrecisionRifle", "Kiiro_MachiningBench", "Kiiro_PrototypeGun", "Kiiro_PTWeapon_PrecisionRifle=1"),
        ("Make_FP_OGRE_meleeone", "CraftingSpot", "Craft_0", "FP_OGRE_meleeone=1"),
        ("Make_FP_OGRE_meleetwo", "FueledSmithy", "Smithing", "FP_OGRE_meleetwo=1"),
        ("Make_RK_Apparel_SpaceArmor", "HyperTailoringBench", "Ratkin_Armor_D1", "RK_Apparel_SpaceArmor=1"),
        ("Make_ShardAnimalPulser", "BioferriteShaper", "InsanityWeaponry", "ShardAnimalPulser=1"),
    ):
        active = stations[recipe, bench]
        result = made[recipe, bench]
        require(tech in edges(active[2]) and active[4:7] == ["True", "True", ""], recipe)
        require(result[2] == "OK" and result[4] == output, recipe)
    alloy = stations["MakeBioferriteAlloy", "BioferriteShaper"]
    require({"BioferriteShaping", "Metals_C1", "MicroelectronicsBasics"} <= edges(alloy[2]), alloy)
    require(alloy[4:7] == ["True", "True", ""], alloy)


def encode(lines):
    return "".join("\t".join(line) + "\r\n" for line in lines).encode("utf-8")


def write(path, header, data):
    with path.open("x", encoding="utf-8", newline="") as out:
        writer = csv.writer(out, delimiter="\t", quoting=csv.QUOTE_NONE, quotechar=None, lineterminator="\n")
        writer.writerow(header.split())
        writer.writerows(data)


def export(runs, profiles, destination):
    destination.mkdir(exist_ok=False)
    membership = {name: defaultdict(list) for name in HEADERS}
    summary = []
    order = []
    for flags in FLAGS:
        first, second = [runs / (prefix + "-" + flags) for prefix in ("Before", "After")]
        compare(first, second)
        index = 0 if flags == "NONE" else sum(1 << i for i, letter in enumerate("RIBA") if letter in flags)
        config = ET.parse(profiles / f"{index}.xml")
        active = [x.text.lower() for x in config.findall("activeMods/li")]
        enabled = {"ludeon.rimworld." + name for i, name in enumerate(DLC) if index & (1 << i)}
        require({x for x in active if x.startswith("ludeon.rimworld.")} == enabled, flags)
        a, b = log(first), log(second)
        for directory in (first, second):
            tag = directory.name
            raw_order = [x[0] for x in rows(directory / "mods.txt")]
            expected = active if directory == second else [x for x in active if x != "hsk.local.researchprogression"]
            require(raw_order == expected, tag)
            require(INDEPENDENT <= set(raw_order), (tag, "HAR и огры"))
            require(RACE_PACK.intersection(raw_order) == (RACE_PACK if index == 15 else set()),
                    (tag, "Общий набор рас"))
            order.append((tag, ",".join(raw_order)))
            data, links, complete, _ = load_graph(directory)
            events = rows(directory / "proof.txt")
            require(events[-1] == ["DONE Matrix"] and any(e[0].startswith("lang ") and
                    e[0].endswith(" 0") for e in events), tag)
            check = next(e for e in events if e[0] == "map")
            require(check[1] == "0" and check[3] == "6" and check[-1] == "4", tag)
            for name in HEADERS:
                table = rows(directory / (name + ".tsv"))
                require(len(set(tuple(row) for row in table)) == len(table), name)
                for entry in table:
                    require(len(entry) == len(HEADERS[name].split()), (name, entry[0]))
                    membership[name][tuple(entry)].append(tag)
            levels = Counter()
            for (level, _), n in log(directory).items():
                levels[level] += n
            summary.append([tag, len(raw_order), len(data), sum(map(len, links.values())),
                            sum(map(len, complete.values())), check[3], check[4], check[-1],
                            sum(n for k, n in levels.items() if k != "WARN"), levels["WARN"],
                            sum((b - a).values()) if directory == second else 0,
                            *[digest(directory / file) for file in ("graph.tsv", "equipment.tsv", "restrictions.tsv",
                                                                    "mods.txt", "Run.txt", "proof.txt", "ModsConfig.xml")]])
    for name in HEADERS:
        write(destination / (name + ".tsv"), HEADERS[name] + " profiles",
              [(*entry, ",".join(tags)) for entry, tags in sorted(membership[name].items())])
    write(destination / "order.tsv", "profile activeMods", order)
    write(destination / "matrix.tsv",
          "profile mods projects direct withEquipment settlers tick finished errors warnings addedEvents "
          "graph equipment restrictions order log proof config", summary)


def restore(source, output=None):
    if output:
        output.mkdir(exist_ok=False)
    expected = rows(source / "matrix.tsv")[1:]
    require([r[0] for r in expected] == [kind + "-" + k for k in FLAGS for kind in ("Before", "After")],
            "Неполная матрица")
    tables = {name: rows(source / (name + ".tsv"))[1:] for name in HEADERS}
    mods = {key: items.split(",") for key, items in rows(source / "order.tsv")[1:]}
    for item in expected:
        name = item[0]
        if output:
            (output / name).mkdir()
        for i, key in enumerate([*HEADERS, "order"]):
            if key == "order":
                data = [[x] for x in mods[name]]
                filename = "mods.txt"
            else:
                data = [r[:-1] for r in tables[key] if name in r[-1].split(",")]
                data.sort(key=lambda row: "\t".join(row).encode("utf-16-be"))
                filename = key + ".tsv"
            payload = encode(data)
            require(sha256(payload).hexdigest() == item[11 + i], (name, key))
            if output:
                (output / name / filename).write_bytes(payload)
    print("По исходным SHA-256 восстановлены графы, оборудование, ограничения и порядок", len(expected))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tables", type=Path)
    parser.add_argument("--runs", type=Path)
    parser.add_argument("--profiles", type=Path)
    parser.add_argument("--restore", type=Path)
    parser.add_argument("--production", type=Path, help="Справочник Tables полной игры")
    args = parser.parse_args()
    if args.production:
        check_production(args.production)
    if args.runs or args.profiles:
        if not (args.runs and args.profiles):
            parser.error("Нужны одновременно --runs и --profiles")
        export(args.runs, args.profiles, args.tables)
    restore(args.tables, args.restore)

