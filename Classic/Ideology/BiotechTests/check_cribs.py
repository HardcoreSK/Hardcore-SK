"""Check the merged HSK definitions after a Biotech launch with Unified XML Export."""

from argparse import ArgumentParser
from pathlib import Path
from xml.etree import ElementTree as ET


PAIRS = {
    "BabySleepingSpot": ("SleepingSpot", "DoubleSleepingSpot"),
    "TribalCrib": ("Bedroll", "BedrollDouble"),
    "Crib": ("Bed", "DoubleBed"),
    "HSK_Crib_HayMat": ("HayBed", "HayBedDouble"),
    "HSK_Crib_Slab": ("SlabBed", "SlabDoubleBed"),
    "HSK_Crib_Bag": ("BagBed",),
    "HSK_Crib_Industrial": ("Bed_Industrial_Single", "Bed_Industrial_Double"),
    "HSK_Crib_Royal": ("RoyalBed",),
    "HSK_Crib_Modern": ("Bed_Millenium_Single", "Bed_Millenium_Double"),
    "HSK_Crib_Cryo": ("Bed_Cryo_Single", "Bed_Cryo_Double"),
    "HSK_Crib_Spacer": ("Bed_Spacer_Single", "Bed_Spacer_Double"),
    "HSK_Crib_Hospital": ("HospitalBed",),
    "HSK_Crib_ImprovedHospital": ("AdvHospitalBed",),
}


def entries(node, field):
    return sorted(item.text for item in node.findall(field + "/li"))


def check(path):
    things = {}
    menu, memes = [], []
    # Consume only top-level defs. The merged file is large and includes
    # research projects which share names with the beds they unlock.
    stream = ET.iterparse(path, events=("start", "end"))
    _, root = next(stream)
    depth = 1
    for event, elem in stream:
        if event == "start":
            depth += 1
            continue
        depth -= 1
        if depth != 1:
            continue
        name = elem.findtext("defName")
        if elem.tag == "ThingDef" and name and elem.findtext("thingClass") == "Building_Bed":
            things[name] = elem
        if name == "SubCategory_KidsBeds":
            menu = entries(elem, "defNames")
        if elem.tag == "MemeDef" and name == "PainIsVirtue":
            memes = entries(elem, "addDesignators")
        root.clear()

    expected = {key for key in PAIRS if key.startswith("HSK_Crib_")}
    actual = {key for key in things if key.startswith("HSK_Crib_")}
    assert actual == expected, actual ^ expected
    assert menu == sorted(set(PAIRS) - {"HSK_Crib_Slab"}), menu
    assert "SlabBed" in memes and memes.count("HSK_Crib_Slab") == 1, memes
    assert things["HSK_Crib_Slab"].findtext("canGenerateDefaultDesignator").lower() == "false"
    for name, beds in PAIRS.items():
        crib = things[name]
        assert float(crib.findtext("building/bed_maxBodySize")) == 0.25, name
        assert crib.findtext("building/bed_humanlike", "true").lower() == "true", name
        assert crib.findtext("size").replace(" ", "") == "(1,1)", name
        for other in beds:
            adult = things[other]
            assert entries(crib, "researchPrerequisites") == entries(adult, "researchPrerequisites"), name
        if not name.startswith("HSK_Crib_"):
            continue
        adult = things[beds[0]]
        assert crib.findtext("building/bed_crib").lower() == "true", name
        assert entries(crib, "stuffCategories") == entries(adult, "stuffCategories"), name
        assert sorted(c.tag for c in crib.findall("costList/*")) == sorted(
            c.tag for c in adult.findall("costList/*")
        ), name
        for field in (
            "constructionSkillPrerequisite", "building/bed_healPerDay", "building/bed_defaultMedical",
            "building/bed_caravansCanUse", "building/bed_slabBed", "statBases/BedRestEffectiveness",
            "statBases/MedicalTendQualityOffset", "statBases/ImmunityGainSpeedFactor",
            "statBases/SurgerySuccessChanceFactor",
        ):
            assert crib.findtext(field) == adult.findtext(field), (name, field)
    print(f"OK: {len(PAIRS)} crib families, {sum(map(len, PAIRS.values()))} adult beds")


if __name__ == "__main__":
    parser = ArgumentParser(description=__doc__)
    parser.add_argument("unified", type=Path, help="Path to Mods/Unified.xml from a patched game")
    check(parser.parse_args().unified)
