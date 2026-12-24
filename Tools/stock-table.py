#!/usr/bin/env python3
"""What towns have in stock in a balance batch of core matches, over all its parts (the STOCK lines of StockMeasure.cs).

    Tools/stock-table.py <folder or file> [<folder or file> ...]      one block of tables for each, to compare before and after
                                                                      (and for each variant of a BAL_SET="a=1|a=2")
"""
import glob, json, os, sys
from collections import Counter, defaultdict

KINDS = ("wood", "food", "gold")
AT = {"food": 0, "wood": 1, "gold": 2}
MINUTES = (4, 6, 8, 10, 12, 14, 16, 18, 20, 24, 28, 32)


def share(xs, part):
    xs = sorted(xs)
    return xs[min(len(xs) - 1, int(len(xs) * part))] if xs else 0


def percent(n, of):
    return "%d of %d (%d%%)" % (n, of, round(100 * n / of)) if of else "-"


blocks = {}
for where in sys.argv[1:]:
    for name in glob.glob(os.path.join(where, "**", "balance.md"), recursive=True) if os.path.isdir(where) else [where]:
        block = where
        for line in open(name):
            if line.startswith("## Balance batch"):
                block = where + (", " + line.split(", set ")[1].strip() if ", set " in line else "")
            elif line.startswith("STOCK "):
                m = json.loads(line[6:])
                blocks.setdefault(block, {})[m["seed"]] = m
for where, matches in blocks.items():
    ms = [matches[k] for k in sorted(matches)]
    print("## %s: %d matches, seeds %s to %s" % (where, len(ms), min(matches), max(matches)))
    groups = defaultdict(list)
    for m in ms:
        groups[" v ".join(sorted(m["levels"]))].append(m)
    bots = [m for m in ms if "once" not in m["levels"]]
    print("\n| matches | played | median minutes (quarters) | to Sundown | behind at 8 and won | first seat won |\n|---|---|---|---|---|---|")
    for name, g in [("all bots", bots)] + sorted(groups.items()):
        if not g:
            continue
        t = [m["ticks"] / 600 for m in g]
        led = [m for m in g if m["ahead8"] >= 0 and m["winner"] >= 0]
        print("| %s | %d | %.1f (%.1f to %.1f) | %s | %s | %s |" % (name, len(g), share(t, .5), share(t, .25), share(t, .75), percent(sum(m["sundown"] for m in g), len(g)),
              percent(sum(m["winner"] != m["ahead8"] for m in led), len(led)), percent(sum(m["winner"] == 0 for m in g), len(g))))
    sides = defaultdict(list)
    for m in ms:
        for p in (0, 1):
            sides[m["levels"][p]].append((m, p))
    wins, played = Counter(), Counter()
    for m in bots:
        for p in (0, 1):
            played[m["races"][p]] += 1
            wins[m["races"][p]] += m["winner"] == p
    print("\nwins by people (bots): " + ", ".join("%s %d of %d" % (r, wins[r], played[r]) for r in sorted(played)))
    for level, ss in sorted(sides.items()):
        print("\n### %s, %d towns: stock by minute, median (the richest quarter has at least)" % (level, len(ss)))
        print("| minute | towns | " + " | ".join(KINDS) + " |\n|---|---|---|---|---|")
        for minute in MINUTES:
            have = [(m, p) for m, p in ss if len(m["stock"][0]) >= minute]
            if have:
                print("| %d | %d | " % (minute, len(have)) + " | ".join("%d (%d)" % (share(x, .5), share(x, .75)) for x in ([m["stock"][p * 3 + AT[k]][minute - 1] for m, p in have] for k in KINDS)) + " |")
        late = sum(max(0, m["ticks"] - 6000) for m, _ in ss) or 1
        print("time a store is full from minute 10 on: " + ", ".join("%s %d%%" % (k, round(100 * sum(m["full"][p * 3 + AT[k]] for m, p in ss) / late)) for k in KINDS)
              + "; any time at all: " + ", ".join("%s %d of %d towns" % (k, sum(m["full"][p * 3 + AT[k]] > 0 for m, p in ss), len(ss)) for k in KINDS))
        what = sorted({k for m, _ in ss for k in m["bought"]})
        print("bought after minute 10, a town: " + "; ".join("%s %s" % (w, " ".join("%d %s" % (n, k) for k in KINDS for n in [round(sum(m["bought"].get(w, [0] * 6)[p * 3 + AT[k]] for m, p in ss) / len(ss))] if n)) for w in what))
        sent = [m.get("columns", [[], []])[p] for m, p in ss]
        if any(sent):
            print("wagon columns: %.1f a town, %d of %d towns sent one, the first at minute %.1f (median), %d before minute 8" % (
                  sum(map(len, sent)) / len(ss), sum(map(bool, sent)), len(ss), share([c[0] / 600 for c in sent if c], .5), sum(t < 4800 for c in sent for t in c)))
        done = [m["done"][p] / 600 for m, p in ss if m["done"][p] > 0]
        if done:
            print("nothing left to buy once: %d of %d towns, median minute %.1f (quarters %.1f to %.1f)" % (len(done), len(ss), share(done, .5), share(done, .25), share(done, .75)))
        end = [[m["stock"][p * 3 + AT[k]][-1] for m, p in ss if m["stock"][0]] for k in KINDS]
        print("at the last full minute: " + ", ".join("%s %d (%d)" % (k, share(x, .5), share(x, .75)) for k, x in zip(KINDS, end)))
    print()
