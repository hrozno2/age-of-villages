#!/usr/bin/env bash
# Lets an older public release update itself on a clean Mac. Usage: mac.sh <version> <older version> <out folder>
# For throw-away machines only: it writes into the game's own save folder. See docs/OTHER-MACHINES.md.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)" version="$1" older="$2" out="$3"
[ "${GITHUB_ACTIONS:-}" = true ] || { echo "only on a throw-away machine"; exit 2; }
mkdir -p "$out"; out="$(cd "$out" && pwd)"
work="$(mktemp -d)" bad=0
own="$HOME/Library/Application Support/DefaultCompany/age of villages"
note() { echo "$(date +%H:%M:%S) $*" | tee -a "$out/summary.txt"; }
fail() { note "FAILED: $*"; bad=1; }
shot() { screencapture -x "$out/$1.png" || note "no picture $1"; }
finish() {
  grep -rnIE "Exception|Crash|[Ss]hader.*(not supported|error|missing)|Failed|ERROR" "$out" --include='*.txt' --exclude=summary.txt | cut -c1-300 | head -200 >"$out/problems.txt"
  note "done, bad=$bad"; exit $bad
}
note "macOS $(sw_vers -productVersion), $(sysctl -n machdep.cpu.brand_string), $(sysctl -n hw.ncpu) threads"
swiftc -O "$here/mac-window.swift" -o "$work/mac-window" || note "no window tool"
stamp() { cat "$1/Contents/Resources/Data/StreamingAssets/release.txt" 2>/dev/null || echo none; }
put() { local at="$(dirname "$game")"; rm -rf "$at"/Age*Villages.app; mkdir -p "$at"; ditto -x -k "$1" "$at"; game="$(echo "$at"/Age*Villages.app)"; } # "AgeOfVillages.app" up to 0.4.0
pidof_game() { pgrep -f "$1/Contents/MacOS/" | head -1; }

new=$("$here/fetch.sh" "$version" mac "$work") || { fail "no $version"; exit 1; }
game="$HOME/Applications/new/AgeOfVillages.app"; put "$new"; mkdir -p "$out/plain"
open -n "$game" --args -screen-fullscreen 0 -screen-width 960 -screen-height 600 -perfLog "$out/plain/perf.txt" -perfPhases title,early,late,load -perfSeconds 10 -perfLateMinute 6 -perfGraphics Low -logFile "$out/plain/player.txt"
for _ in $(seq 1 180); do grep -q '^= load' "$out/plain/perf.txt" 2>/dev/null && break; sleep 1; done
if said=$("$here/played.sh" "$out/plain/perf.txt"); then note "plain: $said"; else fail "$version: $said"; fi
sleep 3; pkill -f "$game/Contents/MacOS/"

newest=$("$here/fetch.sh" newest) || { fail "GitHub does not say which version is the newest, so no copy can update itself now: start this job again"; finish; }
[ "$newest" = "$version" ] || older="$newest" # a pre-release: the copy that everybody has must leave it alone
old=$("$here/fetch.sh" "$older" mac "$work") || { fail "no $older"; exit 1; }
game="$HOME/Applications/Hry a jiné/AgeOfVillages.app"
mkdir -p "$own/saves"; echo "not a real save" >"$own/saves/quicksave.sav"; before=$(shasum <"$own/saves/quicksave.sav")
# A town's name among the settings of a player who never had the newer one; since 0.4.0 the app has another id.
defaults delete com.ageofvillages.game 2>/dev/null; defaults write com.Unity-Technologies.URP-Blank skirmish.banner "Kept town"
begin() {
  : >"$out/$1.txt"
  open -n "$game" --args -screen-fullscreen 0 -screen-width 960 -screen-height 600 -logFile "$out/$1.txt" || note "open refused"
  for _ in $(seq 1 90); do grep -q "Updater:" "$out/$1.txt" && break; sleep 1; done
  sleep 4; shot "$1"; grep "Updater:" "$out/$1.txt" | tee -a "$out/summary.txt"
  pid=$(pidof_game "$(basename "$game")"); note "$1: pid ${pid:-none} $(ps -o command= -p "${pid:-0}" | cut -c1-160)"
}
gone() { for _ in $(seq 1 60); do kill -0 "$1" 2>/dev/null || return 0; sleep 1; done; return 1; }
installed() { for _ in $(seq 1 60); do grep -q installed "$own/updates/helper.log" 2>/dev/null && break; sleep 1; done; sleep 1; cat "$own/updates/helper.log" 2>/dev/null; }
quit() { osascript -e "tell application \"$game\" to quit" || kill "$pid"; gone "$pid" || { kill -9 "$pid"; gone "$pid"; }; }

if [ "$newest" != "$version" ]; then
  note "--- $version is a pre-release: $older, which everybody has, must leave it alone"
  put "$old"; begin prerelease; quit; installed
  grep -q "no update: " "$out/prerelease.txt" || fail "$older did not say that there is no update for it (after a 403: start this job again)"
  note "stays: $(stamp "$game")"; [ "$(stamp "$game")" = "Age of Villages $older" ] || fail "$older took the pre-release"
  finish
fi
note "--- $older, closed"
put "$old"; begin update-close
grep -q "is ready" "$out/update-close.txt" || fail "$older found no update"
quit; installed | tee "$out/update-close-helper.txt"
note "after closing: $(stamp "$game"), Info.plist $(plutil -extract CFBundleShortVersionString raw "$game/Contents/Info.plist")"
[ "$(stamp "$game")" = "Age of Villages $version" ] || fail "not updated when closed"
codesign --verify --deep "$game" && note "signature whole"; xattr -r "$game" | sort | uniq -c | head -5

note "--- $older, 'Restart to update'"
rm -f "$own/updates/helper.log"; put "$old"; begin update-press
"$work/mac-window" "$pid" 147 573 600 | tee -a "$out/summary.txt"; sleep 3; shot update-pressed
if gone "$pid"; then
  installed | tee "$out/update-press-helper.txt"; sleep 15; shot update-restarted
  pid=$(pidof_game "$(basename "$game")"); note "after the button: $(stamp "$game"), running again as ${pid:-nothing}"
  [ -n "$pid" ] || fail "it did not start again"
  [ "$(stamp "$game")" = "Age of Villages $version" ] || fail "not updated by the button"
  cp "$HOME/Library/Logs/DefaultCompany/age of villages/Player.log" "$out/update-restarted.txt" 2>/dev/null
  [ -n "$pid" ] && quit
else fail "the button did not close the game"; quit; fi
if [ "$(shasum <"$own/saves/quicksave.sav")" = "$before" ]; then note "the save is as it was"; else fail "the save changed"; fi
if [ "$(defaults read "$(plutil -extract CFBundleIdentifier raw "$game/Contents/Info.plist")" skirmish.banner)" = "Kept town" ]; then note "the settings came along"; else fail "the settings are lost"; fi

note "--- $older, marked as downloaded and already allowed once (macOS then runs it from a random place)"
game="$HOME/Downloads/AgeOfVillages.app"; put "$old"
xattr -w com.apple.quarantine "01c1;$(printf %x "$(date +%s)");Safari;$(uuidgen)" "$game"
begin update-quarantine; [ -n "$pid" ] && { kill "$pid"; gone "$pid"; }
note "stays: $(stamp "$game")"; [ "$(stamp "$game")" = "Age of Villages $older" ] || fail "changed while run from a random place"
finish
