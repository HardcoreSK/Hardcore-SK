"""Read-only comparison of storage and map items in two near-simultaneous HSK saves."""
import argparse
import csv
import re
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

ROOT = Path(r"G:\MyPrograms\HSK-Integration17\CoherenceAudit")
TABLE = Path(__file__).resolve().parents[1] / "Storage.csv"
RETIRED = {"Armor_SkynetCloak", "Corpse_SkynetAgent", "Corpse_SkynetCovert",
           "Corpse_SkynetInfiltrator", "Corpse_SkynetPrototypeTX"}
# The class list covers loose item classes in this save. The ID comparison below
# checks every non-filth map thing regardless of class, including nested items.
ITEMS = {"ThingWithComps", "SeedsPlease.Seed", "CombatExtended.AmmoThing", "SK.Item_PL",
         "Apparel", "SurvivalToolsLite.SurvivalTool", "MinifiedThing", "Corpse",
         "CombatExtended.Apparel_Shield", "Medicine", "UnfinishedThing"}


def cell(text):
    x, _, z = map(int, re.findall(r"-?\d+", text))
    return x, z


def cells(t, size):
    # Rotate the north-facing occupied rectangle around RimWorld's anchor.
    x, z = cell(t.findtext("pos"))
    rot = int(t.findtext("rot", "0"))
    width, height = map(int, size.split("×"))
    for i in range(-((width-1)//2), width//2+1):
        for j in range(-((height-1)//2), height//2+1):
            dx, dz = [(i, j), (j, -i), (-i, -j), (-j, i)][rot]
            yield x+dx, z+dz


def shape(t):
    children = tuple(shape(x) for x in t)
    if t.tag in ("allowedDefs", "disallowedSpecialFilters", "cells", "members"):
        children = tuple(sorted(children))
    return t.tag, tuple(sorted(t.attrib.items())), (t.text or "").strip(), children


def identity(t):
    return tuple(t.findtext(k) for k in ("def", "id", "pos", "stuff", "health", "quality", "stackCount"))


def snapshot(path, catalog, baseline):
    game = ET.parse(path).getroot().find("game")
    saved, things, stock, owners = {}, {}, {}, {}
    counts, removed, filth = Counter(), Counter(), Counter()
    touched = set()
    print(path, "tick", game.findtext("tickManager/ticksGame"))

    def store(kind, key, t, area=()):
        ref = (mid, kind, key)
        if ref in saved:
            raise ValueError(f"Duplicate storage ID {ref}")
        counts[kind] += 1
        filt = t.find("settings/filter/allowedDefs")
        if baseline and filt is not None:
            old = [x for x in filt if x.text in RETIRED]
            if old:
                removed[kind] += 1
            for x in old:
                filt.remove(x)
        counts["item limits"] += len(t.findall("settings/limitsLimitProfile/allowedPerItem/keys/li"))
        counts["similar stack limits"] += len(t.findall("settings/limitsLimitProfile/allowedSimilarStackCount"))
        saved[ref] = shape(t)
        for pos in area:
            if (mid, pos) in owners:
                raise ValueError(f"Overlapping storage at {mid} {pos}")
            owners[mid, pos] = ref

    for scope in [game, *game.findall("maps/li")]:
        mid = scope.findtext("uniqueID", "game")
        for c in scope.findall("components/li"):
            if c.get("Class", "").startswith("FlickableStorage."):
                saved[mid, "switches", c.get("Class")] = shape(c)
        if scope is game:
            continue
        saved[mid, "map", "ID"] = mid
        for zone in scope.findall("zoneManager/allZones/li"):
            if zone.get("Class") == "Zone_Stockpile":
                store("zone", zone.findtext("ID"), zone, (cell(x.text) for x in zone.findall("cells/li")))
        for group in scope.findall("storageGroups/groups/li"):
            store("group", tuple(sorted(x.text for x in group.findall("members/li"))), group)
        for t in scope.findall("things/thing"):
            name, key = t.findtext("def"), t.findtext("id")
            if name in catalog:
                row = catalog[name]
                store("building", key, t, cells(t, row["Размер"]))
                if row["Новый труд XML"] or row["Изменённые затраты"]:
                    touched.add((mid, "building", key))
            elif t.get("Class") == "AdaptiveStorage.ThingClass":
                raise ValueError(f"Missing from Storage.csv {name}")
            if t.get("Class") == "Filth":
                filth[name] += 1
                continue
            if not key or (mid, key) in things:
                raise ValueError(f"Missing or duplicate thing ID {mid} {key}")
            nested = tuple(sorted((identity(n) for n in t.iter() if n is not t and
                                   n.findtext("def") and n.findtext("id")), key=repr))
            things[mid, key] = (t.get("Class"), identity(t), nested)
            if nested:
                counts["nested"] += len(nested)
            if t.get("Class") in ITEMS:
                stock[mid, key] = (cell(t.findtext("pos")), name, int(t.findtext("stackCount", "1")))
    print("  saved", dict(counts), "items on map", len(stock))
    if baseline:
        print("  filters with retired Skynet references", dict(removed))
    occupied = Counter()
    for (mid, key), (pos, name, qty) in stock.items():
        ref = owners.get((mid, pos))
        if ref:
            occupied[ref] += 1
            if ref in touched:
                print("  patched storage", ref, key, name, qty)
    for kind in ("building", "zone"):
        stacks = [v for k, v in occupied.items() if k[1] == kind]
        print(" ", kind, "occupied", len(stacks), "stacks", sum(stacks))
    print("  patched buildings", sorted(touched))
    return saved, things, filth


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path, nargs="?", default=ROOT / "latest.rws")
    parser.add_argument("after", type=Path, nargs="?", default=ROOT / "checked/Saves/After.rws")
    args = parser.parse_args()
    with TABLE.open(encoding="utf-8-sig", newline="") as src:
        catalog = {r["defName"]: r for r in csv.DictReader(src, delimiter=";")}
    a, b, old = snapshot(args.before, catalog, True)
    c, d, new = snapshot(args.after, catalog, False)
    print("Filth, excluded from comparison. Removed", dict(old-new), "added", dict(new-old))
    for name, one, two in (("storage", a, c), ("map things", b, d)):
        errors = [k for k in one.keys() | two.keys() if one.get(k) != two.get(k)]
        if errors:
            raise SystemExit(f"{name} differences {len(errors)}. First IDs {sorted(errors)[:8]}")
        print("OK", name, len(one))


if __name__ == "__main__":
    main()
