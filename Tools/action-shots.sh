#!/usr/bin/env bash
# The graphics loop: pictures of a real match, each laid beside one of the owner's style pictures and the round before.
# Usage: Tools/action-shots.sh <round-name> [layout]     Result: ~/.cache/age-of-villages/looks/<round-name>/{*.png,sheets/*.jpg}
# The style pictures stay in ~/.cache/age-of-villages/style-refs and never go into the repository.
set -uo pipefail
cd "$(dirname "$0")/.."
round="$1"; looks="$HOME/.cache/age-of-villages/looks"; out="$looks/$round"; refs="$HOME/.cache/age-of-villages/style-refs"
mkdir -p "$out/sheets"
export AOV_ACTION_SHOTS="$out" AOV_ACTION_LAYOUT="${2:-Badlands}"
bash Tools/unity-test.sh "looks-$round" "ActionShotsTest" 2400; code=$?
git log -1 --format='%h %s' > "$out/commit.txt"
old="$(cat "$looks/last-$AOV_ACTION_LAYOUT" 2>/dev/null)"
for pair in fight1-a:32 fight2-a:28 fight3-a:32 fight4-a:28 fight1-play:29 town-built:40-target-town town-full:40-target-town town-street:40-target-town town-edge:40-target-town country-wood:30 country-gold:29 country-food:28 country-middle:32; do
  shot="$out/${pair%%:*}.png"; [ -f "$shot" ] || continue
  row=("$refs/${pair##*:}.jpeg" "$shot")
  [ -n "$old" ] && [ "$old" != "$round" ] && [ -f "$looks/$old/${pair%%:*}.png" ] && row+=("$looks/$old/${pair%%:*}.png")
  magick "${row[@]}" -resize 1100x700 -background black -gravity center -extent 1100x640 +append -quality 88 "$out/sheets/${pair%%:*}.jpg"
done
[ -f "$out/town-full.png" ] && echo "$round" > "$looks/last-$AOV_ACTION_LAYOUT"
echo "reference | $round | ${old:-nothing before}: $out/sheets"; exit $code
