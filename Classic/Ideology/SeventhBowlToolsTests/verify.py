"""Verify the four isolated Seventh Bowl saves without starting RimWorld."""

import argparse
from collections import Counter
from pathlib import Path
import xml.etree.ElementTree as ET


OLD = {
    "Kerem": "Tool_PrimitiveHammer", "Yara": "Tool_PrimitivePickaxe",
    "Tai": "HSK_PrimitiveKnife", "Sana": "Tool_PrimitiveSickle",
    "Mira": "Tool_PrimitiveSickle", "Lis": "Tool_PrimitiveHandaxe",
}
CONTAINERS = {
    "bag": "inventory/innerContainer/innerList/li",
    "hand": "equipment/equipment/innerList/li",
    "clothes": "apparel/wornApparel/innerList/li",
}


def read(path, legacy):
    root = ET.parse(path)
    mods = [e.text.lower() for e in root.findall("meta/modIds/li")]
    assert len(mods) == len(set(mods)) == 181
    assert {"ludeon.rimworld.ideology", "ludeon.rimworld.biotech",
            "ceteam.combatextended", "hskclassic.laststand"} <= set(mods)
    result = {}
    for pawn in root.findall("game/maps/li/things/thing"):
        story = pawn.findtext("story/childhood", "")
        if not story.startswith("HSKLS_"):
            continue
        name = story.split("_")[1]
        assert name in OLD and name not in result, name
        skills = {s.findtext("def"): (s.findtext("level", "0"), s.findtext("passion", "None"))
                  for s in pawn.findall("skills/skills/li")}
        passions = {key for key, (_, passion) in skills.items() if passion in ("Minor", "Major")}
        expected = Counter()
        if legacy or name in {"Tai", "Lis"}:
            expected[OLD[name]] = 1
        if not legacy:
            if "Plants" in passions:
                expected.update(["Tool_PrimitiveSickle", "HSK_PrimitiveHoe"])
            if {"Construction", "Crafting"} & passions:
                expected["Tool_PrimitiveHammer"] = 1
            if "Mining" in passions:
                expected["Tool_PrimitivePickaxe"] = 1
        weapon = "MeleeWeapon_Club"
        if name in {"Tai", "Sana", "Mira"}:
            expected["Ammo_Arrow_Stone"] = 36
            weapon = "Bow_Short"
        if name == "Lis":
            weapon = "HSK_PrimitiveKnife"
        contents = {}
        for key, section in CONTAINERS.items():
            contents[key] = sorted(
                (t.findtext("id"), t.findtext("def"), int(t.findtext("stackCount", "1")),
                 t.findtext("stuff", ""), t.findtext("quality", ""))
                for t in pawn.findall(section))
        assert [t[1] for t in contents["hand"]] == [weapon], name
        assert [(t[1], t[3]) for t in contents["clothes"]] == [("Apparel_TribalA", "Leather_Patch")]
        actual = Counter()
        for _, item, count, stuff, quality in contents["bag"]:
            actual[item] += count
            if "Primitive" in item:
                assert count == 1 and not stuff and quality == "Normal", (name, item)
        assert actual == expected, (name, actual, expected)
        result[name] = (pawn.findtext("id"), skills, contents)
    assert result.keys() == OLD.keys()
    return mods, result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("saves", type=Path)
    parser.add_argument("--combined", type=Path, help="Additional start and reload with all local updates")
    args = parser.parse_args()
    saves = args.saves
    original = read(saves / "BeforeUpdate.rws", True)
    new = read(saves / "Equipped.rws", False)
    assert new[0] == original[0]
    assert new == read(saves / "Reloaded.rws", False), "New gear did not persist"
    assert original == read(saves / "Unchanged.rws", True), "Retroactive change to old gear"
    for member in OLD:
        assert new[1][member][1] == original[1][member][1], member
    print("Verified 6 founders, 181 packages and 4 saves, including item identities on reload.")
    if args.combined:
        combined = read(args.combined / "Equipped.rws", False)
        assert combined[0] == new[0]
        assert combined == read(args.combined / "Reloaded.rws", False)
        for member in OLD:
            assert combined[1][member][1] == new[1][member][1], member
        print("Verified combined start and reload.")
