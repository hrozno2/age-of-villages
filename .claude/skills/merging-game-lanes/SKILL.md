---
name: merging-game-lanes
description: Use when several branches or agent worktrees of this Unity game are ready to combine, when a merge conflicts in Match.cs, MatchSession.cs, MatchSetup.cs, MatchState.cs, GameDefs.cs, defs.json or HudController.cs, or when a test passes on its own branch and fails after a merge
---

# Merging game lanes

Lanes that are green alone still break together. The merge is where the game is first tested, so every merge is one step with its own result.

## The step

1. Merge ONE lane into the integration worktree. Sim lanes first, then world art and sound, then HUD, menus and cinematics last.
2. Run the gate for what the lane touched, and read the output before anything else:
   - Sim files changed: `bash Tools/sim-test.sh` (the whole suite, not a filter).
   - Any `Assets/Game/View` or asset change: Unity EditMode, then PlayMode. A compile error only shows here (`Logs/Editor.log`, search `error CS`).
3. Commit the merge only after reading a result line with numbers in it. An empty result line means the run never started.
4. Then the next lane.

## Conflicts in the shared files

Almost every conflict is "two lanes added a line at the same spot". Keep both lines. Three cases need thought:

| Case | What to do |
|---|---|
| Two lanes each added an optional constructor parameter (`MatchSession`) | One constructor with all of them; change every caller to named arguments, including `Snapshot.cs`, `SaveFile.Load` and tests |
| Two lanes wrap the same value (unit speed) | Nest them and say the order in the comment |
| A lane rewrote a file another lane edited (`MainMenu.cs`) | Take the rewrite, then re-attach the other lane's additions through the rewrite's own seams |

After resolving, ask of each new match-start value: is it in the save file and its replay? A value that reaches `MatchSetup` and not `SaveFile` is a save bug.

## Commands

- Sim: `bash Tools/sim-test.sh`. If it prints a failure count without a name, rerun with `--filter "FullyQualifiedName~<TestClass>"` or read the lines starting `Failed` in its output.
- Unity: `timeout 2400 bash <limiter> test . --mode EditMode --output <file.xml>`, then `--mode PlayMode`. The limiter is the session's `uslot.sh`; without one, the batchmode command in `docs/superpowers/WORKFLOW.md`. The result is the `<test-run ... passed= failed=>` line of the xml.
- Data or docs only (JSON under `Data/Resources`): the sim suite, since defs are loaded by its tests.

## Before blaming load

A single failure in a run is not "flaky" until its name and message are read. Timing assertions fail under load; logic assertions do not. Never make a commit that contains a failure nobody named. A named timing failure gets one rerun of that test on a quiet machine; if it passes, say so in the commit message.

Short on time: stop at the last verified merge and report which lanes are left. Two lanes merged before a failed gate: undo the later merge (`git reset --hard` to the earlier merge commit, only if nothing else was committed on top) and gate them one at a time.

## Unity runs

- One Unity process per project folder; go through the limiter script, with a time limit (`timeout 2400 ...`), so a stuck test fails the run.
- Unity dirties `Assets/Settings`, `ProjectSettings` and `docs/superpowers/mockups`: restore with `git checkout --`, never commit them, stage by path.
- The pin `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` must hold after every sim merge.
