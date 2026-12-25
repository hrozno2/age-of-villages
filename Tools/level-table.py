#!/usr/bin/env python3
"""Sums up the matches of the computer opponent's levels (Assets/Game/Sim.Tests/LevelBatch.cs).

    Tools/level-table.py FOLDER...    folders with the lines of one or more machines (Tools/cloud-rules.sh --out FOLDER)

One block per change, pair of levels and map: who won, the length, then for each side the median of what it went through.
"early": the share of matches in which it lost a tower before minute 7, and had an enemy in its town before minute 10.
"""
import collections, csv, glob, statistics, sys

rows = []
for folder in sys.argv[1:]:
    for path in sorted(glob.glob(folder + "/**/balance.md", recursive=True)):
        head = None
        for line in csv.reader(open(path), delimiter="\t"):
            if line and line[0] == "set": head = line
            elif head and len(line) == len(head): rows.append(dict(zip(head, line)))
            elif line: print("unreadable line in", path, line[:3])


def clock(ticks): return "%d:%02d" % (ticks // 600, ticks // 10 % 60)


def median(values): return statistics.median(values) if values else None


def when(group, name):  # the median tick it happened, and in how many of the matches it happened at all
    at = [int(r[name]) for r in group if int(r[name]) >= 0]
    return "%s (%d)" % (clock(int(median(at))), len(at)) if at else "never"


groups = collections.OrderedDict()
for r in rows:
    for where in (r["map"], "all maps"): groups.setdefault((r["set"], r["a"], r["b"], where), []).append(r)
for (change, a, b, where), g in groups.items():
    if where == "all maps" and len({r["map"] for r in g}) == 1: continue
    n, won = len(g), collections.Counter(r["won"] for r in g)
    chair = sum(r["won"] == "a" for r in g if r["chair"] == "0")
    length = sorted(int(r["ticks"]) for r in g)
    print("\n%s%s against %s, %s, %d matches: %s wins %d (%d%%), %s %d, nobody %d; from the first chair %s wins %d of %d" % ("[" + change + "] " if change else "", a, b, where, n, a, won["a"], round(100 * won["a"] / n), b, won["b"], won["-"], a, chair, sum(r["chair"] == "0" for r in g)))
    print("  length %s to %s, median %s; sundown %d; soldiers first met %s" % (clock(length[0]), clock(length[-1]), clock(int(median(length))), sum(r["sundown"] == "1" for r in g), when(g, "met")))
    for side, name in (("a", a), ("b", b)):
        def at(what): return "/".join("%d" % median([int(r[side + "." + what + str(m)]) for r in g]) for m in (3, 5, 8, 10, 15, 20))
        def share(what, before): return sum(0 <= int(r[side + "." + what]) < before * 600 for r in g)
        print("  %-9s soldiers at 3/5/8/10/15/20 min %s; sent %s; soldier buildings %s; heroes' falls %s, gold in items %s" % (name, at("soldiers"), at("sent"), at("posts"), at("deaths"), at("items")))
        print("  %-9s people %s; gold %s; wood %s" % ("", at("people"), at("gold"), at("wood")))
        print("  %-9s Town %s, Boomtown %s; hero fell %s; tower hit %s, lost %s; enemy in town %s, soldier %s; early: tower %d, town %d of %d; towers left %d" % ("", when(g, side + ".town"), when(g, side + ".boomtown"), when(g, side + ".heroFell"), when(g, side + ".towerHit"), when(g, side + ".towerLost"),
              when(g, side + ".inTown"), when(g, side + ".soldierInTown"), share("towerLost", 7), share("inTown", 10), n, median([int(r[side + ".towersLeft"]) for r in g])))
if not rows: sys.exit("no lines found")
