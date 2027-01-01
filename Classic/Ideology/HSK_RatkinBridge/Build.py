"""Сборка двух пакетов на основе проверенного выпуска NewRatkinPlus 1.7."""
import argparse
from copy import deepcopy
from hashlib import sha256
from pathlib import Path
import re
import shutil
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
OLD = HERE.parents[2] / "Mods/RatkinRaceHSK/1.6/Patches/HSK_Generated/Defs"
SOURCE = "425062fb453e03868a7f35ee6e6ade8c0a68f43a0f6aeca7468dac21d93a8ba4"
# В ХСК названия исследований отличаются от ванильных даже при совпадении defName.
TECH = dict(Carpentry="Greatbow", Agriculture="Food_Plants_A1", Smithing="Smithing",
            Tailoring="Ratkin_Apparel_B1", FoodPreservation="Pemmican", Metallurgy="Metals_C1",
            SwordAndShield="LongBlades", FunctionalApparel="Ratkin_Apparel_B2",
            AdvancedApparel="Ratkin_Apparel_C1", Fortification="Ballista_B1",
            NobleApparel="NobleApparel", RatkinEngineering="Machining",
            GearMechanics="Rifles_C3", ObservationAndSurveying="PrecisionRifling",
            DragonFlame="ChargedShot", OrbitalEquipment="ReconArmor",
            AngryRatProject="ChargedShot", CrusaderArmor="Ratkin_Armor_D1")
# Зависимости от реальных боеприпасов и возраста колониста.
GATES = {
    "RK_Weapon_BFR": "PrecisionRifling",
    "RK_Weapon_Bolter": "Rifles_C3", "RK_Weapon_RatHolicGun": "MultibarrelWeapons",
    "RK_PrototypePulseRifle": "Charge_weapons_D",
    "RK_Weapon_Arbalest": "Bow_B2 Ballista_B1",
    "RK_AutoCrossBow": "Bow_C1 Machining", "RK_Crossbow": "Greatbow",
    "RK_Rifle": "Rifles_C1", "RK_SniperRifle": "Sniper_rifles_C1",
    "RK_Weapon_SawedOff": "GasOperation",
    "RK_ApparelAttr_PlateHelmBase": "Ratkin_Armor_B1 PlateArmor",
    "RK_Plate": "Ratkin_Armor_B1 PlateArmor",
    "RK_ApparelAttr_ShieldDeflect_Heavy_Static": "Ratkin_Armor_B1 PlateArmor",
    "RK_ApparelAttr_ShieldDeflect_Tower_Static": "Ratkin_Armor_B1 PlateArmor Metals_C1",
    "RK_ApparelAttr_ShieldDeflect_Wooden_Static": "Ratkin_Armor_B1",
    "RK_Apparel_ChildrenWinterRobe": "Ratkin_Apparel_B2",
    "RK_BulletProofHelmet": "Ratkin_Apparel_C1",
    "RK_ResearchGlasses": "Ratkin_Apparel_C1",
    "RK_RoyalRobe": "NobleApparel Ratkin_Apparel_C1", "RK_RoyalCrown": "NobleApparel PlateArmor",
    "RK_Weapon_ProtoChainSword": "Melee_C2", "RK_Weapon_ProtoFlameChainSword": "Melee_D1",
    "RK_BaseArtilleryBuilding_Cannon": "Mortars GunPowderTech",
    "RK_Building_Cannon": "Mortars GunPowderTech",
    "RK_HamsterWheelGenerator": "Renewable_energy_C2",
    "RK_ElectricSmithy": "Metals_C1 Electricity", "RK_FueledSmithy": "Metallurgy_B2",
    "RK_ElectricTailoringBench": "Ratkin_Apparel_B2 Electricity",
    "RK_HandTailoringBench": "Ratkin_Apparel_B1",
    "Make_RK_StrawberryBeer": "Brewing", "Make_RK_StrawberryBeer_Bulk": "Brewing",
}

# Ферротитан и заводские комплектующие не должны блокировать средневековое ремесло.
# costStuffCount (основной материал на выбор) сохраняется отдельно.
COSTS = {
    "RK_WoodenShield": dict(ComponentMedieval=2),
    "RK_HeavyShield": dict(ComponentMedieval=6),
    "RK_TowerShield": dict(Steel=40, ComponentMedieval=8),
    "RK_Plate": dict(ComponentMedieval=8),
    "RK_ApparelAttr_PlateHelmBase": dict(ComponentMedieval=3),
    "RK_RoyalCrown": dict(SilverBar=5, ComponentMedieval=2),
    "RK_CrossBack": dict(ComponentMedieval=1),
    "RK_Backpack": dict(ComponentMedieval=2),
    "RK_OutdoorBackpack": dict(ComponentMedieval=3),
    "RK_ExplorerWear": dict(ComponentMedieval=3),
    "RK_GaurdenUniform": dict(Steel=35),
    "RK_SistersDerss": dict(Flaxcloth=35, SilverBar=2),
    "RK_SistersVeil": dict(Flaxcloth=20, SilverBar=1),
    "RK_LightLance": dict(WroughtIron=25),
    "RK_TwoHanded": dict(ComponentMedieval=4, SilverBar=2, WoodPlank=35),
    "RK_HeavyLance": dict(ComponentMedieval=5, WoodPlank=20),
    "RK_Crossbow": dict(WoodPlank=25, WroughtIron=25, ComponentMedieval=6),
}


def catalogue(root):
    files = sorted(f for f in root.rglob("*") if f.is_file() and ".DepotDownloader" not in f.parts)
    return "".join(f"{sha256(f.read_bytes()).hexdigest()}  {f.relative_to(root).as_posix()}\n"
                   for f in files).encode()


def legacy():
    """Читаем только отдельные поля прежних замен. Никаких старых DLL и полных Def."""
    data = {}
    for folder in ("ThingsDefs", "ThingDefs_Building"):
        for path in sorted((OLD / folder).glob("*.xml")):
            for op in ET.parse(path).findall("Operation"):
                match = re.fullmatch(r'Defs/ThingDef\[(?:defName|@Name)="([^"]+)"\]', op.findtext("xpath", ""))
                value = op.find("value")
                if match and value is not None:
                    data[match[1]] = value[0] if op.get("Class") == "PatchOperationReplace" else value
    if "RK_Crossbow" not in data:
        raise ValueError(f"Нет старой адаптации в {OLD}")
    return data


def write_xml(file, root):
    ET.indent(root, space="\t")
    ET.ElementTree(root).write(file, encoding="utf-8", xml_declaration=True)


def set_field(node, key, value):
    for old in node.findall(key):
        node.remove(old)
    if isinstance(value, ET.Element):
        node.append(deepcopy(value))
    elif isinstance(value, list):
        field = ET.SubElement(node, key, Inherit="False")
        for item in value:
            ET.SubElement(field, "li").text = item
    else:
        ET.SubElement(node, key).text = value


def gate(node, tech):
    for key in ("researchPrerequisite", "researchPrerequisites"):
        for elem in node.findall(key):
            node.remove(elem)
    if " " in tech or node.tag == "ThingDef":
        set_field(node, "researchPrerequisites", tech.split())
    else:
        set_field(node, "researchPrerequisite", tech)


def adjust(node, name, old):
    for field in node.iter():
        if field.text and field.text.strip().startswith("RK_Research_") and field.tag != "defName":
            field.text = TECH[field.text.strip().removeprefix("RK_Research_")]
    maker = node.find("recipeMaker")
    if maker is None and name in ("RK_Weapon_ProtoChainSword", "RK_Weapon_ProtoFlameChainSword"):
        maker = ET.SubElement(node, "recipeMaker")
    req = GATES.get(name)
    if old is not None:
        for key in ("costList", "costStuffCount", "stuffCategories"):
            part = old.find(key)
            if part is not None:
                set_field(node, key, part)
        for key in ("WorkToMake", "WorkToBuild"):
            work = old.findtext("statBases/" + key)
            if work and node.find("statBases") is not None:
                set_field(node.find("statBases"), key, work)
        if maker is not None:
            for key in ("recipeUsers", "workSpeedStat", "skillRequirements"):
                part = old.find("recipeMaker/" + key)
                if part is not None:
                    set_field(maker, key, part)
            inherited = old.findtext("recipeMaker/researchPrerequisite")
            if inherited and inherited.startswith("Ratkin_") and not req:
                req = inherited
    if name in COSTS:
        costs = ET.Element("costList", Inherit="False")
        for material, count in COSTS[name].items():
            ET.SubElement(costs, material).text = str(count)
        set_field(node, "costList", costs)
    if name in ("RK_PlateHelmA", "RK_PlateHelmB", "RK_PlateHelmC"):
        node.remove(node.find("costList"))  # крепёж уже учтён у родителя
    if req:
        gate(maker if maker is not None else node, req)
    if name.startswith("Make_RK_StrawberryBeer"):
        # Brewery получает эти же рецепты через авторский RecipePatch.
        set_field(node, "recipeUsers", ["ElectricBrewery"])
    if name in ("RK_Recipe_Hardtack", "RK_Recipe_HardtackBulk"):
        set_field(node, "recipeUsers", ["FueledStove", "ElectricStove", "ElectricStove_Pro"])
    if name == "RK_Ammo_WyvernFire":
        set_field(maker, "recipeUsers", ["AdvWeaponCraftingWorkTable"])
    if name == "Ratkin":
        set_field(node.find("race"), "baseHungerRate", "0.9")
    if name == "RK_HamsterWheelGenerator":
        # Эффект строительства определяется материалом каркаса.
        node.remove(node.find("constructEffect"))
    if name == "RK_Research_SeparationMechanics":
        # Код Comp_BFRAmmoToggle проверяет именно этот проект.
        node.set("ParentName", "IndustrialBase")
        set_field(node, "tab", "Weapon_SK")
        set_field(node, "prerequisites", ["PrecisionRifling"])
        set_field(node, "researchViewX", "15.5")
        set_field(node, "researchViewY", "32.5")
        set_field(node, "techLevel", "Industrial")


def shared_files(base):
    load = base / "LoadFolders.xml"
    root = ET.parse(load).getroot()
    for version in ("v1.5", "v1.6"):
        root.remove(root.find(version))
    write_xml(load, root)
    about = base / "About/About.xml"
    root = ET.parse(about).getroot()
    versions = root.find("supportedVersions")
    for v in list(versions):
        if v.text != "1.7":
            versions.remove(v)
    ET.SubElement(root.find("loadAfter"), "li").text = "skyarkhangel.hsk"
    before = root.find("loadBefore")
    if before is None:
        before = ET.SubElement(root, "loadBefore")
    ET.SubElement(before, "li").text = "skyarkhangel.hsk.core"
    write_xml(about, root)
    # Галеты наследуют запрет и ингредиенты от MealBase. Плиты перечислены у рецепта.
    path = base / "1.6/Patches/Food_Patch.xml"
    root = ET.parse(path).getroot()
    for op in list(root):
        if op.find("value/li[.='RK_Recipe_Hardtack']") is not None:
            root.remove(op)
    comps = root.find("Operation/value/comps")
    for comp in list(comps):
        if comp.get("Class") in ("CompProperties_Forbiddable", "CompProperties_Ingredients"):
            comps.remove(comp)
    write_xml(path, root)


def lab_config(path):
    root = ET.parse(path).getroot()
    active = root.find("activeMods")
    mods = [li.text.lower() for li in active]
    required = {i.text.lower() for i in ET.parse(HERE / "About/About.xml").findall("modDependencies/li/packageId")}
    race = "solaris.ratkinracemod"
    local = "hsk.local.ratkinbridge"
    missing = (required | {"skyarkhangel.hsk", "skyarkhangel.hsk.core"}) - {race} - set(mods)
    if missing or race in mods or local in mods or len(set(mods)) != len(mods):
        raise ValueError(f"Нужен профиль ХСК без повторов и Ratkin. Отсутствуют {sorted(missing)}")
    index = mods.index("skyarkhangel.hsk") + 1
    if index > mods.index("skyarkhangel.hsk.core"):
        raise ValueError("Нарушена очередность модулей Core SK")
    entry = ET.Element("li")
    entry.text = race
    active.insert(index, entry)
    ET.SubElement(active, "li").text = local
    return root


def prepare(src, dest, config=None):
    if src in dest.parents or HERE in dest.parents:
        raise ValueError("Каталог результата должен находиться вне исходников")
    for extra in (HERE / "Anomaly/Languages").rglob("*.xml"):
        if (HERE / extra.relative_to(HERE / "Anomaly")).exists():
            raise ValueError(f"Файл затеняет основной перевод: {extra}")
    for name in ("Assemblies/NewRatkin.CombatExtended.dll", "About/About.xml", "Patches/20_CE_Weapons.xml"):
        if not (HERE / name).is_file():
            raise FileNotFoundError(name)
    if sha256(catalogue(src)).hexdigest() != SOURCE:
        raise ValueError("Нужен оригинал Workshop 1578693166, манифест 6120868942894364985")
    if dest.exists():
        raise FileExistsError(f"Укажите новую папку для результата: {dest}")
    profile = lab_config(config) if config is not None else None
    legacy_fields = legacy()
    base = dest / "Ratkin17"
    shutil.copytree(src, base, ignore=shutil.ignore_patterns(
        ".DepotDownloader", "Released", "1.5", "Source", "Russian", "ResearchPatch.xml"))
    # Без смешивания двух версий NewRatkin.dll. SYS.dll остаётся в общей папке.
    (base / "1.6/Assemblies/NewRatkin.dll").unlink()
    shared_files(base)
    mapping = []
    used = set()
    materials = set()
    for path in sorted((base / "1.6/Defs").rglob("*.xml")):
        root = ET.parse(path).getroot()
        before = ET.tostring(root)
        for node in list(root):
            name = node.findtext("defName", node.get("Name", ""))
            if path.name == "ResearchProjects.xml" and node.tag in ("ResearchTabDef", "ResearchProjectDef") and name != "RK_Research_SeparationMechanics":
                root.remove(node)
                continue
            old = legacy_fields.get(name) if node.tag == "ThingDef" else None
            if old is not None:
                used.add(name)
            if name in COSTS and node.tag == "ThingDef":
                materials.add(name)
            adjust(node, name, old)
            if name in GATES:
                mapping.append((name, GATES[name]))
        if before != ET.tostring(root):
            write_xml(path, root)
    missing = (set(GATES) - dict(mapping).keys()) | (set(COSTS) - materials)
    if missing:
        raise ValueError(missing)
    for folder in ("About", "Anomaly", "Assemblies", "Data", "Languages", "Patches", "Textures"):
        shutil.copytree(HERE / folder, dest / HERE.name / folder)
    shutil.copyfile(HERE / "LoadFolders.xml", dest / HERE.name / "LoadFolders.xml")
    if profile is not None:
        write_xml(dest / "ModsConfig.lab.xml", profile)
    for path in dest.rglob("*.xml"):
        ET.parse(path)
    (dest / "SHA256SUMS").write_bytes(catalogue(dest))
    print(f"Перенос полей из {len(used)} определений. Явных ступеней: {len(mapping)}.")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("workshop", type=Path)
    cli.add_argument("output", type=Path)
    cli.add_argument("--config", type=Path, help="Сохранить отдельный пример порядка для стенда")
    args = cli.parse_args()
    prepare(args.workshop.resolve(), args.output.resolve(), args.config)
