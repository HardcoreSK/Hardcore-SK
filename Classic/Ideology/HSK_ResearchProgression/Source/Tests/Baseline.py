"""Построение таблицы для первой миграции по контрольной выгрузке с этой же сборки."""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET


def build(projects, unified, destination):
    rows = {r[0]: r for r in (line.split("\t") for line in projects.read_text(encoding="utf-8-sig").splitlines())}
    ignored = set()
    for _, node in ET.iterparse(unified):
        if node.tag == "ResearchProjectDef":
            if "ta-ignore" in (n.text for n in node.findall("tags/li")):
                ignored.add(node.findtext("defName"))
            node.clear()

    def needs_print(name, seen):
        if name in seen:
            return False
        seen.add(name)
        row = rows[name]
        return int(row[5]) > 0 or any(needs_print(parent, seen) for col in row[6:8]
                                     for parent in col.split(",") if parent)

    assert "HSK_BasicWeapons" in ignored and "Droids_D1" in rows
    data = ["defName\tcost\ttechLevel\trequiresTechprint\tignored"]
    for name in sorted(rows):
        row = rows[name]
        data.append("\t".join(row[:3] + [str(int(needs_print(name, set()))), str(int(name in ignored))]))
    destination.write_text("\n".join(data) + "\n", encoding="utf-8")
    print(len(rows), "исследований, пропуск", sorted(ignored))


if __name__ == "__main__":
    build(*map(Path, sys.argv[1:]))
