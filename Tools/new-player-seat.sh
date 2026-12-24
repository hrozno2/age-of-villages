#!/usr/bin/env bash
# The player's seat: somebody plays the real game from the title screen on, seeing pictures and using mouse and keys only
# (Assets/Game/View.Tests/NewPlayerSeat.cs; why: docs/superpowers/specs/2026-12-24-new-player-tests.md).
# Usage: Tools/new-player-seat.sh <new folder>      Runs up to four hours; ends after 40 minutes without a command (out/closed.txt).
#
# <folder>/out/000.png is the title screen. Then, for 001, 002, ...: write <folder>/in/NNN.json, wait for
# <folder>/out/NNN.txt, look at <folder>/out/NNN.png. The game stands still between two commands.
#   {"do": [ {"click":[x,y]}, {"rightclick":[x,y]}, {"doubleclick":[x,y]}, {"drag":[x1,y1,x2,y2]}, {"hover":[x,y]},
#            {"scroll":3}, {"key":"b"}, {"hold":"w","seconds":1}, {"wait":10} ], "end": false, "restart": false}
# Pixels count from the top left of the 1366x768 picture. A second of play passes after every action and three after the
# command: what must follow quickly (a confirming second press) goes into the same command.
# scroll: notches of the wheel at the pointer, up is positive. key: b, 7, f1, esc, enter, space, tab, up, delete, shift+tab.
# "with":"shift" beside a mouse action holds a key meanwhile. wait: at most 60 seconds. restart: first the title screen for
# the next new player, then the actions. end: the last command.
# For the researchers only, never the players: <folder>/log/NNN.json (what the game knows, what lay under each click and
# whether anything changed) and <folder>/player-N (their saves and match logs).
set -euo pipefail
[ $# -eq 1 ] || { echo "usage: Tools/new-player-seat.sh <new folder>"; exit 2; }
mkdir -p "$1/in" "$1/out" "$1/log"
export AOV_SEAT="$(cd "$1" && pwd)"
[ -z "$(ls -A "$AOV_SEAT/in")$(ls -A "$AOV_SEAT/out")" ] || { echo "$AOV_SEAT was played in already: take a new folder"; exit 1; }
exec bash "$(dirname "$0")/unity-test.sh" "seat-$(basename "$AOV_SEAT")" NewPlayerSeat 14400
