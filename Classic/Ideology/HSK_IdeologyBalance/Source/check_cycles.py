"""Проверка двух циклов биоскульптора по Unified.xml после загрузки ХСК с Elldar."""
import argparse
from pathlib import Path
import re
import xml.etree.ElementTree as ET


def check(unified, translation):
    keys = [re.fullmatch(r"BiosculpterPod\.comps\.(\d+)\.(label|description)", n.tag)
            for n in ET.parse(translation).getroot()]
    if len(keys) != 2 or not all(keys) or {k[2] for k in keys} != {"label", "description"}:
        raise ValueError("Ожидались название и описание цикла Elldar")
    for _, node in ET.iterparse(unified):
        if node.tag != "ThingDef":
            continue
        if node.findtext("defName") != "BiosculpterPod":
            node.clear()
            continue
        comps = node.findall("comps/li")
        for key in keys:
            i = int(key[1])
            if i >= len(comps) or comps[i].findtext("key") != "bodyrestoration":
                raise ValueError(f"В позиции {i} ожидался bodyrestoration. Проверьте русский перевод")
        for cycle, days, required in [
            ("bioregeneration", "6", ["Bioregeneration"]),
            ("bodyrestoration", "8", ["Bioregeneration", "Medicine_D1"]),
        ]:
            matches = [c for c in comps if c.findtext("key") == cycle]
            if len(matches) != 1 or matches[0].findtext("durationDays") != days:
                raise ValueError(f"Проверьте наличие и длительность цикла {cycle}")
            actual = sorted(r.text for r in matches[0].findall("requiredResearch/li"))
            if actual != required:
                raise ValueError(f"{cycle} — ожидались {required}, получены {actual}")
        return
    raise ValueError("В Unified.xml нет BiosculpterPod")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("unified", type=Path)
    mod = Path(__file__).resolve().parents[1]
    check(parser.parse_args().unified,
          mod / "Elldar/Languages/Russian/DefInjected/ThingDef/BodyRestoration.xml")
    print("BiosculpterPod OK")
