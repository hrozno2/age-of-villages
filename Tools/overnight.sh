#!/usr/bin/env bash
# Plays the game all night and writes down what broke. Stages run one after another and a failure never stops the next.
# Usage: Tools/overnight.sh [out-dir]        Results: <out-dir>/summary.txt, play.log, one log per stage, pictures.
#   NIGHT_STAGES="sim soak campaign scene scampaign view"   which stages, in order (default: all)
#   NIGHT_MATCHES=30      matches in the real scene, five after each other in one Unity (about an hour): 30 have every
#                         people on every map and at every level
#   NIGHT_SEEDS=36        matches in each rules-only test: 36 have every people against every other;  NIGHT_THREADS=2
#   NIGHT_FROM=1          the first match of both: the same number is the same match again
# Every rules-only match writes its line to matches.log as it ends, so a stopped night still shows what it played.
# Rules-only work runs at background priority so the fans stay quiet; Unity must not be throttled, so it is not.
set -uo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"; cd "$here"
out="${1:-$HOME/.cache/age-of-villages/overnight-$(date +%Y%m%d-%H%M)}"; mkdir -p "$out"
stages="${NIGHT_STAGES:-sim soak campaign scene scampaign view}"
matches="${NIGHT_MATCHES:-30}"; seeds="${NIGHT_SEEDS:-36}"; from="${NIGHT_FROM:-1}"; threads="${NIGHT_THREADS:-2}"
editor="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)"
unity="/Applications/Unity/Hub/Editor/$editor/Unity.app/Contents/MacOS/Unity"
sum="$out/summary.txt"
say() { echo "$(date +%H:%M) $*" | tee -a "$sum"; }

# One stage: name, seconds allowed, command. The stage is killed with its children when its time is up.
stage() {
  local name="$1" limit="$2"; shift 2
  local t0=$SECONDS
  perl -e 'my $t=shift; my $p=fork; if(!$p){setpgrp; exec @ARGV or exit 127} $SIG{ALRM}=sub{kill "TERM",-$p; sleep 5; kill "KILL",-$p; exit 124}; alarm $t; waitpid $p,0; exit($? & 127 ? 125 : $?>>8)' "$limit" "$@" > "$out/$name.log" 2>&1
  local code=$?
  if [ $code = 0 ]; then say "ok    $name ($((SECONDS-t0)) s)"; else say "FAIL  $name, exit $code ($((SECONDS-t0)) s): $out/$name.log"; fi
  return 0
}
sim() { local name="$1" limit="$2" filter="$3"; stage "$name" "$limit" bash Tools/sim-test.sh --filter "$filter"; }
# One Unity PlayMode run in a process of its own. No results file means it crashed, hung or did not compile.
scene() {
  local name="$1" limit="$2" filter="$3"; rm -f "$out/$name.xml"
  stage "$name" "$limit" Tools/heavy.py unity "$unity" -batchmode -projectPath "$here" -runTests -testPlatform PlayMode -testFilter "$filter" -testResults "$out/$name.xml" -logFile "$out/$name-unity.log"
  if [ ! -f "$out/$name.xml" ]; then say "      $name wrote no results: crash, hang or compile error; see $out/$name-unity.log"
  elif grep -qE '<test-run [^>]*total="0"' "$out/$name.xml"; then say "FAIL  $name ran no test: none is called $filter"; fi
}

say "start: $(git log --oneline -1), stages: $stages"
for s in $stages; do case "$s" in
  sim) stage sim-suite 5400 bash Tools/sim-test.sh ;;
  soak)
    export SOAK_SEEDS="$seeds" SOAK_FROM="$from" SOAK_THREADS="$threads" SOAK_OUT="$out/matches.log"
    for t in CoreMatches PlausibleFuzz WildFuzz InvalidCommandsLeaveNoTrace IdleHumanMatches; do sim "soak-$t" 10800 "Name=$t"; done ;;
  campaign) CAMPAIGN_SEEDS="$((seeds * 3))" sim campaign-soak 5400 "Name=CampaignSoak" ;;
  scene)
    export AOV_PLAY_OUT="$out" AOV_PLAY_MATCHES=5
    for n in $(seq "$from" 5 $((from + matches - 1))); do export AOV_PLAY_SEED="$n"; scene "scene-from-$n" 9000 CoreMatchesOneAfterAnother; done ;;
  scampaign)
    export AOV_PLAY_OUT="$out"
    for f in $(python3 -c "import json;d=json.load(open('Assets/Game/Data/Resources/campaign.json'));print(*[x['id'] for x in d['factions'] if x['id']!='elder'])"); do
      export AOV_CAMPAIGN_FACTION="$f" AOV_PLAY_SEED="$from"; scene "campaign-$f" 7200 ACampaignPlaysItselfToAnEnding; done ;;
  view) unset AOV_PLAY_OUT; scene view-suite 10800 "AgeOfVillages.View.Tests" ;;
  *) say "unknown stage $s" ;;
esac; done
git checkout -q -- Assets/Settings ProjectSettings 2>/dev/null
say "end. $(grep -c '^..:.. ok' "$sum") ok, $(grep -c '^..:.. FAIL' "$sum") failed; matches: $(grep -c '^\[play\] ok' "$out/play.log" 2>/dev/null) ok, $(grep -c '^\[play\] FAIL' "$out/play.log" 2>/dev/null) failed"
