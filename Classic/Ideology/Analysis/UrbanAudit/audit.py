"""Verify two snapshots from Inspect.cs. Run with Python 3.10+ and two save-data paths."""
import argparse
from collections import Counter, defaultdict
import csv
from graphlib import TopologicalSorter
from pathlib import Path
import re


def read(folder, name):
    with (folder / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        return list(csv.DictReader(src, delimiter="\t", quoting=csv.QUOTE_NONE))


def fields(text):
    return set(text.split(",")) - {""}


def records(rows):
    by_id = {(q["kind"], q["id"]): q for q in rows}
    assert len(by_id) == len(rows), "Duplicate ID"
    return by_id


def key(row):
    return row["project"], row["kind"], row["id"]


def check(folder, before, export):
    raw = read(folder, "All")
    rows = records(raw)
    prev = records(read(before, "All"))
    assert prev.keys() == rows.keys(), "Definition inventory changed"
    projects = {d["id"]: d for d in raw if d["kind"] == "ResearchProjectDef"}
    graph = {}
    for pair, row in rows.items():
        name = row["id"]
        if row["category"] in ("Item", "Building") or row["kind"] == "ResearchProjectDef":
            assert row["label"].strip(), pair
        if row["kind"] == "ResearchProjectDef":
            assert row["description"].strip(), name
            assert not re.search(r"\{\d+\}", row["description"]), name
            graph[name] = fields(row["requires"]) | fields(row["products"])
            assert graph[name] <= projects.keys(), name
            for obj in fields(row["tables"]) | fields(row["details"]):
                assert ("ThingDef", obj) in rows, (name, obj)
        assert fields(row["requires"]) <= projects.keys(), name
        if row["kind"] == "RecipeDef":
            for place in fields(row["tables"]):
                assert ("ThingDef", place) in rows, (name, place)
            for product in fields(row["products"]):
                thing, count = product.rsplit("*", 1)
                assert ("ThingDef", thing) in rows and int(count) > 0, (name, product)
        for column in ("products", "tables", "menu", "size", "category", "type", "tech"):
            assert row[column] == prev[pair][column], (pair, column)
    assert set(TopologicalSorter(graph).static_order()) == projects.keys()
    assert len({q["label"].strip().casefold() for q in projects.values()}) == len(projects)
    changes = {name for (kind, name), row in rows.items() if row["requires"] != prev[kind, name]["requires"]}
    basic = {"AM_DecomposingWeapons", "AM_DisassembleHeavyArmor", "AM_DisassembleLightArmor",
             "AM_DisassemblePolyethylenePlate"}
    assert changes == basic | {"AM_AncientDismantlingWorkbench"}, changes
    tech = "AM_RecyclingAssembly"
    for name in basic:
        assert fields(rows["RecipeDef", name]["requires"]) == {tech}
    assert fields(rows["RecipeDef", "AM_DecomposingWeaponsI"]["requires"]) == {tech, "PrecisionRifling"}
    candidates = {q["id"]: fields(q["candidates"]) for q in read(folder, "Use")}
    assert set(candidates) == basic | {"AM_DecomposingWeaponsI"} and all(candidates.values())
    assert not candidates["AM_DecomposingWeapons"] & candidates["AM_DecomposingWeaponsI"]
    print("Ingredient filters", {k: len(v) for k, v in candidates.items()})
    proof = (folder / "proof.txt").read_text(encoding="utf-8-sig")
    assert "OK bills 0/4/0/5" in proof and "DONE load" in proof
    assert not re.search(r"^(RU |FAIL)", proof, re.M)
    final = read(folder, "Tree")
    old = {key(t): t for t in read(before, "Tree")}
    current = {key(t): t for t in final}
    assert len(final) == len(current) and current.keys() <= old.keys()
    assert {t["id"] for t in final if t["project"] == tech} == basic | {"AM_DecomposingWeaponsI"}
    assert {t[0] for t in old} == {t[0] for t in current}
    duplicates = defaultdict(list)
    for t in final:
        name, kind = t["id"], t["kind"]
        assert t["label"].strip() and t["project"] in projects
        normalized = "RecipeDef" if kind.startswith("RecipeDef") else "TerrainDef" if kind == "TerrainDef" else "ThingDef"
        if kind != "AndroidUpgradeDef":
            assert (normalized, name) in rows, (kind, name)
        duplicates[t["project"], t["label"].strip().casefold()].append(name)
    assert all(len(v) == 1 for v in duplicates.values()), [k for k, v in duplicates.items() if len(v) > 1]
    removed = [old[k] for k in sorted(old.keys() - current.keys())]
    for r in removed:
        assert r["kind"] in {"ThingDef", "TerrainDef", "ThingDef_UF"} or (
            r["project"] == tech and r["id"] == "ButcherCorpseMechanoid"), r
        if not r["id"].startswith("JDS_") and r["kind"] != "RecipeDef":
            assert not rows[r["kind"], r["id"]]["menu"], r
    for tag in ("before", "after"):
        path = (before if tag == "before" else folder) / "Run.txt"
        lines = path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
        assert not any(re.match(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b", line) for line in lines)
        warnings = Counter(line[10:] for line in lines if re.match(r"^\d\d:\d\d:\d\d\s+WARN\b", line))
        print(tag, "warnings", sum(warnings.values()))
        if tag == "before":
            prior = warnings
        else:
            print("New warnings", [q[:128] for q in (warnings - prior)][:8])
    print(Counter(r["kind"] for r in raw))
    print("Unlocks", len(old), "->", len(current), "remaining repeated names",
          {k: v for k, v in duplicates.items() if len(v) > 1})
    print("Changed labels", Counter(k[0] for k, d in rows.items() if d["label"] != prev[k]["label"]))
    print("Items and buildings", sum(q["category"] in ("Building", "Item") and
          q["type"] not in ("RimWorld.Frame", "Verse.Corpse") for q in raw))
    print("Other research mechanics", sorted(projects.keys() - {t[0] for t in current}))
    if export:
        export.mkdir(exist_ok=True, parents=True)
        for name, headings, data in (
            ("Research", ["Код", "Исследование", "Прямые требования", "Строк до", "Строк после", "Описание в игре"],
             ([k, v["label"], v["requires"], sum(r[0] == k for r in old), sum(r[0] == k for r in current),
               v["description"].split("<i><color=#66E0E4")[0].strip()] for k, v in projects.items())),
            ("RemovedRows", ["Код технологии", "Исследование", "Было в списке", "Код объекта", "Название сейчас"],
             ([t["project"], projects[t["project"]]["label"], t["label"], t["id"],
               rows[t["kind"], t["id"]]["label"]] for t in removed)),
            ("Names", ["Тип", "Код", "Было", "Стало"],
             ([k[0], k[1], prev[k]["label"], r["label"]] for k, r in rows.items()
              if r["label"] != prev[k]["label"] and r["category"] != "Ethereal" and r["type"] != "RimWorld.Frame")),
        ):
            with (export / (name + ".csv")).open("w", encoding="utf-8-sig", newline="") as f:
                out = csv.writer(f, delimiter=";", lineterminator="\n")
                out.writerow(headings)
                out.writerows(data)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("before", type=Path)
    cli.add_argument("after", type=Path)
    cli.add_argument("--export", type=Path)
    args = cli.parse_args()
    check(args.after, args.before, args.export)
