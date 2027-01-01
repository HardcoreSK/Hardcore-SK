"""Read-only checks on the two Classic migration fixtures. Run from a fresh pair of probes."""
from pathlib import Path
from collections import Counter
import csv
import importlib.util
import re
import sys
import xml.etree.ElementTree as ET

base = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("verify_save", base / "StorageTools/verify_save.py")
stock = importlib.util.module_from_spec(spec)
spec.loader.exec_module(stock)
root = Path(sys.argv[1])
with (base / "Storage.csv").open(encoding="utf-8-sig", newline="") as src:
    catalog = {r["defName"]: r for r in csv.DictReader(src, delimiter=";")}


def check_log(tag):
    data = (root / tag / "proof.txt").read_text(encoding="utf-8-sig")
    log = (root / tag / "Run.txt").read_text(encoding="utf-8-sig", errors="replace")
    assert re.search("^DONE audit", data, re.M) and not re.search("^(FAIL|MISSING|RU )", data, re.M), tag
    assert not re.search(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b", log, re.M), tag
    assert "colonists=11 bills=75 missingUsers= factions=30" in data
    assert "CHOOSE Make_PrimitivePickaxe CollapsedReinforcedConcrete success=False" in data
    assert "RESULT ZF_ChunkPegmatite picked=False" in data and "RESULT ZF_ChunkDunite picked=False" in data
    assert "RESULT ChunkGranite picked=True output=BlocksGranite*20" in data
    if tag not in ("stage2", "reload2"):
        assert data.count("\nNEW ") == 9
        for d in ("ChjDroid", "ChjBattleDroid"):
            assert f"DROID {d} ButcherCorpseMechanoid ok=True items=RobotParts" in data
            for recipe in ("SmashCorpseMechanoid", "ButcherCorpseFlesh", "Make_SoylentGreen"):
                assert f"DROID {d} {recipe} ok=False" in data
    print(tag, "warnings", len(re.findall(r"^\d\d:\d\d:\d\d\s+WARN\b", log, re.M)))
    return next(s for s in data.splitlines() if s.startswith("BILLS "))


def assignments(path):
    game = ET.parse(path).find("game")
    fields = ("loadID", "recipe", "repeatMode", "targetCount", "repeatCount", "suspended",
              "hskReserveIngredients", "hskReserveEmergency", "storeMode")
    return Counter((t.findtext("id"), *(b.findtext(k) for k in fields))
                   for t in game.findall("maps/li/things/thing")
                   for b in t.findall("billStack/bills/li"))


def compare(original, tag, reload_tag=None):
    before, after = root / original, root / tag / "Saves/After.rws"
    if reload_tag:
        assert check_log(tag) == check_log(reload_tag)
        assert after.read_bytes() == (root / reload_tag / "Saves/Benchmark.rws").read_bytes()
    else:
        check_log(tag)
    assert before.read_bytes() == (root / tag / "Saves/Benchmark.rws").read_bytes()
    assert not re.search(b"skynet|HumanResistance", after.read_bytes(), re.I)
    bills = assignments(before)
    assert sum(bills.values()) == 75 and bills == assignments(after)
    a, b, _ = stock.snapshot(before, catalog, True)
    c, d, _ = stock.snapshot(after, catalog, False)
    assert a == c, "storage or filter changed"
    assert all(d.get(k) == v for k, v in b.items()), "lost or altered map object"
    extra = set(d) - set(b)
    if extra:
        # The map advances one tick on load. Verify each new fungus, its spawn tick and position.
        game = ET.parse(after).find("game")
        tick = int(game.findtext("tickManager/ticksGame"))
        assert tick == int(ET.parse(before).findtext("game/tickManager/ticksGame")) + 1
        spawned = [t for m in game.findall("maps/li") for t in m.findall("things/thing")
                   if (m.findtext("uniqueID"), t.findtext("id")) in extra]
        assert len(spawned) == len(extra) == 2
        parent = next(t for t in spawned if t.findtext("def") == "Cluster")
        child = next(t for t in spawned if t is not parent)
        assert child.findtext("def") in {"Agarilux", "Glowstool"}
        assert parent.findtext("plantDefAsString") == child.findtext("def")
        assert child.findtext("cluster") == "Thing_" + parent.findtext("id")
        assert all(t.findtext("spawnedTick") == str(tick) for t in spawned)
        assert spawned[0].findtext("pos") == spawned[1].findtext("pos")
        print("New cave growth", tick, spawned[0].findtext("pos"))
    print("OK", tag, len(b), "map things", sum(bills.values()), "bills")


compare("latest.rws", "stage2", "reload2")
compare("manual.rws", "league2", "leagueReload")
if (root / "installed").exists():
    compare("manual.rws", "installed")
