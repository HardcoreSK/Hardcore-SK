"""Проверка состава первого изделия. Количество сырья не подменяет цену технологий."""
from collections import defaultdict

from model import Rule, counts, individual, production, reach, split
from registry import join, read, save


SHIP = ("Ship_Beam", "Ship_ComputerCore", "Ship_SensorCluster", "Ship_Engine",
        "Ship_Reactor", "Ship_CryptosleepCasket")
TANK = ("VVE_Bulldog_Blueprint",)
DRILL = ("OilWell", "OilStorage", "OilPipeline", "ResourceConsole", "CrudeCracker",
         "FuelStorage", "RefineryLoadingBay")


def resources(data, rules):
    sources = defaultdict(set)
    for k, b in data.b.items():
        resource = b["mineable"]
        if resource and resource not in {"Jade", "Plasteel", "ComponentIndustrial", "Filth_RubbleRock"}:
            sources[resource].add("руда/" + k)
    # Дикие растения и добыча животных берутся из биомов. Выпуск кожи требует разделки туши.
    prey = {item for line in data.ingredients.get("ButcherCorpseFlesh", ()) for item in split(line["possible"])}
    for row in read(data.root, "wild"):
        k = row["id"]
        if row["kind"] == "plant":
            product = data.plants.get(k, {}).get("harvest")
            if product:
                sources[product].add("сбор/" + k)
        elif row["corpse"] in prey:
            sources[row["corpse"]].add("охота/" + k)
            if row["leather"]:
                needs = individual("R/", ["ButcherCorpseFlesh"]) + individual("M/", [row["corpse"]])
                rules.append(Rule("M/" + row["leather"], k, needs))
    for station, (item, _, _, comp) in data.refineries.items():
        if comp in split(data.b.get(station, {}).get("components", "")) and item in data.b:
            needs = individual("B/", (*DRILL, station)) + individual("M/", ["Pipe"])
            rules.append(Rule("M/" + item, "Rimefeller/" + station, needs))
    # Связка из Buildings_Production_Futuristic.xml и SK.MatterResourceDef.
    if data.extra["feeder"] and "Matter" in data.b:
        for station in data.extra["collider"]:
            for name, (product, _, _, _) in data.extra["matter"].items():
                if product == "Antimatter" and station in data.b:
                    needs = individual("B/", [station, "HadronColliderFeeder"]) + individual("M/", ["Matter"])
                    rules.append(Rule("M/" + product, name, needs))
    return sources


def trace(ready, goals):
    todo = list(goals)
    found = set()
    while todo:
        key = todo.pop()
        if key not in found:
            found.add(key)
            todo.extend(ready[key][1])
    return found


def witness(sc, rules, seeds, ready, goals):
    """Проверяем удаление необязательных технологий в пределах конкретного найденного маршрута."""
    if not goals <= ready.keys():
        return None, None
    subset = {k[2:] for k in trace(ready, goals) if k.startswith("P/")} - sc.gifts
    mandatory = set()
    for target in goals:
        if target.startswith("B/"):
            paths = sc.joint(sc.hardware[target[2:]])
            if paths:
                mandatory.update(frozenset.intersection(*paths))
    for k in sorted(subset - mandatory, key=lambda x: (-sc.price[x], x)):
        if k not in subset:
            continue
        allow = subset - {k}
        trial = reach([r for r in rules if not r.product.startswith("P/") or r.product[2:] in allow], seeds)
        if goals <= trial.keys():
            ready = trial
            subset = {x[2:] for x in trace(trial, goals) if x.startswith("P/")} - sc.gifts
    return subset, ready


def supply(data, out):
    sc = data.sc
    rules = production(sc, data.r, data.ingredients, data.plants)
    sources = resources(data, rules)
    seeds = {"M/" + k for k in sources} | {"P/" + k for k in sc.gifts}
    local = reach(rules, seeds)
    purchases = {k for k in ("Glass", "Plastic", "Rubber") if data.b.get(k, {}).get("trade") in ("All", "Buyable")}
    trade = reach(rules, seeds | {"M/" + k for k in purchases})
    save(out, "sources", "item methods", ([k, join(v)] for k, v in sorted(sources.items())))
    save(out, "reach", "node local route requires withPurchase purchaseRoute purchaseRequires",
         ([k, k in local, local.get(k, ("", ()))[0], join(local.get(k, ("", ()))[1]), k in trade,
           trade.get(k, ("", ()))[0], join(trade.get(k, ("", ()))[1])]
          for k in sorted(set(local) | set(trade) | {r.product for r in rules})))
    save(out, "blocked", "node route missingGroups",
         ([r.product, r.via, "|".join(join(g) or "∅" for g in r.needs if not g.intersection(local))]
          for r in rules if r.product not in local))
    routes, totals, bills = [], [], []
    for name, parts in (("танк", TANK), ("корабль", SHIP)):
        if not set(parts) <= data.b.keys():
            continue
        goals = {"B/" + k for k in parts}
        for part in parts:
            b = data.b[part]
            for item, amount in counts(b["actualCost"]).items():
                methods = [k for k, r in data.r.items() if item in counts(r["products"]) and sc.stations(r)]
                bills.append([name, part, item, amount, join(methods), "M/" + item in local])
            if int(b["actualStuff"]):
                bills.append([name, part, b["stuffCats"], b["actualStuff"], "материал постройки", ""])
        base = sc.best(sc.joint(set().union(*(sc.hardware[k] for k in parts))))
        for outside in ([], ["AIPersonaCore"]) if name == "корабль" else ([],):
            start = seeds | {"M/" + k for k in outside}
            # Единственное доставленное ядро резервируется под компьютер. Нельзя
            # одновременно поставить его, разобрать на чипы и получить из него сплав.
            reserved = {"M/" + k for k in outside}
            permitted = [rule for rule in rules if rule.product == "B/Ship_ComputerCore"
                         or not any(g & reserved for g in rule.needs)] if outside else rules
            available = reach(permitted, start) if outside else local
            path, proof = witness(sc, permitted, start, available, goals)
            totals.append([name, join(outside), sc.total(base) if base is not None else None,
                           sum(sc.price[k] for k in path) if path is not None else None, join(goals - available.keys()),
                           join((path or set()) - (base or set())), join(path or set())])
            if proof is not None:
                used = trace(proof, goals)
                for k, (via, req) in proof.items():
                    if k in used:
                        routes.append([name, join(outside), k, via, join(req)])
    save(out, "components", "target part material count methods local", bills)
    save(out, "supply", "target external plan route missing extra path", totals)
    save(out, "routes", "target external node method needs", routes)
    return local, trade, totals, purchases
