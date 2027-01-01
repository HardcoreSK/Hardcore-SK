"""Compare UrbanTech17 test runs and write the active profile's unlock inventory."""
import csv
from collections import Counter
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET
from graphlib import TopologicalSorter

root = Path(sys.argv[1])
output = Path(__file__).parent
aur = "carbineaction.ancienturbanruins.hsk"
center = "AM_VirutalMiner"
unpack = "HSK_UnpackAncientCPU"
late = "Components_D2"
early = "MicroelectronicsBasics"


def table(tag, name):
    with (root / tag / (name + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        return list(csv.DictReader(src, delimiter="\t", quoting=csv.QUOTE_NONE))


def defs(tag):
    all_defs = table(tag, "All")
    result = {(d["kind"], d["id"]): d for d in all_defs}
    assert len(result) == len(all_defs)
    return result


def splits(x):
    return set(x.split(",")) - {""}


def log(tag):
    lines = (root / tag / "Run.txt").read_text(encoding="utf-8-sig", errors="replace").splitlines()
    proof = (root / tag / "proof.txt").read_text(encoding="utf-8-sig")
    assert "DONE load" in proof and not re.search(r"^(RU |FAIL)", proof, re.M)
    return Counter(x[10:] for x in lines if re.match(r"^\d\d:\d\d:\d\d\s+(WARN|ERROR|EXCEPTION|FATAL)\b", x))


old, new = defs("before"), defs("changed")
assert new.keys() - old.keys() == {("RecipeDef", unpack)} and not old.keys() - new.keys()
permitted = {center, "Frame_" + center, "AM_CPU", "AM_PackagedCPU", early, late}
for key, row in old.items():
    expected = row.copy()
    if row["id"] in permitted:
        expected["description"] = new[key]["description"]
    if row["id"] == center:
        assert row["requires"] == early
        expected["requires"] = late
    assert expected == new[key], key
assert new == defs("reload")
recipe = new["RecipeDef", unpack]
assert (recipe["requires"], recipe["products"], recipe["tables"]) == (late, "AM_CPU*1", "TableElectronics")
edges = lambda tag: {(r["project"], r["id"]) for r in table(tag, "Tree")}
assert edges("changed") == (edges("before") - {(early, center)}) | {(late, center), (late, unpack)}
assert edges("reload") == edges("changed")
assert "OK consumed sealed CPU, made one processor via GenRecipe" in (root / "changed/proof.txt").read_text()
assert "OK reload unlocks, bill and one CPU" in (root / "reload/proof.txt").read_text()
initial = log("before")
for tag in ("changed", "reload"):
    diff = log(tag) - initial
    print(tag, "new warnings/errors", [(line[:135], n) for line, n in diff.items()])
    assert not any(re.match(r"\s*(ERROR|EXCEPTION|FATAL)\b", line) for line in diff)

projects = {name: r for (kind, name), r in new.items() if kind == "ResearchProjectDef"}
direct_graph = {id: splits(q["requires"]) | splits(q["products"]) for id, q in projects.items()}
assert direct_graph[late] == {"Components_D1", "Electronics_D1"}
snapshot = (root / "snapshot.rws").read_bytes()
manager = ET.fromstring(snapshot[snapshot.index(b"<researchManager>"):
                                 snapshot.index(b"</researchManager>") + len(b"</researchManager>")])
progress = {k.text: float(v.text) for k, v in zip(manager.find("progress/keys"), manager.find("progress/values"))}


def pending(targets, include_lab=True):
    # Research Tree SK shows project prerequisites. Count lab facilities
    # separately when the player builds their own, without assuming trade.
    need = set(targets)
    dependencies = {}
    while need:
        x = min(need)
        need.remove(x)
        if x in dependencies:
            continue
        if progress.get(x, 0) >= float(projects[x]["size"]):
            dependencies[x] = set()
            continue
        dependencies[x] = set(direct_graph[x])
        if include_lab:
            for lab in splits(projects[x]["tables"]) | splits(projects[x]["details"]):
                dependencies[x].update(splits(new["ThingDef", lab]["requires"]))
        need.update(dependencies[x] - dependencies.keys())
    order = TopologicalSorter({k: sorted(v) for k, v in dependencies.items()}).static_order()
    return [x for x in order if progress.get(x, 0) < float(projects[x]["size"])]


def names(ids):
    return ", ".join(projects[x]["label"] for x in sorted(ids))


route = pending([late])
print("Research prerequisites only", len(pending([late], False)))
print("Projects to center", len(route), sum(float(projects[x]["size"]) - progress.get(x, 0) for x in route))
with (output / "Route.csv").open("w", encoding="utf-8-sig", newline="") as f:
    writer = csv.writer(f, delimiter=";", lineterminator="\n")
    writer.writerow(["Исследование", "Прямые требования", "Оборудование", "Базовая стоимость", "Код"])
    for x in route:
        lab = splits(projects[x]["tables"]) | splits(projects[x]["details"])
        equipment = ", ".join(new["ThingDef", id]["label"] for id in sorted(lab))
        writer.writerow([projects[x]["label"], names(direct_graph[x]), equipment, projects[x]["size"], x])

with (output / "Unlocks.csv").open("w", encoding="utf-8-sig", newline="") as f:
    writer = csv.writer(f, delimiter=";", lineterminator="\n")
    writer.writerow(["Название", "Меню или станок", "Прямые технологии", "Технологии станка",
                     "Осталось исследований", "Примечание", "Код"])
    for (kind, id), r in new.items():
        if r["mod"] != aur and id != unpack:
            continue
        if kind not in ("ResearchProjectDef", "RecipeDef") and not r["menu"]:
            continue
        direct = splits(r["requires"])
        places = [new["ThingDef", t] for t in splits(r["tables"])] if kind == "RecipeDef" else []
        benches = set().union(*(splits(d["requires"]) for d in places))
        note = ""
        if kind == "ResearchProjectDef":
            note = "Собственное исследование мода"
        if kind == "RecipeDef" and not places:
            note = "Медицинская операция" if r["category"] == "surgery" else "Станки отключены"
        if "AM_AncientDismantlingWorkbench" in r["tables"]:
            note = "Нужен найденный стол с питанием"
        missing = pending(direct | benches | ({id} if kind == "ResearchProjectDef" else set()))
        writer.writerow([r["label"], ", ".join(d["label"] for d in places) or r["menu"],
                         names(direct), names(benches), len(missing) if "отключены" not in note else "",
                         note, id])
