"""Check the exact locally tested HAR release, including the two active HSK profiles."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parent
PROFILES = ("IdeologyData", "IdeologyDefaults")
EXPANSIONS = {f"ludeon.rimworld.{name}" for name in ("royalty", "ideology", "biotech", "anomaly")}
RATKIN = "solaris.ratkinracemod"
BRIDGE = "hsk.local.ratkinbridge"
# DlcRules keeps the two independent Ogre packages active in every profile.
JOINT_RELEASE = {
    RATKIN, BRIDGE, "runnelatki.rabbieracemod", "roo.antyracemod", "seioch.kurin.har",
    "ancot.ancotlibrary", "ancot.kiirorace", "fartresh.ancot.kiirorace",
    "hsk.local.rabbiebridge", "hsk.local.harraces", "hsk.local.fieldkit",
}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def fingerprint(folder):
    digest = sha256()
    files = 0
    for file in sorted(folder.rglob("*"), key=lambda f: f.relative_to(folder).as_posix()):
        require(not file.is_symlink() and not getattr(file, "is_junction", lambda: False)(), file)
        if file.is_file():
            name = file.relative_to(folder).as_posix()
            require(not name.casefold().endswith("probe.dll"), f"Test assembly in {folder}")
            digest.update(name.encode("utf-8") + b"\0" + sha256(file.read_bytes()).digest())
            files += 1
    require(files > 0, f"Empty package {folder}")
    return {"files": files, "sha256": digest.hexdigest()}


def active(config):
    ids = [e.text.strip().casefold() for e in ET.parse(config).findall("activeMods/li")]
    require(len(ids) == len(set(ids)) and ids, f"Empty or duplicate active IDs in {config}")
    return ids


def group_anchor(order, anchor):
    # Keep the Ogre bridge before the contiguous LocalModules block. Profiles
    # predating one or both modules must still be verifiable during rollback.
    components = "hsk.local.componentbalance"
    progression = "hsk.local.researchprogression"
    if anchor == "hsk.logistics" and (components in order or progression in order):
        require(components in order, "Research progression must follow Component balance")
        chain = [components] + ([progression] if progression in order else []) + [anchor]
        start = order.index(components)
        require(order[start:start + len(chain)] == chain, f"Expected consecutive packages {chain}")
        return components
    return anchor


def check_order(order, metadata, anchors):
    full = EXPANSIONS.issubset(order)
    blocked = set() if full else JOINT_RELEASE
    unexpected = blocked.intersection(order)
    missing = set(metadata).difference(blocked, order)
    require(not unexpected, f"HAR packages require all four DLC: {sorted(unexpected)}")
    require(not missing, f"Missing active HAR packages: {sorted(missing)}")
    if full:
        require(order[-1] == BRIDGE, "Ratkin bridge must load last")
    # Compare each complete contiguous group, retaining anchors when a group empties.
    groups = {anchor: [key for key in group if key not in blocked] for anchor, group in anchors.items()}
    core = "skyarkhangel.hsk.core"
    early = ["skyarkhangel.hsk"] + ([RATKIN] if full else []) + groups[core]
    end = order.index(core)
    require(order[end - len(early):end] == early, "Changed HSK / Ratkin core sequence")
    if "hsk.local.fieldkit" in metadata:
        i = order.index("skyarkhangel.hsk.dlc") + 1
        expected = groups["hsk.inspiration"] + ["hsk.inspiration"]
        require(order[i:i + len(expected)] == expected, "Wrong Ancot position")
    for anchor, group in groups.items():
        if anchor in blocked:
            require(not group, f"Active packages without anchor {anchor}")
            continue
        end = order.index(group_anchor(order, anchor))
        require(order[end - len(group):end] == group, f"Unexpected sequence before {anchor}")
    for key, about in metadata.items():
        if key in blocked:
            continue
        i = order.index(key)
        for tag in ("modDependencies/li/packageId", "modDependenciesByVersion/v1.7/li/packageId",
                    "loadAfter/li", "loadBefore/li"):
            for node in about.findall(tag):
                dep = node.text.strip().casefold()
                if tag.startswith("modDependencies") or dep in order:
                    require(dep in (order[i + 1:] if tag == "loadBefore/li" else order[:i]),
                            f"{key} {tag} {dep}")


def verify(game, manifest=None):
    if manifest is None:
        manifest = json.loads((ROOT / "release.json").read_text(encoding="utf-8-sig"))
    require((game / "Version.txt").read_text(encoding="utf-8-sig").strip() == manifest["version"],
            "Unexpected game build")
    metadata = {}
    files = 0
    for pack in manifest["packages"]:
        path = game / "Mods" / pack["folder"]
        about = ET.parse(path / "About/About.xml")
        key = about.findtext("packageId").strip().casefold()
        require(key == pack["id"] and key not in metadata, f"Package ID mismatch {path}")
        require("1.7" in [n.text for n in about.findall("supportedVersions/li")], f"Wrong version {path}")
        metadata[key] = about
        fingerprint_now = fingerprint(path)
        require(fingerprint_now == pack["runtime"], f"Different contents in {path}")
        files += fingerprint_now["files"]
    flat = [key for group in manifest["before"].values() for key in group]
    require(sorted(flat) == sorted(metadata), "Package list and load order differ")
    if "launcher" in manifest:
        require(sha256((game / "Start-HSK.cmd").read_bytes()).hexdigest() == manifest["launcher"],
                "Start-HSK.cmd differs from the tested dispatcher")
    for name in PROFILES:
        if "hsk.local.fieldkit" in metadata:
            block = ET.parse(game / name / "Config/Mod_KiiroRace_Mod_KiiroRace.xml")
            for field in ("kiiro_RaceRestrictedApparel", "kiiro_ShellaStoryTellerTex"):
                require(block.findtext(f"ModSettings/{field}", "").lower() == "false",
                        f"Unexpected {field} in {name}")
        ids = active(game / name / "Config/ModsConfig.xml")
        check_order(ids, metadata, manifest["before"])
        print(f"{name}: {len(ids)} active")
    print(f"HAR: {len(metadata)} packages, {files} files match SHA-256")


if __name__ == "__main__":
    parser = ArgumentParser()
    parser.add_argument("--game", type=Path, required=True)
    verify(parser.parse_args().game)
