"""Compare two actual HSK test exports. Input folders never point to a live save."""
from argparse import ArgumentParser
from collections import defaultdict, Counter
from pathlib import Path


def rows(folder, name):
    return (folder / (name + ".txt")).read_text(encoding="utf-8-sig").splitlines()


def tables(folder, name):
    out = defaultdict(list)
    for line in rows(folder, name):
        key, value = line.split("\t", 1)
        out[key].append(value)
    return out


def compare(control, candidate, colony=False):
    failures = []

    def report(key, problems, count):
        print(f"{key}: {count} original, {len(problems)} changed or missing", *sorted(problems)[:3])
        if problems:
            failures.append(key)

    for name in ("ThingDef", "TerrainDef", "bodies", "trees"):
        before, after = (tables(p, name) for p in (control, candidate))
        if name.endswith("Def"):
            for tab in (before, after):
                for key in tab:
                    tab[key] = [row.split("\t")[0] for row in tab[key]]
                values = [value for entries in tab.values() for value in entries]
                if len(values) != len(set(values)) or "0" in values:
                    failures.append(f"non-unique {name} IDs")
        report(name, [k for k in before if before[k] != after.get(k)], len(before))

    old, new = (rows(p, "mods") for p in (control, candidate))
    if [m for m in new if m in old] != old or len(new) != len(set(new)):
        failures.append("old package sequence")
    print("New packages", *[m for m in new if m not in old])

    if colony:
        for key in ("colonists", "inventory", "health", "research", "factions", "bills",
                    "groups", "storage", "zones", "things"):
            prev, now = (Counter(rows(p, "before-" + key)) for p in (control, candidate))
            lost, added = prev - now, now - prev
            print(f"{key}: {sum(prev.values())} -> {sum(now.values())}, "
                  f"lost or modified {sum(lost.values())}, added or modified {sum(added.values())}")
            if lost or added:
                failures.append(key)
    if failures:
        raise SystemExit("Review differences in " + ", ".join(failures))


if __name__ == "__main__":
    parser = ArgumentParser()
    parser.add_argument("control", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--colony", action="store_true")
    args = parser.parse_args()
    compare(args.control, args.candidate, args.colony)
