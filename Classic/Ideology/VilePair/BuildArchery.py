"""Adapt a fresh Vile's Pre-Industrial export to HSK's existing archery.

Run after extracting MikeMyMan/VilesMods b15ec2a, before copying to a test
installation. Only the local export is writable. Existing colony bills refer
to HSK's original weapon, projectile and recipe IDs, including NoVile IDs.
"""
import argparse
from copy import deepcopy
from difflib import unified_diff
from pathlib import Path
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parent / "HMC Vile's Pre-Industrial"
WEAPONS = ROOT / "Defs/ThingDefs_Weapons"
PATCHES = ROOT / "Patches"
CHANGES = PATCHES / "ThingDefs_Weapons_Weapons_Crossbows.xml"
BOWS = PATCHES / "ThingDefs_Weapons_Weapons_Bows.xml"
AMMO = PATCHES / "Ammo_Patch.xml"
QUARRELS = WEAPONS / "Ammo/01_VileBolts.xml"
HEAVY = WEAPONS / "01_BowsCrossbows.xml"
REPEATER = ROOT / "Economy/Defs/ThingDefs_Weapons/Repeater.xml"
ARMORY = "HSK_BowyerTable"
FALLBACK = PATCHES / "HSK_BowyerFallback.xml"
LIGHT_FILES = ("Defs/Ammo/Bolts_Light.xml", "Patches/Core_SK/Arbalest.xml")


def save(path, root):
    ET.indent(root, space="  ")
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="\n") as f:
        f.write('<?xml version="1.0" encoding="utf-8"?>\n')
        f.write(ET.tostring(root, encoding="unicode") + "\n")


def node(parent, name, text, **attrs):
    child = ET.SubElement(parent, name, **attrs)
    child.text = text
    return child


def bench(owner):
    users = ET.SubElement(owner, "recipeUsers", Inherit="False")
    node(users, "li", ARMORY)


def bowyer_fallback():
    # The table belongs to an optional module. With it disabled, remove only
    # these five overrides so HSK and CE supply the normal recipe users.
    patch = ET.Element("Patch")
    rule = ET.SubElement(patch, "Operation", Class="PatchOperationConditional")
    node(rule, "xpath", f'Defs/ThingDef[defName="{ARMORY}"]')
    missing = ET.SubElement(rule, "nomatch", Class="PatchOperationRemove")
    users = f'recipeUsers[li="{ARMORY}"]'
    node(missing, "xpath",
         f'Defs/ThingDef[defName="Vile_HeavyArbalest" or defName="Vile_RepeatingCrossbow"]/recipeMaker/{users}'
         ' | Defs/RecipeDef[defName="MakeAmmo_Bolt_Broadhead" or defName="MakeAmmo_Bolt_Bodkin"'
         f' or defName="MakeAmmo_Bolt_Light_Venom"]/{users}')
    save(FALLBACK, patch)


def standalone(changes, root, repeating):
    # Reuse the artwork and shooting data of Vile's replacements. No patch
    # touches Arbalest, Norbal_Scorpion, Crossbow or their old ammo sets.
    vanilla = "Norbal_Scorpion" if repeating else "Arbalest"
    source = changes[f'Defs/ThingDef[defName="{vanilla}"]']
    weapon = ET.SubElement(root, "ThingDef", ParentName="RangedWeaponMedievalBase")
    node(weapon, "defName", "Vile_RepeatingCrossbow" if repeating else "Vile_HeavyArbalest")
    for key in ("label", "description", "graphicData"):
        weapon.append(deepcopy(source.find(key)))
    node(weapon, "soundInteract", "Crossbow_I_hold")
    node(ET.SubElement(weapon, "stuffCategories"), "li", "WoodLogs" if repeating else "StrongMetallic")
    node(weapon, "costStuffCount", "55" if repeating else "30")
    node(ET.SubElement(weapon, "costList"), "ComponentMedieval", "10" if repeating else "12")
    stats = deepcopy(source.find("statBases"))
    stats.attrib.pop("Merge", None)
    node(stats, "WorkToMake", "8500" if repeating else "9000")
    if not repeating:
        node(stats, "RangedWeapon_Cooldown", "1.3")
    weapon.append(stats)
    node(ET.SubElement(weapon, "weaponTags"), "li", "CE_Bow")
    node(ET.SubElement(weapon, "weaponClasses"), "li", "ShortShots")
    node(weapon, "tradeability", "Sellable")
    verbs = deepcopy(source.find("verbs"))
    if repeating:
        verbs.find("li/defaultProjectile").text = "Projectile_LightBolt"
        # A nonzero interval keeps CE's burst state advancing on each shot.
        verbs.find("li/ticksBetweenBurstShots").text = "6"
    weapon.append(verbs)
    comps = deepcopy(source.find("comps"))
    comps.find("li/ammoSet").text = "Vile_RepeaterBolts" if repeating else "Vile_HeavyBolts"
    if repeating:
        # Two shots are already defined by the verb. CE rejects an identical alternate burst.
        ET.SubElement(comps, "li", Class="CombatExtended.CompProperties_FireModes")
    weapon.append(comps)
    recipe = ET.SubElement(weapon, "recipeMaker")
    node(recipe, "researchPrerequisite", "Bow_B2")
    node(ET.SubElement(recipe, "skillRequirements", Inherit="False"), "Crafting", "7")
    bench(recipe)
    node(ET.SubElement(weapon, "thingCategories"), "li", "CrossbarRanged")


def add_set(root, name, label, pairs):
    group = ET.SubElement(root, "CombatExtended.AmmoSetDef")
    node(group, "defName", name)
    node(group, "label", label)
    ammo = ET.SubElement(group, "ammoTypes")
    for item, projectile in pairs:
        node(ammo, item, projectile)


def specialty(source, root, kind, projectile):
    # Inherit trade/crafting tags from AmmoBoltBase, patched by HSKBowyer.
    item = deepcopy(source["Ammo_Bolt_" + kind])
    item.set("ParentName", "AmmoBoltBase")
    shot = deepcopy(source["Projectile_" + projectile])
    shot.set("ParentName", "BaseBoltProjectile")
    recipe = deepcopy(source["MakeAmmo_Bolt_" + kind])
    if kind == "Light_Venom":
        node(item.find("statBases"), "Mass", "0.07")
        node(item.find("statBases"), "Bulk", "0.05")
        node(shot.find("projectile"), "speed", "62")
        shot.find("projectile/preExplosionSpawnThingDef").text = "Ammo_Bolt_Light"
        node(recipe, "researchPrerequisite", "Bow_B2")
        node(recipe, "targetCountAdjustment", "60")
    # Use the same wood filter as HSK bolts, not a single tree species.
    for options in recipe.findall("ingredients/li/filter") + [recipe.find("fixedIngredientFilter")]:
        wood = options.find("thingDefs/li[.='WoodLog']")
        if wood is not None:
            defs = options.find("thingDefs")
            defs.remove(wood)
            if not len(defs):
                options.remove(defs)
            categories = options.find("categories")
            if categories is None:
                categories = ET.SubElement(options, "categories")
            node(categories, "li", "Wooden")
    bench(recipe)
    root.extend((item, shot, recipe))


def build(economy):
    source = {t.findtext("defName"): t for t in ET.parse(QUARRELS).getroot()}
    changes = {o.findtext("xpath"): o.find("value") for o in ET.parse(CHANGES).getroot()}
    originals = [economy / "1.6/NoVile" / rel for rel in LIGHT_FILES]
    if not all(p.is_file() for p in originals):
        raise ValueError(f"Expected HSKMoreBalanceEconomy/1.6/NoVile in {economy}")
    if changes:
        heavy, ammo, repeat = (ET.Element("Defs") for _ in range(3))
        standalone(changes, heavy, False)
        standalone(changes, repeat, True)
        add_set(ammo, "Vile_HeavyBolts", "siege crossbow bolts", [
            ("Ammo_Bolt_Metallic", "Projectile_MetallicBolt"),
            ("Ammo_Bolt_Broadhead", "Projectile_BroadheadBolt"),
            ("Ammo_Bolt_Bodkin", "Projectile_BodkinBolt"),
        ])
        add_set(repeat, "Vile_RepeaterBolts", "repeating crossbow bolts", [
            ("Ammo_Bolt_Light", "Projectile_LightBolt"),
            ("Ammo_Bolt_Light_Venom", "Projectile_LightVenomBolt"),
        ])
        categories = ET.parse(AMMO).findall(".//CombatExtended.AmmoCategoryDef")
        if {c.findtext("defName") for c in categories} != {"BroadheadArrow", "BodkinArrow"}:
            raise ValueError("Check upstream ammunition categories")
        ammo.extend(categories)
        specialty(source, ammo, "Broadhead", "BroadheadBolt")
        specialty(source, ammo, "Bodkin", "BodkinBolt")
        specialty(source, repeat, "Light_Venom", "LightVenomBolt")
        for path, defs in ((HEAVY, heavy), (QUARRELS, ammo), (REPEATER, repeat)):
            save(path, defs)
        # Retain these source paths as explicit empty overrides for updates
        # installed on top of a previous export. Never remove the Norbal bow.
        for path in (AMMO, BOWS, CHANGES):
            empty = ET.Element("Patch")
            empty.append(ET.Comment(" Keep HSK archery. Vile models and bolt sets have independent Defs. "))
            save(path, empty)
    elif not REPEATER.is_file():
        raise ValueError("Missing Vile crossbow source and converted definitions")

    # Economy disables its NoVile folder on this packageId. Mirror these
    # definitions only when Economy is present, leaving all saved IDs intact.
    for relative, original in zip(LIGHT_FILES, originals):
        target = ROOT / "Economy" / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(original.read_bytes())
    bowyer_fallback()
    for path in (HEAVY, QUARRELS, REPEATER, BOWS, CHANGES, AMMO, FALLBACK):
        ET.parse(path)


def check(before, after):
    """Compare resolved 1.7 Unified XML exports. No installation or writes."""
    def index(path):
        result = {}
        for element in ET.parse(path).getroot():
            name = element.findtext("defName")
            if name:
                result.setdefault((element.tag, name), []).append(element)
        return result

    def one(defs, key):
        matches = defs.get(key, [])
        if len(matches) != 1:
            raise ValueError(f"{key} expected once, got {len(matches)}")
        return matches[0]

    def canonical(element):
        return ET.canonicalize(ET.tostring(element, encoding="unicode"), strip_text=True)

    baseline = index(before)
    candidate = index(after)
    weapons = "Bow_Short Bow_Great Bow_Recurve NorbalBow_Grape Bow_Compound " \
              "Crossbow Arbalest Norbal_Scorpion Crossbow_Compound"
    expected = {("ThingDef", name) for name in weapons.split()}
    for ammo_set in ("AmmoSet_Arrow", "AmmoSet_StreamlinedArrow", "AmmoSet_Bolt", "AmmoSet_LightBolt"):
        key = ("CombatExtended.AmmoSetDef", ammo_set)
        expected.add(key)
        for link in one(baseline, key).find("ammoTypes"):
            expected.add(("ThingDef", link.tag))
            expected.add(("ThingDef", link.text))
            expected.add(("RecipeDef", "Make" + link.tag))
    changed = []
    for key in sorted(expected):
        old = canonical(one(baseline, key))
        new = canonical(one(candidate, key))
        if old != new:
            changed.append(key)
            print("\n".join(unified_diff(old.split("><"), new.split("><"), key[1], key[1], n=1)))
    if changed:
        raise ValueError(f"Original HSK archery changed: {changed}")
    print(f"Verified {len(expected)} original weapon, ammo, projectile, ammo set and recipe definitions.")
    with_bowyer = ("ThingDef", ARMORY) in candidate
    for weapon in ("Vile_HeavyArbalest", "Vile_RepeatingCrossbow"):
        item = one(candidate, ("ThingDef", weapon))
        ammo = one(candidate, ("CombatExtended.AmmoSetDef", item.findtext("comps/li/ammoSet")))
        if item.findtext("verbs/li/defaultProjectile") not in [link.text for link in ammo.find("ammoTypes")]:
            raise ValueError(f"{weapon}: default projectile missing from CE ammo set")
        recipes = [item.find("recipeMaker")]
        for link in ammo.find("ammoTypes"):
            one(candidate, ("ThingDef", link.text))
            one(candidate, ("ThingDef", link.tag))
            key = ("RecipeDef", "Make" + link.tag)
            if key not in expected:
                recipes.append(one(candidate, key))
        for recipe in recipes:
            users = [li.text for li in recipe.findall("recipeUsers/li")]
            benches = [ARMORY] if with_bowyer else ["ElectricSmithy", "FueledSmithy"]
            if not with_bowyer and recipe.tag == "RecipeDef":
                benches.append("CraftingSpot")
            if sorted(users) != sorted(benches) or recipe.findtext("researchPrerequisite") != "Bow_B2":
                raise ValueError(f"{weapon}: check recipe {recipe.findtext('defName', weapon)}")
        print(weapon, ammo.findtext("defName"), len(recipes), "bowyer recipes" if with_bowyer else "HSK recipes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--economy", type=Path, default=Path("G:/Games/HSK/Mods/HSKMoreBalanceEconomy"))
    parser.add_argument("--check", type=Path, nargs=2, metavar=("BEFORE", "AFTER"),
                        help="read-only comparison of two Unified.xml exports")
    args = parser.parse_args()
    if args.check:
        check(*args.check)
    else:
        build(args.economy)
