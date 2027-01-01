"""Read-only checks for the installed HSK 1.7 profile and its transition data."""

from argparse import ArgumentParser
from collections import defaultdict
from pathlib import Path
import xml.etree.ElementTree as ET


SOURCE = Path(__file__).resolve().parents[1] / "HSK_Custom_Compatibility" / "Source"
BIO = "ludeon.rimworld.biotech"
IDEO = "ludeon.rimworld.ideology"


def check(game):
    previous = (SOURCE / "PreBiotechMods.txt").read_text(encoding="utf-8").splitlines()
    assert len(previous) == len(set(previous)) == 180
    assert {s for s in previous if s.startswith("ludeon.")} == {"ludeon.rimworld", IDEO}
    assert "skyarkhangel.skynet" not in previous
    expected = previous.copy()
    expected.insert(previous.index(IDEO) + 1, BIO)
    for folder in ("IdeologyData", "IdeologyDefaults"):
        file = game / folder / "Config" / "ModsConfig.xml"
        ids = [e.text.lower() for e in ET.parse(file).findall("activeMods/li")]
        assert ids == expected, f"{file}: different content or order"
    for name in ("Core", "Ideology", "Biotech"):
        about = ET.parse(game / "Data" / name / "About" / "About.xml")
        assert about.findtext("packageId").lower() in expected
    assert (game / "Data" / "Biotech" / "Assets.zip").stat().st_size > 0
    for name in ("BiotechNew.txt", "PreBiotechMods.txt", "BiotechKeys.tsv"):
        installed = game / "Mods" / "HSK_Custom_Compatibility" / "Source" / name
        assert installed.read_bytes() == (SOURCE / name).read_bytes(), installed
    print("Both profiles match the previous order plus Biotech (181 entries).")


def check_tables(before, after):
    def lines(root, name):
        return (root / name).read_text(encoding="utf-8-sig").splitlines()

    def hashes(root):
        data = [s.split() for s in lines(root, "hashes.txt")]
        assert len({(row[0], row[1]) for row in data}) == len(data)
        return {(row[0], row[2]): int(row[1]) for row in data}

    def trees(root):
        result = defaultdict(list)
        for line in lines(root, "trees.txt"):
            name, key, kind = line.split()
            result[name].append((key, kind))
        return result

    def align(original, expanded):
        # Compare the first and last possible positions in the larger tree.
        # Repeated, ambiguous node types must never be guessed.
        positions = iter(range(len(expanded)))
        return [next(i for i in positions if expanded[i][1] == kind)
                for _, kind in original]

    old, new = hashes(before), hashes(after)
    assert old.items() <= new.items(), "Existing terrain or thing IDs shifted"
    assert {name for _, name in new.keys() - old.keys()} == set(lines(SOURCE, "BiotechNew.txt"))
    a, b = trees(before), trees(after)
    entries = lines(SOURCE, "BiotechKeys.tsv")
    expected = []
    for name, nodes in a.items():
        expanded = b[name]
        left = align(nodes, expanded)
        right = align(nodes[::-1], expanded[::-1])[::-1]
        for (old_key, kind), i, j in zip(nodes, left, right):
            new_key = expanded[i][0]
            if i == len(expanded) - 1 - j and old_key != new_key:
                expected.append("\t".join((name, old_key, new_key, kind)))
    assert entries == expected
    print(f"Preserved {len(old)} IDs, added {len(new)-len(old)}, checked {len(entries)} job keys.")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("game", type=Path)
    parser.add_argument("--tables", nargs=2, type=Path, metavar=("BEFORE", "AFTER"))
    args = parser.parse_args()
    check(args.game)
    if args.tables:
        check_tables(*args.tables)
