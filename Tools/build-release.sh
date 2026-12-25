#!/usr/bin/env bash
# Builds the Mac, Windows and Linux players into Builds/ and zips each into Builds/release/.
# Usage: Tools/build-release.sh [version]     e.g. Tools/build-release.sh 0.3.0
# With a plain X.Y.Z the built game carries that version and updates itself from the public page; any other name
# ("dev", "perf") keeps the project's version and never does. The project's settings are the same afterwards.
# Needs the Windows and Linux (Mono) build modules for the project's Unity version, and Unity closed on this folder.
# AOV_BUILD_ONLY=mac|windows|linux builds one platform.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
version="${1:-dev}"
case "$version" in ""|*[!A-Za-z0-9.-]*) echo "not a usable version name: $version"; exit 2 ;; esac
release=""
if [[ "$version" =~ ^[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}$ ]]; then release="$version"; fi
editor="$(sed -n 's/^m_EditorVersion: //p' "$here/ProjectSettings/ProjectVersion.txt")"
unity="/Applications/Unity/Hub/Editor/$editor/Unity.app/Contents/MacOS/Unity"
log="$here/Builds/build.log"
mkdir -p "$here/Builds/release"
commit="$(git -C "$here" rev-parse HEAD)"
[ -z "$(git -C "$here" status --porcelain)" ] || commit="$commit with uncommitted changes"
# The build sets the version and puts it back itself; this also covers a build that is cut off.
settings="$here/ProjectSettings/ProjectSettings.asset"
# A project linked to Unity Cloud makes games that report to Unity. "Link project" in the editor would write the id back.
if grep -qE '^  cloudProjectId: *[^ ]' "$settings"; then echo "ProjectSettings has a cloudProjectId: this project must not be linked to Unity"; exit 1; fi
keep="$(mktemp)"
cp "$settings" "$keep"
trap 'cp "$keep" "$settings"; rm -f "$keep"' EXIT
[ "${AOV_BUILD_ONLY:-windows}" != windows ] || rm -f "$here/Builds/windows/AgeOfVillages.exe" # Unity's own again, for windows-details.py
AOV_VERSION="$release" "$here/Tools/heavy.py" unity "$unity" -job-worker-count 6 -batchmode -quit -projectPath "$here" \
  -executeMethod AgeOfVillages.EditorTools.BuildPlayers.All -logFile "$log" \
  || { echo "Build failed; see $log"; grep -E "Release build|error CS|Error building" "$log" | tail -20; exit 1; }
grep "Release build" "$log"
cd "$here/Builds"
for p in ${AOV_BUILD_ONLY:-mac windows linux}; do
  [ -d "$p" ] || { echo "no $p build"; exit 1; }
  if [ "$p" = mac ]; then
    app="mac/Age of Villages.app"; data="$app/Contents/Resources/Data"
    # Every program and library in it runs on both kinds of Mac.
    find "$app" -type f | while IFS= read -r f; do archs="$(lipo -archs "$f" 2>/dev/null)" || continue; [ "$archs" = "x86_64 arm64" ] || { echo "mac: only for $archs: $f"; exit 1; }; done
  else data="$p/AgeOfVillages_Data"; fi
  if [ "$p" = windows ]; then "$here/Tools/windows-details.py" windows/AgeOfVillages.exe "Age of Villages" "${release:-0.0.0}"; fi
  stamp="$data/StreamingAssets/release.txt"
  if [ -n "$release" ]; then
    # What the game calls itself must be the version asked for, or it would offer itself the same update for ever.
    [ "$(cat "$stamp" 2>/dev/null)" = "Age of Villages $release" ] || { echo "$p: the stamp is not $release"; exit 1; }
    LC_ALL=C grep -qaF "$release" "$data/globalgamemanagers" || { echo "$p: the game's own version is not $release"; exit 1; }
    if [ "$p" = mac ]; then
      [ "$(plutil -extract CFBundleShortVersionString raw "$app/Contents/Info.plist")" = "$release" ] || { echo "mac: Info.plist is not $release"; exit 1; }
      codesign --verify --deep "$app" || { echo "mac: the app's signature is broken"; exit 1; }
    else
      # What belongs beside the program: the updater only swaps a folder that holds nothing else (GameFolder.cs).
      ls -A "$p" | grep -v -e _DoNotShip -e _ButDontShipItWithYourGame > "$data/StreamingAssets/files.txt"
    fi
  elif [ -e "$stamp" ]; then echo "$p: an unnumbered build has a release stamp"; exit 1; fi
  out="release/AgeOfVillages-$version-$p.zip"
  rm -f "$out"
  # ditto keeps the Mac app's executable bits and symlinks; zip -y does the same for the others.
  if [ "$p" = mac ]; then ditto -c -k --keepParent "$app" "$out"
  else (cd "$p" && zip -qry "../$out" . -x "*_BurstDebugInformation_DoNotShip/*" -x "*_BackUpThisFolder_ButDontShipItWithYourGame/*"); fi
  echo "$commit" > "$out.commit"  # for Tools/publish-playtest.sh
  echo "$out  $(du -h "$out" | cut -f1)"
done
