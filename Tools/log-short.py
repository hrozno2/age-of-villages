#!/usr/bin/env python3
"""Prints the gist of a match log (the newest, or the file named), short enough to paste into a chat or an issue.
What the human ordered, how both towns stood every two minutes, what fell. No names, no paths."""
import collections, glob, json, os, re, sys
home = os.path.expanduser("~")
places = [home + "/.config/unity3d/DefaultCompany/age of villages/logs", home + "/Library/Application Support/DefaultCompany/age of villages/logs",
          home + "/AppData/LocalLow/DefaultCompany/age of villages/logs"]
logs = sys.argv[1:] or sorted((f for p in places for f in glob.glob(p + "/*.jsonl")), key=os.path.getmtime)[-1:]
if not logs: sys.exit("no match log found")
clock = lambda t: "%d:%02d" % (t // 600, t // 10 % 60)
print("log", os.path.basename(logs[0]))
last, times, first = None, 0, 0
def flush():
    if last: print(clock(first), "YOU", last + (" x%d" % times if times > 1 else ""))
shown = collections.Counter()
for line in open(logs[0], encoding="utf-8", errors="replace"):
    try: d = json.loads(line)
    except ValueError: continue
    t, e = d.get("t", 0), d.get("e")
    if e == "cmd":
        if d.get("by") == "bot": continue
        c = re.sub(r" ?(Player|Origin|Pos|At)=\S+", "", d["cmd"])
        if c == last: times += 1; continue
        flush(); last, times, first = c, 1, t
    elif e == "snapshot" and t % 1200 == 0:
        flush(); last = None
        for p in d["players"]:
            who = "you" if p["p"] == 0 else "foe"
            print(clock(t), who, "food %(food)s wood %(wood)s gold %(gold)s people %(people)s/%(housing)s soldiers %(enlisted)s buildings %(buildings)s hall %(hallTier)s" % p, "board", len([b for b in p.get("board", []) if b]))
    elif e in ("start", "weather_on", "tower_fell", "built", "destroyed", "end", "path_picked", "hero_died", "raid", "went_without") and d.get("p", 0) == 0:
        shown[e] += 1
        if e in ("hero_died", "went_without", "raid") and shown[e] > 6: continue
        flush(); last = None
        print(clock(t), e, " ".join(str(d[k]) for k in ("layout", "weather", "def", "lane", "name", "path", "item", "winner", "built") if k in d))
flush()
print("last", clock(t), dict(shown))
