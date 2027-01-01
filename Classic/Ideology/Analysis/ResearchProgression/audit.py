"""Сверка контрольного запуска и, по выбору, отдельного объединённого кандидата."""
import argparse
import re
from collections import Counter, defaultdict
from pathlib import Path

from milestones import POINTS, checkpoints
from model import split
from registry import Snapshot, join, legacy, read, save, sha, xml_data
from supply import supply
from workshops import compare


def edges(projects):
    return {(k, dep) for k, row in projects.items() for dep in split(row["prereqs"]) | split(row["hidden"])}


def ammo_users(data, out):
    users = defaultdict(set)
    mounted = defaultdict(set)
    for k, item in data.b.items():
        for turret in split(item["vehicleTurrets"]):
            mounted[turret].add(k)
        for group in split(item["ammoSet"]):
            users[group].add(k)
        if item["turret"] in data.b:
            for group in split(data.b[item["turret"]]["ammoSet"]):
                users[group].add(k + "/" + item["turret"])
    for turret in read(data.root, "turrets"):
        for group in split(turret["sets"]) | split(turret["resolved"]):
            users[group].add("башня/" + turret["id"])
            users[group].update(k + "/" + turret["id"] for k in mounted[turret["id"]])
    products = defaultdict(list)
    for r in read(out, "products"):
        products[r["id"]].append(r)
    save(out, "loads", "set consumers ammo projectile recipe count stations tech",
         ([x["id"], join(users[x["id"]]), x["ammo"], x["projectile"], r.get("recipe"), r.get("count"),
           r.get("stations"), r.get("tech")] for x in data.ammo for r in products[x["ammo"]] or [{}]))


def log_errors(root):
    pattern = re.compile(r"^\d\d:\d\d:\d\d\s+(ERROR|EXCEPTION|FATAL)\b")
    return [s for s in (root / "stdout.log").read_text(encoding="utf-8-sig", errors="replace").splitlines()
            if pattern.match(s)]


def report(args):
    control = Snapshot(args.control)
    candidate = args.candidate is not None
    d = Snapshot(args.candidate) if candidate else control
    out = args.out
    if out.resolve() in {args.control.resolve(), d.root.resolve(), args.old.resolve()}:
        raise ValueError("Укажите отдельный выходной каталог")
    out.mkdir(parents=True, exist_ok=True)
    ref = xml_data(args.reference)[0] if args.reference else None
    d.registry(out, ref)
    ammo_users(d, out)
    errors = d.verify(args.full)
    stats, reviews, pending = compare(out, legacy(args.old), control, d, args.approvals)
    checkpoints_rows, forecast_n = checkpoints(out, control, d, candidate)
    local, trade, totals, buys = supply(d, out)
    error_log = log_errors(d.root)
    save(out, "startup", "entry", ([s.replace("\t", " ")] for s in error_log))
    sc = d.sc
    disabled = sc.disabled & d.p.keys()
    blocked = d.p.keys() - sc.paths.keys() - disabled
    local_missing = {k for k in sc.paths if "P/" + k not in local}
    if stats[0] != (1851, 225, 172):
        errors.append("Контроль 248 не воспроизведён")
    if sc.missing or blocked:
        errors.append(f"Пропущенные ссылки {sorted(sc.missing)}, без пути {join(blocked)}")
    if args.full:
        if not candidate and (len(d.mods) != 256 or (len(d.p), len(edges(d.p))) not in {(610, 900), (601, 891)}):
            errors.append("Неожиданный состав контрольного профиля")
        if not candidate and any(x[4] != x[2] or x[5] != x[3] for x in checkpoints_rows if x[0] in POINTS):
            errors.append("Отличие от среза §9")
        if d.run["mode"] != "Bowl":
            errors.append("§9 требует сценарий «Раскол»")
    if candidate and control.run["mode"] != d.run["mode"]:
        errors.append("Для прямого сравнения выбраны разные сценарии")
    if args.strict:
        if not candidate or pending or error_log or local_missing:
            errors.append("Для приёмки нужны кандидат, разбор каждой строки, чистый журнал и пути снабжения")
    xml_delta = edges(d.p) ^ edges(d.xml)
    tier = [k for k in sorted(d.p.keys() & d.xml.keys()) if d.p[k]["tier"] != d.xml[k]["tier"]]
    reference = []
    if ref is not None:
        reference.append(f"Проекты относительно XML из раздела Context. Добавлены {join(d.p.keys() - ref.keys()) or '0'}, "
                         f"исчезли {join(ref.keys() - d.p.keys()) or '0'}. "
                         f"Добавлено рёбер {len(edges(d.p) - edges(ref))}, снято {len(edges(ref) - edges(d.p))}.")
    old_mods = (args.old / "mods.txt").read_text(encoding="utf-8-sig").lower().splitlines()
    extra = set(d.mods) - set(old_mods)
    cases = read(out, "decisions")
    new = Counter(x["pack"] for x in cases if x["old"] == "нет определения" and x["current"] == "разрыв")
    selected = read(out, "ledger")
    transitions = Counter((x["old"], x["current"]) for x in selected)
    save(out, "transitions", "old current count", ([*k, n] for k, n in sorted(transitions.items())))
    validation = ["Проверки выгрузки пройдены" if not errors else "Ошибки проверки", *errors]
    (out / "checks.txt").write_text("\n".join(validation) + "\n", encoding="utf-8")
    inputs = []
    for label, root in (("архив", args.old), ("контроль", args.control), ("текущий", d.root)):
        for path in sorted([*root.glob("*.tsv"), root / "mods.txt"]):
            if label == "архив" and path.stem not in ("research", "recipes", "things", "mods"):
                continue
            inputs.append([label, path.name, sha(path)])
    for label, path in (("XML", d.xml_path), ("XML контроля", control.xml_path), ("срез", args.reference),
                        ("DLL", d.root / "HSKResearchAudit.dll"), ("список", d.root / "Before.xml"),
                        ("журнал", d.root / "stdout.log"), ("решения", args.approvals)):
        if path:
            inputs.append([label, path.name, sha(path)])
    save(out, "inputs", "group file sha256", inputs)
    note = [
        "# Проверка исследований ХСК", "",
        f"{'Кандидат' if candidate else 'Контроль'}, {len(d.mods)} пакетов. {d.run['scenario']}, "
        f"{d.run['difficulty']}, тик {d.run['tick']}. Выданы {join(sc.gifts)}.",
        f"Ошибок в stdout по уровню журнала {len(error_log)}. Статус расчёта — {validation[0].lower()}.", "",
        "## Граф", "",
        f"В итоговом XML {len(d.xml)} проектов и {len(edges(d.xml))} связей. "
        f"В игре {len(d.p)} проектов и {len(edges(d.p))} связей, "
        f"из них скрытых {sum(len(split(x['hidden'])) for x in d.p.values())}. "
        f"Симметрическая разность списков узлов {len(d.xml.keys() ^ d.p.keys())}, рёбер {len(xml_delta)}.",
        *reference,
        f"Знания Anomaly учитываются отдельно у {sum(bool(v['knowledge']) for v in d.p.values())} проектов. "
        f"Для {sum(x['tier'] == 'Undefined' for x in d.xml.values())} проектов XML не задаёт эпоху. "
        "Пустая эпоха читается как Undefined.",
        f"Изменили эпоху {len(tier)}. Сравнение со старшим прямым предком приведено ниже. "
        "Момент измерения — загруженная карта после инициализации ResearchGraph, "
        "если этот тип присутствует. Данные не определяют, какая конкретно DLL изменила поле.", "",
        "|Проект|XML|Игра|Предки итоговой эпохи|", "|---|---|---|---|",
        *[f"|{k}|{d.xml[k]['tier']}|{d.p[k]['tier']}|"
          f"{join(v for v in sc.parents[k] if d.p.get(v, {}).get('tier') == d.p[k]['tier'])}|" for k in tier],
        "", f"Исключено из расчёта {len(disabled)}. Путь знаний найден у {len(sc.paths)}, "
        f"без пути {len(blocked)}. Пропущено ссылок {len(sc.missing)}.", "",
        "## Производство", "",
        "|Категория|Строк|", "|---|---:|",
        f"|Рецепты|{len(d.r)}|", f"|Продукты|{len(read(out,'products'))}|",
        f"|Позиции ингредиентов|{sum(map(len, d.ingredients.values()))}|", f"|Исполнители|{len(d.stations)}|",
        f"|Связи с процессами UF|{len(read(out,'processes'))}|", f"|Переработчики Rimefeller|{len(d.refineries)}|",
        f"|Растения|{len(d.plants)}|", f"|Операции|{len(read(out,'operations'))}|",
        f"|Чертежи|{len(read(out,'blueprints'))}|", f"|Наборы CE|{len({x['id'] for x in d.ammo})}|", "",
        "|Срез|Выборка|Разрывы|Из них один станок|", "|---|---:|---:|---:|",
        *[f"|{title}|{a}|{b}|{c}|" for title, (a, b, c) in zip(("Архив", "Контроль", "Текущий"), stats)],
        "", f"Дополнительные пакеты к архиву — {join(extra)}. "
        f"Новые определения с разрывом по модам — {', '.join(k + ' × ' + str(v) for k, v in sorted(new.items())) or 'нет'}.",
        f"В decisions.tsv {reviews} строк, из них {pending} ждут проверки владельцем. "
        "Предлагаемые решения не являются подтверждением изготовления. В ledger.tsv видны все переходы.",
        "", "## Стоимость от «Раскола»", "",
        f"Число достижимых проектов по модели раздела 9 — {forecast_n}. Расчёт в памяти не меняет игру. "
        "Стоимость в базовых очках с объединением общих предков. Специальные знания, "
        "техпринты, анализ, механитор и предметы требуют отдельного допуска.", "",
        "|Цель|Контроль|Модель §9|Измеренный граф|", "|---|---:|---:|---:|",
        *[f"|{x[0]}|{x[4]}|{x[5]}|{x[6]}|" for x in checkpoints_rows],
        "", "## Снабжение", "",
        f"С учётом материалов условно достижимы {sum(k.startswith('P/') for k in local)} проектов. "
        f"При закупке {join(buys)} — {sum(k.startswith('P/') for k in trade)}. "
        f"Разница с графом знаний — {join(local_missing) or 'нет'}.", "",
        "|Цель|Внешняя поставка|Знания|Путь с производством|Не хватает|", "|---|---|---:|---:|---|",
        *[f"|{x[0]}|{x[1] or 'нет'}|{x[2]}|{x[3] if x[3] is not None else 'нет пути'}|{x[4]}|" for x in totals],
        "", "Считается одна копия каждого типа узла, включая балку и пять систем. "
        "Указан воспроизводимый маршрут, глобальный минимум по материалам не установлен. "
        "Материалы в components.tsv, источники и порядок в routes.tsv. "
        "Расчёт допускает месторождения и биомы, семена, навыки, исправные сети и внешние условия исследований. "
        "Не моделирует фактическую карту, расход сырья во времени, запасы, подход к станку и боевое применение.",
        "", "## Воспроизведение", "",
        "Сценарий и журнал находятся в каталоге пробы. Для запуска используются Run.ps1 из "
        "Classic/Ideology/IntegrationTests/ResearchAudit и audit.py из Classic/Ideology/Analysis/ResearchProgression. "
        "Параметры и проверки описаны в README.md рядом с audit.py. Контрольные хеши приведены в inputs.tsv.",
        "", *validation, ""]
    (out / "Report.md").write_text("\n".join(note), encoding="utf-8")
    print("\n".join(validation))
    print(stats, reviews, pending, "→", out)
    return int(bool(errors))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--control", required=True, type=Path)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--old", required=True, type=Path)
    parser.add_argument("--reference", type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--approvals", type=Path)
    parser.add_argument("--full", action="store_true", help="проверить полный состав и контрольные изделия")
    parser.add_argument("--strict", action="store_true", help="требовать подтверждения владельцев")
    raise SystemExit(report(parser.parse_args()))
