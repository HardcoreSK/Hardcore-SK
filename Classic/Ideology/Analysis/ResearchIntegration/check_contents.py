"""Проверка содержимого контрольных копий XML без изменения сохранений."""
import argparse
from pathlib import Path
import xml.etree.ElementTree as ET


def attributes(node, fields):
    return tuple(node.findtext(k, "") for k in fields.split())


def equipment(path, colonists):
    root = ET.parse(path)
    gear = {}
    skills = {}
    jobs = {}
    for thing in root.iter():
        identity = thing.findtext("id")
        if not identity:
            continue
        if identity in colonists:
            for node in thing.findall("skills/skills/li"):
                skills[identity, node.findtext("def")] = attributes(node, "level passion xpSinceLastLevel xpSinceMidnight")
            for part in ("equipment/equipment", "apparel/wornApparel", "inventory/innerContainer", "carryTracker/innerContainer"):
                for node in thing.findall(part + "/innerList/li"):
                    gear[identity, part, node.findtext("id")] = attributes(
                        node, "def stuff stackCount health quality count currentAmmo selectedAmmo")
        if thing.get("Class") == "UnfinishedThing":
            cost = sorted(attributes(x, "id def stuff stackCount") for x in thing.findall("ingredients/li"))
            jobs[identity] = attributes(thing, "def stuff creator bill recipe workLeft") + (tuple(cost),)
    return dict(skills=skills, gear=gear, jobs=jobs)


def differences(before, after):
    return [(k, before.get(k), after.get(k)) for k in before.keys() | after.keys()
            if before.get(k) != after.get(k)]


def verify(control, candidate, original=None):
    colonists = {line.split("\t")[0] for line in
                 (control / "skills0.tsv").read_text(encoding="utf-8-sig").splitlines()}
    if not colonists:
        raise ValueError("Нет колонистов")
    reference = equipment(original, colonists) if original else None
    previous = None
    for idx in (1, 2):
        data = [equipment(d / "Profile/Saves" / f"Round{idx}.rws", colonists) for d in (control, candidate)]
        baseline, updated = data
        if len(baseline["skills"]) != 12 * len(colonists):
            raise ValueError("Нет всех навыков поселенцев")
        for key in baseline:
            changed = differences(baseline[key], updated[key])
            if changed:
                raise ValueError((idx, key, len(changed), changed[:2]))
            if reference and idx == 1:
                initial = differences(reference[key], baseline[key])
                if initial:
                    print("Отличия контроля от исходного XML", key, len(initial), initial[:3])
            if previous:
                changes = differences(previous[key], updated[key])
                if key == "skills":
                    # Такты при сохранении могут изменить опыт. Уровень и интерес должны сохраниться.
                    changes = [r for r in changes if not r[1] or not r[2] or r[1][:2] != r[2][:2]]
                if changes:
                    raise ValueError((idx, key, len(changes), changes[:2]))
        print(candidate.name, idx, {k: len(v) for k, v in updated.items()})
        previous = updated


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("control", type=Path)
    parser.add_argument("candidate", type=Path)
    parser.add_argument("--original", type=Path)
    args = parser.parse_args()
    verify(args.control, args.candidate, args.original)
