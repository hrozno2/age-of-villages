#!/usr/bin/env python3
"""Puts a timer round every Update and LateUpdate of the view (on), or takes them out again (off), so that a perf
build's log (Assets/Game/View/PerfLog.cs) names the scripts its slow frames were spent in. For measuring only: run
"on", build with Tools/build-release.sh perf, run "off". Never commit the timers.
Usage: Tools/script-timers.py on|off"""
import glob, os, re, sys

os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
MARK = "/*script timer*/"

def on(t):
    if MARK in t: return t
    def wrap(m):
        pad, name = m.group(1), m.group(2)
        owner = [c for dent, c in re.findall(r"(?m)^([ \t]*)[\w ]*\bclass (\w+)", t[:m.start()]) if len(dent) < len(pad)][-1]
        return (f'{pad}void {name}() {{ {MARK} long probe = AgeOfVillages.View.PerfProbe.Begin(); {name}Timed(); '
                f'AgeOfVillages.View.PerfProbe.EndNamed("{owner}.{name}", probe); }}\n{pad}void {name}Timed()')
    return re.sub(r"(?m)^([ \t]+)(?:private )?void (LateUpdate|Update)\(\)", wrap, t)

def off(t):
    return re.sub(r"(?m)^[ \t]+void (?:LateUpdate|Update)\(\) \{ /\*script timer\*/.*\n([ \t]+void (?:LateUpdate|Update))Timed\(\)", r"\1()", t)

if len(sys.argv) != 2 or sys.argv[1] not in ("on", "off"): sys.exit(__doc__)
n = 0
for path in glob.glob("Assets/Game/View/**/*.cs", recursive=True):
    if os.path.basename(path) == "PerfLog.cs": continue
    with open(path, encoding="utf-8", newline="") as f: was = f.read()
    now = on(was) if sys.argv[1] == "on" else off(was)
    if now == was: continue
    with open(path, "w", encoding="utf-8", newline="") as f: f.write(now)
    n += 1
print(n, "files", sys.argv[1])
