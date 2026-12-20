#!/usr/bin/env bash
# Plays the game all night and writes down what broke. Stages run one after another and a failure never stops the next.
# Usage: Tools/overnight.sh [out-dir]        Results: <out-dir>/summary.txt, play.log, one log per stage, pictures.
#   NIGHT_STAGES="sim soak campaign scene scampaign view"   which stages, in order (default: all)
#   NIGHT_ROUNDS=3        rounds of real-scene matches over every map (a new seed, people and weather each round)
#   NIGHT_SEEDS=20        rules-only matches per map;  NIGHT_FROM=1 first seed;  NIGHT_THREADS=2
#   NIGHT_LAYOUTS="..."   only these maps in the scene stage
# Every rules-only match writes its line to matches.log as it ends, so a stopped night still shows what it played.
# Rules-only work runs at background priority so the fans stay quiet; Unity must not be throttled, so it is not.
set -uo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"; cd "$here"
out="${1:-$HOME/.cache/age-of-villages/overnight-$(date +%Y%m%d-%H%M)}"; mkdir -p "$out"
stages="${NIGHT_STAGES:-sim soak campaign scene scampaign view}"
rounds="${NIGHT_ROUNDS:-3}"; seeds="${NIGHT_SEEDS:-20}"; from="${NIGHT_FROM:-1}"; threads="${NIGHT_THREADS:-2}"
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
sim() { local name="$1" limit="$2" filter="$3"; stage "$name" "$limit" taskpolicy -b bash Tools/sim-test.sh --filter "$filter"; }
# One Unity PlayMode run in a process of its own. No results file means it crashed, hung or did not compile.
scene() {
  local name="$1" limit="$2" filter="$3"; rm -f "$out/$name.xml"
  stage "$name" "$limit" "$unity" -batchmode -projectPath "$here" -runTests -testPlatform PlayMode -testFilter "$filter" -testResults "$out/$name.xml" -logFile "$out/$name-unity.log"
  [ -f "$out/$name.xml" ] || say "      $name wrote no results: crash, hang or compile error; see $out/$name-unity.log"
}

say "start: $(git log --oneline -1), stages: $stages"
for s in $stages; do case "$s" in
  sim) stage sim-suite 5400 taskpolicy -b bash Tools/sim-test.sh ;;
  soak)
    export SOAK_SEEDS="$seeds" SOAK_FROM="$from" SOAK_THREADS="$threads" SOAK_OUT="$out/matches.log"
    for t in EveryMapMatrix PlausibleFuzz WildFuzz InvalidCommandsLeaveNoTrace IdleHumanMatches; do sim "soak-$t" 10800 "Name=$t"; done ;;
  campaign) CAMPAIGN_SEEDS="$((seeds * 3))" sim campaign-soak 5400 "Name=CampaignSoak" ;;
  scene)
    layouts="${NIGHT_LAYOUTS:-$(python3 -c "
import re
t=open('Assets/Game/Sim/Map/MapDef.cs').read(); b=re.search(r'enum MapLayout[^{]*\{(.*?)\}',t,re.S).group(1)
print(*[n for n in re.findall(r'[A-Za-z]+',re.sub(r'//.*','',b)) if n not in ('OneLane','ThreeLanes')])")}"
    races=($(python3 -c "import json;print(*[r['id'] for r in json.load(open('Assets/Game/Data/Resources/defs.json'))['races']['races'] if not r.get('locked')])" 2>/dev/null || echo human elf orc))
    weathers=("" dust snow heat rain ash thunder twister snowfall fog)
    export AOV_PLAY_OUT="$out"
    for r in $(seq 1 "$rounds"); do i=0
      for l in $layouts; do i=$((i+1)); k=$((from + r*7 + i))
        export AOV_PLAY_LAYOUT="$l" AOV_PLAY_SEED="$((from*100 + r*20 + i))" AOV_PLAY_RACES="${races[$((k % ${#races[@]}))]},${races[$(((k/2) % ${#races[@]}))]}" AOV_PLAY_WEATHER="${weathers[$((k % ${#weathers[@]}))]}"
        scene "scene-$l-r$r" 3600 AMatchPlaysItselfToTheEnd
      done; done ;;
  scampaign)
    export AOV_PLAY_OUT="$out"
    for f in $(python3 -c "import json;d=json.load(open('Assets/Game/Data/Resources/campaign.json'));print(*[x['id'] for x in d['factions'] if x['id']!='elder'])"); do
      export AOV_CAMPAIGN_FACTION="$f" AOV_PLAY_SEED="$from"; scene "campaign-$f" 7200 ACampaignPlaysItselfToAnEnding; done ;;
  view) unset AOV_PLAY_OUT; scene view-suite 10800 "AgeOfVillages.View.Tests" ;;
  *) say "unknown stage $s" ;;
esac; done
git checkout -q -- Assets/Settings ProjectSettings 2>/dev/null
say "end. $(grep -c '^..:.. ok' "$sum") ok, $(grep -c '^..:.. FAIL' "$sum") failed; matches: $(grep -c '^\[play\] ok' "$out/play.log" 2>/dev/null) ok, $(grep -c '^\[play\] FAIL' "$out/play.log" 2>/dev/null) failed"
