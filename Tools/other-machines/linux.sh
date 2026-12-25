#!/usr/bin/env bash
# Runs a public release on a Linux machine without a graphics card (a virtual screen, Mesa's software drivers), then lets
# an older one update itself. Usage: linux.sh <version> <older version> <out folder>   See docs/OTHER-MACHINES.md.
# For throw-away machines only: it writes into the game's own save folder.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)" version="$1" older="$2" out="$3"
[ "${GITHUB_ACTIONS:-}" = true ] || { echo "only on a throw-away machine"; exit 2; }
mkdir -p "$out"; out="$(cd "$out" && pwd)"
work="$(mktemp -d)" bad=0
own="$HOME/.config/unity3d/DefaultCompany/age of villages"
note() { echo "$(date +%H:%M:%S) $*" | tee -a "$out/summary.txt"; }
fail() { note "FAILED: $*"; bad=1; }
shot() { import -window root "$out/$1.png" 2>/dev/null || note "no picture $1"; }
finish() {
  grep -vrnI ' GL_' "$out" --include='*.txt' --exclude=summary.txt --exclude=folders.txt --exclude=vulkan.txt | grep -E "Exception|Crash|SIG(SEGV|ABRT)|[Ss]hader.*(not supported|error|missing)|Failed|ERROR" | cut -c1-300 | sort | uniq | head -200 >"$out/problems.txt"
  note "done, bad=$bad"; exit $bad
}
note "$(. /etc/os-release; echo "$PRETTY_NAME"), $(nproc) threads, $(lscpu | sed -n 's/^Model name: *//p' | head -1), $(free -g | awk '/^Mem/{print $2}') GB"
export DISPLAY=:99 LC_ALL=C.UTF-8
Xvfb :99 -screen 0 1366x768x24 >"$out/xvfb.txt" 2>&1 &
sleep 2; openbox >/dev/null 2>&1 &
vulkaninfo --summary >"$out/vulkan.txt" 2>&1; grep -m1 deviceName "$out/vulkan.txt" | tee -a "$out/summary.txt"

put() { rm -rf "$2"; mkdir -p "$2"; unzip -q "$1" -d "$2"; }
stamp() { cat "$1/AgeOfVillages_Data/StreamingAssets/release.txt" 2>/dev/null || echo none; }
measure() { # name, seconds allowed, width, height, arguments
  local name="$1" most="$2" w="$3" h="$4" log="$out/$1/perf.txt" code said; shift 4
  mkdir -p "$out/$name"
  (cd "$work/new" && timeout -k 5 "$most" ./AgeOfVillages.x86_64 -screen-fullscreen 0 -screen-width "$w" -screen-height "$h" \
    -perfLog "$log" -perfPhases title,early,late,load -perfSeconds 10 -perfLateMinute "${late:-6}" -perfGraphics Low -logFile "$out/$name/player.txt" "$@"); code=$?
  if said=$("$here/played.sh" "$log") && [ $code = 0 ]; then note "$name: $said"; else note "$name: exit $code, $said"; return 1; fi
}

new=$("$here/fetch.sh" "$version" linux "$work") && put "$new" "$work/new" || { fail "no $version"; exit 1; }
measure plain 300 1366 768 || fail "$version did not play the core game"
measure vulkan 300 1366 768 -force-vulkan
# Next to nothing to draw, so that the software graphics leave the processor to the game: these are the numbers to read.
late=14 measure processor 300 320 180 -perfRender scale=0.25,shadowRes=256
mkdir -p "$out/batch"; (cd "$work/new" && timeout 20 ./AgeOfVillages.x86_64 -batchmode -nographics -logFile "$out/batch/player.txt"); note "batch: exit $? (124 = still running after 20 s, as it should)"

# ---------------- The older one updates itself ----------------
newest=$("$here/fetch.sh" newest) || { fail "GitHub does not say which version is the newest, so no copy can update itself now: start this job again"; finish; }
[ "$newest" = "$version" ] || older="$newest" # a pre-release: the copy that everybody has must leave it alone
old=$("$here/fetch.sh" "$older" linux "$work") || { fail "no $older"; exit 1; }
game="$work/Hry a jiné/Age of Villages" pid=""
mkdir -p "$own/saves"
found=$(find "$out" -name '*.sav' | head -1)
if [ -n "$found" ]; then cp "$found" "$own/saves/quicksave.sav"; else echo "not a real save" >"$own/saves/quicksave.sav"; fi
before=$(sha256sum <"$own/saves/quicksave.sav")
# A town's name among the settings of a player who never had the newer one. After 0.4.0 Unity's own files are in "Age of Villages".
rm -rf "$own/../Age of Villages"
echo '<unity_prefs version_major="1" version_minor="1"><pref name="skirmish.banner" type="string">S2VwdCB0b3du</pref></unity_prefs>' >"$own/prefs"
begin() { # name: starts the older game and waits until its updater has said something
  : >"$out/$1.txt"
  (cd "$game" && exec ./AgeOfVillages.x86_64 -screen-fullscreen 0 -screen-width 960 -screen-height 600 -logFile "$out/$1.txt") & pid=$!
  for _ in $(seq 1 120); do grep -q "Updater:" "$out/$1.txt" && break; kill -0 $pid 2>/dev/null || break; sleep 1; done
  sleep 4; shot "$1"; grep "Updater:" "$out/$1.txt" | tee -a "$out/summary.txt"
}
gone() { for _ in $(seq 1 60); do kill -0 "$1" 2>/dev/null || return 0; sleep 1; done; return 1; }
installed() { for _ in $(seq 1 60); do grep -q installed "$own/updates/helper.log" 2>/dev/null && break; sleep 1; done; sleep 1; cat "$own/updates/helper.log" 2>/dev/null; }

if [ "$newest" != "$version" ]; then
  note "--- $version is a pre-release: $older, which everybody has, must leave it alone"
  put "$old" "$game"; begin prerelease; wmctrl -c 'age of villages'; gone $pid || { kill $pid; gone $pid; }; installed
  grep -q "no update: " "$out/prerelease.txt" || fail "$older did not say that there is no update for it (after a 403: start this job again)"
  note "stays: $(stamp "$game")"; [ "$(stamp "$game")" = "Age of Villages $older" ] || fail "$older took the pre-release"
  finish
fi
note "--- $older, closed by its window"
put "$old" "$game"; begin update-close
grep -q "is ready" "$out/update-close.txt" || fail "$older found no update"
wmctrl -c 'age of villages'
gone $pid || { note "the window's close did not end it; asked to end"; kill $pid; gone $pid; }
installed | tee "$out/update-close-helper.txt"
note "after closing: $(stamp "$game")"
[ "$(stamp "$game")" = "Age of Villages $version" ] || fail "not updated when closed"

note "--- $older, 'Restart to update'"
rm -f "$own/updates/helper.log"; put "$old" "$game"; begin update-press
xdotool mousemove --window "$(xdotool search --name '^age of villages$' | tail -1)" 147 573; sleep 1; xdotool click 1; sleep 3; shot update-pressed
if gone $pid; then
  installed | tee "$out/update-press-helper.txt"; sleep 15; shot update-restarted
  note "after the button: $(stamp "$game")"
  now=$(pgrep -f AgeOfVillages.x86_64 | head -1)
  if [ -n "$now" ]; then note "running again: $(readlink "/proc/$now/exe")"; else fail "it did not start again"; fi
  [ "$(stamp "$game")" = "Age of Villages $version" ] || fail "not updated by the button"
  unitys="$own/../Age of Villages"; [ -d "$unitys" ] || unitys="$own"
  cp "$unitys/Player.log" "$out/update-restarted.txt" 2>/dev/null; cp "$unitys/prefs" "$out/settings.txt"
  pkill -f AgeOfVillages.x86_64; sleep 2
else fail "the button did not close the game"; kill $pid; gone $pid; fi
ls -la "$game" "$own" "$own/updates" "$own/updates/previous" >"$out/folders.txt" 2>&1
if [ "$(sha256sum <"$own/saves/quicksave.sav")" = "$before" ]; then note "the save is as it was"; else fail "the save changed"; fi
if grep -q S2VwdCB0b3du "$out/settings.txt"; then note "the settings came along"; else fail "the settings are lost"; fi

note "--- $older, in a folder that cannot be changed"
put "$old" "$game"; chmod a-w "$(dirname "$game")"; begin update-readonly; kill $pid; gone $pid; chmod u+w "$(dirname "$game")"
note "stays: $(stamp "$game")"; [ "$(stamp "$game")" = "Age of Villages $older" ] || fail "changed in a folder that cannot be changed"
note "--- $older, among other files"
echo mine >"$game/letter.txt"; begin update-mixed; kill $pid; gone $pid
note "stays: $(stamp "$game"), letter: $(cat "$game/letter.txt")"; [ "$(stamp "$game") $(cat "$game/letter.txt")" = "Age of Villages $older mine" ] || fail "changed among other files"

finish
