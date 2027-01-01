"""Два независимых расчёта. Цена знаний и достижимость при заданном снабжении."""
from collections import defaultdict, deque
from dataclasses import dataclass
from decimal import Decimal
from functools import lru_cache


def split(value):
    return frozenset(filter(None, value.split(",")))


def counts(value):
    return {k: Decimal(n) for k, n in (part.rsplit("=", 1) for part in value.split(",") if part)}


EMPTY = frozenset()
BOWL = split("Food_00,Food_0,Craft_0,HSK_BasicWeapons")


def minimal(paths):
    """Отбрасываем только надмножества. Более дорогая ветвь может иметь общего предка с соседней."""
    keep = []
    for path in sorted(set(paths), key=lambda x: (len(x), sorted(x))):
        if not any(prev <= path for prev in keep):
            keep.append(path)
    return tuple(keep)


def combine(groups):
    paths = (EMPTY,)
    for group in groups:
        paths = minimal(a | b for a in paths for b in group)
        if not paths:
            break
    return paths


class Science:
    """Наименьшая неподвижная точка. Неподтверждённое циклическое основание не попадает в пути."""

    def __init__(self, projects, buildings, gifts=(), disabled=()):
        self.projects = projects
        self.buildings = buildings
        self.gifts = frozenset(gifts)
        self.disabled = frozenset(disabled) - self.gifts
        self.price = {k: int(Decimal(p["cost"])) for k, p in projects.items()}
        self.price["ResearchInfinite"] = 0
        self.parents = {k: split(p["prereqs"]) | split(p["hidden"]) for k, p in projects.items()}
        self.hardware = {k: split(b["tech"]) for k, b in buildings.items()}
        self.facilities = {k: split(p["facilities"]) for k, p in projects.items()}
        self.benches = {}
        self.paths = {}
        self.missing = set()
        self.rules = defaultdict(list)
        self.total = lru_cache(maxsize=100000)(self._total)
        fallback = {k for k in ("PrimitiveResearchBench", "SimpleResearchBench", "HiTechResearchBench")
                    if k in buildings}
        for key, p in projects.items():
            tables = split(p["bench"]) | split(p["alternatives"]) or fallback
            fac = self.facilities[key]
            self.missing.update((key, dep) for dep in self.parents[key] - projects.keys())
            self.missing.update((key, dep) for dep in (tables | fac) - buildings.keys())
            self.benches[key] = frozenset(b for b in tables if b in buildings and fac <= split(buildings[b]["links"]))
            if key in self.disabled or not fac <= buildings.keys():
                continue
            for b in sorted(self.benches[key]):
                req = self.parents[key].union(*(self.hardware[h] for h in fac | {b}))
                self.missing.update((key, dep) for dep in req - projects.keys())
                self.rules[key].append(req)
        self._solve()

    def _solve(self):
        dependents = defaultdict(set)
        for k, rules in self.rules.items():
            for req in rules:
                for d in req:
                    dependents[d].add(k)
        self.paths = {k: (EMPTY,) for k in self.gifts if k in self.projects}
        pending = set(self.rules) - self.gifts
        while pending:
            k = pending.pop()
            paths = minimal(path | {k} for rule in self.rules[k] for path in self.joint(rule) if k not in path)
            if paths and self.paths.get(k) != paths:
                self.paths[k] = paths
                pending.update(dependents[k] - self.gifts)

    def joint(self, keys):
        return combine(self.paths.get(k, ()) for k in sorted(keys))

    def _total(self, path):
        return sum(self.price[k] for k in path)

    def best(self, paths):
        return min(paths, key=lambda x: (self.total(x), len(x), sorted(x)), default=None)

    def stations(self, recipe):
        return sorted(k for k in split(recipe["users"]) if self.buildings[k]["category"] == "Building")

    def workshop(self, recipe):
        """Сравнение с совместимым срезом. Путь до знаний изделия и минимальная доплата за один станок."""
        stations = self.stations(recipe)
        req = split(recipe["tech"])
        if not (stations and req and recipe["products"]):
            return None
        routes = self.joint(req)
        path = self.best(routes)
        options = {}
        for station in stations:
            options[station] = self.best(self.joint(req | self.hardware[station]))
        usable = [k for k, route in options.items() if route is not None]
        if path is None or not usable:
            return dict(gap=True, stations=stations, choice="", path=path, extra=None, delta=None, options=options)
        choice = min(usable, key=lambda k: (self.total(options[k]), len(options[k]), k))
        # При двух равных путях сохраняем тот, который даёт рабочую станцию.
        if self.total(options[choice]) == self.total(path):
            path = next((p for p in routes if p == options[choice]), path)
        gap = not any(self.hardware[k] <= (path | self.gifts) for k in stations)
        return dict(gap=gap, stations=stations, choice=choice, path=path, extra=options[choice] - path,
                    delta=self.total(options[choice]) - self.total(path), options=options)


@dataclass(frozen=True)
class Rule:
    product: str
    via: str
    needs: tuple  # Каждый элемент обязателен. Внутри элемента достаточно одной альтернативы.


def reach(rules, seeds):
    """Отдельный проход с нуля, без присвоения недостижимым объектам нулевой цены."""
    ready = {k: ("источник", ()) for k in sorted(seeds)}
    queue = deque(ready)
    required = defaultdict(list)
    left = []
    chosen = []
    for i, rule in enumerate(rules):
        left.append(len(rule.needs))
        chosen.append([None] * len(rule.needs))
        if not rule.needs and rule.product not in ready:
            queue.append(rule.product)
            ready[rule.product] = (rule.via, ())
        for j, group in enumerate(rule.needs):
            for source in group:
                required[source].append((i, j))
    while queue:
        key = queue.popleft()
        for i, j in required.pop(key, ()):
            if chosen[i][j] is not None:
                continue
            chosen[i][j] = key
            left[i] -= 1
            r = rules[i]
            if not left[i] and r.product not in ready:
                ready[r.product] = (r.via, tuple(chosen[i]))
                queue.append(r.product)
    return ready


def individual(prefix, names):
    return tuple(frozenset({prefix + k}) for k in sorted(names))


def alternatives(prefix, names):
    return (frozenset(prefix + k for k in names),)


def production(science, recipes, ingredients, plants):
    """Технологические условия для первой копии. Запасы и количество партий проверяются отдельно."""
    rules = []
    stuff = defaultdict(set)
    for k, b in science.buildings.items():
        for category in split(b["sourceCats"]):
            stuff[category].add(k)
    for k in sorted(science.rules):
        requirements = individual("P/", science.parents[k]) + individual("B/", science.facilities[k])
        requirements += alternatives("B/", science.benches[k])
        rules.append(Rule("P/" + k, "исследование", requirements))
    for k, b in science.buildings.items():
        if b["category"] != "Building" or not b["blueprint"] or b["isBlueprint"] == "True":
            continue
        needs = individual("P/", science.hardware[k]) + individual("M/", counts(b["actualCost"]))
        needs += individual("B/", split(b["buildingPrereqs"]))
        if b.get("unpowered", 0) <= 0 and any(float(x) > 0 for x in split(b.get("power", ""))):
            needs += individual("P/", ["Electricity"])
        if int(b["actualStuff"]) > 0:
            needs += alternatives("M/", set().union(*(stuff[c] for c in split(b["stuffCats"]))))
        rules.append(Rule("B/" + k, "постройка", needs))
    for k, p in plants.items():
        if p["harvest"] and p["sowable"] == "True":
            tags = split(p["tags"])
            needs = individual("P/", split(p["tech"]))
            if "Ground" not in tags:
                if "Hydroponic" not in tags:
                    continue
                needs += individual("B/", ["HydroponicsBasin"])
            rules.append(Rule("M/" + p["harvest"], k, needs))
    for k, r in recipes.items():
        users = science.stations(r)
        if not users or r["surgery"] == "True":
            continue
        needs = individual("P/", split(r["tech"])) + alternatives("B/", users)
        for i in ingredients.get(k, ()):
            needs += alternatives("M/", split(i["possible"]))
        rules.append(Rule("R/" + k, "заказ", needs))
        for product, size in counts(r["products"]).items():
            if size > 0:
                rules.append(Rule("M/" + product, k, individual("R/", [k])))
    return rules
