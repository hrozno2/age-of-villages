#!/usr/bin/env bash
# The whole rules suite in independent parts, side by side in the lanes heavy.py allows. Same tests, less waiting.
# Usage: Tools/sim-test-split.sh [parts=4]   Logs: ~/.cache/age-of-villages/split/<worktree>-<part>.log
set -uo pipefail
cd "$(dirname "$0")/.."
N=${1:-4}; OUT=~/.cache/age-of-villages/split; NAME=$(basename "$PWD"); mkdir -p "$OUT"
# Builds once; the parts only run. Without a build they would test the last one that worked.
bash Tools/sim-test.sh --filter "FullyQualifiedName~NoSuchTest" >"$OUT/$NAME-build.log" 2>&1 || { grep -E "error" "$OUT/$NAME-build.log" | sort -u | head -20; echo "the build failed: nothing was tested"; exit 1; }
CLASSES=($(grep -lE "\[(Test|TestCase|TestCaseSource|Theory)[](]" Assets/Game/Sim.Tests/*.cs | xargs grep -hoE "class [A-Za-z0-9_]+Tests?\b" | awk '{print $2}' | sort -u))
pids=()
for ((p = 0; p < N; p++)); do
  f=""
  for ((i = 0; i < ${#CLASSES[@]}; i++)); do
    if ((p < N - 1)); then ((i % N == p)) && f+="|FullyQualifiedName~.${CLASSES[i]}."
    else ((i % N != p)) && f+="&FullyQualifiedName!~.${CLASSES[i]}."; fi   # the last part takes everything the others do not name
  done
  bash Tools/sim-test.sh --no-build --filter "${f:1}" --logger "trx;LogFileName=$OUT/$NAME-$p.trx" >"$OUT/$NAME-$p.log" 2>&1 &
  pids+=($!)
done
bad=0; for p in "${pids[@]}"; do wait "$p" || bad=1; done
grep -hE "^(Passed|Failed)!|^  Failed |Error Message" "$OUT/$NAME"-*.log
exit $bad
