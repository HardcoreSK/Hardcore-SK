"""Stage local, private session builds. Never edits the game or the input releases."""
from argparse import ArgumentParser
from hashlib import sha256
import json
from pathlib import Path
import shutil
import xml.etree.ElementTree as ET

from verify import ROOT, active, check_order, fingerprint, group_anchor, require


EARLY = ["runnelatki.rabbieracemod", "zal.simpleogrerace", "roo.antyracemod", "seioch.kurin.har"]
BEFORE = {
    "skyarkhangel.hsk.core": EARLY,
    "hsk.logistics": ["hsk.local.ogrebridge"],
    "hsk.inspiration": ["ancot.ancotlibrary", "ancot.kiirorace", "fartresh.ancot.kiirorace"],
    "hsk.local.ratkinbridge": ["hsk.local.rabbiebridge", "hsk.local.harraces", "hsk.local.fieldkit"],
}
INPUTS = {"Ogre": ["Ogre17"], "Rabbie": ["Rabbie17", "HSK_RabbieBridge"],
          "Anty": ["Anty17"], "Kurin": ["Kurin17"], "Kiiro": ["HSK_FieldKit"]}

ORIGINALS = {"2988801276": "AncotLibrary", "2988200143": "KiiroRace", "2989692064": "KiiroRu"}
SETTINGS = "Mod_KiiroRace_Mod_KiiroRace.xml"


def insert_kiiro(data):
    """Upgrade an existing seven-package installation without changing other entries."""
    for anchor, group in BEFORE.items():
        if anchor in ("hsk.inspiration", "hsk.local.ratkinbridge"):
            data = insert(data, anchor, group if anchor == "hsk.inspiration" else group[-1:])
    return data


def insert(data, anchor, group):
    newline = b"\r\n" if b"\r\n" in data else b"\n"
    old = [node.text.strip().casefold() for node in ET.fromstring(data).findall("activeMods/li")]
    anchor = group_anchor(old, anchor)
    marker = f"<li>{anchor}</li>".encode()
    require(old.count(anchor) == 1 and data.count(marker) == 1, f"Missing anchor {anchor}")
    require(not set(group).intersection(old), f"Partial or pre-existing installation before {anchor}")
    added = b"".join(f"<li>{key}</li>".encode() + newline + b"    " for key in group)
    return data.replace(marker, added + marker)


def expand(data):
    for anchor, group in BEFORE.items():
        data = insert(data, anchor, group)
    return data


def originals(source, mods):
    for wid, name in ORIGINALS.items():
        base = source / "Kiiro/Sources" / wid
        expected = (base.parent / (wid + ".sha256")).read_text(encoding="utf-8").splitlines()
        require(base.resolve() == base.absolute(), f"Linked source {base}")
        shutil.copytree(base, mods / name, ignore=shutil.ignore_patterns(".DepotDownloader"), symlinks=True)
        files = list((mods / name).rglob("*"))
        require(all(p.resolve() == p.absolute() for p in files), f"Linked dependency {name}")
        actual = sorted(sha256(p.read_bytes()).hexdigest() + "  " + p.relative_to(mods / name).as_posix()
                        for p in files if p.is_file())
        require(expected and actual == expected, f"Unexpected Workshop contents for {wid}")


def launch_files(output, game):
    launcher = "Start-HSK.cmd"
    shutil.copyfile(ROOT / "FieldKit" / launcher, output / launcher)
    for profile in ("IdeologyData", "IdeologyDefaults"):
        config = Path(profile) / "Config" / SETTINGS
        (output / config).parent.mkdir(parents=True, exist_ok=True)
        if (game / config).exists():
            tree = ET.parse(game / config)
            settings = tree.find("ModSettings[@Class='Kiiro.KiiroRaceSettings']")
            require(settings is not None, f"Unknown settings {config}")
            for key in ("kiiro_RaceRestrictedApparel", "kiiro_ShellaStoryTellerTex"):
                node = settings.find(key)
                if node is None:
                    node = ET.SubElement(settings, key)
                node.text = "False"
            tree.write(output / config, encoding="utf-8", xml_declaration=True)
        else:
            shutil.copyfile(ROOT / "FieldKit/Profile/Config" / SETTINGS, output / config)
    return sha256((output / launcher).read_bytes()).hexdigest()


def package(source, output, game):
    output.mkdir(parents=True, exist_ok=False)
    mods = output / "Mods"
    originals(source, mods)
    for race, folders in INPUTS.items():
        for name in folders:
            shutil.copytree(source / race / "Release/Mods" / name, mods / name)
    # Apply only the reviewed runtime differences over the original per-race releases.
    shutil.copytree(ROOT / "Balance/Mods", mods, dirs_exist_ok=True)
    # This bridge is the project version. Keep raid policy and scope under HSK control.
    for source_dir in (ROOT / "HSK_Races", ROOT.parent / "HSK_OgreBridge"):
        shutil.copytree(source_dir, mods / source_dir.name,
                        ignore=shutil.ignore_patterns("Source", ".*", "*.md", "*.pdb"))
    # HSK Bowyer registers workbenches late. Keep the hard requirement in HSK_Races,
    # after the workbench, so the early race does not depend on a later module.
    about = mods / "Anty17/About/About.xml"
    tree = ET.parse(about)
    deps = tree.find("modDependencies")
    for item in list(deps):
        if item.findtext("packageId", "").casefold() == "hsk.local.bowyer":
            deps.remove(item)
            tree.write(about, encoding="utf-8", xml_declaration=True)

    metadata = {}
    packages = []
    for path in sorted(mods.iterdir()):
        about = ET.parse(path / "About/About.xml")
        key = about.findtext("packageId").strip().casefold()
        require(key not in metadata, f"Duplicate ID {key}")
        metadata[key] = about
        packages.append({"folder": path.name, "id": key, "runtime": fingerprint(path)})
    require(set(metadata) == set(sum(BEFORE.values(), [])), "Wrong package set")
    manifest = {"version": "1.7.5041 rev1065", "packages": packages, "before": BEFORE,
                "launcher": launch_files(output, game)}
    require((game / "Version.txt").read_text(encoding="utf-8-sig").strip() == manifest["version"],
            "Unexpected game build")
    for name in ("IdeologyData", "IdeologyDefaults"):
        config = Path(name) / "Config/ModsConfig.xml"
        dst = output / config
        dst.parent.mkdir(parents=True, exist_ok=True)
        dst.write_bytes(expand((game / config).read_bytes()))
        check_order(active(dst), metadata, BEFORE)
    (output / "release.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = ArgumentParser()
    parser.add_argument("source", type=Path, help="Local folder holding one Release per race")
    parser.add_argument("output", type=Path, help="New empty stage path")
    parser.add_argument("--game", type=Path, required=True, help="Pre-upgrade copy (read only)")
    args = parser.parse_args()
    require(not args.output.resolve().is_relative_to(args.game.resolve()), "Use an isolated output")
    package(args.source, args.output, args.game)
