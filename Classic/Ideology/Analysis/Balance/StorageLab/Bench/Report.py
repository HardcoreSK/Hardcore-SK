"""Summarise the in-game probe without exporting pawns or coordinates."""
import csv
from collections import defaultdict, Counter
from pathlib import Path
from statistics import median
import sys

lab = Path(sys.argv[1]) if len(sys.argv)>1 else Path(r'G:\MyPrograms\HSK-Integration17\StorageLab')
out = Path(__file__).resolve().parents[1]


def read(run, name):
    assert "DONE" in (lab/run/"proof.txt").read_text(encoding="utf-8-sig")
    with (lab/run/(name + ".tsv")).open(encoding="utf-8-sig") as src:
        return list(csv.DictReader(src, delimiter="\t"))


def write(name, columns, rows):
    with (out / name).open("w", encoding="utf-8-sig", newline="") as dst:
        table = csv.writer(dst, delimiter=";")
        table.writerow(columns.split("|"))
        table.writerows(rows)


samples = defaultdict(list)
for r in read("lane1", "controlled"):
    assert r["state"] == "ok" and r["amount"] == r["received"]
    samples[tuple(r[k] for k in ("store", "item", "amount", "distance", "fill"))].append(r)
assert len(samples) == 23 and all(len(group)==3 for group in samples.values())
trips = []
for k, group in sorted(samples.items()):
    ticks = [int(x["drop"]) for x in group]
    steps = [int(x["steps"]) for x in group]
    trips.append([*k, *ticks, median(ticks), median(steps), group[0]["speed"]])
write("Trials.csv", "Хранилище|Груз|Единиц|Смещение цели|Занято до|Тики 1|Тики 2|Тики 3|Медиана тиков|Медиана шагов|Скорость", trips)
print("Verified controlled transfers", sum(map(len, samples.values())))

by_job = defaultdict(list)
items = defaultdict(list)
total = Counter()
for row in read("twodays", "jobs"):
    by_job[row["job"]].append(row)
    total[row["pawn"]] += int(row["ticks"])
    if row["job"] in ("HaulToCell", "HaulToInventory"):
        items[row["item"], row["target"]].append(row)
assert len(total)==11 and set(total.values())=={120000}


def stats(rows):
    ticks = sum(int(r["ticks"]) for r in rows)
    moving = sum(int(r["movingTicks"]) for r in rows)
    steps = sum(int(r["steps"]) for r in rows)
    edges = sum(r["end"] == "window" or r["start"]=="0" for r in rows)
    return [len(rows), ticks, moving, steps, edges]


cols = "Отрезков заданий|Тиков|Тиков с активным движением|Смен клеток внутри задания|На границе замера"
jobs = sorted(([k,*stats(rows)] for k,rows in by_job.items()), key=lambda r: -r[2])
write("Jobs.csv", "Задание|"+cols, jobs)
types = sorted(([*k,*stats(rows)] for k,rows in items.items()), key=lambda r:-r[3])
write("Trips.csv", "Первая цель A|Пункт B в начале|"+cols, types)
hauling = ["HaulToCell", "HaulToInventory", "UnloadYourHauledInventory"]
for job in hauling:
    print(job,*stats(by_job[job]))
all_jobs = stats([r for j in hauling for r in by_job[j]])
print("Total",*all_jobs,"share",round(100*all_jobs[1]/sum(total.values()),2))
print("Limestone, steel slag and mech slag",stats([r for k in items if k[0] in
      ("ChunkLimestone","ChunkSlagSteel","ChunkMechanoidSlag") for r in items[k]]))

import re
menu=(lab/"menu1/proof.txt").read_text(encoding="utf-8-sig")
for line in ["DONE menu","rows=61->45","rows=21->13","families=9 variants=25",
             "MERGE single 0","MERGE linked 68","allowed=64 seedDefs=64 exact=True",
             "PACKED 29 stacks 1136 items placed=29 failed=0 exact=True",
             "EXTRA before=15 accepted=True","EXTRA before=16 accepted=False"]:
    assert line in menu, line
log=(lab/"harvest/proof.txt").read_text(encoding="utf-8-sig")
assert 'OK reloaded both boxes' in log and 'DONE seedroute' in log
trend = [tuple(map(int, x)) for x in re.findall(
    r"STOCK tick=(\d+) stacks=(\d+) kinds=(\d+) items=(\d+) previous=(\d+)/(\d+) per=(\d+),(\d+) other=(\d+)",log)]
assert [row[0] for row in trend] == list(range(0,120001,10000))
assert all(a+b==stacks and max(a,b)<=16 and other==0
           for tick,stacks,types,count,old,old_count,a,b,other in trend)
write("SeedTransfer.csv","Тик|Стопок в паре|Видов|Семян в паре|Стопок в A и B|Семян в A и B|Стопок в первом|Стопок во втором|Посторонних стопок", trend)
print("Verified menus, packing, transfer and reloading", trend[-1])

if (lab/"immediate/ids.tsv").exists():
    def hashes(file):
        with file.open(encoding="utf-8-sig") as src:
            return {(r["type"],r["id"]):r["hash"] for r in csv.DictReader(src,delimiter="\t")}
    a = hashes(lab.parent / "CoherenceAudit/installed/Hashes.tsv")
    b = hashes(lab/"immediate/ids.tsv")
    diff = [k for k in a if b.get(k)!=a[k]]
    print("Existing keys",len(a),"changed",len(diff),"examples",diff[:3],"new",list(b.keys()-a.keys())[:8])
    assert "OK reloaded both boxes" in (lab/"immediate/proof.txt").read_text(encoding="utf-8-sig")
