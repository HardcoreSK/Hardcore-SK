"""Apply selected mod files to the existing Russian HSK + Ideology installation."""

import argparse
from hashlib import sha256
import io
from pathlib import Path
from tempfile import NamedTemporaryFile
import xml.etree.ElementTree as ET

from build import CORE, ROOT, verify_profile
from localize import RussianProfile


GAME = Path("G:/Games/HSK")


def plan(game, paths):
    game = game.resolve(strict=True)
    if not (game / "RimWorld.exe").is_file() or not (game / "Data/Ideology/Assets.zip").is_file():
        raise ValueError(f"Expected a RimWorld installation with Ideology in {game}")
    if not (game / "Version.txt").read_text(encoding="utf-8-sig").startswith("1.7."):
        raise ValueError("Expected RimWorld 1.7")
    profile = ET.parse(game / "IdeologyData/Config/ModsConfig.xml")
    active = {node.text.lower() for node in profile.findall("activeMods/li")}
    if {p for p in active if p.startswith(CORE + ".")} != {CORE + ".ideology"}:
        raise ValueError("Expected Ideology as the only active expansion")
    folders = {mod.name for mod in verify_profile(ideology=True)}
    russian = RussianProfile(ideology=True)
    changes = {}
    for path in paths:
        parts = path.parts
        if (len(parts) < 3 or parts[0] != "Mods" or parts[1] not in folders
                or ".." in parts or ".git" in parts or ":" in str(path)):
            raise ValueError(f"Specify a file in an active mod relative to the repository: {path}")
        source = ROOT / path
        target = game / path
        if (not source.is_file() or source.resolve() != source or target.resolve() != target
                or target == source):
            raise ValueError(f"Invalid source or destination for {path}")
        about = Path(*parts[:2]) / "About/About.xml"
        package = ET.parse(ROOT / about).findtext("packageId").strip().lower()
        if package not in active or ET.parse(game / about).findtext("packageId").strip().lower() != package:
            raise ValueError(f"Inactive or mismatched package for {path}")
        data = source.read_bytes()
        if path.suffix.lower() == ".xml":
            ET.fromstring(data)
            translated = russian.compile(path, io.BytesIO(data))
            if translated == b"":
                raise ValueError(f"Excluded from the Ideology profile: {path}")
            if translated is not None:
                data = translated
        old = target.read_bytes() if target.exists() else None
        if old != data:
            changes[target] = (old, data)
    return changes


def apply(game, changes):
    game = game.resolve(strict=True)
    for target, (old, data) in changes.items():
        relative = target.relative_to(game)
        if old is not None:
            archive = game.parent / "HSK-Classic-Backups/Updates" / relative.parent
            backup = archive / f"{relative.name}.{sha256(old).hexdigest()}.bak"
            archive.mkdir(parents=True, exist_ok=True)
            if not backup.exists():
                with backup.open("xb") as file:
                    file.write(old)
            if backup.read_bytes() != old:
                raise OSError(f"Invalid backup for {relative}")
        target.parent.mkdir(parents=True, exist_ok=True)
        with NamedTemporaryFile(dir=target.parent, delete=False) as file:
            temp = Path(file.name)
            file.write(data)
        try:
            if (target.read_bytes() if target.exists() else None) != old:
                raise OSError(f"File changed during update: {relative}")
            temp.replace(target)
        finally:
            temp.unlink(missing_ok=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", nargs="+", type=Path, help="Individual Mods/... files")
    parser.add_argument("--game", type=Path, default=GAME, help="Existing HSK installation")
    parser.add_argument("--apply", action="store_true", help="Write changes after checking all paths")
    args = parser.parse_args()
    changes = plan(args.game, args.paths)
    for target in changes:
        print(target)
    if args.apply:
        apply(args.game, changes)
        print(f"Updated {len(changes)} files")
    else:
        print(f"Preview: {len(changes)} files would change")
