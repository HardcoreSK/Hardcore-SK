"""Summarize the 1x game loop CSVs produced by the isolated RaidBench probe."""
import csv
import statistics
import sys
from pathlib import Path


def summarize(name, phase, rows):
    if not rows:
        return
    frames = sorted(row[1] for row in rows)
    ticks = sum(row[3] for row in rows)
    cpu = sum(row[2] for row in rows)
    seconds = sum(frames) / 1000
    values = [
        len(frames) / seconds,
        ticks / seconds,
        cpu / max(1, ticks),
        statistics.median(frames),
        frames[int(.95 * len(frames))],
        frames[int(.99 * len(frames))],
        max(frames),
        100 * sum(t > 50 for t in frames) / len(frames),
        rows[0][1],
    ]
    print(name, phase, int(ticks), *(f"{v:.2f}" for v in values))


print("case phase ticks FPS TPS ms/tick p50 p95 p99 max %>50ms first_ms")
for folder in map(Path, sys.argv[1:]):
    all_rows = []
    warm = []
    for path in sorted(folder.glob("pass*.csv")):
        with path.open(newline="") as stream:
            reader = csv.reader(stream)
            next(reader)
            rows = [list(map(float, r)) for r in reader]
        if rows[-1][0] < 1800 or sum(r[3] for r in rows) != rows[-1][0]:
            raise ValueError(f"{path} has incomplete tick coverage")
        all_rows.extend(rows)
        if path.stem != "pass1":
            warm.extend(rows)
        else:
            summarize(folder.name, "first-240", [r for r in rows if r[0] <= 240])
        summarize(folder.name, path.stem, rows)
    summarize(folder.name, "warm", warm)
    summarize(folder.name, "all", all_rows)
    for start, end in [(0, 240), (240, 720), (720, 1200), (1200, 1802)]:
        summarize(folder.name, f"{start}-{end}", [r for r in all_rows if start < r[0] <= end])
