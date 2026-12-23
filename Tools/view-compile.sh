#!/usr/bin/env bash
# Offline compile check for Assets/Game/View (and Assets/Game/Sim), without starting Unity.
# Uses the installed Unity 6000.7 managed engine libraries and the project's package runtime DLLs.
# Usage: bash Tools/view-compile.sh [--exclude-campaign]
# Build output goes to Tools/ViewCompile/bin and Tools/ViewCompile/obj (outside Assets; gitignored).
set -euo pipefail
export PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$ROOT/Tools/ViewCompile/ViewCompile.csproj"
EXCLUDE_CAMPAIGN=false
for arg in "$@"; do
    case "$arg" in
        --exclude-campaign) EXCLUDE_CAMPAIGN=true ;;
        *) echo "view-compile: unknown option $arg" >&2; exit 2 ;;
    esac
done

# 1. Installed Unity engine modules (the folder holding UnityEngine.CoreModule.dll).
UNITY_MANAGED="${UNITY_MANAGED_DIR:-}"
if [ -z "$UNITY_MANAGED" ]; then
    for d in \
        "/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine" \
        "/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/Managed/UnityEngine" \
        "$HOME/Applications/Unity/Hub/Editor/6000.7.0f1/Unity.app/Contents/Resources/Scripting/Managed/UnityEngine"; do
        if [ -f "$d/UnityEngine.CoreModule.dll" ]; then UNITY_MANAGED="$d"; break; fi
    done
fi
if [ -z "$UNITY_MANAGED" ]; then
    FOUND="$(mdfind -name UnityEngine.CoreModule.dll 2>/dev/null | grep -E '/Unity\.app/Contents/(Resources/Scripting/)?Managed/UnityEngine/UnityEngine\.CoreModule\.dll$' | head -1 || true)"
    if [ -n "$FOUND" ]; then UNITY_MANAGED="$(dirname "$FOUND")"; fi
fi
if [ -z "$UNITY_MANAGED" ] || [ ! -f "$UNITY_MANAGED/UnityEngine.CoreModule.dll" ]; then
    echo "view-compile: could not find Unity engine libraries (UnityEngine.CoreModule.dll)." >&2
    echo "Set UNITY_MANAGED_DIR to the folder containing UnityEngine.CoreModule.dll and retry." >&2
    exit 1
fi

# 2. Project package runtime DLLs named by the View asmdef: Unity.InputSystem,
#    Unity.RenderPipelines.Core.Runtime, Unity.RenderPipelines.Universal.Runtime.
needs_dir() { [ -f "$1/Unity.InputSystem.dll" ] && [ -f "$1/Unity.RenderPipelines.Core.Runtime.dll" ] && [ -f "$1/Unity.RenderPipelines.Universal.Runtime.dll" ]; }
UNITY_PACKAGES="${UNITY_PACKAGE_DIR:-}"
if [ -z "$UNITY_PACKAGES" ]; then
    CANDIDATES=()
    # This worktree's Library, then the first (main) worktree's Library.
    CANDIDATES+=("$ROOT/Library/ScriptAssemblies")
    MAIN_WT="$(git -C "$ROOT" worktree list --porcelain 2>/dev/null | awk '/^worktree / && !f {sub(/^worktree /, ""); print; f=1}')"
    if [ -n "$MAIN_WT" ]; then CANDIDATES+=("$MAIN_WT/Library/ScriptAssemblies"); fi
    # Precompiled project-template caches shipped with the Unity Editor.
    while IFS= read -r d; do CANDIDATES+=("$d"); done < <(find /Applications/Unity/Hub/Editor -path "*ProjectTemplates/libcache/*/ScriptAssemblies" -type d 2>/dev/null | sort -r)
    for d in "${CANDIDATES[@]}"; do
        if [ -n "$d" ] && needs_dir "$d"; then UNITY_PACKAGES="$d"; break; fi
    done
fi
if [ -z "$UNITY_PACKAGES" ] || ! needs_dir "$UNITY_PACKAGES"; then
    echo "view-compile: could not find Unity.InputSystem.dll, Unity.RenderPipelines.Core.Runtime.dll and Unity.RenderPipelines.Universal.Runtime.dll." >&2
    echo "Set UNITY_PACKAGE_DIR to a folder containing all three and retry." >&2
    exit 1
fi

echo "view-compile: Unity engine: $UNITY_MANAGED"
echo "view-compile: Unity packages: $UNITY_PACKAGES"
if [ "$EXCLUDE_CAMPAIGN" = true ]; then
    echo "view-compile: compiling Assets/Game/Sim and Assets/Game/View without Assets/Game/View/Campaign (not the tests)"
    exec "$ROOT/Tools/heavy.py" sim dotnet build -maxcpucount:2 "$PROJ" --nologo -v minimal \
        -p:UnityManagedDir="$UNITY_MANAGED" -p:UnityPackageDir="$UNITY_PACKAGES" -p:ExcludeCampaign=true
else
    echo "view-compile: compiling Assets/Game/Sim and Assets/Game/View (not the tests)"
    exec "$ROOT/Tools/heavy.py" sim dotnet build -maxcpucount:2 "$PROJ" --nologo -v minimal \
        -p:UnityManagedDir="$UNITY_MANAGED" -p:UnityPackageDir="$UNITY_PACKAGES"
fi
