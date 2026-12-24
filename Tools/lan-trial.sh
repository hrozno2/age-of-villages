#!/usr/bin/env bash
# A LAN trial on this machine: three copies of the built game find each other over the network and play by themselves
# (Assets/Game/View/Net/LanTrial.cs). Bob is killed and started again, Cyd sleeps for twelve seconds, Bob's match is changed
# against the rules, Cyd is killed for good, Ann gives up, and the next match begins with the two who are left.
# Usage: Tools/lan-trial.sh <game.app or program> <new folder for the files>      about seven minutes, no window
# Passes when the host read out every one of those lines, the next match runs at Bob's too, and all copies' matches were the
# same at every tick they wrote down.
set -euo pipefail
game="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"; mkdir -p "$2"; cd "$2"
if [ -d "$game" ]; then # a Mac app: a copy with a name of its own, so the player's settings are not touched
  cp -R "$game" trial.app
  plutil -replace CFBundleIdentifier -string com.example.lantrial trial.app/Contents/Info.plist
  codesign --force --sign - trial.app
  game="$PWD/trial.app/Contents/MacOS/$(plutil -extract CFBundleExecutable raw trial.app/Contents/Info.plist)"
fi
start() { nice -n 10 "$game" -batchmode -nographics -noUpdate -logFile "$PWD/$1.log" -lanTrial "$PWD/$1.txt" -lanName "$@" & echo $! > "$1.pid"; }
stop() { kill "$2" "$(cat "$1.pid")"; }
soon() { # seconds, the line, whose file (the host's when not said)
  for ((i = 0; i < $1; i++)); do if grep -q -- "$2" "${3:-Ann}.txt" 2>/dev/null; then return 0; fi; sleep 1; done
  echo "FAILED: no \"$2\" from ${3:-Ann} within $1 s"; exit 1
}
trap 'kill -9 $(cat ./*.pid) 2>/dev/null; wait 2>/dev/null' EXIT
start Ann -lanHost 3 -lanRace human -lanResign 2400
start Bob -lanRace elf
start Cyd -lanRace orc
soon 120 "^tick 7 300 "; stop Bob -KILL
soon 20 "^says Waiting for Bob to come back"; start Bob -lanRace elf -lanSplit 1510
soon 60 "^says Bob is back"
soon 90 "^tick 7 900 "; stop Cyd -STOP; sleep 12; stop Cyd -CONT
soon 30 "^says Cyd is back"
soon 120 "^says Two machines did not agree"
soon 90 "^tick 7 1800 "; stop Cyd -KILL
soon 60 "^says Cyd left the match"
soon 90 "^tick 7 2400 "; soon 60 "^tick 8 300 " Bob; sleep 2
awk '$1 == "tick" { at = $2 " " $3; if (at in sum && sum[at] != $4) { print "differs at seed and tick " at " (" FILENAME ")"; bad = 1 } else if (at in sum) same++; else sum[at] = $4 }
  END { print same " lines compared, " (bad ? "NOT the same" : "all the same"); exit bad || !same }' ./*.txt
