"""Compare two exported HSK definitions and profiles. No game or save is written."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
from pathlib import Path
import re
import xml.etree.ElementTree as ET


PACKAGE = "zal.simpleogrerace"
COMPAT = "hsk.custom.integration17"
ADDED = {
    "FP_OgreRace", "HalfOgre", "FP_OGRE_meleeone", "FP_OGRE_meleetwo",
    "FPOGRE_Rock", "FP_OGRE_rock_Thrown", "FP_OGRE_Leather",
    "Corpse_FP_OgreRace", "Corpse_HalfOgre", "Meat_FP_OgreRace", "Meat_HalfOgre",
}


def profile(folder):
    profile_file = folder / "ModsConfig.xml"
    if not profile_file.exists():
        profile_file = folder / "IdeologyData/Config/ModsConfig.xml"
    return [e.text.lower() for e in ET.parse(profile_file).findall("activeMods/li")]


def definitions(folder):
    exported = folder / "Unified.xml"
    if not exported.exists():
        exported = folder / "Mods/Unified.xml"
    groups = defaultdict(list)
    for node in ET.parse(exported).getroot():
        key = (node.tag, node.findtext("defName") or node.get("Name"))
        groups[key].append(sha256(ET.tostring(node, encoding="utf-8")).digest())
    return groups


def lines(folder, name):
    return (folder / name).read_text(encoding="utf-8-sig").splitlines()


def compare_tables(before, after):
    def hashes(folder):
        rows = [s.split() for s in lines(folder, "hashes.txt")]
        assert len({(r[0], r[1]) for r in rows}) == len(rows), "shortHash collision"
        result = {(r[0], r[2]): r[1] for r in rows}
        assert len(result) == len(rows), "Duplicate definition"
        return result

    old, new = hashes(before), hashes(after)
    assert old.items() <= new.items(), "An existing shortHash changed"
    assert new.keys() - old.keys() == {("T", name) for name in ADDED}
    print(f"Preserved {len(old)} short hashes, added {len(ADDED)}.")
    for name in ("bodies.txt", "trees.txt"):
        previous = lines(before, name)
        assert previous == lines(after, name), name
        print(f"Unchanged {name} ({len(previous)} rows).")


def check_run(folder):
    # Redirected game output mixes native Windows messages and UTF-8.
    # Only ASCII error prefixes and defNames are needed from this stream.
    log = (folder / "Run.txt").read_text(encoding="utf-8-sig", errors="replace").splitlines()
    problems = [s[:220] for s in log if re.match(r"^\d\d:\d\d:\d\d +(ERROR|FATAL|EXCEPTION)\b", s)
                or "Verb_CompEquippable_FPOGRE_Rock" in s]
    assert not problems, problems[:5]
    proof = lines(folder, "proof.txt")
    failed = [s for s in proof if s.startswith(("TRANS ", "FAIL", "RAID ", "MISSING "))]
    assert not failed, failed
    assert any(s.startswith("DONE ") for s in proof)
    assert any("biotech=True ideology=True count=182" in s for s in proof)
    assert "lang Russian (Русский) 0" in proof
    return proof


def check_health(paths):
    def read(path):
        root = ET.parse(path).getroot()
        return Counter(
            (pawn.findtext("id"), pawn.findtext("def"), h.findtext("def"),
             h.findtext("part/body"), h.findtext("part/index"))
            for pawn in root.iter() if pawn.find("healthTracker") is not None
            for h in pawn.findall("healthTracker/hediffSet/hediffs/li")
        )

    original, control, saved, reloaded = map(read, paths)
    parts = Counter({k: n for k, n in original.items() if k[-1] is not None})
    assert parts and parts <= saved and parts <= reloaded, "Body part references changed"
    assert saved == reloaded == control, "Health differs from a save without Continued"
    print(f"Preserved {sum(parts.values())} body part references, health matches control.")


def verify(before, after):
    base = profile(before)
    assert len(base) == len(set(base)) == 181 and PACKAGE not in base
    expected = base.copy()
    expected.insert(expected.index(COMPAT), PACKAGE)
    assert profile(after) == expected, "Unexpected change to the mod list or load order"
    old, new = definitions(before), definitions(after)
    assert ("FactionDef", "OgreMutants") in old and ("ThingDef", "Mutant_Ogre") in old
    changed = [key for key, values in old.items() if new.get(key) != values]
    assert not changed, changed[:40]
    assert ("ThingDef", "FP_OgreRace") in new and ("ThingDef", "HalfOgre") in new
    print(f"Unchanged {len(old)} definition groups. Added {len(new.keys() - old.keys())}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("--tables", nargs=2, type=Path, metavar=("BEFORE", "AFTER"))
    parser.add_argument("--roundtrip", nargs=2, type=Path, metavar=("SAVE", "RELOAD"))
    parser.add_argument("--health", nargs=4, type=Path,
                        metavar=("ORIGINAL", "CONTROL", "SAVE", "RELOAD"))
    args = parser.parse_args()
    verify(args.before, args.after)
    if args.tables:
        compare_tables(*args.tables)
    if args.roundtrip:
        first, second = map(check_run, args.roundtrip)
        pawns = Counter(s for s in first if s.startswith("PAWN "))
        assert sum(pawns.values()) == 9
        assert pawns == Counter(s for s in second if s.startswith("PAWN "))
        assert "OK save-safe cooldown" in first and "OK stone throw" in first
        assert any(s.startswith("STANCE Stance_Cooldown ") for s in second)
        assert sum(s.startswith("OK bill ") for s in first) == 3
        samples = [s for s in first if s.startswith("ARMED ")]
        for kind in ("Tribal", "Pirate"):
            group = [s for s in samples if f"FP_OGRE_{kind}_Berserker " in s]
            assert len(group) == 60
            for row in group:
                assert row.split()[2] in {"FP_OGRE_meleeone", "FP_OGRE_meleetwo"}
                assert "Apparel_TribalA" in row and "Apparel_WarMask" in row
                assert kind != "Pirate" or "Apparel_ShieldBelt" in row
        print("Verified equipment, throwing, cooldown, bills and reload.")
    if args.health:
        check_health(args.health)
