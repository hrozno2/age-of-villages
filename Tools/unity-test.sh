#!/usr/bin/env bash
# PlayMode tests in Unity, one Unity at a time on this Mac and never while the game is being played.
# Usage: Tools/unity-test.sh <name> "<TestA|TestB>" [seconds]   Result: ~/.cache/age-of-villages/<name>.xml
set -uo pipefail
cd "$(dirname "$0")/.."
unity="${UNITY:-/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/MacOS/Unity}"
out="$HOME/.cache/age-of-villages/$1.xml"; log="$HOME/.cache/age-of-villages/$1-unity.log"
rm -f "$out"
Tools/heavy.py unity timeout "${3:-1500}" "$unity" -batchmode -projectPath "$PWD" -runTests -testPlatform PlayMode \
  -testFilter "$2" -testResults "$out" -logFile "$log"
git checkout -- Assets/Settings ProjectSettings
if [ ! -f "$out" ]; then echo "no result file:"; grep "error CS" "$log" | sort -u | head; exit 1; fi
python3 - "$out" <<'P'
import sys, xml.etree.ElementTree as E
r = E.parse(sys.argv[1]).getroot(); print({k: r.get(k) for k in ("total", "passed", "failed", "inconclusive", "skipped")})
for c in r.iter("test-case"):
    if c.get("result") not in ("Passed", "Skipped"): print(c.get("result"), c.get("fullname"), " ".join((c.findtext(".//message") or "").split())[:400])
if int(r.get("total") or 0) == 0: print("no test has that name"); sys.exit(1)
sys.exit(int(r.get("failed")) > 0)
P
