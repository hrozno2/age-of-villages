#!/usr/bin/env bash
# Downloads one public release zip and checks its size and sha256 against the release page.
# Usage: fetch.sh <X.Y.Z> <mac|windows|linux> <folder>      prints the zip's path; by its tag, so a pre-release too
#        fetch.sh newest                                    prints the version everybody gets, never a pre-release
# AOV_PAGE names another repository (default: the playtest page, which every version so far is on).
set -euo pipefail
repo="${AOV_PAGE:-hrozno2/age-of-villages-playtest}"
if [ "$1" = newest ]; then
  # The question every installed copy asks. GitHub answers one address 60 an hour, and these machines share theirs with
  # many others: this waits for an answer, so that the game, which asks next, gets one too.
  for _ in $(seq 1 14); do
    tag=$(curl -fsS --max-time 20 -H "User-Agent: AgeOfVillages-Check" "https://api.github.com/repos/$repo/releases/latest" | jq -r .tag_name | tr -d '\r') && { echo "${tag#v}"; exit 0; }
    sleep "${AOV_WAIT:-20}"
  done
  exit 1
fi
version="$1" system="$2" folder="$3"
[[ "$version" =~ ^[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}$ ]] || { echo "not X.Y.Z: $version" >&2; exit 2; }
name="AgeOfVillages-$version-$system.zip"
mkdir -p "$folder"
get() { curl -fsSL --retry 5 --retry-all-errors --max-time 240 -H "User-Agent: AgeOfVillages-Check" "$@"; }
get "https://github.com/$repo/releases/download/v$version/$name" -o "$folder/$name"
size=$(wc -c <"$folder/$name" | tr -d ' ')
if command -v sha256sum >/dev/null; then sha=$(sha256sum <"$folder/$name" | cut -d' ' -f1); else sha=$(shasum -a 256 <"$folder/$name" | cut -d' ' -f1); fi
# GitHub's own record of the file; a shared runner's address is often over the limit for asking, so that is no failure.
if curl -fsSL --max-time 30 -H "User-Agent: AgeOfVillages-Check" "https://api.github.com/repos/$repo/releases/tags/v$version" -o "$folder/release-$version.json" 2>/dev/null; then
  want=$(jq -r --arg n "$name" '.assets[] | select(.name == $n) | "\(.size) \(.digest)"' "$folder/release-$version.json" | tr -d '\r')
  [ "$want" = "$size sha256:$sha" ] || { echo "$name is $size sha256:$sha, the release says $want" >&2; exit 1; }
  echo "$name: $size bytes, sha256 $sha, as on the release page" >&2
else
  echo "$name: $size bytes, sha256 $sha (the release page's own numbers could not be asked)" >&2
fi
[ "$size" -gt 20000000 ] || { echo "$name is too small" >&2; exit 1; }
echo "$folder/$name"
