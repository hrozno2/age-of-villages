#!/usr/bin/env bash
# One machine's share of a cloud rules run (.github/workflows/rules.yml). Tests: part PART of PARTS of the classes, or
# FILTER as it is. Bot matches: every machine plays its own seeds (BAL_FROM and SOAK_FROM move on by BAL_SEEDS, SOAK_SEEDS).
set -uo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
root="$PWD"; mkdir -p out
for pair in $SETTINGS; do
  [[ "$pair" =~ ^(BAL|SOAK|CAMPAIGN|SIEGE)_[A-Z0-9_]+=[^[:cntrl:]]*$ ]] || { echo "refused setting: $pair"; exit 2; }
  export "${pair?}"
done
[ -z "${BAL_SEEDS:-}" ] || export BAL_FROM=$(( ${BAL_FROM:-1} + PART * BAL_SEEDS )) BAL_OUT="$root/out/balance.md" BAL_THREADS="${BAL_THREADS:-4}"
[ -z "${SOAK_SEEDS:-}" ] || export SOAK_FROM=$(( ${SOAK_FROM:-1} + PART * SOAK_SEEDS )) SOAK_OUT="$root/out/matches.log" SOAK_THREADS="${SOAK_THREADS:-4}"
if [ -z "$FILTER" ]; then
  mapfile -t classes < <(grep -lE "\[(Test|TestCase|TestCaseSource|Theory)[](]" Assets/Game/Sim.Tests/*.cs | xargs grep -hoE "class [A-Za-z0-9_]+Tests?\b" | awk '{print $2}' | sort -u)
  f=""
  for ((i = 0; i < ${#classes[@]}; i++)); do
    if ((PART < PARTS - 1)); then ((i % PARTS == PART)) && f+="|FullyQualifiedName~.${classes[i]}."
    else ((i % PARTS != PART)) && f+="&FullyQualifiedName!~.${classes[i]}."; fi # the last part takes everything the others do not name
  done
  FILTER="${f:1}"
fi
cd Tools/SimTests
dotnet test --nologo -v q ${FILTER:+--filter "$FILTER"} --logger "console;verbosity=normal" --logger "trx;LogFileName=$root/out/tests.trx" > "$root/out/log.txt" 2>&1
code=$?
grep -E "^(Passed|Failed)!|^ +Failed |Error Message|Expected:|But was:|error CS" "$root/out/log.txt" | cut -c1-300 | tee "$root/out/summary.txt"
sed -n '/^## Balance batch/,$p' "$root/out/log.txt" >> "$root/out/summary.txt"
exit $code
