## Core rules of the game (owner, 25 Dec 2026; above all others)

- Never invent a mechanic. No new rule, limit, bonus, event or automatic effect goes into the game before the owner has heard the idea and said yes. Ideas are always asked first, in plain words.
- An existing mechanic the owner may not know about is told to them as soon as it is found, not quietly kept or changed.
- A match has no time limit: it ends when a Town Hall falls. If matches drag, tell the owner instead of adding a fix.

Global constraints that bind every task (verbatim from the plan):
- The simulation assembly `AgeOfVillages.Sim` has `"noEngineReferences": true`. Nothing under `Assets/Game/Sim/` may use `UnityEngine` or `UnityEditor`.
- Simulation state uses `int`/`long` only. No `float`, `double`, `System.Random`, `DateTime`, `Dictionary` iteration, or LINQ ordering inside `Assets/Game/Sim/`. Randomness goes through `SimRandom`.
- 10 ticks per second. Positions are in milli-tiles (1 tile = 1000). Resources are stored in milli-units (1 food = 1000).
- The simulation changes only through `Match.Enqueue(Command)`. The view and the bot never write to `MatchState`.
- An invalid command is ignored and never throws.
- No combat unit can be selected or ordered by the player.
- Every number that affects balance comes from `Assets/Game/Data/Resources/defs.json`, not from code.
- Desktop only, mouse and keyboard.
- No accounts, sign-in or online services: the project template's sign-in, cloud save and online switch are removed (owner, 21 Dec 2026). The one thing a released game fetches by itself is the public update page on GitHub. Do not add another without the owner's yes.
- Do not touch `Assets/Editor/BlenderModelImport.cs`, `Tools/`, `Art/`.
- Never hand-edit `Packages/manifest.json`, `.unity`, `.prefab` or `.asset` files.
- Every `.cs` or asset is committed with its `.meta`. `Library/`, `Temp/`, `Logs/`, `UserSettings/` are never committed.
Controller ruling (binding): MovementSystem owns ALL unit movement, including walking toward a combat target that is out of range; CombatSystem only chooses targets, attacks, fires towers and removes the dead.

## Stream ownership

Three streams build in parallel; each has its own system, already wired into the tick, the command switch, the checksum, the defs and the HUD (`LaneSystem`, `TeamSystem`, `TechSystem`; `defs.json` blocks `lane`, `team`, `tech`; `IHudPart` lines in `HudController.CreateParts`).

- Stream A (map and lanes) owns `Sim/Lanes/`, `Sim/Map/`, `LaneShield.cs`, and creep routing in `WaveSystem`, `MovementSystem` and `FlowField`.
- Stream B (hero team) owns `Sim/Team/` and `Sim/Hero/`.
- Stream C (town tech) owns `Sim/Tech/`, `Board.cs`, unit stats at spawn in `WaveSystem`, and `Sim/Town/`.
- Shared files (`Match.cs`, `MatchState.cs`, `defs.json`, `HudController.cs`, `MatchSceneBuilder`, `PlaceholderModels.*`) take additions only at the marked places; a stream that needs more says so in its report.
- `XSystem.Validate` errors must start with `lane.`, `team.` or `tech.`.

## Assets from outside

Every asset from outside (model, texture, sound, font) gets a line in `Assets/Game/View/Menu/Resources/Credits/credits.md`
in the same commit: name, author, licence, link. Only CC0 or CC BY, or a licence that allows use in a sold game. Keep
`ai-use.md` beside it true: when AI is used in a new way, say so there.
- Write the least code that does the job: no speculative layers, no unused helpers, no wordy comments; early returns and built-in engine methods before own boilerplate (owner, 21 Dec 2026).
