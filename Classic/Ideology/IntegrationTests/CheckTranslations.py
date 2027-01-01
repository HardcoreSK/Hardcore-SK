"""Verify Russian XML files that can load together in the HSK 1.7 profile."""
import json
from pathlib import Path
import xml.etree.ElementTree as ET


def modules_for_check(ideology, include_optional):
    manifest = ideology / "LocalModules" / "modules.json"
    modules = json.loads(manifest.read_text(encoding="utf-8-sig"))
    names = [item["folder"] for item in modules if include_optional or item["active"]]
    if "HSK_Custom_Compatibility" not in names:
        raise ValueError(f"Missing compatibility package in {manifest}")
    for name in names:
        mod = ideology / name
        if not (mod / "About" / "About.xml").is_file():
            raise ValueError(f"Missing local mod: {mod}")
        yield mod


def check_mod(mod, entries):
    load_file = mod / "LoadFolders.xml"
    if load_file.exists():
        folders = [li.text.strip("/") for li in ET.parse(load_file).findall("v1.7/li")]
        assert folders, f"No RimWorld 1.7 load folders in {mod}"
    else:
        folders = [""]
    paths = {}
    for folder in folders:
        root = mod / folder / "Languages" / "Russian"
        for path in sorted(root.rglob("*.xml")):
            relative = path.relative_to(root)
            # LoadedLanguage.TryRegisterFileIfNew ignores the second file,
            # even if it belongs to another conditional folder of this mod.
            name = relative.as_posix().casefold()
            if name in paths:
                raise ValueError(f"Shadowed translation file: {paths[name]} and {path}")
            paths[name] = path
            data = ET.parse(path).getroot()
            if data.tag != "LanguageData":
                raise ValueError(f"Unexpected language root in {path}")
            scope = relative.parts[:2] if relative.parts[0] == "DefInjected" else relative.parts[:1]
            for entry in data:
                key = (*scope, entry.tag)
                if key in entries:
                    raise ValueError(f"Duplicate {key} in {entries[key]} and {path}")
                entries[key] = path
    return len(paths)


def check(ideology, include_optional=False):
    entries = {}
    files = sum(check_mod(mod, entries) for mod in modules_for_check(ideology, include_optional))
    if not files:
        raise ValueError("No Russian translation files")
    return files, len(entries)


if __name__ == "__main__":
    root = Path(__file__).resolve().parents[1]
    print("Active mods", check(root))
    print("Including optional mods", check(root, include_optional=True))
