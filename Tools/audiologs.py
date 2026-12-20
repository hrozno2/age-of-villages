#!/usr/bin/env python3
"""The audiologs' script and voices. Calls no service: voices are made elsewhere (Higgsfield, Eleven v4) and brought in here.

    Tools/audiologs.py check                  what has a voice, and which voices no longer match the written words
    Tools/audiologs.py script                 writes docs/superpowers/audiologs-script.md for reading and marking up
    Tools/audiologs.py import <id> <file>     brings a finished recording in: levels it and times the captions

The words live in audiologs.json. Change them there, then import a new recording. Needs ffmpeg.
"""
import hashlib, json, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RES = os.path.join(ROOT, "Assets/Game/View/Audiolog/Resources")
WORDS, TIMES = os.path.join(RES, "audiologs.json"), os.path.join(RES, "audiolog-times.json")
DOC = os.path.join(ROOT, "docs/superpowers/audiologs-script.md")


def load(path, empty):
    return json.load(open(path)) if os.path.exists(path) else empty


def captions(text):
    """The same split as Audiologs.Captions in the game."""
    out, line = [], ""
    for word in text.split(" "):
        line += (" " if line else "") + word
        if word[-1:] in ".?!" and word and len(line) >= 45:
            out.append(line)
            line = ""
    return out + ([line] if line else [])


def stamp(log):
    return hashlib.sha1(log["text"].encode()).hexdigest()[:12]


def bring(doc, times, log, path):
    out = os.path.join(RES, "Audiologs", log["id"] + ".mp3")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", path, "-af", "loudnorm=I=-18:TP=-2", "-ac", "1", "-ar", "44100",
                    "-c:a", "libmp3lame", "-b:a", "128k", out], check=True)
    said = subprocess.run(["ffmpeg", "-i", out, "-af", "silencedetect=n=-38dB:d=0.18", "-f", "null", "-"], capture_output=True, text=True).stderr
    h, m, sec = re.search(r"Duration: (\d+):(\d+):([\d.]+)", said).groups()
    length = int(h) * 3600 + int(m) * 60 + float(sec)
    pauses = [float(x) for x in re.findall(r"silence_end: ([\d.]+)", said)]
    # A caption starts where its share of the letters says, moved to the nearest pause in the voice.
    starts, at = [0.0], 0
    caps = captions(log["text"])
    for c in caps[:-1]:
        at += len(c) + 1
        guess = length * at / len(log["text"])
        near = [p for p in pauses if abs(p - guess) < 2.5 and p > starts[-1] + 0.8]
        starts.append(round(min(near, key=lambda p: abs(p - guess)) if near else max(guess, starts[-1] + 0.8), 2))
    times[log["id"]] = {"id": log["id"], "stamp": stamp(log), "length": round(length, 2), "starts": starts}
    json.dump({"logs": [times[k["id"]] for k in doc["logs"] if k["id"] in times]}, open(TIMES, "w"), indent=1)
    print(log["id"], round(length, 1), "s", starts)


PARTS = [("Open from the start: the people", "quill compact saints kin dominion grusha sorrel"),
         ("Open from the start: the places", "train bayou salt storm noon"),
         ("Found on the campaign map", "find.t20 find.t21 find.t22 find.t24 find.t27 find.t28"),
         ("The story turns", "story.elves story.hags story.glacians story.pact story.truth story.banner"),
         ("A nation joins by treaty", "sworn.compact sworn.saints sworn.kin sworn.dominion"),
         ("A nation is taken by force", "taken.compact taken.saints taken.kin taken.dominion"),
         ("The last battle and the endings", "final end.openHand end.ironRoad end.longTable end.dread end.fallen")]


def script(doc, times):
    logs, cast = {l["id"]: l for l in doc["logs"]}, {c["id"]: c for c in doc["cast"]}
    out = ["# Audiologs: the script", "", "%d recordings, %d speakers. Written by `Tools/audiologs.py script` from `audiologs.json`, which is the source." % (len(logs), len(cast)),
           "", "## Who speaks", "", "| Speaker | Who they are | Voice |", "|---|---|---|"]
    out += ["| %s | %s | %s |" % (c["name"], c["role"], c["voice"]) for c in doc["cast"]]
    shown = set()
    for title, ids in PARTS:
        out += ["", "## " + title]
        for i in ids.split():
            l = logs[i]
            shown.add(i)
            out += ["", "### %s" % l["title"], "*%s, %s* (`%s`%s)" % (cast[l["who"]]["name"], l["place"], i, ", test voice made" if i in times else ""), "", l["text"]]
    assert shown == set(logs), set(logs) ^ shown
    open(DOC, "w").write("\n".join(out) + "\n")
    print("wrote", DOC)


def main():
    what, args = (sys.argv[1] if len(sys.argv) > 1 else "check"), sys.argv[2:]
    doc, times = load(WORDS, None), {t["id"]: t for t in load(TIMES, {"logs": []})["logs"]}
    logs = {l["id"]: l for l in doc["logs"]}
    if what == "import":
        bring(doc, times, logs[args[0]], args[1])
    elif what == "script":
        script(doc, times)
    else:
        print("%d written, %d with a voice" % (len(logs), len(times)))
        print("voice no longer matches the words:", ", ".join(i for i, t in times.items() if t["stamp"] != stamp(logs[i])) or "none")


main()
