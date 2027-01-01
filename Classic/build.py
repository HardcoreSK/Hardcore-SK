"""Verify and package HSK Classic with or without Ideology."""

import argparse
from pathlib import Path
import xml.etree.ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile
from localize import RussianProfile


CLASSIC = Path(__file__).resolve().parent
ROOT = CLASSIC.parent
CORE = "ludeon.rimworld"


def profile_dir(ideology):
    return CLASSIC / "Ideology" if ideology else CLASSIC


def verify_profile(ideology=False):
    directory = profile_dir(ideology)
    full = ET.parse(ROOT / "ModsConfig.xml")
    classic = ET.parse(directory / "ModsConfig.xml")
    manifest = ET.parse(directory / "hsk_manifest.xml")
    dlcs = ["Ideology"] if ideology else []
    if manifest.find("DlcRequirements") is None or [
        entry.get("Id") for entry in manifest.findall("DlcRequirements/Dlc")
    ] != dlcs:
        raise ValueError(f"{directory.name} requires exactly these expansions: {dlcs}")
    game_packages = {CORE, *(f"{CORE}.{name.lower()}" for name in dlcs)}
    compatibility = "Compatibility/RimWorld"
    if manifest.find(compatibility).attrib != ET.parse(ROOT / "hsk_manifest.xml").find(compatibility).attrib:
        raise ValueError("Classic must support the same RimWorld version as the full pack")
    version = full.findtext("version")
    if not version.startswith("1.7.") or classic.findtext("version") != version:
        raise ValueError("Check the RimWorld 1.7 profile versions")

    folders = {}
    dependencies = {}
    for path in (ROOT / "Mods").glob("*/About/About.xml"):
        about = ET.parse(path)
        name = about.findtext("packageId", "").strip().lower()
        if not name or name in folders:
            raise ValueError(f"Missing or duplicate packageId in {path}")
        folders[name] = path.parent.parent
        group = about.find("modDependenciesByVersion/v1.7")
        if group is None:
            group = about.find("modDependencies")
        dependencies[name] = set() if group is None else {
            entry.text.strip().lower() for entry in group.findall("li/packageId")
        }

    expansions = [node.text for node in full.findall("knownExpansions/li")]
    if expansions != [node.text for node in classic.findall("knownExpansions/li")]:
        raise ValueError("Keep the full knownExpansions list to prevent automatic activation")
    # These two mods depend on Royalty and Biotech content without declaring it.
    excluded = set(expansions) - game_packages
    excluded.update({"zuoyao.simplemonumentquest", "zylle.childboodbackstories"})
    # Only the Ideology template retired Skynet. The full upstream pack and
    # the standalone no-DLC Classic template still ship it.
    if ideology:
        excluded.add("skyarkhangel.skynet")
    while True:
        blocked = {name for name, deps in dependencies.items() if deps & excluded}
        if blocked <= excluded:
            break
        excluded.update(blocked)

    expected = [node.text for node in full.findall("activeMods/li") if node.text not in excluded]
    expected.append("hskclassic.laststand")
    active = [node.text for node in classic.findall("activeMods/li")]
    if active != expected or len(active) != len(set(active)) or not game_packages.issubset(active):
        raise ValueError(f"Check {directory}/ModsConfig.xml order and package IDs: {set(expected) ^ set(active)}")
    for name in active:
        if name in game_packages:
            continue
        if name not in folders or name.startswith(CORE + "."):
            raise ValueError(f"Missing mod or unexpected DLC: {name}")
        missing = dependencies[name].difference(active)
        if missing:
            raise ValueError(f"{name} requires {missing}")
    return [folders[name] for name in active if name not in game_packages]


def profile_files(ideology=False):
    # Only pack HSK presets. A checkout used for playing can also contain local
    # preferences, caches and the full pack's ModsConfig.xml.
    config = ROOT / "Config"
    presets = sorted(config.glob("Mod_*.xml"))
    if not presets:
        raise ValueError("Missing HSK mod presets in Config")
    files = {Path("Config/ModsConfig.xml"): profile_dir(ideology) / "ModsConfig.xml"}
    for path in [*presets, config / "KeyPrefs.xml"]:
        ET.parse(path)
        # Match the actual mod directory on case-sensitive filesystems.
        name = path.name.replace("Mod_Ignorance Is Bliss_", "Mod_Ignorance is Bliss_")
        files[Path("Config") / name] = path
    for name in ("options.txt", "pawnslots.txt"):
        path = ROOT / "CharacterEditor" / name
        if not path.is_file():
            raise FileNotFoundError(path)
        files[path.relative_to(ROOT)] = path
    return files


def build_archive(destination, mods, profile, ideology=False):
    if any((ROOT / name) in destination.resolve().parents for name in ("Mods", "Config", "CharacterEditor")):
        raise ValueError("Choose a destination outside the packaged folders")
    russian = RussianProfile(ideology=ideology)
    edition = "Ideology" if ideology else "Classic"
    with ZipFile(destination, "x", compression=ZIP_DEFLATED, compresslevel=1) as archive:
        for folder in mods:
            for path in folder.rglob("*"):
                if ".git" in path.parts or not path.is_file() or path.is_symlink():
                    continue
                relative = path.relative_to(ROOT)
                localized = russian.compile(relative, path) if path.suffix.lower() == ".xml" else None
                if localized is None:
                    archive.write(path, relative)
                elif localized:
                    archive.writestr(relative.as_posix(), localized)
        # Keep a ready-to-play cross-platform profile and a pristine copy for
        # restoring missing files without overwriting existing player settings.
        for relative, path in profile.items():
            for folder in (edition + "Data", edition + "Defaults"):
                archive.write(path, Path(folder) / relative)
        for name in ("hsk_manifest.xml", f"Start-{edition}.cmd", "README.md"):
            archive.write(profile_dir(ideology) / name, name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ideology", action="store_true", help="Enable Ideology as the only expansion")
    parser.add_argument("--zip", type=Path, help="Create a new mod-only ZIP for manual installation")
    args = parser.parse_args()
    mods = verify_profile(ideology=args.ideology)
    profile = profile_files(ideology=args.ideology)
    edition = "Ideology" if args.ideology else "no expansions"
    print(f"RimWorld Core + {len(mods)} mods, {edition}")
    print(f"{sum(path.name.startswith('Mod_') for path in profile)} mod presets, key bindings and Character Editor")
    if args.zip:
        build_archive(args.zip, mods, profile, ideology=args.ideology)
