#!/usr/bin/env python3
"""Sums up RaceBatch runs: Tools/race-table.py FOLDER... (each holds part-*/balance.md): win rates by people, by pair, by faction."""
import collections, glob, statistics as S, sys
rows = []
for folder in sys.argv[1:]:
    for path in glob.glob(folder + "/**/balance.md", recursive=True):
        head = None
        for line in open(path):
            cells = line.rstrip("\n").split("\t")
            if cells[0] == "set": head = cells
            elif head and len(cells) == len(head): rows.append(dict(zip(head, cells)))
for change in sorted({r["set"] for r in rows}):
    these = [r for r in rows if r["set"] == change]
    ticks = sorted(int(r["ticks"]) / 600 for r in these)
    fell = sorted(int(r["hallFell"]) / 10 for r in these if r["won"] != "-")
    print("== %s: %d matches, length %.0f/%.0f/%.0f min (quarter, half, three quarters), longest %.0f, undecided %d, a hall falls in %.0f s (half), shortest %.0f s, chair 0 wins %d%%" % (
        change or "as it is", len(these), ticks[len(ticks) // 4], S.median(ticks), ticks[len(ticks) * 3 // 4], ticks[-1], sum(r["won"] == "-" for r in these), S.median(fell or [0]), min(fell or [0]),
        100 * sum((r["won"] == "a") == (r["chair"] == "0") for r in these if r["won"] != "-") / max(1, len(fell))))
    for title, name in (("people", lambda r, w: r[w]), ("faction", lambda r, w: r[w] + "/" + r[w + ".style"]), ("map", None)):
        if name is None: continue
        won, all_, more = collections.Counter(), collections.Counter(), collections.defaultdict(list)
        for r in these:
            for w in "ab":
                if r["won"] != "-": all_[name(r, w)] += 1; won[name(r, w)] += r["won"] == w
                more[name(r, w)].append(r)
        for k in sorted(all_, key=lambda k: -won[k] / all_[k]): print("  %-28s %3d%%  of %d" % (k, 100 * won[k] / all_[k], all_[k]))
    pair = collections.defaultdict(list)
    for r in these:
        if r["won"] != "-": pair[r["a"], r["b"]].append(r["won"] == "a")
    print("  pairs: " + ", ".join("%s-%s %d:%d" % (a, b, sum(v), len(v) - sum(v)) for (a, b), v in sorted(pair.items())))
