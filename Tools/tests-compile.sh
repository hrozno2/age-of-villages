#!/usr/bin/env bash
# Compiles the game and all its tests as separate assemblies, as Unity does, without starting Unity. Run it after a merge:
# view-compile.sh leaves the tests out, and the rules tests' own project lets them use what Unity does not.
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
cd "$(dirname "$0")/.."
main="$(git worktree list --porcelain | sed -n '1s/^worktree //p')"
nunit="$(ls -d "$main"/Library/PackageCache/com.unity.ext.nunit@*/net472/unity-custom/nunit.framework.dll | head -1)"
managed="/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine"
for tests in SimTests/AgeOfVillages.Sim.Tests ViewTests/AgeOfVillages.View.Tests; do
    Tools/heavy.py sim dotnet build -maxcpucount:2 "Tools/TestsCompile/$tests.csproj" --nologo -v minimal \
        -p:UnityManagedDir="$managed" -p:UnityPackageDir="$main/Library/ScriptAssemblies" -p:Nunit="$nunit"
done
