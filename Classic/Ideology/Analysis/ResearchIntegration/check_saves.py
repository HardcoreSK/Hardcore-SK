"""Проверка двух циклов загрузки на копиях. Не читает сохранения из рабочей игры."""
import argparse
import math
import re
from pathlib import Path

from check_pair import compare, log, read_log
from check_run import require, rows


def element(text, key):
    match = re.search(fr"<{key}(?:\s*/>|>(.*?)</{key}>)", text, re.S)
    if not match:
        return None
    return (match[1] or "").strip()


def state(path):
    raw = path.read_text(encoding="utf-8-sig")
    queue = raw.partition('Class="ResearchTreeSK.ResearchQueue"')[2].partition("</queue>")[0]
    return (element(raw, "TargetProjectQueue"), element(raw, "currentProj"),
            element(queue + "</queue>", "queue"), element(raw, "HSKRP_revision"),
            element(raw, "HSKRP_level"), element(raw, "HSKRP_points"))


def snapshot(directory, part, index):
    return rows(directory / f"{part}{index}.tsv")


def verify(control, candidate):
    compare(control, candidate)
    modes = [rows(d / "proof.txt")[-1][0].split()[1] for d in (control, candidate)]
    require(modes[0] == modes[1] and modes[0] in ("Bowl", "Early", "Industrial"), modes)
    maps = []
    for directory in (control, candidate):
        events = [r for r in rows(directory / "proof.txt") if r[0] == "map"]
        require([r[1] for r in events] == ["0", "1", "2"], "Нет двух загрузок")
        require(all(r[2:4] + r[5:] == events[0][2:4] + events[0][5:] for r in events), events)
        maps.append(events[0][2:4] + events[0][5:])
        saves = directory / "Profile/Saves"
        first = state(saves / "Round1.rws")
        second = state(saves / "Round2.rws")
        require(first == second, "Повторная обработка или изменение очереди")
        if directory == candidate:
            require(first[3] == "1" and first[4] == events[0][5] and first[5], "Снимок прогресса или эпоха")
            migrations = read_log(directory)
            count = len(re.findall(r"\[HSK Research\] [^\n]*? v1,", migrations))
            require(count == (0 if modes[0] == "Bowl" else 1), ("Число переносов", count))
        if directory == control:
            original_queue = first[:3]
        else:
            require(original_queue == first[:3], "Изменилась очередь")
        for item in ("ammo", "skills", "bills", "storage", "progress"):
            initial = snapshot(directory, item, 0)
            for index in (1, 2):
                require(snapshot(directory, item, index) == initial, (directory.name, item, index))
    require(maps[0] == maps[1], maps)
    differences = []
    for item in ("ammo", "skills", "bills", "storage"):
        old = snapshot(control, item, 0)
        new = snapshot(candidate, item, 0)
        if old != new:
            differences.append(item)
            print(item, "различия", len(old), len(new))
            if item == "skills":
                previous = {(r[0], r[1]): r[2:] for r in old}
                current = {(r[0], r[1]): r[2:] for r in new}
                for key in sorted(previous.keys() | current.keys()):
                    if previous.get(key) != current.get(key):
                        print(key, previous.get(key), current.get(key))
        print(item, len(old))
    original, updated = [{r[0]: r[1:] for r in snapshot(d, "progress", 0)} for d in (control, candidate)]
    require(original.keys() == updated.keys(), "Изменился состав проектов")
    for key, old in original.items():
        new = updated[key]
        require(old[3:] == new[3:] and math.isclose(float(old[2]), float(new[2]), abs_tol=0.00001),
                (key, old, new))
    if original["Electricity"][3] == "True" and original["SteamEngineTech"][3] == "False":
        print("Сохранено электричество без выдачи паровой механизации")
    print("Карта, поселенцы, эпоха, сложность, завершено", *maps[0])
    print("Исходные и итоговые ошибки", *[sum(n for (level, _), n in log(d).items() if level != "WARN")
                                            for d in (control, candidate)])
    print("Проверены две загрузки и доли прогресса", len(original))
    require(not differences, f"Изменились записи {differences}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("candidate", type=Path)
    pair = parser.parse_args()
    verify(pair.control, pair.candidate)
