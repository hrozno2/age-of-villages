#!/usr/bin/env bash
# Runs the explicit soak and fuzz tests (Assets/Game/Sim.Tests/SoakTests.cs) in bulk, without Unity.
# Usage: Tools/soak.sh [TestName ...]   e.g. Tools/soak.sh BadlandsBotMatches WildFuzz
#   SOAK_SEEDS=40 SOAK_FROM=1 SOAK_THREADS=6 Tools/soak.sh      (matches per test, first seed, parallel matches)
#   SOAK_FOG=0 plays without fog (the bots see everything); default: fog and blind bots, as in the game.
# Every match's result line is appended to SOAK_OUT (default: Tools/soak-out/<date>.log); lines starting FAIL
# are the ones to look at, and "STALLS" lists things that stood still for minutes.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Tools/soak-out
export SOAK_OUT="${SOAK_OUT:-$PWD/Tools/soak-out/$(date +%Y%m%d-%H%M%S).log}"
tests=("$@")
if [ ${#tests[@]} -eq 0 ]; then
  tests=(BadlandsBotMatches OldMapBotMatches BadlandsOtherTeamSizes IdleHumanMatches WildFuzz PlausibleFuzz InvalidCommandsLeaveNoTrace)
fi
filter=""
for t in "${tests[@]}"; do
  filter="${filter:+$filter|}FullyQualifiedName~SoakTests.$t"
done
echo "soak: ${tests[*]} -> $SOAK_OUT"
status=0
bash Tools/sim-test.sh --filter "$filter" || status=$?
ok=$(grep -c '^\[.*\] ok' "$SOAK_OUT" 2>/dev/null || true)
failed=$(grep -c '^\[.*\] FAIL' "$SOAK_OUT" 2>/dev/null || true)
echo "soak: ${ok:-0} ok, ${failed:-0} failed; log $SOAK_OUT"
exit $status
