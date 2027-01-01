"""Проверка двух локальных адаптаций в профилях ХСК 1.7."""
import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET


def package_files(root):
    count = 0
    digest = hashlib.sha256()
    for path in sorted(root.rglob("*"), key=lambda p: p.relative_to(root).as_posix()):
        if path.is_symlink() or getattr(path, "is_junction", lambda: False)():
            raise ValueError(f"Unexpected link {path}")
        if path.is_file():
            if path.suffix.casefold() == ".xml":
                ET.parse(path)
            digest.update(path.relative_to(root).as_posix().encode() + b"\0")
            digest.update(hashlib.sha256(path.read_bytes()).digest())
            count += 1
    return {"files": count, "sha256": digest.hexdigest()}


def verify(game):
    manifest = json.loads(Path(__file__).with_name("ports.json").read_text(encoding="utf-8"))
    if (game / "Version.txt").read_text(encoding="utf-8-sig").strip() != manifest["version"]:
        raise ValueError("Unexpected game version")
    orders = {}
    for profile in ("IdeologyData", "IdeologyDefaults"):
        cfg = game / profile / "Config/ModsConfig.xml"
        ids = [e.text.strip().casefold() for e in ET.parse(cfg).findall("activeMods/li")]
        if not ids or len(ids) != len(set(ids)) or ids[-1] != "hsk.local.ratkinbridge":
            raise ValueError(f"Invalid order {cfg}")
        orders[profile] = ids
    for folder, mod in manifest["packages"].items():
        root = game / "Mods" / folder
        if package_files(root) != mod["contents"]:
            raise ValueError(f"Unexpected files {root}")
        meta = ET.parse(root / "About/About.xml")
        key = meta.findtext("packageId").strip().casefold()
        if key != mod["packageId"] or "1.7" not in [e.text for e in meta.findall("supportedVersions/li")]:
            raise ValueError(f"Unexpected metadata {root}")
        for profile, ids in orders.items():
            pos = ids.index(key)
            if pos <= ids.index(mod["after"]) or pos >= ids.index(mod["before"]):
                raise ValueError(f"Unexpected position {key} in {profile}")
            for tag in ("modDependencies/li/packageId", "loadAfter/li", "loadBefore/li", "incompatibleWith/li"):
                for e in meta.findall(tag):
                    dep = e.text.strip().casefold()
                    if tag.startswith("modDependencies") and dep not in ids:
                        raise ValueError(f"{key} missing {dep}")
                    if dep not in ids:
                        continue
                    if tag.startswith("incompatibleWith") or (ids.index(dep) < pos) == tag.startswith("loadBefore"):
                        raise ValueError(f"{profile} {key} {tag} {dep}")
        print(key, mod["contents"]["files"], "files OK")
    print("Both profiles OK", {name: len(ids) for name, ids in orders.items()})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", type=Path, required=True)
    verify(parser.parse_args().game)
