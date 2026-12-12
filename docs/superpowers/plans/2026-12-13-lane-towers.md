# Lane Towers Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** On the one-lane map, replace the three capture points with two lane towers per side (outer, inner) that shoot creeps, shield what stands behind them, pay a bounty when they fall, and are pushed in order toward the enemy hall.

**Architecture:** Lane towers are ordinary `Building`s placed complete at match start from new `MapDef.LaneTowers` sites, like town halls. A new `laneTier` on `BuildingDef` (outer 1, inner 2, hall 3) drives a damage shield in `CombatSystem` and keeps them off the build bar and out of `Placement`. The one-lane map has no capture points, so `Targets` collapses to Push (enemy town) and Defend with no new target code; creeps already attack the nearest enemy tower within reach before the hall.

**Tech Stack:** Unity 6000.7.0f1, C# (plain .NET 8 for `Assets/Game/Sim`), NUnit via Unity Test Framework and `Tools/sim-test.sh`.

**Spec:** `docs/superpowers/specs/2026-12-13-moba-tropes-design.md` §7 "Strategic points become towers", with `docs/superpowers/specs/2026-12-13-hero-and-walls-design.md` §4 "The lane as a MOBA".

## Global Constraints

- Everything in `docs/superpowers/CONSTRAINTS.md` binds every task (Sim has no Unity references; ints only; changes only through commands; every balance number in `defs.json`; every mutable field in `Match.Checksum`; never hand-edit `.unity` / `.prefab` / `.asset` / `Packages/manifest.json`; every new `.cs` committed with its `.meta`).
- Tower order (spec §7): outer, then inner, then the hall ("then barracks" waits for barracks, which do not exist yet).
- "A structure takes 75% less damage while the one in front of it stands": `rules.shieldedDamagePercent = 25`.
- Bounty (spec §7): destroying an enemy tower pays the town 150 gold: `rules.towerBountyGold = 150`. The hero purse half (80) waits for the hero.
- Towers cannot be rebuilt: no `PlaceBuilding` may create a lane tower.
- The three-lane map keeps its capture points, target bar and point income unchanged, and has no lane towers.
- Point income is gone on the one-lane map (it has no points).
- Target bar on the one-lane map: **Push** and **Defend** only.

## Decisions this plan makes (not in the spec)

- **Creeps are not weakened in this round.** Spec §4 cuts creep health and damage to about 60% "so the hero is the main damage dealer"; with no hero yet that only lengthens matches. It lands with the hero core.
- **The aggro rule** (towers switch to a hero who attacks their hero) waits for the hero. Lane towers shoot the nearest enemy unit, as watchtowers do.
- **Shield reading:** a lane structure (laneTier > 0) is shielded while any standing building of the same owner has a lower, non-zero laneTier. So the inner tower is shielded while the outer stands, and the hall while either tower stands. Shielding is read from the state at the start of the damage step, so a tower that falls this tick still shields this tick.
- **Tower numbers** (first pass, tuned once in Task 5): both 2x2, towerRange 6000, towerDamage 40, towerCooldownTicks 15; outer hp 5000, inner hp 7000.
- **Sites** (2x2 origins; player 1 is the point mirror, tile t → 95 − t, so a 2x2 origin o → 94 − o): player 0 outer (29,29), inner (22,22); player 1 outer (65,65), inner (72,72). The outer sits on the old Near point's dirt plaza; the inner at the edge of the build zone.

## Review Focus

1. **Both towers of a side die on the same tick** → both bounties paid (300 gold), the hall is still shielded for that tick's damage and unshielded on the next. Test in Task 3.
2. **The three-lane map is unchanged**: no lane towers, three points paying income, the hall takes full damage, the bar shows Defend + three points + Enemy town. Tests in Tasks 2, 3 and 4.
3. **A player tries to place a lane tower** (stale UI, crafted command, bot) → `PlacementResult.UnknownBuilding`, nothing paid. Test in Task 1.
4. **Selecting an enemy lane tower** shows "Enemy town", its hp out of its def hp, its damage per shot and, while shielded, that it is shielded. Test in Task 4.
5. **Defend while the enemy pushes the inner tower** (inside the zone): defenders engage the attackers and the inner tower keeps firing. Test in Task 3.

---

### Task 1: Lane tower defs and placement guard

**Files:**
- Modify: `Assets/Game/Sim/Defs/GameDefs.cs`, `Assets/Game/Sim/Defs/DefIndex.cs`, `Assets/Game/Data/Resources/defs.json`, `Assets/Game/Sim/Town/Placement.cs`, `Assets/Game/View/UI/BuildBar.cs`
- Test: `Assets/Game/Sim.Tests/DefsTests.cs`, `Assets/Game/Sim.Tests/PlacementTests.cs`, `Assets/Game/View.Tests/BuildBarTest.cs`

**Interfaces:**
- Produces: `BuildingDef.laneTier` (int; 0 = not a lane structure); `RulesDef.shieldedDamagePercent`, `RulesDef.towerBountyGold` (ints); building ids `"outertower"` (laneTier 1) and `"innertower"` (laneTier 2), `"townhall"` gets laneTier 3; `DefIndex.LaneTower(GameDefs defs, int tier) -> int` (index of the non-hall building def with that laneTier, or -1).

- [ ] **Step 1: Write the failing tests**
  - `DefsTests.LaneTowersAreDefinedInOrder`: `LaneTower(d,1)` is `"outertower"`, `LaneTower(d,2)` is `"innertower"`, `LaneTower(d,3) == -1` (the hall is not a lane tower), the hall's laneTier is 3, `rules.shieldedDamagePercent == 25`, `rules.towerBountyGold == 150`, both towers have `towerDamage > 0`, width 2, height 2.
  - `DefsTests.ValidateReportsLaneTierFaults`: on loaded defs, setting innertower's laneTier to 1 (two tier-1 towers) gives 1 error; separately `shieldedDamagePercent = 101` gives 1 error and `-1` gives 1 error; `towerBountyGold = -1` gives 1 error; `laneTier = -1` on a house gives 1 error.
  - `DefsTests.EachBuildingHasABuildBarCategory`: keep the tab lists as they are and also skip `laneTier > 0` buildings when collecting `inDefsOrder` (the towers have category "Defence" but are not on the bar).
  - `PlacementTests.LaneTowersCannotBePlaced`: on a three-lane match with 9999 of each resource, `Placement.Validate` for each tower def at a free 2x2 grass spot in the zone returns `UnknownBuilding`; enqueuing `PlaceBuilding` for it and ticking once leaves the building count and the player's gold unchanged.
  - `BuildBarTest`: the build bar has no button for `outertower` or `innertower` (Defence tab still holds only Watchtower).

- [ ] **Step 2: Run the tests to verify they fail**
  Run: `bash Tools/sim-test.sh --filter "FullyQualifiedName~DefsTests|FullyQualifiedName~PlacementTests"`
  Expected: FAIL (no `laneTier`, no `LaneTower`, no tower defs).

- [ ] **Step 3: Implement**
  - `GameDefs.cs`: `public int laneTier;` on `BuildingDef` (doc: 0 for buildings the player places; 1 outer tower, 2 inner tower, 3 town hall; a lane structure is shielded while one with a lower tier of its owner stands); `shieldedDamagePercent, towerBountyGold` on `RulesDef`.
  - `defs.json`: rules `"shieldedDamagePercent": 25, "towerBountyGold": 150`; `"laneTier": 3` on townhall; append after `market`:
    `outertower`: name "Outer tower", category "Defence", 2x2, costWood 0, costGold 0, buildTicks 1, hp 5000, workers 0, housing 0, towerRange 6000, towerDamage 40, towerCooldownTicks 15, laneTier 1, modifiers [] (other fields empty/0/false as the watchtower's are). `innertower`: the same with name "Inner tower", hp 7000, laneTier 2.
  - `DefIndex`: `LaneTower`; in `Validate`, laneTier < 0 is an error, and two non-hall buildings sharing a non-zero laneTier is one error; in `ValidateRules`, `shieldedDamagePercent` outside 0..100 and `towerBountyGold < 0` are errors.
  - `Placement.Validate`: `laneTier > 0` returns `UnknownBuilding` (alongside the hall check).
  - `BuildBar`: skip `bd.laneTier > 0` with the hall.

- [ ] **Step 4: Run the tests to verify they pass**
  Run: `bash Tools/sim-test.sh`
  Expected: all pass (previous 241 plus the new ones; 3 skipped).

- [ ] **Step 5: Commit**
  `git add` the files above and commit: `Add lane tower defs; lane structures cannot be placed`

---

### Task 2: One-lane map has tower sites, no points; matches start with the towers

**Files:**
- Modify: `Assets/Game/Sim/Map/MapDef.cs`, `Assets/Game/Sim/Map/MapGenerator.cs`, `Assets/Game/Sim/Core/Match.cs`
- Test: `Assets/Game/Sim.Tests/MapTests.cs`, `Assets/Game/Sim.Tests/MatchCoreTests.cs`

**Interfaces:**
- Consumes: `DefIndex.LaneTower(defs, tier)` (Task 1).
- Produces: `public struct LaneTowerSite { public int Owner, Tier; public TilePos Origin; }` in `MapDef.cs`; `MapDef.LaneTowers` (`LaneTowerSite[]`, never null; order: player 0 outer, player 0 inner, player 1 outer, player 1 inner). At match start each site is a complete `Building` (Hp = def hp, BuildProgress = buildTicks) added after both halls in site order, with its tiles set in `Occupancy`.

- [ ] **Step 1: Write the failing tests**
  - Replace `MapTests.OneLanePointsLieOnTheLineBetweenTheHalls` with `OneLaneTowersLieOnTheLaneInOrder`: one-lane map has `Points.Length == 0` and 4 sites, as listed; each site's 2x2 centre lies within 1 tile of the hall-to-hall diagonal; for each player the outer tower is farther from its own hall centre than the inner; the inner tower's centre is within `buildZoneRadius` (14) of its hall centre, the outer's is not; player 1's sites are player 0's mirrored (origin o → 94 − o).
  - `MapTests.ThreeLanesHasNoLaneTowers`: `LaneTowers.Length == 0`, `Points.Length == 3`.
  - Keep `OneLaneIsADirtRoadBetweenTheZones` passing: the outer tower's plaza stays dirt (keep `NearPoint` on the old Near tile (30,30) and its mirror).
  - `MapTests.OneLaneHallsCanReachEachOther`: still passes with target `Targets.EnemyTown(s)` (now 0); drop its point loop or make it loop the tower sites' neighbouring tiles instead.
  - `MatchCoreTests.OneLaneMatchStartsWithFourLaneTowers`: for each site there is a building of that owner, def `LaneTower(d, tier)`, origin as the site, `Complete`, `Hp == def hp`, its four tiles map to its id in `Occupancy`; `Targets.Count(s) == 2`, `Targets.EnemyTown(s) == 0`, `Targets.Home(s) == 1`, and both players start with `TargetId == 0`.
  - `MatchCoreTests.ChecksumIsStableOnOneLane`: two one-lane matches, same seed, 300 ticks each, equal checksums (if an equivalent test already runs on OneLane, extend it instead).

- [ ] **Step 2: Run to verify they fail**
  Run: `bash Tools/sim-test.sh --filter "FullyQualifiedName~MapTests|FullyQualifiedName~MatchCoreTests"`
  Expected: FAIL (`LaneShield` undefined).

- [ ] **Step 3: Implement**
  - `MapDef.LaneTowers` with a doc comment; `CreateThreeLanes` sets an empty array.
  - `CreateOneLane`: `Points = new TilePos[0]`; `LaneTowers` as in the Decisions section; update its doc comment (one dirt lane, two towers a side, no points; the old Near plaza is the outer tower's).
  - `Match.CreateState`: after the hall loop, add each site's building as above. A site whose tier has no def (`LaneTower` returns -1) is skipped.

- [ ] **Step 4: Run all simulation tests**
  Run: `bash Tools/sim-test.sh`
  Expected: all pass, except possibly the one-lane bot tests (`BotVersusBotFinishesOnOneLane`, `SameOrderBotMatchesFinishOnOneLane`); if those fail, note their ticks and leave them for Task 5. Nothing else may fail.

- [ ] **Step 5: Commit**
  `Put two lane towers a side on the one-lane map in place of its points`

---

### Task 3: Shield and bounty

**Files:**
- Create: `Assets/Game/Sim/War/LaneShield.cs` (+ `.meta`, generated by Unity or copied from a sibling with a fresh guid)
- Modify: `Assets/Game/Sim/War/CombatSystem.cs`
- Test: create `Assets/Game/Sim.Tests/LaneTowerTests.cs` (+ `.meta`)

**Interfaces:**
- Consumes: `BuildingDef.laneTier`, `rules.shieldedDamagePercent`, `rules.towerBountyGold` (Task 1); towers at match start (Task 2).
- Produces: `public static class LaneShield` with `public static bool Shielded(MatchState s, GameDefs d, Building b)` (the HUD reads it in Task 4) and `internal static int ShieldedDamage(GameDefs d, int damage)` returning `(int)((long)damage * shieldedDamagePercent / 100)`.

- [ ] **Step 1: Write the failing tests** (in `LaneTowerTests`, one-lane match unless named; damage set straight on the scratch is not available, so drive it with parked units as `CombatTests` does: `speed = 0` for all units, spawn with `TestWorld.SpawnUnit` within range of the target and out of reach of anything else, and make lane towers harmless where needed by setting their `towerDamage = 0` in the defs tweak)
  - `InnerTowerTakesAQuarterWhileOuterStands`: one enemy gunslinger attacking player 0's inner tower for one shot: inner Hp falls by `14 * 25 / 100 = 3` (gunslinger damage 14). Then set the outer's Hp to 0 and tick until it is removed; the next shot takes the full 14.
  - `HallIsShieldedWhileEitherTowerStands`: hall takes the reduced damage with both towers; with only the inner standing; with only the outer standing; full damage with neither.
  - `ThreeLaneHallIsNeverShielded`: three-lane match, a unit hitting the hall deals full damage; `Shielded` is false for the hall.
  - `ShieldedIsFalseForOrdinaryBuildings`: a house and a watchtower are never shielded.
  - `DestroyingATowerPaysTheOtherTownOnce`: set player 0's outer tower Hp to 1, a player 1 unit kills it; player 1's Gold after that tick is exactly 150000 more than in a control match built the same way (same seed, same units) whose tower keeps full Hp; the tower is gone from `Buildings` and its tiles are free; ticking on pays nothing more.
  - `BothTowersFallingOnOneTickPayTwice` (Review Focus 1): both player 0 towers at Hp 1, each hit by its own player 1 unit on the same tick: +300000 gold to player 1; on that tick the hall (also under attack by a third unit) takes reduced damage, on the next tick full damage.
  - `LaneTowerShootsTheNearestEnemyUnit`: an enemy deputy 4 tiles from the outer tower loses 40 hp on the tower's first shot, then again 15 ticks later.
  - `CreepsPushTheOuterTowerBeforeTheHall`: one-lane match, player 1 target `EnemyTown`, a player 1 deputy spawned 3 tiles past player 0's outer tower on the road toward player 1 (moving allowed; player 0's tower damage set to 0): within 100 ticks its `TargetEntityId` is the outer tower's id.
  - `DefendersFightRaidersAtTheInnerTower` (Review Focus 5): player 0 on Defend (`TargetId = Targets.Home`) with two deputies at their guard spots; three player 1 deputies attacking player 0's inner tower; within 300 ticks the inner tower has fired at least once (some raider lost hp to 40-damage shots) and at least one defender's `TargetEntityId` is a raider.

- [ ] **Step 2: Run to verify they fail**
  Run: `bash Tools/sim-test.sh --filter "FullyQualifiedName~LaneTowerTests"`
  Expected: FAIL to compile (`LaneShield` undefined).

- [ ] **Step 3: Implement**
  - `LaneShield.Shielded`: true when `d.buildings[b.Def].laneTier > 0` and some other building with the same owner, `Hp > 0`, and laneTier in `1 .. own laneTier − 1` exists. Class doc comment states the rule and the tick-start reading.
  - `CombatSystem.Step`: before applying building damage, compute shielding for every building with queued damage (into a reused `bool[]` in `CombatScratch`, sized like `BuildingDamage`), then apply `ShieldedDamage` to those. Update the class doc comment.
  - `CombatSystem.RemoveDeadBuildings`: when a removed building has laneTier > 0 (towers only; the hall is never removed) and its owner is 0 or 1, add `towerBountyGold * 1000` to the other player's Gold. Update its comment.

- [ ] **Step 4: Run all simulation tests**
  Run: `bash Tools/sim-test.sh`
  Expected: all pass except possibly the one-lane bot tests noted in Task 2.

- [ ] **Step 5: Commit**
  `Shield lane structures behind the one in front; pay a bounty for a fallen tower`

---

### Task 4: View: Push/Defend bar, tower models, shielded on the card

**Files:**
- Modify: `Assets/Game/View/UI/TargetBar.cs`, `Assets/Game/View/UI/HudController.cs`, `Assets/Game/View/Art/PlaceholderModels.Buildings.cs`, `Assets/Game/View/World/MapView.cs`
- Test: `Assets/Game/View.Tests/MatchSceneSmokeTest.cs`, `Assets/Game/View.Tests/DefendTownTest.cs` (or a new `LaneTowerViewTest.cs` + `.meta`)

**Interfaces:**
- Consumes: `LaneShield.Shielded` (Task 3); `MapDef.LaneTowers` (Task 2).

- [ ] **Step 1: Write the failing tests** (PlayMode; the Match scene defaults to OneLane)
  - Rewrite `MatchSceneSmokeTest.TargetBarButtonsSetTheTarget` to be layout-neutral: `buttons.Count == points + 2`; first is Home, last is EnemyTown; click the button whose target is not the current one and assert `TargetId` changed to it and it has class `current`.
  - `TargetBarOnOneLaneIsPushAndDefend`: exactly two buttons, names "Defend" and "Push", in that order.
  - `SelectingAnEnemyTowerShowsItIsShielded` (Review Focus 4): select player 1's inner tower through the same path a click uses (as the existing info-card tests do); the status label reads "Enemy town" and contains "shielded"; the hp label is "7000 / 7000"; the damage reads "40 per shot". Selecting player 1's outer tower shows no "shielded".
  - `EveryLaneTowerHasAModel`: after the scene loads there is a building view named `outertower #<id>` / `innertower #<id>` for each of the four towers (`BuildingViews` names them `def.id + " #" + b.Id`), each with a renderer.

- [ ] **Step 2: Run to verify they fail**
  Close the Editor, then: `unity test . --mode PlayMode --output ~/.cache/age-of-villages/playmode.xml`
  Expected: the new tests FAIL.

- [ ] **Step 3: Implement**
  - `TargetBar`: when `s.Points.Length == 0` label the enemy-town button "Push" (keep "Enemy town" otherwise).
  - `HudController` info card: for a building with `laneTier > 0`, append `"  •  shielded, takes 75% less damage"` to the status while `LaneShield.Shielded` is true, the percent computed as `100 − shieldedDamagePercent` from the rules.
  - `PlaceholderModels.Building`: `"outertower"` and `"innertower"` cases: a 2x2 stone-based tower in the team colour (taller than the watchtower; inner a little taller than outer), built from the existing `MeshKit` parts; `Finish(s, id, new Vector2(2, 2), height, true)`.
  - `MapView` clutter: skip decoration within `pointR` of each lane tower site's centre, as it does for points.

- [ ] **Step 4: Run all tests**
  Run: `bash Tools/sim-test.sh`, then (Editor closed) `unity test . --mode EditMode ...` and `--mode PlayMode ...`.
  Expected: all PlayMode tests pass; Sim as after Task 3.

- [ ] **Step 5: Commit**
  `Show lane towers: models, Push and Defend, shielded on the card`

---

### Task 5: Bot matches, one tuning pass, docs

**Files:**
- Modify: `Assets/Game/Sim.Tests/BotTests.cs`, possibly `Assets/Game/Data/Resources/defs.json` (lane tower hp/damage only), `README.md`, `docs/superpowers/STATUS.md`

- [ ] **Step 1: Measure**
  Temporarily remove the tick cap and run each one-lane bot-vs-bot case (`BotVersusBot(OneLane, 1..3)`, `SameOrder(OneLane, 0..2)`), recording the end tick and winner of each. A bot on the one-lane map always targets the enemy town (there are no points); confirm with a test `BotPushesOnOneLane`: after its first think, a bot's `TargetId == Targets.EnemyTown(s)`.

- [ ] **Step 2: One tuning pass, if needed**
  If `BotVersusBotFinishesOnOneLane` (seed 1) or `SameOrderBotMatchesFinishOnOneLane` (order 0) now run past their 24000-tick bound, change only the two lane towers' hp and towerDamage, once, and re-measure. Do not touch other numbers.

- [ ] **Step 3: Record**
  Each case that still runs past the bound is moved into an `[Ignore("…")]` test with its measured ticks, following the file's existing pattern; update the "Measured without a cap" comments with the new numbers. Commit the defs change (if any) and the test changes together: `Measure one-lane bot matches with lane towers`.

- [ ] **Step 4: Docs**
  - `README.md`: map layout paragraph (one-lane: two towers a side, no points, Push/Defend; three-lane unchanged), a "Lane towers" paragraph (order, shield, bounty, cannot be rebuilt), the controls table's target bar row.
  - `STATUS.md`: lane towers built; the measured bot numbers; still open from this round (creep weakening, aggro rule, hero purse bounty, barracks in the order) and next (the hero core).
  - Commit: `Document lane towers`

- [ ] **Step 5: Final check**
  `bash Tools/sim-test.sh`; with the Editor closed, `unity test . --mode EditMode` and `--mode PlayMode`. All pass apart from the recorded ignores. `git status` shows only the two URP assets the notes leave uncommitted.
