"""Rebase Vile clothing onto HSK 1.7 without replacing items in existing saves.

Run on a freshly extracted Pre-Industrial folder or rerun to validate it.
Use --check BEFORE.xml AFTER.xml to compare the game's merged Defs.
"""

import argparse
from pathlib import Path
import re
import xml.etree.ElementTree as ET
from xml.parsers import expat


ROOT = Path(__file__).resolve().parent
MOD = ROOT / "HMC Vile's Pre-Industrial"
APPAREL = MOD / "Defs/ThingDefs_Apparel"
CORE = ROOT.parents[2] / "Mods/Core_SK/Defs/ThingDefs_Apparel"
RENAME = {
    "Apparel_TribalHeaddress": "Vile_FrogmouthHelmet",
    "Apparel_PlateArmor": "Vile_MunitionHalfPlate",
    "Apparel_Jacket": "Vile_Topcoat",
    "CE_Apparel_TribalBackpack": "Vile_PackBasket",
    "Apparel_WarVeil": "Vile_ThatchedHat",
    "Apparel_TribalA": "Vile_StrawCape",
}
KEEP_HSK = {"Apparel_WarMask", "Apparel_CollarShirt", "Apparel_Parka", "Apparel_Duster"}
WORKWEAR = {
    "Apparel_TunicFine": "Vile_Kirtle",
    "Apparel_TunicPoor": "Vile_WorkTunic",
    "Apparel_RagDress": "Vile_BlacksmithApron",
}
OLD = RENAME.keys() | KEEP_HSK | WORKWEAR.keys()
NEW = set(RENAME.values()) | set(WORKWEAR.values())
REPAIRS = {"MendTextileApparel", "MendRepairArmor"}


def thing_spans(data):
    """Offsets of active ThingDefs only. Keep upstream whitespace, comments and BOM."""
    parser = expat.ParserCreate()
    starts, ends = [], []
    parser.StartElementHandler = lambda tag, _: starts.append(parser.CurrentByteIndex) if tag == "ThingDef" else None
    parser.EndElementHandler = lambda tag: ends.append(parser.CurrentByteIndex) if tag == "ThingDef" else None
    parser.Parse(data, True)
    for start, end in zip(starts, ends):
        if not data.startswith(b"</ThingDef>", end):
            raise ValueError("Unexpected self-closing ThingDef")
        stop = end + len(b"</ThingDef>")
        yield start, stop, ET.fromstring(data[start:stop])


def split_items(data):
    for start, stop, thing in reversed(list(thing_spans(data))):
        old = thing.findtext("defName")
        if old in KEEP_HSK:
            data = data[:start] + data[stop:]
        elif old in RENAME:
            segment = data[start:stop]
            key = f"<defName>{old}</defName>".encode()
            if segment.count(key) != 1:
                raise ValueError(old)
            segment = segment.replace(key, f"<defName>{RENAME[old]}</defName>".encode())
            if old == "Apparel_WarVeil":
                segment = segment.replace(b"<li>UpperOverdressCat</li>", b"<li>HeaddressCat</li>")
            data = data[:start] + segment + data[stop:]
    return data


def overlay(base, changes):
    # These three upstream operations only use field replacement and one-level merge.
    for field in changes:
        original = base.find(field.tag)
        if field.attrib.pop("Merge", "") == "True" and original is not None:
            overlay(original, field)
        elif original is None:
            base.append(field)
        else:
            base.insert(list(base).index(original), field)
            base.remove(original)


def workwear(patch):
    source = {thing.findtext("defName"): thing
              for era in ("Medieval", "Neolitic")
              for thing in ET.parse(CORE / f"Apparel_Body_NonArmor_{era}.xml").findall("ThingDef")}
    defs = ET.Element("Defs")
    for operation in ET.parse(patch).getroot():
        if operation.get("Class") != "SK.PatchOperationReplaceExtended":
            raise ValueError(f"Review new upstream operation in {patch}")
        old = re.fullmatch(r'Defs/ThingDef\[defName="(\w+)"\]', operation.findtext("xpath"))[1]
        item = source[old]
        overlay(item, operation.find("value"))
        item.find("defName").text = WORKWEAR[old]
        item.set("ParentName", "ApparelMedievalBase")
        if old == "Apparel_TunicFine":
            item.find("recipeMaker/researchPrerequisite").text = "Apparel_B3"
        if old == "Apparel_RagDress":
            # The apron no longer derives mood effects from a slave's ragged dress.
            offsets = item.find("equippedStatOffsets")
            for key in ("SocialImpact", "MentalBreakThreshold"):
                offsets.remove(offsets.find(key))
        defs.append(item)
    ET.indent(defs, space="\t")
    return ET.tostring(defs, encoding="utf-8", xml_declaration=True) + b"\n"


def build():
    patch = MOD / "Patches/ThingDefs_Apparel_Apparel.xml"
    repair = MOD / "Patches/Vile_Mending.xml"
    if repair.exists():
        ops = ET.parse(repair).getroot()
        expected = {f'Defs/RecipeDef[defName="{key}"]' for key in REPAIRS}
        if len(ops) != len(expected) or {op.findtext("xpath") for op in ops} != expected:
            raise ValueError(f"Review new upstream operations in {repair}")
    output = APPAREL / "Apparel_Vile_Workwear.xml"
    planned = {p: split_items(p.read_bytes()) for p in APPAREL.rglob("*.xml")}
    if patch.exists():
        planned[output] = workwear(patch)
    items = [t for data in planned.values() for t in ET.fromstring(data).findall("ThingDef")]
    names = [t.findtext("defName") for t in items]
    if OLD.intersection(names) or any(names.count(n) != 1 for n in NEW):
        raise ValueError("Unexpected item layout, check upstream edits")
    hat = next(t for t in items if t.findtext("defName") == "Vile_ThatchedHat")
    if hat.findtext("thingCategories/li") != "HeaddressCat":
        raise ValueError("Incorrect thatched hat category")
    for path, data in planned.items():
        if not path.exists() or path.read_bytes() != data:
            path.write_bytes(data)
            print(path.relative_to(MOD))
    if patch.exists():
        # All three operations have been materialized as independent Defs above.
        patch.unlink()
    if repair.exists():
        # HSK already handles these clothes via Apparel and its material and
        # tech filters. Vile's old category lists omit backpacks and lose the filters.
        repair.unlink()
    print("Vile apparel ready:", len(OLD), "HSK items preserved,", len(NEW), "new IDs")


def merged(path):
    defs = {}
    repair_defs = {}
    for item in ET.parse(path).getroot():
        key = item.findtext("defName")
        if item.tag == "RecipeDef" and key in REPAIRS:
            if key in repair_defs:
                raise ValueError("Duplicate " + key)
            repair_defs[key] = ET.canonicalize(ET.tostring(item), strip_text=True)
        if item.tag == "ThingDef" and key in OLD | NEW:
            if key in defs:
                raise ValueError("Duplicate " + key)
            defs[key] = item
    return defs, repair_defs


def check(before, after):
    base, base_repairs = merged(before)
    result, repairs = merged(after)
    if base_repairs.keys() != REPAIRS or base_repairs != repairs:
        raise ValueError("HSK mending recipes changed")
    if base.keys() != OLD or result.keys() != OLD | NEW:
        raise ValueError((OLD ^ base.keys(), (OLD | NEW) ^ result.keys()))
    for key in sorted(OLD):
        for field in ("label", "graphicData", "apparel", "recipeMaker", "statBases",
                      "equippedStatOffsets", "stuffCategories", "costList", "costStuffCount"):
            def value(item):
                node = item.find(field)
                return ET.canonicalize(ET.tostring(node), strip_text=True) if node is not None else ""
            if value(base[key]) != value(result[key]):
                raise ValueError(f"{key} changed: {field}")
    if result["Apparel_WarMask"].findtext("apparel/layers/li") != "StrappedHead":
        raise ValueError("War mask no longer uses the face slot")
    for key in sorted(NEW):
        t = result[key]
        if not t.findtext("recipeMaker/researchPrerequisite") or not t.findtext("recipeMaker/recipeUsers/li"):
            raise ValueError(f"{key} missing research or workbench")
        print(key, t.findtext("apparel/layers/li"), t.findtext("recipeMaker/researchPrerequisite"))
    print("Verified", len(base), "HSK items and", len(repairs), "repair recipes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", nargs=2, metavar=("BEFORE", "AFTER"))
    args = parser.parse_args()
    if args.check:
        check(*args.check)
    else:
        build()
