#!/usr/bin/env bash
# Re-export every .blend under Art/Blender to Assets/Art/Models (headless).
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
find "$root/Art/Blender" -name '*.blend' -print0 | while IFS= read -r -d '' file; do
  blender -b "$file" --python "$root/Tools/blender/unity_fbx_export.py" -- --export </dev/null
done
