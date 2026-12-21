#!/usr/bin/env bash
# Puts a built version on the public playtest page, where every installed copy of the game finds it and updates itself.
# Usage: Tools/publish-playtest.sh <X.Y.Z> [--notes file] [--yes]
#   Without --yes it only checks and shows what it would do; nothing is sent.
#   The notes are read from docs/releases/<X.Y.Z>.md unless --notes names another file. They are public.
# Build first, from the same commit: Tools/build-release.sh <X.Y.Z>
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
repo="hrozno2/age-of-villages-playtest"
version="" notes="" yes=0
while [ $# -gt 0 ]; do
  case "$1" in
    --yes) yes=1 ;;
    --notes) notes="${2:?--notes needs a file}"; shift ;;
    -*) echo "unknown option $1"; exit 2 ;;
    *) [ -z "$version" ] || { echo "one version only"; exit 2; }; version="$1" ;;
  esac
  shift
done
stop() { echo "Not published: $*" >&2; exit 1; }
[[ "$version" =~ ^[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}$ ]] || { echo "usage: Tools/publish-playtest.sh <X.Y.Z> [--notes file] [--yes]"; exit 2; }
notes="${notes:-$here/docs/releases/$version.md}"
tag="v$version"

[ -z "$(git -C "$here" status --porcelain)" ] || stop "the working tree has uncommitted changes"
[ -s "$notes" ] || stop "no release notes at $notes"
head="$(git -C "$here" rev-parse HEAD)"
files=()
for p in mac windows linux; do
  zip="$here/Builds/release/AgeOfVillages-$version-$p.zip"
  [ -s "$zip" ] || stop "missing $zip (Tools/build-release.sh $version)"
  [ "$(cat "$zip.commit" 2>/dev/null)" = "$head" ] || stop "$(basename "$zip") was not built from this commit (${head:0:7}); build again"
  if [ "$p" = mac ]; then stamp="AgeOfVillages.app/Contents/Resources/Data/StreamingAssets/release.txt"; else stamp="AgeOfVillages_Data/StreamingAssets/release.txt"; fi
  [ "$(unzip -p "$zip" "$stamp" 2>/dev/null)" = "Age of Villages $version" ] || stop "the game in $(basename "$zip") does not call itself $version"
  files+=("$zip")
done

# The public page, read without an account.
latest="$(curl -fsS --max-time 20 -H "User-Agent: AgeOfVillages-Publisher" "https://api.github.com/repos/$repo/releases/latest" \
  | python3 -c 'import json,sys; print(json.load(sys.stdin)["tag_name"])')" || stop "could not read the playtest page"
python3 - "$latest" "$version" <<'P' || stop "$version is not newer than $latest, so no game would take it"
import re, sys
old, new = (tuple(map(int, t.lstrip("v").split("."))) if re.fullmatch(r"v?\d+\.\d+\.\d+", t) else (0, 0, 0) for t in sys.argv[1:])
sys.exit(not new > old)
P

echo "Release $tag on https://github.com/$repo (public; now $latest)"
echo "Title: Age of Villages $tag (playtest)"
for f in "${files[@]}"; do echo "  $(basename "$f")  $(stat -f %z "$f") bytes  sha256 $(shasum -a 256 "$f" | cut -d' ' -f1)"; done
echo "Notes ($notes):"
sed 's/^/  | /' "$notes"
if [ "$yes" != 1 ]; then echo; echo "Nothing was sent. Add --yes to publish this."; exit 0; fi

command -v gh >/dev/null || stop "the gh command is missing"
gh release view "$tag" --repo "$repo" >/dev/null 2>&1 && stop "$tag is already there (perhaps a draft from an earlier try)"
# A draft first: no game sees the release until every file is up and checked.
gh release create "$tag" "${files[@]}" --repo "$repo" --draft --title "Age of Villages $tag (playtest)" --notes-file "$notes"
up="$(gh release view "$tag" --repo "$repo" --json assets --jq '.assets[] | "\(.name) \(.digest)"')"
for f in "${files[@]}"; do
  want="$(basename "$f") sha256:$(shasum -a 256 "$f" | cut -d' ' -f1)"
  grep -qxF "$want" <<<"$up" || stop "GitHub's copy of $(basename "$f") differs; $tag stays a draft, look at it there"
done
gh release edit "$tag" --repo "$repo" --draft=false --prerelease=false --latest
echo "Published: https://github.com/$repo/releases/tag/$tag"
