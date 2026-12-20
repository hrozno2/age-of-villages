#!/usr/bin/env bash
# Prints a report of a match from its save (re-run through the current simulation) or its event log, without Unity.
# Usage: Tools/match-report.sh <file.sav | file.jsonl> [log.jsonl to fall back on if the save no longer fits]
# Saves and logs: ~/Library/Application Support/DefaultCompany/age of villages/{saves,logs}
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
here="$(cd "$(dirname "$0")" && pwd)"
args=()
for a in "$@"; do args+=("$(cd "$(dirname "$a")" && pwd)/$(basename "$a")"); done
"$here/heavy.py" sim dotnet build -maxcpucount:2 "$here/MatchReport" -c Release -v q --nologo -clp:ErrorsOnly >/dev/null
exec "$here/heavy.py" sim dotnet "$here/MatchReport/bin/Release/net8.0/MatchReport.dll" "$(cd "$here/.." && pwd)" "${args[@]}"
