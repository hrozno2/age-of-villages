#!/usr/bin/env bash
# Measures a built Mac player with its -perfLog mode (Assets/Game/View/PerfLog.cs) and samples, once a second, the
# process's CPU use (ps) and the GPU's busy percentage (ioreg, the whole machine's GPU) into <out>.ext.
# Usage: Tools/perf-run.sh <out.log> [window|native] [extra player args...]
#   window: 1366x768 windowed (default); native: fullscreen at the display's native resolution.
# Build first: AOV_BUILD_ONLY=mac AOV_FRAME_TIMING=1 Tools/build-release.sh perf   (AOV_DEV_BUILD=1 for a development build)
set -euo pipefail
here="$(cd "$(dirname "$0")/.." && pwd)"
out="$1"; mode="${2:-window}"; shift || true; shift || true
app="${AOV_APP:-$here/Builds/mac/Age of Villages.app}"
bin="$app/Contents/MacOS/$(defaults read "$app/Contents/Info" CFBundleExecutable)"
mkdir -p "$(dirname "$out")"
# Another copy of the game or a Unity batch process skews every number: wait until none runs.
others() { pgrep -ifl "MacOS/age of villages|MacOS/Unity -" || true; }
while [ -n "$(others)" ]; do echo "waiting for: $(others | cut -c1-120 | tr '\n' ';')"; sleep 25; done
if [ "$mode" = native ]; then
  size=(-screen-fullscreen 1 -screen-width "${AOV_NATIVE_W:-3456}" -screen-height "${AOV_NATIVE_H:-2234}")
else
  size=(-screen-fullscreen 0 -screen-width "${AOV_WIN_W:-1366}" -screen-height "${AOV_WIN_H:-768}")
fi
# open(1) brings the window forward (a player behind other windows can stall waiting for vsync).
open -n "$app" --args "${size[@]}" -perfLog "$out" -logFile "${out%.log}.player.log" "$@"
pid=""
for i in $(seq 1 40); do pid="$(pgrep -f "$bin.*-perfLog $out" | head -1)"; [ -n "$pid" ] && break; sleep 0.5; done
[ -n "$pid" ] || { echo "player did not start"; exit 1; }
echo "start others: [$(others | tr '\n' ';')]" > "${out%.log}.ext"
started=$(date +%s)
while kill -0 "$pid" 2>/dev/null; do
  if [ $(( $(date +%s) - started )) -gt "${AOV_PERF_MAX_SECONDS:-400}" ]; then echo "timed out" >> "${out%.log}.ext"; kill "$pid"; break; fi
  cpu="$(ps -o %cpu= -p "$pid" 2>/dev/null | tr -d ' ' || true)"
  gpu="$(ioreg -r -d 1 -w 0 -c IOAccelerator | sed -n 's/.*"Device Utilization %"=\([0-9]*\).*/\1/p' | head -1)"
  echo "$(date +%s) cpu $cpu gpu $gpu" >> "${out%.log}.ext"
  sleep 1
done
echo "end others: [$(others | tr '\n' ';')]" >> "${out%.log}.ext"
grep -E "^(#|=)" "$out" || true
if grep -q "^timed out" "${out%.log}.ext" || ! grep -q "^=" "$out"; then echo "FAILED: the run did not finish"; exit 1; fi
