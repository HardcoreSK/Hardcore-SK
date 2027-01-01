"""Проверка всех загруженных исследований и их зависимостей."""
import sys
from pathlib import Path


def table(path):
    return [line.split("\t") for line in path.read_text(encoding="utf-8-sig").splitlines()]


def check(root):
    rows = table(root / "projects.tsv")
    projects = {row[0]: row for row in rows}
    assert len(rows) == len(projects)
    assert "Droids_D1" in projects
    active = projects.keys()
    parents = {key: {parent for col in projects[key][6:8] for parent in col.split(",") if parent}
               for key in active}
    missing = {key: required - active for key, required in parents.items() if required - active}
    assert not missing, missing
    reached = set()
    while step := {key for key, required in parents.items() if required <= reached} - reached:
        reached.update(step)
    assert reached == active, sorted(active - reached)
    uses = {}
    for recipe, single, many, *_ in table(root / "recipes.tsv"):
        deps = {single, *many.split(",")}
        if "Droids_D1" in deps:
            uses[recipe] = deps
    assert {"MakeRobotParts", "MakeHexcell"} <= uses.keys()
    print(f"Действующие проекты {len(reached)}/{len(active)}, пропусков и циклов нет.")
    print("Droids_D1", *sorted(uses))


if __name__ == "__main__":
    check(Path(sys.argv[1]))
