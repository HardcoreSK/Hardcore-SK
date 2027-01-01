"""Чтение таблиц пробы и итогового XML одного и того же запуска."""
import csv
import hashlib
import re
import xml.etree.ElementTree as ET
from collections import defaultdict
from pathlib import Path

from model import BOWL, Science, counts, split


def read(folder, table):
    with (folder / (table + ".tsv")).open(encoding="utf-8-sig", newline="") as src:
        result = list(csv.DictReader(src, delimiter="\t", quoting=csv.QUOTE_NONE))
    if any(None in row or None in row.values() for row in result):
        raise ValueError(f"{table}: нарушена структура TSV")
    return result


def index(folder, table):
    rows = read(folder, table)
    result = {x["id"]: x for x in rows}
    if not result or "" in result or len(result) != len(rows):
        raise ValueError(f"{table}: пустая таблица или повтор ключа")
    return result


def join(values):
    return ",".join(sorted(values))


def save(out, name, columns, rows):
    with (out / (name + ".tsv")).open("w", encoding="utf-8-sig", newline="") as f:
        writer = csv.writer(f, delimiter="\t", lineterminator="\n", quoting=csv.QUOTE_NONE, quotechar=None)
        writer.writerow(columns.split())
        writer.writerows(rows)


def sha(path):
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def xml_data(path):
    """MissileGirl сохраняет Item/path, штатный дамп содержит голый Defs."""
    projects, refs, generated, refineries = {}, set(), set(), {}
    extra = {"unpowered": {}, "collider": {}, "feeder": False, "matter": {}}
    for event, elem in ET.iterparse(path, events=("start", "end")):
        if event == "start":
            if elem.tag == "Item" and "path" in elem.attrib:
                source = re.split(r"\\(?=Data\\|Mods\\)", elem.get("path"), maxsplit=1)[-1]
            elif elem.tag == "Defs":
                source = ""
            continue
        key = elem.findtext("defName")
        if not key or elem.get("Abstract", "false").lower() == "true":
            continue
        if elem.tag == "ResearchProjectDef":
            if key in projects:
                raise ValueError(f"Дубль XML {key}")
            projects[key] = dict(tier=elem.findtext("techLevel", "Undefined"),
                                 prereqs=join({v.text for v in elem.findall("prerequisites/li") if v.text}),
                                 hidden=join({v.text for v in elem.findall("hiddenPrerequisites/li") if v.text}),
                                 source=source, label=elem.findtext("label", ""))
        factor = elem.findtext("building/unpoweredWorkTableWorkSpeedFactor")
        if factor:
            extra["unpowered"][key] = float(factor)
        if elem.findtext("thingClass") == "SK.Building_HadronCollider":
            extra["collider"][key] = True
        if key == "HadronColliderFeeder":
            extra["feeder"] = any(v.text == "Matter" for v in elem.iter("li"))
        if elem.tag == "SK.MatterResourceDef":
            extra["matter"][key] = [elem.findtext(s) for s in (
                "resourceDefName", "spawnRangeMin", "spawnRangeMax", "ticksToProduce")]
        for comp in elem.findall('comps/li[@Class="Rimefeller.CompProperties_Refinery"]'):
            refineries[key] = (comp.findtext("Product"), comp.findtext("StackSize"), comp.findtext("ConsumeRate"),
                               comp.findtext("compClass"))
        if elem.find("recipeMaker") is not None:
            generated.add(key)
        for xpath in (".//researchProject", ".//requiredResearch", ".//requiredResearch/li",
                      ".//startingResearchProjects/li", ".//researchPrerequisite", ".//researchPrerequisites/li",
                      ".//sowResearchPrerequisites/li", ".//researchProjects/li", ".//researchProjectsRequired/li"):
            for node in elem.findall(xpath):
                if node.text and node.text.strip():
                    refs.add((node.text.strip(), elem.tag, key, xpath[3:], source))
        elem.clear()
    return projects, refs, generated, refineries, extra


def legacy(folder):
    """Ранее измерялся только основной тип стола. Не переносим сюда сегодняшние определения."""
    p = index(folder, "research")
    b = index(folder, "things")
    for x in p.values():
        x["alternatives"] = ""
    # В старой выгрузке нет linkableFacilities. Используем лишь уже наблюдавшиеся пары.
    for x in b.values():
        x["links"] = ""
    for x in p.values():
        if x["bench"]:
            row = b[x["bench"]]
            row["links"] = join(split(row["links"]) | split(x["facilities"]))
    return Science(p, b, BOWL), index(folder, "recipes")


class Snapshot:
    def __init__(self, path, disabled=()):
        self.root = path
        if (path / "result.txt").read_text().strip() != "DONE":
            raise ValueError("Проба не завершена")
        self.mods = (path / "mods.txt").read_text(encoding="utf-8-sig").lower().splitlines()
        for filename in ("Before.xml", "Config/ModsConfig.xml"):
            expected = [n.text.lower() for n in ET.parse(path / filename).findall("./activeMods/li")]
            if expected != self.mods:
                raise ValueError(f"Порядок {filename} не совпадает с игрой")
        cache = path / "MissileGirl/Cache"
        self.xml_path = cache / "Unified.xml"
        if self.xml_path.exists():
            if [x.get("packageId").lower() for x in ET.parse(cache / "ModList.xml").findall("Mod")] != self.mods:
                raise ValueError("Порядок кэша не совпадает с игрой")
        else:
            self.xml_path = path / "Unified.xml"
        self.xml, self.refs, self.makers, self.refineries, self.extra = xml_data(self.xml_path)
        self.run, = read(path, "run")
        self.p = index(path, "research")
        self.r = index(path, "recipes")
        self.b = index(path, "things")
        for k, factor in self.extra["unpowered"].items():
            if k in self.b:
                self.b[k]["unpowered"] = factor
        self.plants = index(path, "plants")
        self.stations = index(path, "stations")
        self.ammo = read(path, "ammo")
        self.ingredients = defaultdict(list)
        for row in read(path, "ingredients"):
            self.ingredients[row["id"]].append(row)
        gifts = {k for k, x in self.p.items() if x["finished"] == "True"}
        if self.run["mode"] == "Bowl" and gifts != BOWL:
            raise ValueError(f"Неожиданная выдача «Раскола» {gifts}")
        # Скрытые знания Anomaly остаются условно достижимыми. Скрытие обычного
        # проекта берём из реальной колонии, не из ожидаемого состава кандидата.
        hidden = {k for k, x in self.p.items() if x["isHidden"] == "True" and not x["knowledge"]}
        self.sc = Science(self.p, self.b, gifts, set(disabled) | hidden)

    def verify(self, full):
        errors = []
        reverse = defaultdict(set)
        for k, x in self.stations.items():
            for r in split(x["all"]):
                reverse[r].add(k)
            if split(x["processes"]) - split(x["all"]):
                errors.append(f"{k} процессы вне AllRecipes")
        for k, x in self.r.items():
            if reverse[k] != split(x["users"]) or split(x["allUsers"]) != reverse[k]:
                errors.append(f"{k} расхождение AllRecipeUsers и AllRecipes")
            if split(x["single"]) | split(x["multiple"]) != split(x["tech"]):
                errors.append(f"{k} несовпадение условий")
            for z in self.ingredients[k]:
                if not split(z["defaults"]) <= split(z["possible"]) <= split(z["raw"]):
                    errors.append(f"{k} фильтр {z['index']}")
        if full:
            for thing, station in [("GlassEye", "TableBasicProsthetic"), ("CE_Apparel_ExoFrame", "HyperTailoringBench")]:
                r = self.r["Make_" + thing]
                if (thing not in self.makers or counts(r["products"]) != {thing: 1}
                        or station not in split(r["users"]) or not self.b[thing]["makerUsers"]):
                    errors.append(f"{thing} генерация")
            if (not {"TableFurnace", "GlassworkTable"} <= split(self.r["MakeGlass"]["users"])
                    or "MakeGlass" not in split(self.stations["TableFurnace"]["declared"])
                    or "MakeGlassBatch_Process" not in split(self.stations["Vile_CeramicKiln"]["processes"])
                    or split(self.ingredients["MakeGlass"][0]["possible"]) != {"GlassBatch"}
                    or "Glass" not in counts(self.r["MakeGlass"]["products"])):
                errors.append("Стекло и шихта")
            if "MakeGlassBatch" not in split(self.stations["GlassworkTable"]["all"]):
                errors.append("Второй путь шихты")
            if not self.ammo or not any(x["surgery"] == "True" for x in self.r.values()):
                errors.append("Отсутствуют боеприпасы или операции")
        return errors

    def registry(self, out, ref=None):
        sc = self.sc
        rows = []
        # Ушедшие из состава определения перечисляет сравнение в Report.md.
        # В реестре маршрутов нужны только определения проверяемой сборки.
        for k in sorted(self.xml.keys() | self.p.keys()):
            p, x = self.p.get(k, {}), self.xml.get(k, {})
            old = (ref or {}).get(k, {})
            path = sc.best(sc.paths.get(k, ()))
            status = "отключён" if k in sc.disabled else "выдан" if k in sc.gifts else (
                "нет пути" if path is None else "условно" if p.get("knowledge") else "путь")
            rows.append([k, p.get("label"), p.get("pack"), x.get("source"), x.get("tier"), p.get("preTree"), p.get("tier"),
                         x.get("prereqs"), p.get("prereqs"), x.get("hidden"), p.get("hidden"), p.get("tags"),
                         p.get("bench"), p.get("alternatives"), join(sc.benches.get(k, ())), p.get("facilities"),
                         p.get("mods"), p.get("items"), p.get("analyzed"), p.get("techprints"), p.get("mechanitor"),
                         p.get("knowledge"), p.get("points"), p.get("isHidden"), p.get("hideWhen"), status,
                         p.get("cost"), p.get("effective"), p.get("apparent"), p.get("factor"),
                         sc.total(path) if path is not None and k != "ResearchInfinite" else None, join(path or ()),
                         old.get("tier"), old.get("prereqs"), old.get("hidden")])
        save(out, "projects", "id label pack xmlSource xmlTier preTree tier xmlParents parents xmlHidden hidden tags "
             "bench alternatives compatible facilities mods items analyzed techprints mechanitor knowledge points "
             "hiddenNow hideWhen status base effective apparent factor total path referenceTier referenceParents referenceHidden", rows)
        # Отдельные прямые ссылки двух стадий. При различных назначениях defName
        # одинаковый текст в нерелевантном поле не является ссылкой на исследование.
        direct = set()
        for k, p in self.p.items():
            for field in ("prereqs", "hidden"):
                for dep in split(p[field]):
                    direct.add((dep, "игра", "ResearchProjectDef", k, field, p["pack"]))
        for table, kind, fields in ((self.b, "BuildableDef", ("tech", "makerTech")),
                                    (self.plants, "Plant", ("tech",)), (self.r, "RecipeDef", ("tech",))):
            for k, item in table.items():
                for field in fields:
                    for dep in split(item[field]):
                        direct.add((dep, "игра", kind, k, field, item.get("pack", self.b.get(k, {}).get("pack"))))
        for dep, kind, k, field, source in self.refs:
            if dep in self.p:
                direct.add((dep, "XML", kind, k, field, source))
        save(out, "vanilla", "project label original stage type consumer field source",
             ([dep, self.p[dep]["label"], self.xml.get(dep, {}).get("label"), *link]
              for dep, *link in sorted(direct) if self.p[dep]["pack"].lower().startswith("ludeon.rimworld")))
        save(out, "equipment", "id tech links power unpoweredFactor components",
             ([k, x["tech"], x["links"], x["power"], x.get("unpowered"), x["components"]]
              for k, x in self.b.items() if x["category"] == "Building" and x["blueprint"]))
        save(out, "collider", "id product min max ticks stations feeder",
             ([k, *v, join(self.extra["collider"]), self.extra["feeder"]] for k, v in self.extra["matter"].items()))
        save(out, "refineries", "station product stack rate comp active",
             ([k, *v, v[3] in split(self.b.get(k, {}).get("components", ""))] for k, v in self.refineries.items()))
        save(out, "processes", "id station tech products days",
             ([k, station, self.r[k]["tech"], self.r[k]["products"], self.r[k]["processDays"]]
              for station, row in self.stations.items() for k in sorted(split(row["processes"]))))
        save(out, "operations", "id users tech worker adds removes body skills",
             ([k, x["users"], x["tech"], x["worker"], x["adds"], x["removes"], x["body"], x["skills"]]
              for k, x in self.r.items() if x["surgery"] == "True"))
        save(out, "blueprints", "id blueprint tech cost stuff categories skill",
             ([k, x["blueprint"], x["tech"], x["actualCost"], x["actualStuff"], x["stuffCats"], x["skill"]]
              for k, x in self.b.items() if x["blueprint"] and self.b.get(x["blueprint"], {}).get("isBlueprint") == "True"))
        save(out, "products", "id recipe count tech stations",
             ([item, k, amount, x["tech"], x["users"]] for k, x in self.r.items()
              for item, amount in counts(x["products"]).items()))
