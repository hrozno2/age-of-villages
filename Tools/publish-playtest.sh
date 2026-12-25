#!/usr/bin/env bash
# Puts a built version on the game's public page, where every installed copy finds it and updates itself, and the same
# files on the old playtest page, because versions up to 0.3.1 look there.
# Usage: Tools/publish-playtest.sh <X.Y.Z> [--notes file] [--pre] [--yes]
#        Tools/publish-playtest.sh <X.Y.Z> --newest [--yes]
#   Without --yes it only checks and shows what it would do; nothing is sent.
#   The notes are read from docs/releases/<X.Y.Z>.md unless --notes names another file. They are public.
#   --pre puts it up as a pre-release, to be tried on other machines first (docs/OTHER-MACHINES.md): it is on the pages, but
#   no installed copy takes it (they ask for the newest full release, and ReleaseFeed.cs refuses a pre-release).
#   --newest then turns that pre-release into the version everybody gets; its files stay the ones that were tried.
# Build first, from the same commit: Tools/build-release.sh <X.Y.Z>
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
main="hrozno2/age-of-villages" old="hrozno2/age-of-villages-playtest"
repos=("$main" "$old") # made public in this order
version="" notes="" yes=0 pre=0 newest=0
while [ $# -gt 0 ]; do
  case "$1" in
    --yes) yes=1 ;;
    --pre) pre=1 ;;
    --newest) newest=1 ;;
    --notes) notes="${2:?--notes needs a file}"; shift ;;
    -*) echo "unknown option $1"; exit 2 ;;
    *) [ -z "$version" ] || { echo "one version only"; exit 2; }; version="$1" ;;
  esac
  shift
done
stop() { echo "Not published: $*" >&2; exit 1; }
[[ "$version" =~ ^[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}$ ]] || { echo "usage: Tools/publish-playtest.sh <X.Y.Z> [--notes file] [--pre | --newest] [--yes]"; exit 2; }
notes="${notes:-$here/docs/releases/$version.md}"
tag="v$version"

newer_on() { # a page, read without an account
  local latest
  latest="$(curl -fsS --max-time 20 -H "User-Agent: AgeOfVillages-Publisher" "https://api.github.com/repos/$1/releases/latest" \
    | python3 -c 'import json,sys; print(json.load(sys.stdin)["tag_name"])')" || stop "could not read the latest release of $1"
  python3 - "$latest" "$version" <<'P' || stop "$version is not newer than $latest on $1, so no game would take it"
import re, sys
old, new = (tuple(map(int, t.lstrip("v").split("."))) if re.fullmatch(r"v?\d+\.\d+\.\d+", t) else (0, 0, 0) for t in sys.argv[1:])
sys.exit(not new > old)
P
  echo "Release $tag on https://github.com/$1 (public; now $latest)"
}

if [ "$newest" = 1 ]; then
  seen=""
  for repo in "${repos[@]}"; do
    newer_on "$repo"
    up="$(gh release view "$tag" --repo "$repo" --json isDraft,isPrerelease,assets --jq 'select(.isPrerelease and (.isDraft | not)) | .assets | sort_by(.name)[] | "  \(.name)  \(.digest)"')" || stop "$tag is not on $repo"
    [ "$(grep -c "sha256:" <<<"$up")" = 3 ] || stop "$tag is not a pre-release with its three files on $repo"
    [ -z "$seen" ] || [ "$up" = "$seen" ] || stop "the files of $tag are not the same on both pages"
    seen="$up"
  done
  echo "$seen"
  if [ "$yes" != 1 ]; then echo; echo "Nothing was changed. Add --yes to give this version to everybody."; exit 0; fi
  for repo in "${repos[@]}"; do
    gh release edit "$tag" --repo "$repo" --prerelease=false --latest || stop "$repo still has $tag as a pre-release. Finish by hand: gh release edit $tag --repo $repo --prerelease=false --latest"
    echo "Now the newest: https://github.com/$repo/releases/tag/$tag"
  done
  exit 0
fi

[ -z "$(git -C "$here" status --porcelain)" ] || stop "the working tree has uncommitted changes"
[ -s "$notes" ] || stop "no release notes at $notes"
head="$(git -C "$here" rev-parse HEAD)"
files=()
for p in mac windows linux; do
  zip="$here/Builds/release/AgeOfVillages-$version-$p.zip"
  [ -s "$zip" ] || stop "missing $zip (Tools/build-release.sh $version)"
  [ "$(cat "$zip.commit" 2>/dev/null)" = "$head" ] || stop "$(basename "$zip") was not built from this commit (${head:0:7}); build again"
  if [ "$p" = mac ]; then stamp="Age of Villages.app/Contents/Resources/Data/StreamingAssets/release.txt"; else stamp="AgeOfVillages_Data/StreamingAssets/release.txt"; fi
  [ "$(unzip -p "$zip" "$stamp" 2>/dev/null)" = "Age of Villages $version" ] || stop "the game in $(basename "$zip") does not call itself $version"
  files+=("$zip")
done

for repo in "${repos[@]}"; do newer_on "$repo"; done
# On the game's own page the tag names the commit it was built from, so that commit has to be there.
curl -fsS --max-time 20 -o /dev/null -H "User-Agent: AgeOfVillages-Publisher" "https://api.github.com/repos/$main/commits/$head" 2>/dev/null \
  || stop "commit ${head:0:7} is not on https://github.com/$main yet; push it first"
tagged="$(git -C "$here" ls-remote "https://github.com/$main.git" "refs/tags/$tag" "refs/tags/$tag^{}" | tail -1 | cut -f1)" || stop "could not read the tags of $main"
[ -z "$tagged" ] || [ "$tagged" = "$head" ] || stop "the tag $tag on $main is already another commit (${tagged:0:7})"

hash_of() { shasum -a 256 "$1" | cut -d' ' -f1; }
echo "Title: Age of Villages $tag (playtest)"
for f in "${files[@]}"; do echo "  $(basename "$f")  $(wc -c <"$f" | tr -d ' ') bytes  sha256 $(hash_of "$f")"; done
echo "Notes ($notes):"
sed 's/^/  | /' "$notes"
how=(--prerelease=false --latest)
if [ "$pre" = 1 ]; then how=(--prerelease --latest=false); echo "As a pre-release: no installed copy takes it before --newest."; fi
if [ "$yes" != 1 ]; then echo; echo "Nothing was sent. Add --yes to publish this on both pages."; exit 0; fi

command -v gh >/dev/null || stop "the gh command is missing"
for repo in "${repos[@]}"; do
  gh release view "$tag" --repo "$repo" >/dev/null 2>&1 && stop "$tag is already on $repo (perhaps a draft from an earlier try)"
done
# Drafts first, on both: no game sees the release until every file is up and checked in both places.
for repo in "${repos[@]}"; do
  at=(); [ "$repo" = "$main" ] && at=(--target "$head")
  gh release create "$tag" "${files[@]}" --repo "$repo" ${at[@]+"${at[@]}"} --draft --title "Age of Villages $tag (playtest)" --notes-file "$notes" \
    || stop "the upload to $repo failed; delete the drafts of $tag before trying again"
done
for repo in "${repos[@]}"; do
  up="$(gh release view "$tag" --repo "$repo" --json assets --jq '.assets[] | "\(.name) \(.digest)"')" || stop "could not read the draft on $repo; $tag stays a draft on both"
  for f in "${files[@]}"; do
    grep -qxF "$(basename "$f") sha256:$(hash_of "$f")" <<<"$up" || stop "the copy of $(basename "$f") on $repo differs; $tag stays a draft on both, look at it there"
  done
done
for repo in "${repos[@]}"; do
  gh release edit "$tag" --repo "$repo" --draft=false "${how[@]}" \
    || stop "$repo still has $tag as a draft. Finish by hand: gh release edit $tag --repo $repo --draft=false ${how[*]}"
  echo "Published: https://github.com/$repo/releases/tag/$tag"
done
