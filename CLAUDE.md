# Age of Villages: project rules

Western RTS/MOBA. Unity 6000.7.0f1, URP, UI Toolkit, Input System, Force Text serialization. Desktop only.

## Core rules (owner, 25 Dec 2026; they win over everything else here)
- Never invent a mechanic. No new rule, limit, bonus, event or automatic effect goes into the game before the owner has heard the idea and said yes. Ideas are always asked first, in plain words.
- An existing mechanic the owner may not know about is told to them as soon as it is found, not quietly kept or changed.
- A match has no time limit: it ends when a Town Hall falls. If matches drag, tell the owner instead of adding a fix.

## Where things are
- `Assets/Game/Sim`: the rules. Plain C#, integers only, deterministic, 10 ticks a second, no Unity types.
- `Assets/Game/View`: draws and takes input. Never changes the match except through commands.
- `Assets/Game/Data/Resources/*.json`: every number and text that affects play. Not in code, not in ScriptableObjects.
- `docs/superpowers/GAME-PLAN.md` (the game), `CONSTRAINTS.md` (binding), `QA-PHASES.md` (how we work), `LATER.md` (parked ideas).

## How to work
- Look, plan, build, prove. For more than two files: name the files and what "done" means before editing.
- One fault or feature per task. Leave unrelated files alone.
- A bug gets a failing test first. A visual change gets a picture from the same place before and after.
- Least code that does the job: flat functions, early returns, engine methods first, no unused helpers, no layers "for later".
- UI is UI Toolkit (`.uss`, `.uxml`), paths are our own flow fields. No uGUI, no NavMesh.

## Done means
- `bash Tools/view-compile.sh`: 0 errors (10 seconds, no Unity; it does not compile the tests in `View.Tests`).
- Rules changed: `bash Tools/cloud-rules.sh <pushed branch>` (GitHub's machines), or `bash Tools/sim-test.sh --filter "..."` here.
- View changed: `bash Tools/unity-test.sh <name> "<Tests>" <seconds>`; afterwards `git checkout -- Assets/Settings ProjectSettings`.
- The pin `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` holds. Golden rows are re-recorded only on purpose, with the reason beside them.
- 60 fps in every frame on Medium (`PERF-TARGET.md`).

## Never
- Commit `Assets/Settings` or `ProjectSettings` changes a Unity run made; forget a new file's `.meta`; use bare `git stash`.
- Start heavy jobs past `Tools/heavy.py`; run them while the owner plays.
- Copy another game's art, names or creatures. Every outside asset gets its credit line in the same commit.
- Put accounts, sign-ins, secrets or personal data into the game or this public repository.
