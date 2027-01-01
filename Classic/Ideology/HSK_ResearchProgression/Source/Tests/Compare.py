"""Сверка узлов трёх пересохранений и позиции старого заказа."""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def order(path):
    game = ET.parse(path).find("game")
    bill, = [b for b in game.findall(".//bills/li")
             if b.findtext("recipe") == "Make_CE_Apparel_ExoFrame" and b.findtext("repeatCount") == "7"]
    assert bill.findtext("storeMode") == "SpecificStockpile"
    assert bill.findtext("storeGroup") and bill.findtext("pawnRestriction") and bill.findtext("boundUft")
    assert bill.findtext("ingredientSearchRadius") == "13"
    assert bill.find("ingredientFilter") is not None
    work_id = bill.findtext("boundUft").removeprefix("Thing_")
    work, = [i for i in game.findall(".//thing") if i.findtext("id") == work_id]
    material = tuple((n.findtext("id"), n.findtext("def"), n.findtext("stackCount"))
                     for n in work.findall("ingredients/li"))
    assert len(material) == 1 and material[0][2] == "3", material
    # В фильтре игра сериализует множества, порядок значений в них несущественен.
    def normalized(element):
        return element.tag, (element.text or "").strip(), sorted(normalized(e) for e in element)
    return normalized(bill), work.findtext("workLeft"), material


def snapshot(path):
    game = ET.parse(path).find("game")
    research = game.find("researchManager")
    progress = dict(zip((n.text for n in research.findall("progress/keys/li")),
                        (float(n.text) for n in research.findall("progress/values/li")), strict=True))
    queue = game.find("world/components/li[@Class='ResearchTreeSK.ResearchQueue']/queue")
    assert research.findtext("HSKRP_revision") == "1"
    assert research.findtext("HSKF_KiiroCostRevision") == "2"
    assert research.findtext("currentProj") == "MicroelectronicsBasics"
    assert [n.text for n in queue] == ["MicroelectronicsBasics", "GeneProcessor"]
    assert research.findtext("HSKRP_level") == "Ultra"
    assert progress["MicroelectronicsBasics"] == 900 and progress["Kiiro_Apparel_I"] == 110
    assert progress["Neurosurgery"] == 1125 and progress.get("SteamEngineTech", 0) == 0
    assert progress.get("Mechs_E1", 0) == 0 and progress["Mechs_E2"] == 8000
    shots = tuple(n.text for n in research.findall("HSKRP_points/li"))
    assert any(line.startswith("MicroelectronicsBasics|2400|900|") for line in shots)
    return shots, {k: v for k, v in progress.items() if v}


def main(root):
    evidence = (root / "proof.log").read_text(encoding="utf-8-sig").splitlines()
    bills = [line for line in evidence if line.startswith("BILL ")]
    epochs = [line for line in evidence if line.startswith("TA ")]
    assert len(bills) == 3 and len(set(bills)) == 1, bills
    assert len(epochs) == 3 and len(set(epochs)) == 1, epochs
    data = (root / "Out.log").read_bytes()
    log = data.decode("utf-8-sig", errors="replace")
    if "[HSK Research] Перенос" not in log:
        log = data.decode("cp1251", errors="replace")
    assert log.count("[HSK Research] Перенос v1") == 1
    assert log.count("[HSK Research] Сохранённая эпоха") == 1
    assert not any(line.startswith("FAIL") for line in evidence)
    first, second, third = [snapshot(root / "Saves" / f"Pass{i}.rws") for i in range(3)]
    assert first == second == third
    original = order(root / "Saves/Input.rws")
    for i in range(3):
        assert original == order(root / "Saves" / f"Pass{i}.rws")
    print("OK", len(first[0]), "snapshots", bills[0], epochs[0])


if __name__ == "__main__":
    main(Path(sys.argv[1]))
