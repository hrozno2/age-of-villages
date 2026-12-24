#!/usr/bin/env python3
"""When things happen in core matches, one column for each folder or file (the PACE lines of PaceBatch.cs), to compare before and after.

    Tools/pace-table.py [--each] <folder or file> [...]      --each: one line a match as well
"""
import glob, json, os, sys
from collections import defaultdict

args = sys.argv[1:]
each = "--each" in args
runs = {}
for where in (a for a in args if a != "--each"):
    for name in glob.glob(os.path.join(where, "**", "balance.md"), recursive=True) if os.path.isdir(where) else [where]:
        for line in open(name):
            if line.startswith("PACE "):
                m = json.loads(line[5:])
                runs.setdefault((os.path.basename(where.rstrip("/")) + (" " + m["set"].replace("houseRules.stream.pace.", "") if m["set"] else ""))[:60], []).append(m)
            elif line.startswith("ERROR"):
                print(line[:300])


def at(xs, part):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(len(xs) * part))] if xs else 0


def mins(xs, digits=1):
    return "%.*f (%.*f-%.*f), %d" % (digits, at(xs, .5) / 600, digits, at(xs, .1) / 600, digits, at(xs, .9) / 600, len(xs)) if xs else "never"


def secs(xs):
    return "%.0f s (%.0f-%.0f), %d" % (at(xs, .5) / 10, at(xs, .1) / 10, at(xs, .9) / 10, len(xs)) if xs else "-"


def sides(ms, key):
    return [x for m in ms for x in m[key] if x > 0]


def by_minute(ms, column, minute):
    return at([m["minutes"][minute - 1][p * 8 + column] for m in ms for p in (0, 1) if len(m["minutes"]) >= minute], .5)


def gaps(m, p, start=1200):
    marks = [start] + [t for t in m["asks"][p] if t > start] + [m["ticks"]]
    return [b - a for a, b in zip(marks, marks[1:])]


rows = defaultdict(dict)
order = []


def row(name, run, value):
    if name not in order:
        order.append(name)
    rows[name][run] = value


for run, ms in runs.items():
    n = len(ms)
    row("matches", run, n)
    row("length, median (tenths), minutes", run, mins([m["ticks"] for m in ms]))
    row("shortest / longest", run, "%.1f / %.1f" % (min(m["ticks"] for m in ms) / 600, max(m["ticks"] for m in ms) / 600))
    row("ended in minute 35 to 55", run, "%d of %d" % (sum(21000 <= m["ticks"] <= 33000 for m in ms), n))
    row("at Sundown / draws", run, "%d / %d" % (sum(m["sundown"] for m in ms), sum(m["winner"] < 0 for m in ms)))
    row("first seat won", run, "%d of %d" % (sum(m["winner"] == 0 for m in ms), n))
    row("first soldier", run, mins([m["soldier"] for m in ms if m["soldier"]]))
    row("first hero past the middle", run, mins([m["crossing"] for m in ms if m["crossing"]]))
    towers = [f for m in ms for f in m["fell"] if f[1] < 3]
    row("first tower falls", run, mins([min(f[2] for f in m["fell"] if f[1] < 3) for m in ms if any(f[1] < 3 for f in m["fell"])]))
    row("a tower that falls stood under attack", run, secs([f[3] for f in towers]))
    row("of these under 30 s", run, "%d%%" % (100 * sum(f[3] < 300 for f in towers) / max(1, len(towers))))
    row("the hall from nine tenths to nothing", run, secs([f[3] for m in ms for f in m["fell"] if f[1] >= 3]))
    row("of these under 60 s", run, sum(f[3] < 600 for m in ms for f in m["fell"] if f[1] >= 3))
    row("play style", run, mins(sides(ms, "style")))
    row("Town Hall level 2", run, mins(sides(ms, "town")))
    row("Town Hall level 3", run, mins(sides(ms, "boom")))
    row("all heroes at the top level", run, mins(sides(ms, "top")))
    row("last item reached a hero", run, mins(sides(ms, "item")))
    row("last thing bought for the town", run, mins(sides(ms, "bought")))
    row("quiet from then to the end", run, mins([m["ticks"] - m["bought"][p] for m in ms for p in (0, 1)]))
    row("longest calm stretch of a town (from 2:00)", run, secs([max(gaps(m, p)) for m in ms for p in (0, 1)]))
    row("calm stretches of 60 s and more a town", run, "%.1f" % (sum(g >= 600 for m in ms for p in (0, 1) for g in gaps(m, p)) / (2 * n)))
    row("times a town asks, a minute", run, "%.2f" % (sum(len(m["asks"][p]) * 600 / m["ticks"] for m in ms for p in (0, 1)) / (2 * n)))
    for label, column in (("soldiers of a town", 0), ("gold", 1), ("wood", 2), ("food", 3), ("people", 4), ("hero levels, five heroes", 5), ("items, five heroes", 6), ("buildings", 7)):
        row(label + " at 5/10/15/20/30/40", run, " / ".join(str(by_minute(ms, column, k)) for k in (5, 10, 15, 20, 30, 40)))
    for key, groups in (("map", defaultdict(list)), ("people", defaultdict(list))):
        for m in ms:
            for p in (0, 1):
                groups[m["map"] if key == "map" else m["races"][p]].append((m, p))
        for g in sorted(groups):
            xs = groups[g]
            row(key + " " + g + ": median, won", run, "%.0f, %d of %d" % (at([m["ticks"] for m, _ in xs], .5) / 600, sum(m["winner"] == p for m, p in xs), len(xs)) if key == "people" else "%.0f (%.0f-%.0f) of %d" % (at([m["ticks"] for m, _ in xs], .5) / 600, min(m["ticks"] for m, _ in xs) / 600, max(m["ticks"] for m, _ in xs) / 600, len(xs) // 2))
    if len({l for m in ms for l in m["levels"]}) > 1:
        for level in sorted({l for m in ms for l in m["levels"]}):
            row("won by " + level, run, "%d of %d" % (sum(m["winner"] >= 0 and m["levels"][m["winner"]] == level for m in ms), n))
    if each:
        for m in sorted(ms, key=lambda m: m["seed"]):
            print("%s %3d %-17s %-25s %4.1f min, seat %d%s, towers %s, hall 2 %s, hall 3 %s" % (run, m["seed"], m["map"], "/".join(m["races"]), m["ticks"] / 600, m["winner"], " at Sundown" if m["sundown"] else "",
                  " ".join("%d:%.0f(%.0fs)" % (f[0], f[2] / 600, f[3] / 10) for f in m["fell"]), "/".join("%.0f" % (t / 600) for t in m["town"]), "/".join("%.0f" % (t / 600) for t in m["boom"])))
print("| |" + "|".join(" %s " % r for r in runs) + "|\n|---|" + "---|" * len(runs))
for name in order:
    print("| %s |" % name + "|".join(" %s " % rows[name].get(r, "-") for r in runs) + "|")
