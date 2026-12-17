#!/usr/bin/env bash
# Builds the Mac, Windows and Linux players into Builds/ and zips each into Builds/release/.
# Usage: Tools/build-release.sh [version]     e.g. Tools/build-release.sh 0.2.0
# Needs the Windows and Linux (Mono) build modules for the project's Unity version, and Unity closed on this folder.
# AOV_BUILD_ONLY=mac|windows|linux builds one platform.
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
version="${1:-dev}"
editor="$(sed -n 's/^m_EditorVersion: //p' "$here/ProjectSettings/ProjectVersion.txt")"
# UNITY_EDITOR=/path/to/Unity overrides the Hub's default install path for this host.
if [ -n "${UNITY_EDITOR:-}" ]; then unity="$UNITY_EDITOR"
elif [ "$(uname)" = Darwin ]; then unity="/Applications/Unity/Hub/Editor/$editor/Unity.app/Contents/MacOS/Unity"
else unity="$HOME/Unity/Hub/Editor/$editor/Editor/Unity"; fi
[ -x "$unity" ] || { echo "No Unity $editor at $unity (set UNITY_EDITOR)"; exit 1; }
log="$here/Builds/build.log"
mkdir -p "$here/Builds/release"
"$unity" -batchmode -quit -projectPath "$here" -executeMethod AgeOfVillages.EditorTools.BuildPlayers.All -logFile "$log" \
  || { echo "Build failed; see $log"; grep -E "Release build|error CS|Error building" "$log" | tail -20; exit 1; }
grep "Release build" "$log"
cd "$here/Builds"
for p in mac windows linux; do
  [ -d "$p" ] || continue
  out="release/AgeOfVillages-$version-$p.zip"
  rm -f "$out"
  # ditto keeps the Mac app's executable bits and symlinks; zip -y does the same for the others.
  if [ "$p" = mac ] && command -v ditto >/dev/null; then ditto -c -k --keepParent "mac/AgeOfVillages.app" "$out"
  else (cd "$p" && zip -qry "../$out" . -x "*_BurstDebugInformation_DoNotShip/*" -x "*_BackUpThisFolder_ButDontShipItWithYourGame/*"); fi
  echo "$out  $(du -h "$out" | cut -f1)"
done
