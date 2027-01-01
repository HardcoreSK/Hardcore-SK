"""Только для копии Output.rws тестовой колонии из режима control."""
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET


def prepare(control, baseline, destination):
    assert control.name == "Output.rws" and not destination.exists()
    src = control.read_bytes()
    literal = re.search(rb"<researchManager>.*?</researchManager>", src, re.DOTALL)
    node = ET.fromstring(literal[0])
    assert node.findtext("currentProj") == "MicroelectronicsBasics"
    revision = node.find("HSKF_KiiroCostRevision")
    if revision is not None:
        node.remove(revision)
    keys = node.find("progress/keys")
    values = node.find("progress/values")
    assert len(keys) == len(values)
    index = {x.text: i for i, x in enumerate(keys)}

    def give(name, amount):
        if name not in index:
            index[name] = len(keys)
            ET.SubElement(keys, "li").text = name
            ET.SubElement(values, "li")
        values[index[name]].text = str(amount)

    # В ревизии 0 у этого проекта были 275 очков. Пересчёт выполняет FieldKit.
    give("Kiiro_Apparel_I", 137.5)
    # Для прежних эпох преодолеваем порог B ровно на один проект.
    rows = [line.split("\t") for line in baseline.read_text(encoding="utf-8").splitlines()[1:]]
    spacer = [r for r in rows if r[2] == "Spacer" and r[4] == "0"]
    data = ET.fromstring(re.search(rb"<TA_Expose_Numbers>.*?</TA_Expose_Numbers>", src, re.DOTALL)[0])
    cfg = {key.text: int(item.text) for key, item in zip(data.find("keys"), data.find("values"))}
    assert cfg["Conditionvalue_B"] == 1 and not cfg["configCheckboxIgnoreNonMainTreeTechs"]
    assert not cfg["configCheckboxIgnoreResearchNeedingTechprints"]
    needed = len(spacer) * cfg["Conditionvalue_B_s"] // 100 + 1
    print("TA", cfg["Conditionvalue_A"], cfg["Conditionvalue_B"], cfg["Conditionvalue_B_s"])
    free = [r for r in spacer if r[0] not in {"Mechs_E1", "Droids_D1",
            "Apparel_D1", "Neurosurgery", "GeneProcessor", "MicroelectronicsBasics", "AdvancedThoracicSurgery"}]
    free.sort(key=lambda r: (r[0] != "Mechs_E2", r[0]))
    assert len(free) >= needed
    for name, cost, *_ in free[:needed]:
        give(name, cost)
    print(f"Spacer {needed}/{len(spacer)}")
    replacement = ET.tostring(node, encoding="utf-8")
    with destination.open("xb") as file:
        file.write(src[:literal.start()] + replacement + src[literal.end():])


if __name__ == "__main__":
    prepare(*map(Path, sys.argv[1:]))
