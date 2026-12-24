#!/usr/bin/env bash
# One machine's part of a cloud rules run (.github/workflows/rules.yml). The whole suite: four shares of the classes side by
# side, one for each processor, because a test runs on one. FILTER: as it is. Bot matches: every machine plays its own seeds
# (BAL_FROM and SOAK_FROM move on by BAL_SEEDS, SOAK_SEEDS) on all its processors.
set -uo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
root="$PWD"; mkdir -p out
for pair in $SETTINGS; do
  [[ "$pair" =~ ^(BAL|SOAK|CAMPAIGN|SIEGE)_[A-Z0-9_]+=[^[:cntrl:]]*$ ]] || { echo "refused setting: $pair"; exit 2; }
  export "${pair?}"
done
[ -z "${BAL_SEEDS:-}" ] || export BAL_FROM=$(( ${BAL_FROM:-1} + PART * BAL_SEEDS )) BAL_OUT="$root/out/balance.md" BAL_THREADS="${BAL_THREADS:-4}"
[ -z "${SOAK_SEEDS:-}" ] || export SOAK_FROM=$(( ${SOAK_FROM:-1} + PART * SOAK_SEEDS )) SOAK_OUT="$root/out/matches.log" SOAK_THREADS="${SOAK_THREADS:-4}"
filters=("$FILTER")
if [ -z "$FILTER" ]; then
  mapfile -t classes < <(grep -lE "\[(Test|TestCase|TestCaseSource|Theory)[](]" Assets/Game/Sim.Tests/*.cs | xargs grep -hoE "class [A-Za-z0-9_]+Tests?\b" | awk '{print $2}' | sort -u)
  shares=$((PARTS * 4)); filters=()
  for ((share = PART; share < shares; share += PARTS)); do
    f=""
    for ((i = 0; i < ${#classes[@]}; i++)); do
      if ((share < shares - 1)); then ((i % shares == share)) && f+="|FullyQualifiedName~.${classes[i]}."
      else ((i % shares != share)) && f+="&FullyQualifiedName!~.${classes[i]}."; fi # the last share takes everything the others do not name
    done
    [ -z "$f" ] || filters+=("${f:1}")
  done
fi
cd Tools/SimTests
dotnet build --nologo -v q > "$root/out/log.txt" 2>&1 || { grep "error" "$root/out/log.txt" | sort -u | cut -c1-300 | tee "$root/out/summary.txt"; exit 1; }
pids=()
for i in "${!filters[@]}"; do
  dotnet test --no-build --nologo -v q ${filters[i]:+--filter "${filters[i]}"} --logger "console;verbosity=normal" --logger "trx;LogFileName=$root/out/share-$i.trx" > "$root/out/log-$i.txt" 2>&1 &
  pids+=($!)
done
code=0
for i in "${!pids[@]}"; do wait "${pids[i]}" || { code=1; echo "share $i ended with an error"; }; done
cat "$root"/out/log-*.txt >> "$root/out/log.txt"
# One result file for the part, and none at all when a share left none: a crash must not look like a pass.
python3 - "$root/out" "${#filters[@]}" <<'PY' || code=1
import os, sys, xml.etree.ElementTree as E
out, shares = sys.argv[1], int(sys.argv[2])
E.register_namespace("", "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"); n = "{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}"
whole = None
for i in range(shares):
    path = os.path.join(out, "share-%d.trx" % i); share = E.parse(path).getroot(); os.remove(path)
    if whole is None: whole = share; continue
    for tag in ("Results", "TestDefinitions", "TestEntries"):
        if share.find(n + tag) is not None: whole.find(n + tag).extend(share.find(n + tag))
    total, more = whole.find(".//" + n + "Counters"), share.find(".//" + n + "Counters")
    for name in total.attrib: total.set(name, str(int(total.get(name)) + int(more.get(name, 0))))
E.ElementTree(whole).write(os.path.join(out, "tests.trx"), encoding="utf-8", xml_declaration=True)
PY
grep -E "^(Passed|Failed)!|^ +Failed |Error Message|Expected:|But was:|error CS" "$root/out/log.txt" | cut -c1-300 | tee "$root/out/summary.txt"
sed -n '/^## Balance batch/,$p' "$root/out/log.txt" >> "$root/out/summary.txt"
exit $code
