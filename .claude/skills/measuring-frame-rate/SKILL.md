---
name: measuring-frame-rate
description: Use when checking this game against its 60 fps floor, when measuring a build after art, effects, HUD or sound changed, when a perf run writes only a header or times out, or when comparing Low, Medium and High graphics
---

# Measuring frame rate

The floor is 60 frames a second, never less, and Low must be a real saving. Only a built player on a quiet machine counts; editor numbers and numbers taken while tests run are noise.

## Run

1. Build: `AOV_BUILD_ONLY=mac AOV_FRAME_TIMING=1 bash Tools/build-release.sh perf`, then copy the app out of `Builds/` so a later build cannot replace it mid-measurement.
2. Measure: `AOV_APP=<app> bash Tools/perf-run.sh <out.log> native -perfSeconds 15` and again with `-perfGraphics Low` and `-perfGraphics Medium`.
3. Read the `= title / early / late / paused` lines (fps, main thread ms, render ms, GPU ms) and the `frames p50 p99 worst over16.7` lines.

## Before trusting a number

| Check | Why |
|---|---|
| The screen is unlocked and awake | A locked screen presents no frames: the player sits on a black screen and the log has only its header |
| No other Unity or test run is alive | Under load, play dipped to 100 fps and pause to 40 to 50 with nothing wrong in the game |
| The `late` phase's tick advances between samples | A fixed tick means the match had ended: that is a drawn scene, not a simulated fight |
| `# phase` line shows the graphics level asked for | Confirms the preset was applied (render scale, cascades, shadow size) |
| The player log has no exception | A thrown error can end a phase early |

Check in the order of the table. A stuck player you started is stopped by its process id; never another program.

The floor is judged on the `late` phase of a live match: average fps at or above 60, and the count over 16.7 ms near zero. A reading equal to the display's refresh (60 or 120) is the cap, not the headroom; headroom is read from main thread and GPU ms. When `late` is a finished match, `early` and `paused` still stand; rerun `late` on a seed or bot pairing that is still fighting at that tick.

## Reporting

Give fps, main thread and GPU per level, the worst frame, and how many frames went over 16.7 ms, next to the same numbers from before the change. State the machine. An M1 Max result is not evidence for a low-end machine; say that it is unproven instead of implying it.

## When Low saves nothing

Compare main thread and GPU separately. Render scale lowers GPU only. If the main thread is the same on Low, the cost is in scripts (per-frame mesh work, particles, HUD parts): find it in the `hud parts` and `steps` lines before cutting visuals.
