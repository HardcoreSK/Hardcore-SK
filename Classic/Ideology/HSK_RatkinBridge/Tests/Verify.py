"""Compare the exported definitions, runtime tests and game log against a control."""
import argparse
from collections import Counter
from pathlib import Path
import re
import xml.etree.ElementTree as ET


def require(condition, message):
    if not condition:
        raise ValueError(message)


def lines(folder, name):
    return (folder / (name + ".txt")).read_text(encoding="utf-8-sig", errors="replace").splitlines()


def errors(folder):
    pattern = re.compile(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\s+(.+)")
    return Counter(m[2] for line in lines(folder, "Run") if (m := pattern.match(line)))


def defs(folder, name):
    rows = [row.split("\t") for row in lines(folder, name)]
    ids = {row[0]: row[1] for row in rows}
    require(len(ids) == len(rows) == len(set(ids.values())), name + " duplicate ID")
    return ids


def definitions(base, test):
    mods = lines(base, "mods")
    result = lines(test, "mods")
    require("solaris.ratkinracemod" not in mods and "hsk.local.ratkinbridge" not in mods, "invalid control")
    mods.insert(mods.index("skyarkhangel.hsk") + 1, "solaris.ratkinracemod")
    mods.append("hsk.local.ratkinbridge")
    require(result == mods, "unexpected profile or load order")
    for kind in ("ThingDef", "TerrainDef"):
        old, new = defs(base, kind), defs(test, kind)
        diff = [k for k, v in old.items() if new.get(k) != v]
        require(not diff, f"{kind} modified IDs {diff}")
        print(kind, len(old), "preserved,", len(new) - len(old), "added")
    parts = Counter(lines(base, "bodies"))
    require(not (parts - Counter(lines(test, "bodies"))), "body part index changed")
    for key in ("ratkin-missing", "ratkin-not-applied", "ratkin-duplicates"):
        require(not lines(test, key), key)
    loot = {"SantaRobe", "SantaHat", "SantaSack", "WhiteCoat", "Sack", "MagicWand"}
    require(set(lines(test, "ratkin-orphans")) == {"Make_RK_" + n for n in loot}, "unexpected loot")
    projects = {s.split("\t")[0] for s in lines(test, "ratkin-research")}
    require(len(projects) == 6, "research count")
    tree = ET.parse(test / "Unified.xml").getroot()
    nodes = {e.findtext("defName"): e for e in tree.findall("ResearchProjectDef") if e.findtext("defName")}
    checked = set()

    def visit(key, path):
        if key in checked:
            return
        require(key in nodes and key not in path, f"invalid research path {path} -> {key}")
        for li in nodes[key].findall("prerequisites/li"):
            if li.get("MayRequire") is None or li.text in nodes:
                visit(li.text, path + [key])
        checked.add(key)

    for name in projects:
        visit(name, [])
        ext = nodes[name].findall("modExtensions/li[@Class='ResearchTreeSK.ResearchTreeSKModExtension']")
        require(len(ext) == 1, "invalid extension on " + name)
    for row in lines(test, "ratkin-recipes"):
        for field in row.split("\t")[5:7]:
            for key in filter(None, field.split(",")):
                visit(key, [])
    print("checked research nodes", len(checked))


def explosions(path):
    expected = {"RK_StrawberryBeer": "RK_StrawberryBeer_Bullet",
                "RK_Building_CannonTurret": "Stone_Ball", "RK_Weapon_BFR": "Bullet_BFR_HE"}
    found = {}
    for _, node in ET.iterparse(path):
        if node.get("Class") == "CombatExtended.ExplosionCE" and node.findtext("weapon") in expected:
            found[node.findtext("weapon")] = node.findtext("projectile")
            require(len(node.findall("damagedThings")) == 1, "duplicate explosion references")
    require(found == expected, "expected three active Ratkin explosions")
    print("verified active explosions", len(found))


def verify(base, test, compare_map=False, production=False, reload=False):
    proof = lines(test, "proof")
    require(proof[-1] == "DONE" and not any(l.startswith(("FAIL", "REVIEW")) for l in proof), str(test))
    additions = errors(test) - errors(base)
    require(not additions, f"new game errors {additions.most_common(5)}")
    warnings = [l for l in lines(test, "Run") if " WARN " in l and "Could not find think node" in l]
    require(not warnings, f"AI keys {warnings[:5]}")
    require(any("[HSK Ratkin] Verified" in l for l in lines(test, "Run")), "job mapping not validated")
    print(test.name, "baseline errors", sum(errors(base).values()), "observed errors", sum(errors(test).values()))
    definitions(base, test)
    if compare_map:
        for name in ("bills", "groups", "health", "inventory", "research", "storage", "things", "zones"):
            before = lines(base, "before-" + name)
            require(before == lines(test, "before-" + name), "different " + name)
            print(name, len(before), "identical")
    if production:
        for marker in ("OK Ratkin production recipes=82 benches tested=146 of 146", "OK tower shield",
                       "OK beer throw", "OK bolter live target", "OK Combat ", "OK Trader "):
            require(any(s.startswith(marker) for s in proof), marker)
        for prefix, total in (("OK SurvivalTools ", 7), ("OK turret ", 2), ("OK shot ", 12)):
            require(sum(s.startswith(prefix) for s in proof) == total, prefix)
    if reload:
        for marker in ("OK saved Ratkin identity", "OK original colonists", "OK Rakinia exists"):
            require(any(s.startswith(marker) for s in proof), marker)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("control", type=Path)
    cli.add_argument("test", type=Path)
    cli.add_argument("--compare-map", action="store_true")
    cli.add_argument("--production", action="store_true")
    cli.add_argument("--reload", action="store_true")
    cli.add_argument("--active-save", type=Path)
    args = cli.parse_args()
    verify(args.control, args.test, args.compare_map, args.production, args.reload)
    if args.active_save:
        explosions(args.active_save)
