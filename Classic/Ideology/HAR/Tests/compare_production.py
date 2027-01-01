"""Verify the resolved production data and both loads of a lab-only save with old costs."""
import argparse
import csv
from pathlib import Path


def table(folder, name, key):
    with (folder / f"supply-{name}.txt").open(encoding="utf-8-sig") as file:
        return {row[key]: row for row in csv.DictReader(file, delimiter="\t")}


def check(condition, message):
    if not condition:
        raise ValueError(message)


def verify(before, after, loads):
    old = table(before, "research", "project")
    new = table(after, "research", "project")
    check(old.keys() <= new.keys(), "Missing project")
    changed = {k for k in old if old[k]["cost"] != new[k]["cost"]}
    check(len(changed) == 71, f"Expected 71 repriced projects, found {len(changed)}")
    check(not any(new[k]["cycle"] == "True" for k in changed), "Cycle in research")
    print(f"{len(changed)} prices changed, no cycles in those projects")
    recipes = table(after, "recipes", "recipe")
    for key in ("Kiiro_InstallArtificialTail", "Kiiro_InstallBionicTail"):
        row = recipes[key]
        check(row["allUsers"] == "Kiiro_Race" and row["inputSlots"] == "2", key)
        check("duplicate-user" not in row["issues"], key)
    for key, gate in (("Make_RK_Plate", "Armor_B2"), ("Make_RK_Weapon_BFR", "Oil_Industry_C5"),
                      ("Make_Kurin_Middle_Body_Armor", "Kurin_CombatT3"),
                      ("Make_FP_OGRE_rock", "Craft_0")):
        check(gate in recipes[key]["tech"].split(","), key)
    check(recipes["HSK_RB_Emergency"]["work"] == "3600", "Rabbie")
    check("PlantProcessingTable" in recipes["HSKF_ExtractCatmint"]["allUsers"], "Kiiro")
    proof = (after / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    check(sum(line.startswith("OK order ") for line in proof) == 3, "Missing saved order test")
    check("DONE" in proof and not any(line.startswith("FAIL") for line in proof), "Test incomplete")
    print(f"{len(recipes)} recipes exported, sampled requirements and order checks passed")
    for folder in loads:
        with (folder / "before-points.txt").open(encoding="utf-8-sig") as file:
            rows = {k: (float(points), float(cost), done) for k, points, cost, done in csv.reader(file, delimiter="\t")}
        for i, key in enumerate(sorted(changed)):
            prior = int(old[key]["cost"])
            current = int(new[key]["cost"])
            # BalanceOld uses one quarter for RBpowerarmor and alternate price reductions.
            full = key != "RBpowerarmor" and (i % 2 == 0 or current > prior)
            amount, cost, done = rows[key]
            expected = current if full else current / 4
            check(cost == current and abs(amount - expected) < .001 and done == str(full), key)
        print(f"{folder.name} verified all {len(changed)} research values")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("loads", type=Path, nargs=2)
    args = parser.parse_args()
    verify(args.before, args.after, args.loads)
