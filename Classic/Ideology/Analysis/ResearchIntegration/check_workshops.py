"""Привязать игровую проверку отдельных условий и выпуска к решениям audit.py."""
import argparse
import csv
import math
from pathlib import Path

from check_run import edges, require, rows


def indexed(path, columns):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        records = list(csv.DictReader(stream, delimiter="\t", quoting=csv.QUOTE_NONE))
    result = {r["id"]: r for r in records}
    require(len(records) == len(result) and bool(result), path)
    require(set(columns) <= records[0].keys(), path)
    return result


def group(path):
    records = rows(path)
    result = {tuple(r[:2]): r[2:] for r in records}
    require(records and len(records) == len(result), path)
    return result


def smelting(trial):
    # У обломков собственный набор smeltProducts. В игре доли округляются для каждой плавки.
    limits = {"ChunkSlagSteel": {"Steel": 10, "AluminiumBar": 5, "CopperBar": 3},
              "ChunkMechanoidSlag": {"Steel": 5, "AluminiumBar": 5, "CopperBar": 3, "Tungsten": 5}}
    data = {}
    for row in rows(trial / "proof.txt"):
        if row[0] != "Переплавка":
            continue
        _, table, material, actual = row
        pair = table, material
        require(pair not in data and material in limits, pair)
        amounts = {name: int(qty) for name, qty in (entry.split("=") for entry in actual.split(","))}
        require(amounts.keys() == limits[material].keys() and len(amounts) == len(actual.split(",")), pair)
        require(all(0 < qty <= limits[material][name] for name, qty in amounts.items()), pair)
        data[pair] = actual
    require(data.keys() == {(table, k) for table in ("EAF", "Kiln", "ElectricSmelter") for k in limits},
            "Нужны обе плавки на каждой печи")
    return data


def compare(model, trial, output):
    decisions = indexed(model / "decisions.tsv", ["digest", "current"])
    ledger = indexed(model / "ledger.tsv", ["current_tech", "current_users", "current_products"])
    checks = group(trial / "workshops.tsv")
    made = group(trial / "fabricated.tsv")
    smelted = smelting(trial) if any(k[0] == "ExtractMetalFromSlag" for k in made) else {}
    require(all(v[0] == "OK" for v in made.values()), "Не удалась проба изготовления")
    successful_memes = {(r[1], r[2]): r[3] for r in rows(trial / "proof.txt")
                        if r[0] == "Мем" and r[-1] == "True"}
    require(not any(pair[4] for pair in checks.values()), "Обход условий станка, заказа или рецепта")
    require(set(made) == set(map(tuple, rows(trial / "test-crafts.tsv"))), "Неполная проверка изготовления")
    require(all(k in decisions for k, row in ledger.items() if row["current"] == "разрыв"
                or row["control"] == "разрыв" or row["beforeSHA"] != row["afterSHA"]), "Не все изменения учтены")
    review = []
    with output.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream, delimiter="\t", lineterminator="\n", quoting=csv.QUOTE_NONE)
        writer.writerow("id table tech bench products materials actual efficiency status digest".split())
        for key, row in decisions.items():
            item = ledger[key]
            require(item["current"] == row["current"], key)
            stations = edges(row["stations"])
            if not stations or row["current"] not in ("совпало", "разрыв"):
                review.append((key, "-", "проверить маршрут", row["current"]))
                continue
            for table in sorted(stations):
                result = checks.get((key, table))
                production = made.get((key, table))
                problems = []
                if result is None:
                    problems.append("нет пары в игре")
                else:
                    tech, bench, recipe_ok, bench_ok, violations = result[:5]
                    expected = edges(item["current_tech"])
                    if key == "MakeAmmo_SlingBall_Stone" and expected == {"Craft_0"}:
                        # В исходном «Расколе» эффективное условие задаётся в BowlRules.
                        expected = {"HSK_BasicWeapons"}
                    if edges(tech) != expected:
                        problems.append("условия " + tech)
                    if violations:
                        problems.append(violations)
                    special = successful_memes.get((key, table))
                    if bench_ok != "True" or (recipe_ok != "True" and special not in edges(result[6])):
                        problems.append("внешнее условие")
                if production:
                    if production[0] != "OK":
                        problems.append("выпуск " + production[1])
                    elif key == "ExtractMetalFromSlag":
                        material, qty = production[1].split("=")
                        if qty != "1" or production[2] != smelted.get((table, material)):
                            problems.append("переплавка не совпала с пробой")
                    else:
                        multiplier = float(production[3]) if len(production) > 3 else 1.0
                        stats = [v for v in production[4:] if v]
                        if multiplier != 1 and not stats:
                            problems.append("нет характеристики для коэффициента")
                        expected = set()
                        for item_count in edges(item["current_products"]):
                            product, quantity = item_count.rsplit("=", 1)
                            expected.add(f"{product}={math.ceil(int(quantity) * multiplier)}")
                        if edges(production[2]) != expected:
                            problems.append("изменён выход " + production[2])
                elif row["current"] == "разрыв" or int(row["delta"] or 0) >= 10000:
                    problems.append("нет пробы выпуска")
                if problems:
                    review.append((key, table, *problems))
                status = ", ".join(problems) if problems else "изготовлено" if production else "допуск"
                writer.writerow([key, table, result[0] if result else item["current_tech"], result[1] if result else "",
                                 item["current_products"], production[1] if production and production[0] == "OK"
                                 else "", production[2] if production and production[0] == "OK" else "",
                                 " ".join(x for x in production[3:] if x) if production else "", status, row["digest"]])
    print(len(ledger), "в реестре,", len(decisions), "в разборе,", len(checks), "пар,", len(made),
          "проб производства,", len(review), "требуют отдельной проверки")
    for issue in review:
        print(*issue, sep="\t")
    return review


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("model", type=Path)
    parser.add_argument("trial", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    raise SystemExit(bool(compare(args.model, args.trial, args.output)))
