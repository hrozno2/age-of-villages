#!/usr/bin/env bash
# Says in one line what a -perfLog run played. Fails unless it was the core game, from the title to a save that came back, without an exception.
# Usage: played.sh <perf.txt>
log="$1"
[ -s "$log" ] || { echo "it wrote nothing"; exit 1; }
last="last line: $(tail -1 "$log" | tr -d '\r' | cut -c1-120)"
grep -q ' rules ' "$log" || { echo "it does not say which rules it played (up to 0.4.0 this was the old game); $last"; exit 1; }
if grep -q ' rules old' "$log"; then echo "it played the OLD game; $last"; exit 1; fi
grep -q '^# load: the saved match came back' "$log" || { echo "the core game, but no save came back; $last"; exit 1; }
for p in title early late load; do grep -q "^= $p " "$log" || { echo "the core game, but without $p; $(grep -m1 "^# $p:" "$log" | tr -d '\r'); $last"; exit 1; }; done
error="$(grep -m1 Exception "$(dirname "$log")/player.txt" 2>/dev/null | tr -d '\r' | cut -c1-200)" # the game's own log lies beside it
[ -z "$error" ] || { echo "the core game, but with an error: $error"; exit 1; }
echo "played the core game: title, early, late, saved and loaded"
