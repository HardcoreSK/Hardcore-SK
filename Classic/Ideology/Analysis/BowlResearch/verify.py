"""Read the isolated BowlResearch17 probes. No RimWorld or user save is opened."""
import argparse
import collections
import re
from pathlib import Path


FOUR = {"Food_00", "Food_0", "Craft_0", "HSK_BasicWeapons"}
EIGHT = {"Flowers_A1", "Flowers_A2", "TreeSowing", "Beekeeping", "Bow_A1",
         "RecurveBow", "PassiveCooler", "Enjoyment_A1"}
ORIGINAL = FOUR - {"HSK_BasicWeapons"} | EIGHT
WEAPONS = {"Make_MeleeWeapon_Club", "Make_Bow_Short", "Make_Sling",
           "MakeAmmo_Arrow_Stone", "MakeAmmo_SlingBall_Stone"}
BASIC = WEAPONS | {"Make_MeleeWeapon_Schiv", "Make_PrimitiveKnife"}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read(path):
    return path.read_text(encoding="utf-8-sig", errors="replace").splitlines()


def check_menu(rows, stage, knife, bombs):
    for recipe, expected in {**dict.fromkeys(BASIC, True), "MakeStickBomb": bombs,
                             "Make_MeleeWeapon_Knife": knife}.items():
        prefix = f"BILL {stage} {recipe} "
        target = f" available={expected} menu={expected} enabled={expected} "
        require(any(row.startswith(prefix) and target in row for row in rows), prefix + target)


def verify(root):
    warnings = None
    for case in ("base2", "gates", "reload", "after", "legacy", "control"):
        folder = root / ("reload2" if case == "reload" else case)
        rows = read(folder / "proof.txt")
        log = read(folder / "Run.txt")
        errors = [s for s in rows if s.startswith(("FAIL ", "TRANS "))]
        errors.extend(s for s in log if re.match(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b", s))
        require(not errors, (case, errors[:4]))
        require(any(s.startswith("DONE ") for s in rows), case + " incomplete")
        require(any(s.startswith("MENU biotech=True ideology=True count=181 ") for s in rows), case)
        missing = [s for s in rows if s.startswith("lang ") and not s.endswith(" 0")]
        require(not missing, missing)
        warning = collections.Counter(re.sub(r"^\d\d:\d\d:\d\d\s+WARN ", "", s)
                                      for s in log if re.match(r"^\d\d:\d\d:\d\d\s+WARN ", s))
        if warnings is None:
            warnings = warning
        require(not (warning - warnings), (case, "new warnings", list(warning - warnings)[:3]))
        have = set(next(s[5:] for s in rows if s.startswith("TECH ")).split("|"))
        expected = ORIGINAL if case in {"base2", "legacy", "control"} else FOUR
        if case == "after":
            expected = FOUR | {"Craft_B1", "Bow_A1", "RecurveBow"}
        require(have == expected, (case, have ^ expected))
        if case == "base2":
            check_menu(rows, "before", True, True)
            require("OK crafted x5" in rows and "OK no job without ingredients" in rows, case)
        else:
            require("OK node in tree" in rows and "OK no duplicate unlocks" in rows, case)
            for snapshot in ("hashes.txt", "bodies.txt", "trees.txt"):
                require((folder / snapshot).read_bytes() == (root / "base2" / snapshot).read_bytes(),
                        f"{case} changed {snapshot}")
            require("KNIFE CraftingSpot,FueledSmithy,ElectricSmithy routes=Make_MeleeWeapon_Knife" in rows, case)
            require("OK knife I only" in rows, case)
        if case == "gates":
            for stage, knife, bombs in (("fresh", False, False), ("metal", True, False),
                                         ("bows1", True, False), ("bows2", True, True)):
                check_menu(rows, stage, knife, bombs)
            for msg in ("OK five real gates", "OK summary", "OK crew supplies", "OK bench allowed"):
                require(msg in rows, msg)
            require(any(s.startswith("BONUS ") and all(x in s for x in
                        ("TreeConnection", "NaturePrimacy", "Tunneler", "HighLife")) for s in rows), case)
            for proj in ("Craft_B1", "Bow_A1", "RecurveBow"):
                require("OK study " + proj in rows, proj)
        if case == "reload":
            check_menu(rows, case, False, False)
            for proj in EIGHT | {"Craft_B1", "Research_table_B1"}:
                require("OK study " + proj in rows, proj)
            require("OK trees need a better bench" in rows and "OK crafted x5" in rows, case)
        if case == "after":
            check_menu(rows, case, True, True)
        if case in {"reload", "after"}:
            for bench in ("FueledSmithy", "ElectricSmithy"):
                require("OK smith knife " + bench in rows, bench)
        if case == "legacy":
            for msg in ("OK knife bill retained on hold", "OK same bill resumes"):
                require(msg in rows, msg)
            check_menu(rows, case, True, True)
        if case == "control":
            check_menu(rows, case, False, True)
        print(case, len(have), "projects,", sum(warning.values()), "warnings")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("lab", type=Path)
    verify(parser.parse_args().lab)
