"""Check the installed files or staging directory and compare in-game probes."""
from pathlib import Path
import argparse
import hashlib
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parent
MOD = ROOT.parent / "HSK_Fungoponics"
LAB = Path(r"G:\MyPrograms\HSK-Integration17\RackLab")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def hashes(path):
    return dict(line.split("\t") for line in path.read_text(encoding="utf-8-sig").splitlines())


def log(folder):
    # Native Windows stdout mixes ANSI diagnostics and UTF-8 mod output.
    text = (folder / "Run.txt").read_text(encoding="utf-8-sig", errors="backslashreplace")
    errors = re.findall(r"^.{8}\s+(?:ERROR|EXCEPTION|FATAL)\b.*", text, re.M)
    assert not errors, errors[:4]
    warnings = re.findall(r"^.{8}\s+WARN\s+(.*)", text, re.M)
    print(folder.name, "warnings", len(warnings), "errors", len(errors))
    return set(warnings)


def check(test, live):
    rels = (ROOT / "Files.txt").read_text(encoding="utf-8-sig").splitlines()
    assert len(set(rels)) == len(rels) == 11
    for rel in rels:
        path = MOD / rel
        if path.suffix == ".xml":
            ET.parse(path)
        assert sha(path) == sha(LAB / "lab/Mods/HSK_Fungoponics" / rel), rel
        if live:
            installed = Path(r"G:\Games\HSK\Mods\HSK_Fungoponics") / rel
            # The deployed package excludes build sources. The lab copy includes all 11 files.
            if not rel.startswith("Source/") or installed.exists():
                assert sha(path) == sha(installed), rel
    source = ET.parse(MOD / rels[0]).getroot()
    ids = {x.text for x in source.findall("*/defName")}
    assert len(ids) == 16
    translated = [k.tag for f in rels[2:4] for k in ET.parse(MOD / f).getroot()]
    assert sorted(translated) == sorted(f"{k}.{field}" for k in ids for field in ("label", "description"))
    def keys(rel):
        data = ET.parse(MOD / rel).getroot()
        result = {k.tag: sorted(re.findall(r"\{\d+\}", k.text)) for k in data}
        assert len(result) == len(data)
        return result
    assert keys(rels[4]) == keys(rels[5])
    base = LAB / "Base4"
    assert sha(base / "Saves/After.rws") == sha(test / "Saves/Benchmark.rws")
    for kind in ("ThingDef", "TerrainDef", "RecipeDef"):
        old = hashes(base / (kind + ".tsv"))
        new = hashes(test / (kind + ".tsv"))
        assert old.items() <= new.items(), sorted(old.items() - new.items())[:5]
        print(kind, len(old), "retained, new", len(new)-len(old))
    proof = (test / "proof.txt").read_text(encoding="utf-8-sig").splitlines()
    assert proof[-1] == "DONE verified" and not any(l.startswith("FAIL") for l in proof)
    for check_name in ("OK original harvest", "OK saved ingredient reference", "OK exact seed", "OK one mycelium"):
        assert sum(l.startswith(check_name) and "from stored" not in l for l in proof) == 5, check_name
    assert any(l.startswith("OK barrel preserved") for l in proof)
    print("Assertions", sum(l.startswith("OK ") for l in proof))
    before = log(base)
    after = log(test)
    for warning in sorted(after-before):
        print("Review warning", warning[:190])


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("run")
    parser.add_argument("--live", action="store_true")
    args = parser.parse_args()
    check(LAB / args.run, args.live)
