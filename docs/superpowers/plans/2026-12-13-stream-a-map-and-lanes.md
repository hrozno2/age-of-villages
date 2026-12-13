# Stream A: Map and Lanes Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Finish the Badlands map (arroyo, wooded wedges), make every creep walk and fight its own lane, make the lane shield per lane, add the High noon and Sundown ending rules, show it all at 128 × 128, and prove that bot matches on Badlands end.

**Architecture:** Terrain stays in `MapGenerator`. Creeps on a map with lanes follow a new kind of flow field, one per (player, lane), that leads to `Lanes.NextEnemyStructure` and costs more off that lane's corridor (a band round its waypoints), so they keep to their lane and come back to it after a chase. `LaneShield` gets a per-lane rule used only when the map has lanes. High noon and Sundown are pure functions of `s.Tick` and the `lane` rules, with one bool of state (`LaneState.Sundown`). They are read through two marked calls in `CombatSystem` and one in `VictorySystem`, and they apply only on maps with lanes, so `OneLane` and `ThreeLanes` do not move.

**Tech Stack:** Unity 6000.7.0f1, plain C# simulation in `Assets/Game/Sim` (no Unity types), NUnit tests in `Assets/Game/Sim.Tests` run by `bash Tools/sim-test.sh`, UI Toolkit view in `Assets/Game/View`, PlayMode tests in `Assets/Game/View.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-13-builder-behind-the-team-master-design.md` (§4, §6 first bullet, §17). Contracts: `docs/superpowers/plans/2026-12-13-round0-shared-shapes.md` (planned as if all four of its tasks are done).

## Global Constraints

Copied from `docs/superpowers/CONSTRAINTS.md`:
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
- Controller ruling (binding): MovementSystem owns ALL unit movement, including walking toward a combat target that is out of range; CombatSystem only chooses targets, attacks, fires towers and removes the dead.

Plus, for this stream:
- Commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Never `git add -A`; add files by name.
- Do not commit `Assets/Settings/*RPAsset.asset` or anything under `Assets/Game/View/Art/Generated/`.
- New `.cs` files get their `.meta` from a Unity run (`unity test . --mode EditMode --output ~/.cache/age-of-villages/a-editmode.xml`), never by hand. Only one Unity process may run per project folder; this stream's worktree has its own.
- Existing tests on `OneLane` and `ThreeLanes` keep passing, and the recorded bot results in `docs/superpowers/STATUS.md` do not move: lane routing, the per-lane shield, High noon and Sundown all apply only when `s.Map.Lanes.Length > 0`.
- `MatchRunner.Layout` stays `OneLane`. Badlands becomes the default at integration, not here.
- Not in this stream: neutral camps, the Thunderbird, resource points, barracks, hero behaviour, unit stats other than the High noon multiplier.

## Shared-file edits

| File | Exactly what this stream adds |
|---|---|
| `Assets/Game/Data/Resources/defs.json` | Fills the existing `"lane": {}` block with seven numbers (Task 2 adds two, Task 4 adds five). Nothing else. |
| `Assets/Game/Sim/War/CombatSystem.cs` | (1) The line that applies shielded damage calls `LaneShield.ShieldedDamage(s, d, damage)` (the method gains `s`). (2) In `UnitTurn`, right before the damage is queued, one line `int damage = LaneSystem.CreepDamage(s, d, u, u.Damage); // Stream A: High noon`; the three places below it that queue `u.Damage` (unit, building, splash) queue `damage`. Stream B's bond call goes at the same spot; the merger chains them (B's percent applies to A's result or the reverse; either is fine, they multiply). |
| `Assets/Game/Sim/War/WaveSystem.cs` | `FreeTileNear` gains an `int lane` parameter and gets its field from `LaneRoutes.Field(s, d, player, lane, targetId)` in place of `FlowField.Get`; `SpawnWave` passes `Lanes.OfSlot(d, s.Map, slot)`. Unit stats at spawn (stream C) are not touched. |
| `Assets/Game/View/UI/HudController.cs` | One entry, `new EndingClock()`, in the `IHudPart[] parts` array at the "stream A adds its parts here" line. |
| `Assets/Game/View/UI/EndScreen.cs` | In `ShowEnd`, the subtitle reads `s.Lane.Sundown` first and shows the Sundown wording (Task 6). Three lines. |
| `Assets/Game/Sim.Tests/StreamSeamTests.cs` (round 0) | `DefsWithoutTheNewBlocksStillLoad` keeps "loads with non-null empty rules" but no longer expects an empty `lane` block to validate: it asserts that every validation error that appears starts with `"lane."`, `"team."` or `"tech."`. Streams B and C will meet the same test; the merger keeps this wording. |

Not touched: `Match.cs`, `MatchState.cs`, `Commands.cs`, `GameDefs.cs` (`LaneRules` and `LaneState` live in `LaneSystem.cs` per round 0), `MatchSceneBuilder`, `PlaceholderModels.*`, `BotController.cs`. No new commands. No new fields on `Unit`, `Building` or `HeroState`.

Stream A's own files: `Sim/Lanes/*` (`LaneSystem.cs` from round 0, new `LaneCorridor.cs`, `LaneRoutes.cs`), `Sim/Map/MapDef.cs`, `Sim/Map/MapGenerator.cs`, `Sim/War/LaneShield.cs`, `Sim/War/FlowField.cs`, `Sim/War/MovementSystem.cs` (the non-hero path only), `Sim/War/VictorySystem.cs`, `View/World/MapView.cs`, `View/UI/Minimap.cs`, `View/RtsCamera.cs`, new `View/UI/EndingClock.cs`.

## The `lane` rules block (starting values)

```json
"lane": {
  "corridorHalfWidth": 5,
  "offLanePathFactor": 4,
  "highNoonStartTicks": 12000,
  "highNoonStepTicks": 600,
  "highNoonShieldStepPercent": 10,
  "highNoonCreepDamageStepPercent": 10,
  "sundownTicks": 24000
}
```
- Corridor: a tile is in lane L's corridor when it lies within `corridorHalfWidth` tiles of L's waypoint polyline. A lane field charges terrain cost × `offLanePathFactor` outside it.
- High noon: minute 20 (tick 12000) is step 1, each further 600 ticks one more step. The effective shielded-damage percent is `rules.shieldedDamagePercent + steps × 10`, capped at 100 (25 → 35 at minute 20; no shield left from minute 27). Creep damage is `× (100 + steps × 10) / 100` (+10% at minute 20, +200% in the last minute before Sundown). Heroes are not scaled.
- Sundown: minute 40 (tick 24000).

Map shape numbers (arroyo width, forest share, shoulders) stay constants in `MapGenerator`, like the one-lane map's `OffLanePercent`; they are layout, not balance.

## Review Focus

1. **A creep pulled off its lane by a chase** (it followed a hero into a wedge, nearer another lane) must walk back to its own lane, not join the nearer one. Test in Task 2: `AStrayCreepReturnsToItsOwnLane`.
2. **The town's own buildings across a lane's exit** must not strand that lane's creeps. They detour off-corridor, and spawning still finds a tile that reaches the lane. Test in Task 2: `OwnBuildingsAcrossALaneStillLeaveARoute`.
3. **A tower falling while creeps are mid-lane:** the lane's creeps go on to the next structure that same tick, without waiting for another occupancy change. Test in Task 2: `LaneFieldMovesOnWhenItsTowerFalls`.
4. **A hall falling on the Sundown tick:** the normal rule wins and it is not a Sundown result. Test in Task 4: `AHallFallingOnTheSundownTickIsAnOrdinaryWin`.
5. **The old maps drifting:** High noon, Sundown, lane routing and the per-lane shield must not reach `OneLane` or `ThreeLanes`. Tests in Task 4 (`EndingRulesSkipMapsWithoutLanes`) and Task 5 (the existing `ATeamOfOneOnThreeLanesStillEndsAt9637` and every existing `BotTests` case keep passing unchanged).

---

### Task 1: Badlands terrain, finished

**Files:**
- Modify: `Assets/Game/Sim/Map/MapDef.cs`, `Assets/Game/Sim/Map/MapGenerator.cs`
- Test: `Assets/Game/Sim.Tests/BadlandsTerrainTests.cs` (new)

**Interfaces:**
- Consumes (round 0): `MapLayout.Badlands`, `MapDef.Lanes`, `LaneTowerSite.Lane`, `MapGenerator.BadlandsSize`, `MapGenerator.Create(MapLayout, int)`.
- Produces:
  - `MapDef.Arroyo` (`TilePos[]`, never null): the arroyo's centre line, `{ (8,119), (119,8) }` on Badlands; empty on `OneLane` and `ThreeLanes`.
  - Badlands tiles: the arroyo band is `Terrain.Dirt`; the wedges are partly `Terrain.Forest`; lanes, zones and tower sites are as round 0 left them.

**The terrain (decorate the first half, `y < 64`, then the existing `Mirror` step makes the second half):**
- **Arroyo:** tiles with `|x + y − 127| ≤ 3` and `8 ≤ x ≤ 119` are `Dirt`. The band maps onto itself under the point mirror. It crosses the north trail at its corner (12,115), the main street at the centre (63,64)/(64,63), and the south trail at (115,12): each lane's middle by walking distance.
- **Wedge forest:** a tile outside the build zone (the existing `InZone`), more than 4 tiles from every lane centre line (the `OnBadlandsLane` test with half-width 4), with `|x + y − 127| > 5`, and not on or next to a lane tower footprint (the footprint grown by one tile), is `Forest` when `rng.Next(100) < 55` (`WedgeForestPercent = 55`), else `Grass`. `rng` is `new SimRandom((uint)seed)` over the first half in row-major order, as on the other layouts. So the map now varies with the seed outside the zones.
- The zones, the lanes' dirt, the halls and the twelve tower sites do not change.

- [ ] **Step 1: Write the failing tests** in `BadlandsTerrainTests.cs`:
  - `ArroyoCrossesEveryLaneAtItsMiddle`: `Create(Badlands, 1).Arroyo` equals `{ (8,119), (119,8) }`; for every `x` in 8..119, `At(x, 127 − x) == Dirt`; `At(12,115)`, `At(63,64)`, `At(64,63)` and `At(115,12)` are `Dirt`.
  - `OldLayoutsHaveNoArroyo`: `Arroyo.Length == 0` on `OneLane` and `ThreeLanes`.
  - `EveryWedgeIsWooded`: tiles are sorted into wedges by the sign of `x − y` and of `x + y − 127` (tiles on a lane's dirt or the arroyo are skipped). Each of the four wedges has at least 500 `Forest` tiles. The two wedges of each mirrored pair have equal counts.
  - `TheMapIsPointSymmetricOnEverySeed`: for seeds 1, 2 and 3, every tile satisfies `At(x, y) == At(127 − x, 127 − y)`.
  - `TheSeedVariesTheWedgesOnly`: seeds 1 and 2 differ in at least one tile. Every tile inside either build zone (within `ZoneRadius + 1` of a hall's centre tile) is equal across the two seeds.
  - `TheZonesKeepTheirAuthoredGround`: within player 0's zone there are exactly 32 `Forest`, 20 `Fertile` and 8 `GoldVein` tiles (the authored strip, patch and veins), so town tuning carries over.
  - `LanesAndTowerSitesStayClear`: no `Forest` tile lies within 2 tiles of any lane's centre line, and none on a tower footprint or the ring of tiles round it.
  - The round 0 tests in `BadlandsMapTests.cs` keep passing unchanged.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter BadlandsTerrainTests`. Expected: it does not compile, because `MapDef.Arroyo` is not defined.
- [ ] **Step 3: Implement** `MapDef.Arroyo` (set to `new TilePos[0]` in `CreateOneLane` and `CreateThreeLanes`). Then, in `CreateBadlands(seed)`, the arroyo band and the wedge forest in the first-half loop, before `AuthorZone` and `Mirror`. Add the private helpers `OnArroyo(x, y, int band)` and `NearTowerSite(x, y)`, and give `OnBadlandsLane` a half-width parameter.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, the same 3 ignored as before.
- [ ] **Step 5: Commit** `BadlandsTerrainTests.cs`, `MapDef.cs`, `MapGenerator.cs`: `Finish the Badlands terrain: the arroyo and wooded wedges`.

---

### Task 2: Creeps walk and fight their own lane

**Files:**
- Create: `Assets/Game/Sim/Lanes/LaneCorridor.cs`, `Assets/Game/Sim/Lanes/LaneRoutes.cs`
- Modify: `Assets/Game/Sim/Lanes/LaneSystem.cs` (rules fields, `Validate`), `Assets/Game/Sim/War/FlowField.cs`, `Assets/Game/Sim/War/MovementSystem.cs`, `Assets/Game/Sim/War/WaveSystem.cs` (shared, see the table), `Assets/Game/Data/Resources/defs.json` (shared: `corridorHalfWidth`, `offLanePathFactor`), `Assets/Game/Sim.Tests/StreamSeamTests.cs` (shared, see the table)
- Test: `Assets/Game/Sim.Tests/LaneRouteTests.cs` (new), `Assets/Game/Sim.Tests/LaneRulesTests.cs` (new)

**Interfaces:**
- Consumes (round 0): `Unit.Lane`, `Building.Lane`, `Lanes.OfSlot(GameDefs, MapDef, int)`, `Lanes.NextEnemyStructure(MatchState, GameDefs, int owner, int lane)`, `LaneRules`, `LaneSystem.Validate(GameDefs, List<string>)`.
- Produces:
  - `LaneRules.corridorHalfWidth`, `LaneRules.offLanePathFactor` (`int`).
  - `public static class LaneCorridor`:
    - `public static bool Contains(MapDef map, int lane, int x, int y, int halfWidth)`: true when tile (x, y) lies within `halfWidth` tiles of any segment of `map.Lanes[lane].Waypoints`. False for a lane out of range.
    - `internal static bool[] Mask(MatchState s, GameDefs d, int lane)`: row-major, cached on `FlowFieldCache` (static map data, left out of the checksum).
  - `public static class LaneRoutes`:
    - `public static bool Active(MatchState s)`: `s.Map.Lanes.Length > 0`.
    - `public static FlowField Field(MatchState s, GameDefs d, int player, int lane, int targetId)`: on a map with lanes and `targetId != Targets.Home(s)`, `FlowField.GetLane(s, d, player, lane)`; otherwise `FlowField.Get(s, d, player, targetId)`.
  - `public static FlowField FlowField.GetLane(MatchState s, GameDefs d, int player, int lane)`: the field to `Lanes.NextEnemyStructure(s, d, player, lane)`. Its goal is that structure's centre tile, `(Origin.X + width / 2, Origin.Y + height / 2)`. It is null for an unknown player, a lane outside `0..Lanes.Length − 1`, or no structure. It is cached per (player, lane) in `FlowFieldCache.LaneFields`, and rebuilt when `Occupancy.Version` changes or when the goal structure's id differs from the one it was built for. Enter costs: terrain cost (1 open, 2 forest) × `offLanePathFactor` outside the lane's corridor, × 1 inside it. Buildings work as in every other field (own buildings impassable, enemy ones `enemyBuildingPathCost`, the goal always enterable).

**Segment distance, integers only:** with `a`, `b` the segment ends and `p` the tile, `L2 = |b − a|²` and `t = (p − a)·(b − a)`. If `t ≤ 0` compare `|p − a|²`; if `t ≥ L2` compare `|p − b|²`; otherwise compare `cross(b − a, p − a)²` with `halfWidth² × L2`. All in `long`.

**Routing rules (only for units with `IsHero == false`; the hero path is stream B's):**
- `MovementSystem.Move` gets its field from `LaneRoutes.Field(s, d, u.Owner, u.Lane, targetId)` in place of `FlowField.Get(s, d, u.Owner, targetId)`. `BlockerAhead` takes that same field (signature `BlockerAhead(MatchState s, Unit u, FlowField field)`). The defending branch, the guard fields, the chase rule and the capture-point hold do not change.
- `WaveSystem.FreeTileNear` checks reachability with `LaneRoutes.Field(s, d, player, lane, targetId)` for the slot's lane.
- On Badlands the player's `TargetId` is only ever `EnemyTown` (= 0, Push) or `Home` (= 1, Defend), because `Points` is empty. Push means "every creep walks its own lane". Combat targeting (anything in aggro range, the Blocker, then a nearby tower or the hall) is unchanged.

**Validation (`LaneSystem.Validate`):** `"lane.corridorHalfWidth must be at least 3 (the lane's dirt is 2 tiles either side)"` when below 3, and `"lane.offLanePathFactor must be at least 1"` when below 1. Every lane error message starts with `"lane."`.

- [ ] **Step 1: Write the failing tests.** In `LaneRouteTests.cs`, all on Badlands, seed 1, `TestWorld.NoHeroes`, Push unless stated:
  - `EveryLaneTowerIsInsideItsLanesCorridor`: for every lane tower building, every tile of its footprint satisfies `LaneCorridor.Contains(map, b.Lane, x, y, 5)`.
  - `CorridorsMirror`: `Contains(map, L, x, y, 5) == Contains(map, 2 − L, 127 − x, 127 − y, 5)` for every tile and lane.
  - `LaneFieldLeadsToTheLanesNextStructure`: for each owner and lane, `GetLane(...).Goal` is the centre tile of `Lanes.NextEnemyStructure(...)` (the enemy outer tower of that lane).
  - `FromEverySpawnTheRouteKeepsToItsLane`: for each of the 18 slots of player 0, start at `WaveSystem.SpawnTile(s, d, 0, slot)` and follow `GetLane(s, d, 0, Lanes.OfSlot(d, map, slot)).Next` until it stops. It stops on the field's `Goal`, after no more than 400 steps. At most 10 of the tiles it passes lie outside that lane's corridor (5 as the corridor). The same holds for player 1.
  - `LaneFieldMovesOnWhenItsTowerFalls`: set player 1's lane 2 outer tower `Hp = 0` and tick once. `GetLane(s, d, 0, 2).Goal` is now the lane 2 inner tower's centre tile. Lanes 0 and 1 keep their outer-tower goals. With the inner tower gone too, the goal is hall 1's centre tile.
  - `ACreepWalksItsOwnLane`: spawn a `rider` for player 0 at its column-0 spawn tile with `Lane = 0`, and one each at the column-2 tile with `Lane = 1` and the column-4 tile with `Lane = 2`. Run 300 ticks. Each stands inside its own lane's corridor and not inside either other lane's (lane 0 further north than at the start, lane 2 further east, lane 1 on the diagonal).
  - `ACreepFightsItsLanesOuterTowerFirst`: a `deputy` of player 0 with `Lane = 2`, at its spawn tile. Run up to 3000 ticks, recording the first `TargetEntityId` that names a building. It is player 1's lane 2 outer tower.
  - `AStrayCreepReturnsToItsOwnLane`: a `rider` of player 0 with `Lane = 0`, placed at (30,48), in the wedge between lanes 0 and 1, outside both corridors and nearer the main street than the north trail. After 400 ticks it stands inside lane 0's corridor.
  - `OwnBuildingsAcrossALaneStillLeaveARoute`: player 0 gets completed houses (`TestWorld.CompleteBuilding`) on every free 2-wide spot along y = 22..23, x = 8..17, inside the zone. From the column-0 spawn tile, `GetLane(s, d, 0, 0).Cost` is not `Unreachable`, and following `Next` still ends on the goal.
  - `DefendStillRecallsEveryCreepHome`: one `rider` per lane, run 400 ticks on Push, then `SetTarget { TargetId = Targets.Home(s) }`. After 900 more ticks every one is inside player 0's build zone (`Defence.InZone`).
  - `WavesSpawnOnTilesThatReachTheirLane`: give player 0 a Sheriff's Office and resources, put deputies in a slot of each column pair, and run until the wave spawns. Each spawned unit's tile has a finite `GetLane(s, d, 0, u.Lane).Cost`.
  - `OldLayoutsStillMarchByTarget`: on `OneLane`, `LaneRoutes.Active` is false and `LaneRoutes.Field(s, d, 0, 0, Targets.EnemyTown(s))` is the same object as `FlowField.Get(s, d, 0, Targets.EnemyTown(s))`. `GetLane` returns null.
  
  In `LaneRulesTests.cs`:
  - `ShippedLaneRulesValidate`: `DefIndex.Validate(TestWorld.LoadDefs())` is empty.
  - `ANarrowCorridorIsRefused`: `corridorHalfWidth = 2` gives exactly one error, starting `"lane.corridorHalfWidth"`.
  - `AnOffLaneFactorBelowOneIsRefused`: `offLanePathFactor = 0` gives one error, starting `"lane.offLanePathFactor"`.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter "FullyQualifiedName~LaneRouteTests|FullyQualifiedName~LaneRulesTests"`. Expected: it does not compile (`LaneCorridor`, `LaneRoutes` and `GetLane` are not defined).
- [ ] **Step 3: Implement.** Add the two rules fields and their validation, then the two numbers to `defs.json`. Write `LaneCorridor`, `LaneRoutes`, and `FlowField.GetLane`: a `lane` constructor parameter (−1 for the other kinds), a `goalBuildingId` field, and `FlowFieldCache.LaneFields` and `Corridors` sized `players × Lanes.Count(map)`. Move `MovementSystem` and `WaveSystem` onto `LaneRoutes.Field`. Amend `StreamSeamTests.DefsWithoutTheNewBlocksStillLoad` as in the shared-file table.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored. `MovementTests`, `WaveTests`, `DefendTests` and `LaneTowerTests` are unchanged and green.
- [ ] **Step 5: Commit** the new files, `LaneSystem.cs`, `FlowField.cs`, `MovementSystem.cs`, `WaveSystem.cs`, `defs.json` and `StreamSeamTests.cs`: `Creeps walk and fight their own lane on Badlands`.

---

### Task 3: The shield, per lane

**Files:**
- Modify: `Assets/Game/Sim/War/LaneShield.cs`
- Test: `Assets/Game/Sim.Tests/LaneShieldTests.cs` (new)

**Interfaces:**
- Consumes: `Building.Lane` (round 0), `LaneRoutes.Active` (Task 2).
- Produces: `LaneShield.Shielded(MatchState s, GameDefs d, Building b)`, with the same signature and a new rule on maps with lanes:
  - tier 1 (outer tower): never shielded;
  - tier 2 (inner tower): shielded while a standing (`Hp > 0`) tier 1 tower of the same owner **with the same `Lane`** exists;
  - tier 3 (the hall): shielded while, for **every** lane `0..Lanes.Length − 1`, a standing tier 2 tower of the same owner in that lane exists. So it opens when any one inner tower falls, whatever the outers are doing.
  - On maps without lanes the current rule stays word for word (any own standing structure of a lower non-zero tier shields it).

- [ ] **Step 1: Write the failing tests** in `LaneShieldTests.cs`. They are on Badlands, set `Hp = 0` and tick once to remove a tower, and use a local helper `Building Tower(Match m, int owner, int lane, int tier)`:
  - `EachInnerIsShieldedByItsOwnOuterOnly`: with all towers standing, the three inner towers of player 1 are shielded. With lane 0's outer gone, lane 0's inner is not shielded, and lanes 1 and 2 still are.
  - `OuterTowersAreNeverShielded`: all six outer towers report false.
  - `TheHallIsShieldedWhileAllThreeInnersStand`: the hall is shielded at the start. It is still shielded with all three outers gone. With lane 1's inner gone (outers standing), it is not.
  - `ShieldedDamageLandsPerLane`: a `deputy` of player 0 with `Damage = 100`, next to player 1's lane 0 inner tower, which is its Blocker, with lane 0's outer gone. One hit takes exactly 100 hp (no shield). The same hit on lane 1's inner tower (its outer standing) takes `100 × 25 / 100 = 25`. The tick is before High noon.
  - The existing `LaneTowerTests` (`InnerTowerTakesAQuarterWhileOuterStands`, `HallIsShieldedWhileEitherTowerStands`, `ThreeLaneHallIsNeverShielded`, `ShieldedIsFalseForOrdinaryBuildings`) stay unchanged and green.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter LaneShieldTests`. Expected: `EachInnerIsShieldedByItsOwnOuterOnly` and `TheHallIsShieldedWhileAllThreeInnersStand` fail (the one-ladder rule shields every inner while any outer stands).
- [ ] **Step 3: Implement** the lane branch in `LaneShield.Shielded`, keyed by `Building.Lane`. Update the class summary.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored.
- [ ] **Step 5: Commit** `LaneShield.cs`, `LaneShieldTests.cs`: `Shield lane towers per lane on Badlands`.

---

### Task 4: High noon and Sundown

**Files:**
- Modify: `Assets/Game/Sim/Lanes/LaneSystem.cs` (rules, state, checksum, validation, the functions below), `Assets/Game/Sim/War/LaneShield.cs`, `Assets/Game/Sim/War/VictorySystem.cs`, `Assets/Game/Sim/War/CombatSystem.cs` (shared: two marked lines), `Assets/Game/Data/Resources/defs.json` (shared: five numbers)
- Test: `Assets/Game/Sim.Tests/EndingRulesTests.cs` (new), `Assets/Game/Sim.Tests/LaneRulesTests.cs`

**Interfaces:**
- Consumes: `LaneRoutes.Active` (Task 2), round 0's `LaneSystem.Checksum(MatchState, ref Match.Fnv)` and `Validate`.
- Produces:
  - `LaneRules`: `highNoonStartTicks, highNoonStepTicks, highNoonShieldStepPercent, highNoonCreepDamageStepPercent, sundownTicks` (`int`).
  - `LaneState.Sundown` (`bool`): true once a match ended at Sundown. It is in `LaneSystem.Checksum`.
  - In `LaneSystem`:
    - `public static bool EndingRulesApply(MatchState s)`: the same as `LaneRoutes.Active(s)`.
    - `public static int HighNoonSteps(MatchState s, GameDefs d)`: 0 when the rules do not apply or `s.Tick < highNoonStartTicks`; otherwise `(s.Tick − highNoonStartTicks) / highNoonStepTicks + 1`.
    - `public static int ShieldedDamagePercent(MatchState s, GameDefs d)`: `min(100, rules.shieldedDamagePercent + HighNoonSteps × highNoonShieldStepPercent)`.
    - `public static int CreepDamage(MatchState s, GameDefs d, Unit u, int damage)`: `damage` for a hero, else `damage × (100 + HighNoonSteps × highNoonCreepDamageStepPercent) / 100` in `long`, and at least 1 when `damage ≥ 1`.
    - `public static int StructureHealth(MatchState s, int owner, GameDefs d)`: the sum of `max(0, Hp)` over the owner's buildings whose def has `laneTier > 0` (towers and the hall).
    - `public static int TicksToHighNoon(MatchState s, GameDefs d)` and `public static int TicksToSundown(MatchState s, GameDefs d)`: never below 0, for the HUD.
  - `LaneShield.ShieldedDamage(MatchState s, GameDefs d, int damage)` = `damage × LaneSystem.ShieldedDamagePercent(s, d) / 100`, which replaces the two-argument form. On maps without lanes it gives the old value, because the steps are 0.
  - `VictorySystem.Step`: after the existing hall and resign checks, and only if they left `Winner.None`, when `EndingRulesApply(s)` and `s.Tick + 1 >= sundownTicks`: compare `StructureHealth` for players 0 and 1. The higher one wins; equal is `Winner.Draw`. Set `s.Lane.Sundown = true`. So the match ends on the `Tick()` call that leaves `State.Tick == sundownTicks`.

**Validation:** `highNoonStepTicks ≥ 1`; `highNoonStartTicks ≥ 0`; `sundownTicks > highNoonStartTicks`; both step percents `≥ 0`. Each failure is one error message starting with `"lane.<field>"`.

- [ ] **Step 1: Write the failing tests** in `EndingRulesTests.cs`. They are on Badlands, `NoHeroes`, and set `m.State.Tick` directly for the pure functions:
  - `HighNoonStepsCountMinutesFromTwenty`: with `Tick` at 11999, 12000, 12599, 12600 and 23999, the steps are 0, 1, 1, 2 and 20.
  - `ShieldsWeakenAtHighNoonAndStopAtNothing`: `ShieldedDamagePercent` is 25 at 11999, 35 at 12000, 95 at 15600 (step 7), and 100 at 16200 and at 23999.
  - `CreepsHitHarderEachMinute`: a creep with `CreepDamage(…, 100)` gives 100 at 11999, 110 at 12000 and 120 at 12600. A hero unit gives 100 at 12600.
  - `AHighNoonHitOnAShieldedTowerLandsBothRules`: at `Tick = 12000`, a `deputy` of player 0 with `Damage = 100` hits player 1's lane 1 inner tower (its outer standing). The tower loses exactly `110 × 35 / 100 = 38` hp.
  - `SundownWaitsForMinuteForty`: with `d.lane.sundownTicks = 100`, after 99 ticks `Winner` is `None`; after one more, `State.Tick == 100`, `Winner == Draw` (untouched structures) and `s.Lane.Sundown` is true.
  - `MoreStructureHealthWinsAtSundown`: the same setup with player 1's lane 0 outer tower set to `Hp − 1` before the run. `Winner == Player0`, `Sundown` true.
  - `AFallenTowerCountsNothing`: player 0 loses its lane 2 outer tower (removed) and player 1's hall is set to `Hp − 4000`. With 5000 for the tower against 4000 for the hall, player 1 has more left, so `Winner == Player1`.
  - `AHallFallingOnTheSundownTickIsAnOrdinaryWin`: `sundownTicks = 100`, run 99 ticks, set hall 1 `Hp = 0`, tick. `Winner == Player0`, `Sundown` false.
  - `EndingRulesSkipMapsWithoutLanes`: on `OneLane` and `ThreeLanes` with `sundownTicks = 100` and `highNoonStartTicks = 0`, run 200 ticks. `Winner == None`, `HighNoonSteps == 0`, `ShieldedDamagePercent == 25`, and `CreepDamage(…, 100) == 100`.
  - `SundownIsInTheChecksum`: two identical matches; setting `State.Lane.Sundown = true` in one makes the checksums differ.
  
  In `LaneRulesTests.cs`, one refusal test for each validation rule above (`AZeroHighNoonStepIsRefused`, `SundownBeforeHighNoonIsRefused`, `ANegativeShieldStepIsRefused`, `ANegativeCreepStepIsRefused`, `ANegativeHighNoonStartIsRefused`). Each expects exactly one error with the named prefix.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter "FullyQualifiedName~EndingRulesTests|FullyQualifiedName~LaneRulesTests"`. Expected: it does not compile (`HighNoonSteps`, `LaneState.Sundown` and the new rules are not defined).
- [ ] **Step 3: Implement** the rules, state and functions in `LaneSystem.cs`, the checksum line for `Sundown` and the validation. Then the new `ShieldedDamage` signature, the two marked `CombatSystem` lines, the Sundown branch in `VictorySystem`, and the five numbers in `defs.json`. Update the `VictorySystem` and `CombatSystem` summaries in a sentence each.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored. Every existing `BotTests` case keeps its recorded tick.
- [ ] **Step 5: Commit** `LaneSystem.cs`, `LaneShield.cs`, `VictorySystem.cs`, `CombatSystem.cs`, `defs.json`, `EndingRulesTests.cs`, `LaneRulesTests.cs`: `High noon and Sundown end every Badlands match`.

---

### Task 5: Proof that Badlands matches end

**Files:**
- Test: `Assets/Game/Sim.Tests/BadlandsMatchTests.cs` (new)
- Modify (only if Step 4 calls for it): `Assets/Game/Data/Resources/defs.json` (`lane` block only)

**Interfaces:**
- Consumes: everything above. `BotController(int player, int seed)` and `Think`, used the same way `BotTests.Play` uses them (copy that harness into the new file; do not change `BotTests.cs`).
- **The bot does not change.** On Badlands, `ChooseTarget` already returns `Targets.EnemyTown(s)` (there are no points), so the bot always pushes, and every creep it fields walks the lane of its board column. It never picks Defend. Its board, build order and hero settings are as today.

- [ ] **Step 1: Write the tests:**
  - `BotVersusBotOnBadlandsEnds` (`[TestCase(1)] [TestCase(2)] [TestCase(3)]`): `new MatchSetup { Map = MapGenerator.Create(Badlands, seed), Seed = seed, TeamSize = 1 }`, with `new BotController(0, seed)` against `new BotController(1, seed + 1)`. Play until there is a winner or `State.Tick > defs.lane.sundownTicks`. Assert `Winner != None` and `State.Tick <= defs.lane.sundownTicks`. Write to `TestContext.Out` the end tick, the winner, `Lane.Sundown`, and the number of lane towers each side lost.
  - `BadlandsBotMatchesAreDeterministic`: seed 1 played twice from scratch to its end. Both have the same end tick, winner and `Checksum()`.
  - `BotThinkNeverChangesTheStateOnBadlands`: as `BotTests.BotThinkNeverChangesTheState`, on Badlands for 3000 ticks.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter BadlandsMatchTests`. Expected: pass, because Sundown guarantees an end. Write down the three end ticks, winners, Sundown flags and towers lost.
- [ ] **Step 3: Check the result against the design's intent.** If all three seeds end at Sundown with no lane tower lost on either side, High noon is too gentle. Make **one** tuning pass, in the `lane` block only: raise `highNoonCreepDamageStepPercent` to 20 and `highNoonShieldStepPercent` to 15, then rerun. Keep whichever setting has more matches ending before Sundown. Do not touch towers, units or heroes. Do not try to fix the ignored one-lane bot tests.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored.
- [ ] **Step 5: Commit** `BadlandsMatchTests.cs` (and `defs.json` if Step 3 changed it): `Prove bot matches on Badlands end, with the measured ticks`. Put the measured table in the commit body.

---

### Task 6: The view at 128 × 128, lanes drawn, the ending clock

**Files:**
- Create: `Assets/Game/View/UI/EndingClock.cs`
- Modify: `Assets/Game/View/World/MapView.cs`, `Assets/Game/View/UI/HudController.cs` (shared: one array entry), `Assets/Game/View/UI/EndScreen.cs` (shared: the subtitle). Also `Assets/Game/View/RtsCamera.cs` and `Assets/Game/View/UI/Minimap.cs`, only if a test below fails on them; both already size from `map.Width` and `map.Height`.
- Test: `Assets/Game/View.Tests/BadlandsViewTest.cs` (new)

**Interfaces:**
- Consumes: `MapDef.Lanes`, `MapDef.Arroyo` (Task 1), `LaneSystem.EndingRulesApply / HighNoonSteps / TicksToHighNoon / TicksToSundown`, `LaneState.Sundown` (Task 4), round 0's `IHudPart { void Build(VisualElement root, MatchRunner runner); void Refresh(); }`.
- Produces:
  - `MapView.RoadLines(MapDef map)`: on a map with lanes it returns, for every lane, one pair of points per waypoint segment, at tile centres (`+0.5f`). That is 10 points on Badlands, drawn as wagon tracks on the ground and the minimap. The arroyo is left as plain dirt (no tracks), so it reads as a riverbed beside the tracked lanes. `OneLane` and `ThreeLanes` are unchanged.
  - `MapView.TreeCount` (`int`, public getter): the trees placed by `BuildScenery`, for tests.
  - `public sealed class EndingClock : IHudPart`: one `Label` named `"ending-clock"`, with the existing `caption` class and a small inline style, at the top centre. It is hidden (`DisplayStyle.None`) when `EndingRulesApply` is false. Before High noon it reads `"High noon in m:ss"`. During High noon it reads `"HIGH NOON +N% · Sundown in m:ss"`, where N is `HighNoonSteps × highNoonCreepDamageStepPercent`, and it gets the class `ending-clock--noon`. `Refresh` rebuilds the text only when the whole second shown changes, and reads `runner.Match` fresh each time, so a restart on another layout is followed.
  - `EndScreen`: when `s.Lane.Sundown`, the subtitle is `"Sundown: your town has more structure health left."`, `"Sundown: the enemy town has more structure health left."` or `"Sundown: both towns hold the same structure health."` for a win, a loss and a draw.
  - The target bar needs no code: with no capture points it already shows Defend and Push.

Each PlayMode test loads `"Match"`, then sets `runner.Layout = MapLayout.Badlands` and calls `runner.Restart()`. It ends by waiting `SimWait.Ticks(runner)` and `LogAssert.NoUnexpectedReceived()`.

- [ ] **Step 1: Write the failing PlayMode tests** in `BadlandsViewTest.cs`:
  - `TargetBarOnBadlandsIsPushAndDefend`: exactly 2 buttons, named "Defend" and "Push".
  - `TheMapCoversAllOfBadlands`: `MapView.MapBounds.size` is (128, 1, 128). `MapView.Roads.Length == 10`. `MapView.TreeCount` is at least the number of `Forest` tiles on the map. `hud.Minimap.ToMinimap(new Vector3(128, 0, 0))` equals the minimap element's width on x and its height on y, within 1.5 px. After `rts.LookAt(new Vector3(200, 0, -50), 24)`, `rts.Focus` is (128, 0, 0) within 0.01.
  - `MinimapShowsBothBadlandsHalls`: as `MinimapTest.MinimapShowsBothTownHalls`, on Badlands.
  - `TheEndingClockCountsDownToHighNoon`: `"ending-clock"` is shown and its text starts with `"High noon in "`. After `runner.Match.Defs.lane.highNoonStartTicks = runner.Match.State.Tick` and two ticks, it starts with `"HIGH NOON +10%"`.
  - `TheEndingClockIsHiddenOnOneLane`: without the restart, `"ending-clock"` has `resolvedStyle.display == DisplayStyle.None`.
  - `SundownEndsTheMatchWithItsOwnWords`: `runner.Match.Defs.lane.sundownTicks = runner.Match.State.Tick + 3`, then wait until `Winner != None`. `"end-title"` reads "Draw", "Victory" or "Defeat", and `"end-subtitle"` starts with `"Sundown: "`.
  - The existing `LaneTowerViewTest`, `MinimapTest` and `MatchSceneSmokeTest` stay green on `OneLane`.
- [ ] **Step 2: Run** `unity test . --mode PlayMode --output ~/.cache/age-of-villages/a-playmode.xml`. Expected: the new tests fail (no `EndingClock`, `Roads.Length == 0`, no `TreeCount`). This run also imports `EndingClock.cs` and creates its `.meta`.
- [ ] **Step 3: Implement** the lane branch of `RoadLines`, `TreeCount`, `EndingClock` and its entry in `HudController`, and the `EndScreen` subtitle. Touch `RtsCamera` or `Minimap` only if their tests fail.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`, then the EditMode and PlayMode Unity runs. Expected: all pass. Then look at one Badlands match by hand: set `Layout` to `Badlands` in the Inspector, without saving the scene, and run. The arroyo, the wedge forests, the three tracked lanes, the minimap and the camera clamp should all look right. Note anything off for the report.
- [ ] **Step 5: Commit** `EndingClock.cs` with its `.meta`, `MapView.cs`, `HudController.cs`, `EndScreen.cs`, `BadlandsViewTest.cs` with its `.meta`, and any `RtsCamera.cs` or `Minimap.cs` change: `Show Badlands at full size, its lanes and the ending clock`.

---

### Task 7: Document stream A

**Files:**
- Modify: `README.md` (a new section, `## Badlands: lanes and the ending rules`, only), `docs/superpowers/STATUS.md` (a "Built" entry)

- [ ] **Step 1: Write the README section:**
  - how to open a Badlands match (the `Layout` field on `MatchRunner`; the default is still OneLane until integration);
  - the map: three lanes, the arroyo, the wooded wedges, six towers a side;
  - lanes: board column pairs pick the lane; Push walks every lane, Defend recalls everyone;
  - the per-lane shield;
  - High noon and Sundown, with the `lane` numbers;
  - the `Sim/Lanes/` files and the new tests.
- [ ] **Step 2: Add to STATUS.md** under a new `## Built on stream A (map and lanes)` heading:
  - one line each for terrain, lane routing, the per-lane shield, High noon and Sundown, and the view;
  - the measured Badlands table from Task 5 (seed, end tick, winner, Sundown or not, towers lost);
  - the sim and PlayMode test counts at the last run;
  - any problem seen when looking at the match by hand in Task 6, under "Known problems".
- [ ] **Step 3: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored.
- [ ] **Step 4: Commit** `README.md`, `docs/superpowers/STATUS.md`: `Document the Badlands lanes and the ending rules`.
