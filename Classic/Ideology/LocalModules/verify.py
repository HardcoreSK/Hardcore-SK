"""Verify the split HSK modules. Pass --game to check the installed profile too."""
import argparse
from hashlib import sha256
import json
import subprocess
import sys
from pathlib import Path
import xml.etree.ElementTree as ET


IDEOLOGY = Path(__file__).resolve().parents[1]
LOGISTICS = "hsk.logistics"
CORE = "ludeon.rimworld"
EXPANSIONS = tuple(f"{CORE}.{name}" for name in ("royalty", "ideology", "biotech", "anomaly"))
# These separate projects are not built or distributed by LocalModules.
INDEPENDENT = {"HSK_Logistics", "HSK_InsectoidSwarm", "HSK_RatkinBridge"}
RACE = "solaris.ratkinracemod"
BRIDGE = "hsk.local.ratkinbridge"
# SHA-256 of the sorted relative file manifest of the prepared Workshop snapshot.
RATKIN_BASE = "484fb82b9c918010c31a934344bba8482409dcfad2036452f8f371b915fca333"
CONTENT = {"Assemblies", "Defs", "Languages", "Patches", "Sounds", "Textures", "AssetBundles"}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def unique(values, context):
    seen = set()
    for value in values:
        key = value.strip().casefold()
        require(key and key not in seen, f"{context}: empty or duplicate {value!r}")
        seen.add(key)
    return seen


def ids(xml, path):
    return [node.text.strip().casefold() for node in xml.findall(path)]


def runtime(mod):
    # The migration tables and the Russian lexicon are read from Source at runtime.
    require(mod.is_dir(), f"Missing mod folder: {mod}")
    for path in mod.rglob("*"):
        rel = path.relative_to(mod)
        if not path.is_file() or path.name.startswith(".") or path.suffix == ".md":
            continue
        if rel.parts[0] == "Source" and path.suffix not in {".tsv", ".txt"}:
            continue
        yield rel


def check_package(mod, row):
    about = ET.parse(mod / "About/About.xml").getroot()
    require(about.tag == "ModMetaData", f"{mod}: invalid About root")
    require(ids(about, "packageId") == [row["packageId"].casefold()], f"{mod}: wrong packageId")
    require("1.7" in ids(about, "supportedVersions/li"), f"{mod}: RimWorld 1.7 missing")
    deps = ids(about, "modDependencies/li/packageId")
    require(unique(deps, mod) == unique(row["requires"], mod), f"{mod}: dependencies differ")
    load = mod / "LoadFolders.xml"
    folders = [""]
    if load.exists():
        folders = [n.text.strip().strip("/") for n in ET.parse(load).findall("v1.7/li")]
        require(folders, f"{mod}: missing load folders for 1.7")
        unique((name or "/" for name in folders), load)
        dirs = {d.name for d in mod.iterdir() if d.is_dir()}
        for folder in folders:
            require(not folder or folder in dirs, f"{mod}: invalid load folder {folder!r}")

    libraries = []
    content = 0
    for rel in runtime(mod):
        path = mod / rel
        if path.suffix == ".xml":
            ET.parse(path)
        if rel.parts[0] in {"About", "Source", "LoadFolders.xml"}:
            continue
        prefix = "" if rel.parts[0] in CONTENT else rel.parts[0]
        require(prefix in folders and rel.relative_to(prefix).parts[0] in CONTENT,
                f"{path}: outside declared load folders")
        if path.suffix == ".dll":
            require(path.parent.name == "Assemblies", f"{path}: misplaced DLL")
            with path.open("rb") as stream:
                require(stream.read(2) == b"MZ", f"{path}: invalid DLL")
            libraries.append(path.stem)
        content += 1
    require(content, f"{mod}: no runtime content")
    require(unique(libraries, mod) == unique(row["assemblies"], mod), f"{mod}: DLLs differ")
    return about


def project(root):
    catalog = root / "LocalModules/modules.json"
    modules = json.loads(catalog.read_text(encoding="utf-8-sig"))
    require(modules and all(isinstance(m["active"], bool) for m in modules), f"{catalog}: invalid active flags")
    package_ids = unique((m["packageId"] for m in modules), catalog)
    require(LOGISTICS not in package_ids, f"{catalog}: logistics is a separate mod")
    unique((lib for m in modules for lib in m["assemblies"]), catalog)
    names = unique((m["folder"] for m in modules), catalog)
    folders = {d.name.casefold() for d in root.glob("HSK_*") if d.is_dir() and d.name not in INDEPENDENT}
    require(names == folders, f"Catalog coverage mismatch: {sorted(names ^ folders)}")
    meta = {m["packageId"].casefold(): check_package(root / m["folder"], m) for m in modules}
    meta[LOGISTICS] = ET.parse(root / "HSK_Logistics/About/About.xml").getroot()
    require(ids(meta[LOGISTICS], "packageId") == [LOGISTICS], "Unexpected logistics package")
    return modules, meta


def profile_order(config):
    order = ids(ET.parse(config), "activeMods/li")
    active = unique(order, config)
    require(CORE in active, f"{config}: missing Core")
    start = order.index(CORE) + 1
    selected = [key for key in EXPANSIONS if key in active]
    require(order[start:start + len(selected)] == selected, f"{config}: wrong DLC order after Core")
    return order


def check_order(modules, meta, config=None):
    expected = [m["packageId"].casefold() for m in modules if m["active"]] + [LOGISTICS]
    order = expected
    if config is not None:
        order = profile_order(config)
        # Only a disabled expansion can release a catalog requirement.
        missing = set(EXPANSIONS).difference(order)
        expected = [key for key in expected
                    if missing.isdisjoint(ids(meta[key], "modDependencies/li/packageId"))]
        local = [key for key in order if key in meta]
        require(local == expected, f"{config}: wrong active modules or order: {local}")
    for key in expected:
        about = meta[key]
        for dep in ids(about, "modDependencies/li/packageId"):
            if config is not None or dep in meta:
                require(dep in order and order.index(dep) < order.index(key), f"{key} requires earlier {dep}")
        for path, before in (("loadBefore/li", True), ("loadAfter/li", False)):
            for other in ids(about, path):
                if other in order:
                    require((order.index(key) < order.index(other)) == before, f"{key}: {path} {other}")
    return order


def check_dlc_dependencies(game, order):
    missing = set(EXPANSIONS).difference(order)
    if not missing:
        return
    # Psychology references Ideology in its shared definitions but omits it from About.
    if "ludeon.rimworld.ideology" in missing:
        require("tk421storm.psychologyresurrected" not in order, "Psychology requires Ideology")
    for path in (game / "Mods").glob("*/About/About.xml"):
        about = ET.parse(path)
        key = about.findtext("packageId", "").strip().casefold()
        if key not in order:
            continue
        group = about.find("modDependenciesByVersion/v1.7")
        if group is None:
            group = about.find("modDependencies")
        if group is not None:
            unavailable = missing.intersection(ids(group, "li/packageId"))
            require(not unavailable, f"{key} requires disabled DLC: {sorted(unavailable)}")


def ratkin_files(root, game):
    base = game / "Mods/Ratkin17"
    bridge = game / "Mods/HSK_RatkinBridge"
    rows = sorted((f.relative_to(base).as_posix(), sha256(f.read_bytes()).hexdigest())
                  for f in base.rglob("*") if f.is_file())
    manifest = "".join(f"{digest}  {name}\n" for name, digest in rows).encode()
    require(sha256(manifest).hexdigest() == RATKIN_BASE, f"{base}: prepared Ratkin 1.7 file set or SHA-256 differs")
    source = root / bridge.name
    expected = {Path("LoadFolders.xml")}
    for folder in ("About", "Anomaly", "Assemblies", "Data", "Languages", "Patches", "Textures"):
        expected.update(f.relative_to(source) for f in (source / folder).rglob("*") if f.is_file())
    actual = {f.relative_to(bridge) for f in bridge.rglob("*") if f.is_file()}
    require(expected == actual, f"{bridge}: file set differs: {sorted(expected ^ actual)}")
    for rel in expected:
        require(sha256((source / rel).read_bytes()).digest() == sha256((bridge / rel).read_bytes()).digest(),
                f"{bridge / rel}: SHA-256 mismatch")
    return len(rows) + len(actual)


def ratkin_order(game, config):
    order = profile_order(config)
    full = all(key in order for key in EXPANSIONS)
    if full:
        require(RACE in order and order[-1] == BRIDGE, f"{config}: missing or misplaced Ratkin package")
        i = order.index(RACE)
        extras = []
        if "hsk.local.harraces" in order:
            manifest = json.loads((IDEOLOGY / "HAR/release.json").read_text(encoding="utf-8-sig"))
            extras = manifest["before"]["skyarkhangel.hsk.core"]
        require(i > 0 and order[i - 1] == "skyarkhangel.hsk" and
                order[i + 1:i + 2 + len(extras)] == extras + ["skyarkhangel.hsk.core"],
                f"{config}: Ratkin must load between the HSK base and core module")
    else:
        require(RACE not in order and BRIDGE not in order, f"{config}: Ratkin requires all four DLC")
    for folder, key in (("Ratkin17", RACE), ("HSK_RatkinBridge", BRIDGE)):
        about = ET.parse(game / "Mods" / folder / "About/About.xml")
        require(ids(about, "packageId") == [key], f"{folder}: wrong package ID")
        if full:
            for dep in ids(about, "modDependencies/li/packageId"):
                require(dep in order[:order.index(key)], f"{config}: {key} requires earlier {dep}")


def installation(root, game, modules, meta):
    for profile in ("IdeologyData", "IdeologyDefaults"):
        config = game / profile / "Config/ModsConfig.xml"
        order = check_order(modules, meta, config)
        check_dlc_dependencies(game, order)
        ratkin_order(game, config)
    files = ratkin_files(root, game)
    for name in [m["folder"] for m in modules if m["active"]] + ["HSK_Logistics"]:
        source, live = root / name, game / "Mods" / name
        if name == "HSK_Logistics":
            paths = {Path("About/About.xml")}  # Only metadata changed in this independent mod.
        else:
            paths, deployed = set(runtime(source)), set(runtime(live))
            require(paths == deployed, f"{name}: file set differs: {sorted(paths ^ deployed)}")
        for rel in paths:
            require(sha256((source / rel).read_bytes()).digest() == sha256((live / rel).read_bytes()).digest(),
                    f"{live / rel}: SHA-256 mismatch")
            files += 1
    return files


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, help="RimWorld HSK installation directory")
    args = parser.parse_args()
    modules, meta = project(IDEOLOGY)
    check_order(modules, meta)
    print(f"Catalog OK: {len(modules)} modules, {sum(m['active'] for m in modules)} active")
    if args.game:
        files = installation(IDEOLOGY, args.game, modules, meta)
        if any(m["active"] and m["packageId"] == "hsk.local.ogrebridge" for m in modules):
            subprocess.run([sys.executable, "-B", str(IDEOLOGY / "HAR/verify.py"),
                            "--game", str(args.game)], check=True)
        print(f"Both profiles OK. SHA-256 matched for {files} files including Logistics metadata.")


if __name__ == "__main__":
    main()
