Global constraints that bind every task (verbatim from the plan):
- The simulation assembly `AgeOfVillages.Sim` has `"noEngineReferences": true`. Nothing under `Assets/Game/Sim/` may use `UnityEngine` or `UnityEditor`.
- Simulation state uses `int`/`long` only. No `float`, `double`, `System.Random`, `DateTime`, `Dictionary` iteration, or LINQ ordering inside `Assets/Game/Sim/`. Randomness goes through `SimRandom`.
- 10 ticks per second. Positions are in milli-tiles (1 tile = 1000). Resources are stored in milli-units (1 food = 1000).
- The simulation changes only through `Match.Enqueue(Command)`. The view and the bot never write to `MatchState`.
- An invalid command is ignored and never throws.
- No combat unit can be selected or ordered by the player.
- Every number that affects balance comes from `Assets/Game/Data/Resources/defs.json`, not from code.
- Desktop only, mouse and keyboard.
- Do not touch `Assets/PlayerAuthentication`, `Assets/PlayerSave`, `Assets/LiveOps`, `Assets/Editor/BlenderModelImport.cs`, `Tools/`, `Art/`.
- Never hand-edit `Packages/manifest.json`, `.unity`, `.prefab` or `.asset` files.
- Every `.cs` or asset is committed with its `.meta`. `Library/`, `Temp/`, `Logs/`, `UserSettings/` are never committed.
Controller ruling (binding): MovementSystem owns ALL unit movement, including walking toward a combat target that is out of range; CombatSystem only chooses targets, attacks, fires towers and removes the dead.
