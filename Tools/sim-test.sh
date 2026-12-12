#!/usr/bin/env bash
# Runs the simulation tests without Unity (about ten seconds). Needs the .NET 8 SDK.
# Usage: Tools/sim-test.sh [--filter "FullyQualifiedName~BotTests"]
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cd "$(dirname "$0")/SimTests"
exec dotnet test --nologo -v q "$@"
