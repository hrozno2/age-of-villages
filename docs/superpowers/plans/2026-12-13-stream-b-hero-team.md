# Stream B: The Hero Team Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Five heroes a side with one automatic ability each, bonds to their creeps, recall to the hall, and one deterministic scorer that replaces today's hero AI on every layout, shown on a roster strip with a per-hero panel.

**Architecture:** Everything new lives in `Assets/Game/Sim/Team/` (team state, roster table, bonds, abilities, lane pressure, recall) and `Assets/Game/Sim/Hero/` (the scorer, which keeps the name `HeroAi`, and `HeroRoute` for lane walking). `TeamSystem.Step` runs after `HeroSystem` and before movement: it tracks hits, measures lane pressure, runs the scorer for every hero, counts recall channels, heals on the plaza and fires abilities. Movement and combat read the scorer's choice (`HeroState.Mode`, extended) and the per-hero plan in `TeamState`. Creep bonuses reach combat through one call, `TeamSystem.AttackBonusPercent`.

**Tech Stack:** Unity 6000.7.0f1, plain C# simulation in `Assets/Game/Sim` (no Unity types), NUnit tests in `Assets/Game/Sim.Tests` run by `bash Tools/sim-test.sh`, UI Toolkit view in `Assets/Game/View`, PlayMode tests in `Assets/Game/View.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-13-builder-behind-the-team-master-design.md` (§5, §6 "Bonds", §17). Contracts: `docs/superpowers/plans/2026-12-13-round0-shared-shapes.md` (plan against all four tasks as done). Known problems: `docs/superpowers/STATUS.md` "Known problems".

## Global Constraints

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
- All new mutable state is added to the checksum (`TeamSystem.Checksum`).
- Commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Never `git add -A`; add files by name.
- Do not commit `Assets/Settings/*RPAsset.asset` or anything under `Assets/Game/View/Art/Generated/`.
- New `.cs` files get their `.meta` from a Unity run (`unity test . --mode EditMode --output ~/.cache/age-of-villages/editmode.xml`); never write a `.meta` by hand. Only one Unity process may run per project folder (this worktree has its own).
- Existing tests on `OneLane` and `ThreeLanes` keep passing, except the ones this plan lists as changed (Task 4 and Task 5 name each one and its new assertion).
- Stream B owns `Sim/Team/`, `Sim/Hero/`, hero targeting in `CombatSystem`, the hero movement branch in `MovementSystem`, and the hero views and panels. It never edits creep routing, tower firing or unit stats at spawn.

## Shared-file edits

Every edit below is additive or confined to one marked place, so the merger can take it as a block.

- `Assets/Game/Sim/Core/MatchState.cs`: `HeroMode` gets four values appended after `Dead`: `Recall, Heal, Rotate, Group` (existing values keep their numbers). `Unit` gets `public int StunTicks;` (ticks the unit can neither move nor attack). Nothing else; team state lives in `TeamState`.
- `Assets/Game/Sim/Defs/GameDefs.cs`: `HeroDef` gets three fields, `public string role; public AbilityDef ability; public BondDef bond;` (the two classes are defined in `Sim/Team/TeamDefs.cs`).
- `Assets/Game/Sim/Core/Match.cs`: in the `SetHeroFocus` case, one line: `HeroFocus.Points` is ignored when `s.Points.Length == 0`. No change to `CreateState`, the tick order or the checksum (round 0's seams carry the rest).
- `Assets/Game/Data/Resources/defs.json`: `role`, `ability` and `bond` on the Marshal; four new entries appended to `heroes`; the `team` block filled (values in Task 1).
- `Assets/Game/Sim/War/CombatSystem.cs`: (1) in `UnitTurn`, after the cooldown countdown, `if (u.StunTicks > 0) { u.TargetEntityId = 0; return; }`; (2) in `UnitTurn`, one marked line before the attack is queued: `int damage = u.Damage * (100 + TeamSystem.AttackBonusPercent(s, d, u)) / 100` (long arithmetic), with a `// Stream B: bond bonus` comment, and `damage` used for the queued hit and the splash (stream A adds High noon on the next line); (3) after a hero queues a hit, `TeamSystem.NoteDealt(s, u, damage)`; (4) in `HeroTargets`, `Recall` behaves like `Retreat` (no target) and `Heal` picks only an enemy unit within plain range, never a building; (5) `MarkForTowers` becomes `internal`.
- `Assets/Game/Sim/War/MovementSystem.cs` (stream A's file, hero branch only): (1) at the top of `Move`, after `u.Blocker = 0`, `if (u.StunTicks > 0) return;`; (2) the `if (u.IsHero) { ... }` block becomes `if (u.IsHero && MoveHero(s, d, u, def, ref targetId, ref defending, ref chase)) return;` and a private `MoveHero` is added at the end of the class under a `// Stream B: hero movement` comment. Creep paths are untouched.
- `Assets/Game/View/UI/HudController.cs`: one entry, `new RosterStrip()`, on the "stream B adds its parts here" line.
- `Assets/Game/View/Art/PlaceholderModels.Units.cs`: four `case` lines in `BuildUnit` and `bool hero = IsHeroId(id);` in place of `id == MarshalId`.
- `Assets/Game/View/Art/PlaceholderModels.Hero.cs`: four ids, four model builders and `IsHeroId`.
- `Assets/Game/View/MatchRunner.cs`: in `Restart`, `TeamSize = Layout == MapLayout.Badlands ? 5 : 1` on the `MatchSetup`.
- `Assets/Game/View/UI/Hud.uss`: one appended block under `/* Stream B: roster strip */`.
- `BotController.cs`, `Commands.cs`, `WaveSystem.cs`, `MatchSceneBuilder`: no edits. Round 0 already makes the bot set stance and focus for every hero; Task 5 only tests it.

## Review Focus

1. **A hero dies while channelling a recall, stunned, or following a creep.** Its `TeamHero` plan must be cleared so the respawned hero starts clean (no teleport on arrival, no stale follow). Test `DeathClearsThePlan` in Task 5.
2. **The creep or team-mate a hero follows dies or leaves.** The follow target is re-picked every tick, never read from a dead id. Test `GroupPicksAnotherWhenTheFollowedDies` in Task 4.
3. **No enemy structure left in a lane** (`Lanes.NextEnemyStructure` returns null once the enemy hall is gone, on the tick the match ends). The scorer and `HeroRoute` must not throw. Test `ScorerCopesWithNoEnemyStructure` in Task 4.
4. **The whole team dead.** The roster strip, the panel and `Space` must not throw and must not move the camera. PlayMode test `SpaceWithTheWholeTeamDead` in Task 6.
5. **A team of five on a map without lanes** (`ThreeLanes`, `TeamSize = 5`): one lane id, so Rotate never fires and nobody roams; it must run. Test `TeamOfFiveOnThreeLanesRuns` in Task 4.

## Choices this plan makes (designer's calls, stated once)

- **Lane ids are global.** The slot table puts both teams' Marshal and Preacher on lane 2, both Tinkerers on lane 1 and both Prospectors on lane 0, so duo meets duo on the same physical trail. The map is transpose-symmetric enough (towers (16,82)/(82,16) and (16,27)/(27,16)) that this is fair.
- **Farm focus is not built.** `HeroFocus` keeps `Push, Hunt, Points, Guard`; no `Farm` value is added (no camps in this cut). On Badlands the panel shows `Push` as "Lane" and hides "Take points"; the sim ignores `Points` on any map without capture points.
- **The Outlaw roams.** Its slot has `roams: true`: it rotates to the lane fight that most needs it, else groups with the nearest team-mate, and its `HeroState.Lane` follows it.
- **The bond bonus is damage.** A bonded creep near its living hero, in the hero's lane, deals `team.bondDamagePercent` (20) more. One number for every bond.
- **"Out of sight" for Ambush means quiet:** the Outlaw has lost no hp for `quietTicks`. There is no fog of war.
- **A hit is a drop in hp between two readings** (end of one `TeamSystem.Step` to the start of the next). A Saloon heal or a Hymn on the same tick can hide a small hit; that is accepted.
- **Recall is a teleport done by MovementSystem** on the tick the channel ends, to a free tile on a ring round the hall (`HeroRoute.ArrivalPoint`).
- **Heroes walk lanes by waypoints.** Outside the zones the map is open, so a hero steps straight toward the next waypoint of its lane; wherever the straight way is blocked (inside a zone) it takes one step of the existing flow field. No new flow fields; `FlowField.cs` is untouched.

---

### Task 1: Five heroes, the slot table and the team state

**Files:**
- Create: `Assets/Game/Sim/Team/TeamDefs.cs` (`AbilityDef`, `BondDef`, `RosterSlot`)
- Modify: `Assets/Game/Sim/Team/TeamSystem.cs` (`TeamState`, `TeamRules`, new `TeamHero`; `Init`, `Checksum`, `Validate`), `Assets/Game/Sim/Defs/GameDefs.cs` (`HeroDef`), `Assets/Game/Sim/Core/MatchState.cs` (`HeroMode`, `Unit.StunTicks`), `Assets/Game/Sim/Core/Match.cs` (Points refusal), `Assets/Game/Sim/Hero/HeroRewards.cs` (clear the plan on death), `Assets/Game/Data/Resources/defs.json`
- Test: `Assets/Game/Sim.Tests/TeamRosterTests.cs` (new)

**Interfaces:**
- Consumes (round 0): `MatchState.TeamSize`, `HeroState.Index/Slot/Lane`, `Unit.HeroIndex`, `Unit.Lane`, `Teams.First/Of/At`, `Lanes.Count`, `MapDef.Lanes`, `TeamSystem.Init/Step/Apply/Checksum/Validate`, `Match.Fnv`, `MatchState.Team`, `GameDefs.team`.
- Produces:
  - `[Serializable] public class AbilityDef { public string id, name, kind; public int cooldownTicks, range, radius, targets, damage, heal, stunTicks, belowPercent, quietTicks, bondPercent, bondExtraTargets, bondCap; }` — `kind` is one of `Burst`, `Hymn`, `Chain`, `Stun`, `Ambush`. Ranges and radii in milli-tiles.
  - `[Serializable] public class BondDef { public string kind, id; }` — `kind` `Trait` (id a trait id), `Row` (id `Front`, `Middle` or `Back`) or `Unit` (id a unit id).
  - `[Serializable] public class RosterSlot { public string hero; public int lane; public bool roams; }`
  - `TeamRules` fields (all `int` unless noted): `List<RosterSlot> badlandsRoster`; `bondDamagePercent, bondRadius`; `recallChannelTicks, recallQuietTicks, recallSafeRange`; `plazaRadius` (tiles), `plazaHealPercentPerMinute, plazaHealPauseTicks`; `threatRange, rotateRange, rotateMinNeedRoamer, rotateMinNeedLaner, huntSeekRange, defendReachTiles, towerLookAhead, walkLookAhead, followGap`; `List<int> optionScores` (indexed by `HeroMode`), `rotateNeedScore, rotateScoreCap`.
  - `public sealed class TeamHero { public int AbilityCooldown, RecallTicks, LastHp, QuietTicks, PlazaRemainder, PlazaPause, FollowId, Dealt; public bool RecallArrive, HasWalk, Roams; public Vec2i WalkTo; }`
  - `TeamState.Heroes` (`TeamHero[]`, parallel to `MatchState.Heroes`, never null).
  - `public static TeamHero TeamSystem.Of(MatchState s, HeroState h)`.
  - `internal static void TeamSystem.HeroDied(MatchState s, HeroState h)`: clears `RecallTicks`, `RecallArrive`, `HasWalk`, `FollowId`, `PlazaPause`; sets `LastHp = 0`. Called from `HeroRewards.UnitDied` where the hero is marked dead.
  - `HeroMode` = `Lane, Fight, Retreat, Defend, Dead, Recall, Heal, Rotate, Group`.

**The heroes (defs.json `heroes`, in this order; slot i on other layouts keeps round 0's `i % heroes.Count`, so the Marshal stays slot 0 everywhere):**

| id | name | role | hp | damage | range | cooldownTicks | speed | targeting | ability (kind) | bond |
|---|---|---|---|---|---|---|---|---|---|---|
| marshal | The Marshal | carry | 900 | 32 | 4000 | 8 | 240 | Nearest | Fan the hammer (Burst) | Trait lawman |
| preacher | The Preacher | support | 850 | 18 | 3500 | 10 | 230 | Nearest | Hymn (Hymn) | Row Front |
| tinkerer | The Tinkerer | mage | 700 | 26 | 4500 | 12 | 230 | Nearest | Chain lightning (Chain) | Unit sparker |
| prospector | The Prospector | tank | 1300 | 22 | 1500 | 9 | 220 | Nearest | Dynamite (Stun) | Trait sharpshooter |
| outlaw | The Outlaw | roamer | 850 | 30 | 1500 | 7 | 270 | BackLine | Ambush (Ambush) | Unit rider |

Ability numbers (unset fields 0):
- Fan the hammer: cooldownTicks 80, range 4000, targets 3, damage 45, bondPercent 10, bondCap 4.
- Hymn: cooldownTicks 120, radius 4000, heal 90, belowPercent 75, bondPercent 10, bondCap 4.
- Chain lightning: cooldownTicks 100, range 5000, radius 3000, targets 3, damage 60, bondExtraTargets 1, bondCap 3.
- Dynamite: cooldownTicks 140, range 4500, radius 2000, damage 40, stunTicks 20, bondPercent 10, bondCap 4.
- Ambush: cooldownTicks 120, range 2000, damage 200, quietTicks 30, bondPercent 10, bondCap 4.

**The `team` block:** `badlandsRoster` = marshal lane 2, preacher lane 2, tinkerer lane 1, prospector lane 0, outlaw lane 1 roams; `bondDamagePercent` 20, `bondRadius` 8000; `recallChannelTicks` 40, `recallQuietTicks` 20, `recallSafeRange` 7000; `plazaRadius` 7, `plazaHealPercentPerMinute` 180, `plazaHealPauseTicks` 30; `threatRange` 12000, `rotateRange` 45000, `rotateMinNeedRoamer` 3, `rotateMinNeedLaner` 6, `huntSeekRange` 30000, `defendReachTiles` 30, `towerLookAhead` 1500, `walkLookAhead` 3000, `followGap` 1500; `optionScores` [100, 600, 900, 800, 0, 950, 850, 400, 300] (Lane, Fight, Retreat, Defend, Dead, Recall, Heal, Rotate, Group), `rotateNeedScore` 10, `rotateScoreCap` 599.

**Init rule:** on `Badlands` with `TeamSize == 5` and five roster slots, each owner's slot i takes `badlandsRoster[i]`: `h.Def` = that hero's index, `h.Lane` = its lane, `Roams` = its flag; the hero unit's `Lane`, `CooldownTicks`, `MaxHp` and `Damage` (via `HeroSystem.ApplyLevel`) and `Hp = MaxHp` are set from it. Otherwise round 0's assignment stands and nobody roams. Every `TeamHero` starts with `LastHp` = its unit's hp and `QuietTicks = recallQuietTicks`.

**Checksum:** for each `TeamHero` in order, every field above; then `StunTicks` of every unit in list order.

**Validate** adds an error (text names the field) for: a roster hero id not in `heroes`; a roster lane outside 0..2; `badlandsRoster` not empty and not 5 long; a hero without `ability` or `bond`; an unknown ability `kind`; `cooldownTicks` below 1; an unknown bond `kind`, or a bond id not found (trait id in `traits`, unit id in `units`, row not Front/Middle/Back); `optionScores` not 9 long; `rotateScoreCap` not below `optionScores[Fight]`; any negative number.

- [ ] **Step 1: Write the failing tests** in `TeamRosterTests.cs`:
  - `FiveHeroDefsShip`: hero ids are `marshal, preacher, tinkerer, prospector, outlaw` in order; ability kinds `Burst, Hymn, Chain, Stun, Ambush`; ability names `"Fan the hammer", "Hymn", "Chain lightning", "Dynamite", "Ambush"`; bonds `(Trait, lawman), (Row, Front), (Unit, sparker), (Trait, sharpshooter), (Unit, rider)`.
  - `BadlandsTeamOfFiveFollowsTheTable`: Badlands, team 5; for owners 0 and 1, slot → def id is `marshal, preacher, tinkerer, prospector, outlaw`, slot → `Lane` is `2, 2, 1, 0, 1`, `Roams` is true only for slot 4; each hero unit's `Lane` equals its state's; level-1 `MaxHp` is `900, 850, 700, 1300, 850` and `Hp == MaxHp`.
  - `OtherSizesKeepTheSimpleRule`: Badlands team 3 → defs `marshal, preacher, tinkerer`, lanes `0, 1, 2`, nobody roams; ThreeLanes team 1 → `marshal`, lane 0, `MaxHp` 900.
  - `RespawnKeepsTheDefAndLane`: Badlands team 5, kill player 0's slot 3 (`Hp = 0`, tick), run its respawn wait; the new unit has `MaxHp` 1300 and `Lane` 0, `TeamSystem.Of(...).RecallTicks == 0`.
  - `TeamStateIsInTheChecksum`: two identical Badlands team-5 matches; in one change, in turn, one hero's `AbilityCooldown`, `RecallTicks`, `QuietTicks`, `WalkTo.X`, `Dealt`, `Roams`, and one unit's `StunTicks`; each time the checksums differ.
  - `TeamDefsValidate`: the shipped defs give no errors; a roster hero `"nobody"`, an ability kind `"Fireball"`, a bond id `"cowboy"`, `optionScores` of length 8 and `rotateScoreCap` 600 each give exactly one error.
  - `PointsFocusIsIgnoredWithoutPoints`: Badlands, `SetHeroFocus { Player = 0, Hero = 1, Focus = Points }`, tick → focus stays `Push`; ThreeLanes slot 0 → `Points`.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter TeamRosterTests` — expected: compile failure (`AbilityDef` not defined).
- [ ] **Step 3: Implement** the defs classes, the `HeroDef` fields, the defs.json entries and `team` block, `TeamHero`/`TeamState.Heroes`, `TeamSystem.Of`, `Init`, `Checksum`, `Validate`, `HeroDied` and its call in `HeroRewards.UnitDied`, the enum values, `Unit.StunTicks`, and the Points line in `Match.Apply`.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh` — expected: all pass (the ignored count unchanged). Then the EditMode Unity run to create the new `.meta` files.
- [ ] **Step 5: Commit** `Add the five heroes, the Badlands slot table and the team state` (add each file by name, with `TeamDefs.cs.meta` and `TeamRosterTests.cs.meta`).

---

### Task 2: Bonds

**Files:**
- Create: `Assets/Game/Sim/Team/Bonds.cs`
- Modify: `Assets/Game/Sim/Team/TeamSystem.cs` (`AttackBonusPercent`, `NoteDealt`), `Assets/Game/Sim/War/CombatSystem.cs` (shared edits 2 and 3)
- Test: `Assets/Game/Sim.Tests/BondTests.cs` (new)

**Interfaces:**
- Consumes: `HeroDef.bond`, `TeamRules.bondDamagePercent/bondRadius`, `TeamHero.Dealt` (Task 1).
- Produces:
  - `public static bool Bonds.IsBonded(GameDefs d, HeroDef hero, Unit creep)`: false for heroes and units without a valid def. `Trait`: the creep's unit def lists the trait id. `Row`: the creep's board row (`Slot / rules.boardCols`, 0 front) matches (`Front` 0, `Middle` `boardRows / 2`, `Back` `boardRows − 1`); a creep with `Slot < 0` is in no row. `Unit`: the def id matches.
  - `public static bool Bonds.Counts(MatchState s, GameDefs d, HeroState h, Unit heroUnit, Unit creep)`: the creep is the hero's owner's, alive, bonded to the hero's def, `creep.Lane == h.Lane`, within `bondRadius` of the hero unit.
  - `public static int Bonds.CountNear(MatchState s, GameDefs d, HeroState h, Unit heroUnit, int cap)`: the number of creeps that `Counts`, at most `cap`.
  - `public static int TeamSystem.AttackBonusPercent(MatchState s, GameDefs d, Unit attacker)`: 0 for a hero; for a creep, `bondDamagePercent` if any living hero of its team `Counts` it, else 0. Never stacks.
  - `internal static void TeamSystem.NoteDealt(MatchState s, Unit hero, int damage)`: adds to that hero's `Dealt`, saturating at `int.MaxValue`.

- [ ] **Step 1: Write the failing tests** in `BondTests.cs` (calm matches: `waveIntervalTicks` 1000000; dummies are frozen deputies with damage 0 unless the test gives them damage; the enemy target has hp 100000 so it never dies):
  - `BondsFollowTheDesignTable`: `IsBonded` is true for marshal–deputy, marshal–gunslinger, preacher–a deputy in slot 2 (row 0), tinkerer–sparker, prospector–gunslinger, prospector–sparker, outlaw–rider; false for marshal–rider, preacher–a deputy in slot 8 (row 1), preacher–a unit with `Slot = −1`, prospector–deputy, any hero unit.
  - `ABondedCreepNearItsHeroHitsHarder`: Badlands team 5, enemy heroes removed; player 0's Marshal (lane 2) at (64000, 30000); an own deputy, `Lane = 2`, 2 tiles from it, with its normal damage; an enemy target 1 tile from the deputy; after the deputy's first hit the target has lost exactly `deputy.Damage * 120 / 100`.
  - `NoBonusFarDeadOrElsewhere`: the same setup four times; the target loses exactly `deputy.Damage` when the Marshal stands 9 tiles off, when it is dead, when the deputy has `Lane = 1`, and when the creep is a rider instead.
  - `TheBonusReachesTheSplash`: the Tinkerer (lane 1) with an own sparker, `Lane = 1`, 2 tiles off; two enemy targets 1 tile apart within the sparker's splash; both lose `sparker.Damage * 120 / 100` from one shot.
  - `CountNearStopsAtTheCap`: the Marshal with six bonded deputies of lane 2 within 8 tiles and one of lane 1 → `CountNear(..., 4) == 4`; with two of lane 2 → 2; with none → 0.
  - `OldMapsBondToo`: ThreeLanes team 1, the Marshal with an own deputy 2 tiles off (both lane 0) → `AttackBonusPercent == 20`; 9 tiles off → 0.
  - `HeroHitsAreCounted`: the Marshal hits an enemy dummy once → its `Dealt == 32`.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter BondTests` — expected: compile failure.
- [ ] **Step 3: Implement** `Bonds`, the two `TeamSystem` methods, and the marked `CombatSystem` lines.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh` — expected: all pass. EditMode run for the `.meta` files.
- [ ] **Step 5: Commit** `Bonded creeps hit harder near their hero`.

---

### Task 3: Abilities and the stun

**Files:**
- Create: `Assets/Game/Sim/Team/Abilities.cs`
- Modify: `Assets/Game/Sim/Team/TeamSystem.cs` (`Step` calls), `Assets/Game/Sim/War/CombatSystem.cs` (shared edits 1 and 5), `Assets/Game/Sim/War/MovementSystem.cs` (shared edit 1 only)
- Test: `Assets/Game/Sim.Tests/AbilityTests.cs` (new)

**Interfaces:**
- Consumes: `AbilityDef`, `TeamHero.AbilityCooldown/QuietTicks/Dealt`, `Bonds.CountNear`, `CombatSystem.MarkForTowers`.
- Produces:
  - `internal static void Abilities.CountDown(MatchState s)`: every unit's `StunTicks` above 0 goes down by 1; every `AbilityCooldown` above 0 goes down by 1 (dead heroes too).
  - `internal static void Abilities.Fire(MatchState s, GameDefs d)`: two phases, as in `CombatSystem`. First every hero that may fire, in index order, chooses targets and queues damage, heals and stuns into a reused scratch (`TeamState` internal, left out of the checksum); then all of it lands at once: damage, then heals (capped at `MaxHp`), then stuns (`StunTicks = max(current, new)`). A hero that fires sets `AbilityCooldown = cooldownTicks` and adds its damage to `Dealt`; a hit on an enemy hero calls `MarkForTowers`. Units brought to 0 hp are removed by `CombatSystem` later this tick, which pays the rewards.
- A hero may fire when: its unit lives, `StunTicks == 0`, `AbilityCooldown == 0`, its mode is `Lane`, `Fight`, `Defend`, `Rotate`, `Group` or `Heal`, and the kind has a target. Targets are enemy units with `Hp > 0`; never buildings. Distances from the hero unit's position; ties to the nearest, then the lowest id. With `n = CountNear(..., bondCap)`, a bond-scaled number is `value * (100 + bondPercent * n) / 100`.
  - **Burst**: the `targets` nearest enemies within `range`, each takes scaled `damage`.
  - **Hymn**: fires when some own living unit (hero or creep, the Preacher included) within `radius` has `Hp * 100 < MaxHp * belowPercent`; every own living unit within `radius` gains scaled `heal`.
  - **Chain**: the nearest enemy within `range`, then up to `targets + bondExtraTargets * n − 1` jumps, each to the enemy not yet hit nearest the last one hit within `radius`; each takes `damage`.
  - **Stun**: the centre is the enemy within `range` with the most enemies within `radius` of it (ties: nearest the hero, then lowest id); every enemy within `radius` of the centre takes scaled `damage` and scaled `stunTicks`.
  - **Ambush**: fires when `QuietTicks >= quietTicks`; the target is the enemy hero within `range` with the lowest hp, else the enemy unit within `range` with the lowest hp (ties lowest id); it takes scaled `damage`.

- [ ] **Step 1: Write the failing tests** in `AbilityTests.cs` (calm Badlands team-5 matches, enemy heroes removed unless named, the firing hero's unit given `Cooldown = 100000` so only its ability hits, frozen damage-0 dummies at 2000 hp):
  - `FanTheHammerHitsTheThreeNearest`: dummies at 1, 2, 3 and 3.5 tiles from the Marshal; after one tick the first three lost 45, the fourth 0, `AbilityCooldown == 80`; it fires again on the 80th tick after, not the 79th.
  - `FanTheHammerGrowsWithLawmen`: as above with two own lane-2 deputies (damage 0) within 8 tiles → each of the three lost 54.
  - `HymnHealsHurtAlliesInItsRadius`: the Preacher with an own Marshal at 400/900 three tiles off and another own unit at 50% 6 tiles off → after one tick the Marshal has 490 and the far one is unchanged; with every ally at or above 75% nothing heals and `AbilityCooldown` stays 0.
  - `ChainLightningJumpsAndGrowsWithSparkers`: five dummies in a row 2 tiles apart, the first 3 tiles from the Tinkerer → the first three lost 60, the last two 0; with two own lane-1 sparkers within 8 tiles → all five lost 60.
  - `DynamiteStunsTheCrowd`: three enemy dummies within 1.5 tiles of each other 4 tiles off and one alone 3 tiles off on the other side → the three lost 40 and have `StunTicks == 20`, the lone one is untouched; a stunned walking enemy deputy (not frozen, waves on) does not move for 20 ticks and moves on the 21st; a stunned dummy with damage does not attack while stunned.
  - `AmbushWaitsForQuiet`: the Outlaw with an enemy hero (its unit at 850 hp) and an enemy creep within 2 tiles → after one tick the hero lost 200; after a hit on the Outlaw (`QuietTicks` set to 0) and its cooldown cleared, it does not fire for 29 ticks and fires on the 30th.
  - `NoAbilityWhenItCannot`: with the hero in `Retreat`, in `Recall`, or with `StunTicks > 0`, nothing fires and `AbilityCooldown` stays 0.
  - `AbilitiesLandTogether`: two enemy Marshals 2 tiles apart, both at 40 hp, both ready → after one tick both are `Dead`, whichever index fires first.
  - `AbilitiesSkipTheDead`: the nearest dummy is at `Hp = 0` → Fan hits the next three.
  - `AnAbilityOnAHeroUnderItsTowerMarks`: the Marshal within range of an enemy lane tower hits the enemy hero with Fan → its `AggroTicks == towerAggroTicks`.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter AbilityTests` — expected: compile failure.
- [ ] **Step 3: Implement** `Abilities`; in `TeamSystem.Step` call `CountDown` first and `Fire` at the place Task 4 fixes (until then, last); the stun lines in `CombatSystem` and `MovementSystem`.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh` — expected: all pass. EditMode run for the `.meta` files.
- [ ] **Step 5: Commit** `Hero abilities on cooldowns, stronger per bonded creep; Dynamite stuns`.

---

### Task 4: The scorer and lane walking

**Files:**
- Create: `Assets/Game/Sim/Hero/HeroRoute.cs`, `Assets/Game/Sim/Team/LanePressure.cs`
- Modify: `Assets/Game/Sim/Hero/HeroAi.cs` (rewritten as the scorer; the unguarded-tower helpers stay), `Assets/Game/Sim/Hero/HeroSystem.cs` (no longer calls `HeroAi.Decide`), `Assets/Game/Sim/Team/TeamSystem.cs` (`Step` order, plaza heal), `Assets/Game/Sim/War/MovementSystem.cs` (shared edit 2), `Assets/Game/Sim/War/CombatSystem.cs` (shared edit 4)
- Test: `Assets/Game/Sim.Tests/HeroScorerTests.cs` (new); `HeroAiTests.cs` and `HeroTests.cs` as listed below

**Interfaces:**
- Consumes: `Lanes.NextEnemyStructure(s, d, owner, lane)`, `Lanes.Count`, `MapDef.Lanes`, `TeamHero`, `TeamRules`, `HeroAi.UnguardedTowers/UnderTower`, `MovementSystem.ClearApproach`, `FlowField.Get`, `Defence.InZone/HallCentre/EnemyInZone`.
- Produces:
  - `public static void HeroAi.Decide(MatchState s, GameDefs d, HeroState h)` (same signature): sets `h.Mode`, `h.Goal`, and the `TeamHero` plan (`HasWalk`, `WalkTo`, `FollowId`, `RecallTicks` when a recall starts; for a roamer, `h.Lane` and its unit's `Lane`).
  - `internal static int HeroAi.Score(MatchState s, GameDefs d, HeroState h, Unit hero, HeroMode option)`: the option's score, 0 when its condition fails (table below). `Decide` takes the highest; ties go to the earlier in `Recall, Retreat, Heal, Defend, Fight, Rotate, Group, Lane`.
  - `public static int HeroAi.GoalFor(MatchState s, GameDefs d, HeroState h)`: Home for `Retreat`, `Recall`, `Heal`, `Defend` and focus Guard; for `Rotate` and `Group`, `HeroRoute.FallbackGoal(s, d, h.Owner, plan.WalkTo)`; otherwise as today (Points focus to the nearest open point, else the enemy town).
  - `public static Vec2i HeroRoute.LanePoint(MatchState s, GameDefs d, int owner, int lane, Vec2i from, Building target)`: the lane's waypoints in the owner's walking order (owner 1 reversed); `from` is placed on the polyline at its nearest segment (ties to the lower segment) as a distance along it in milli-tiles (integer square root for segment lengths). The result is the first waypoint more than 1 tile further along than `from`, unless `target`'s nearest point lies no further along than that waypoint, in which case it is `target`'s nearest point; with no waypoint ahead, `target`'s nearest point.
  - `public static int HeroRoute.FallbackGoal(MatchState s, GameDefs d, int owner, Vec2i to)`: `Targets.Home` when `to` is in the owner's zone, else `Targets.EnemyTown`.
  - `public static bool HeroRoute.OnPlaza(MatchState s, GameDefs d, int owner, Vec2i p)`: within `plazaRadius` tiles of the hall centre.
  - `internal static void LanePressure.Measure(MatchState s, GameDefs d)` and `public static int TeamSystem.LaneNeed(MatchState s, int owner, int lane)`, `public static Vec2i TeamSystem.FightAt(MatchState s, int owner, int lane)`: recomputed every tick before use (derived, left out of the checksum). For each owner and lane, the owner's front structure is `Lanes.NextEnemyStructure(s, d, 1 − owner, lane)`, found once per tick. Every living enemy unit whose lane (a hero's `HeroState.Lane`, else `Unit.Lane`) is that lane and which stands within `threatRange` of the front's nearest point adds 3 (hero) or 1 (creep); every living own hero within `threatRange` of it takes off 3. `FightAt` is the counted enemy nearest the front (ties lowest id). On a map with one lane (`Lanes.Count == 1`), every need is 0.

**The options.** "Withdrawing" means hp below the stance's `heroRetreatPercent`, or the current mode is `Retreat`, `Recall` or `Heal` and hp is below `heroReadyPercent`. "Safe" means `QuietTicks >= recallQuietTicks`, no living enemy unit within `recallSafeRange`, and the hero is not within range of a standing enemy tower. Scores are `team.optionScores[option]`:

| Option | Condition | Plan |
|---|---|---|
| Recall | channelling (`RecallTicks > 0`), or withdrawing, safe and outside its own zone | starting sets `RecallTicks = recallChannelTicks` (Task 5 adds the channel and arrival) |
| Retreat | withdrawing and not on its own plaza | walk home (Home field), never fight |
| Heal | on its own plaza and withdrawing | stand on the plaza, plaza heal, shoot enemy units in plain range |
| Defend | focus Guard; or an enemy unit in its own zone and the hero is in its zone, or (`Lanes.Count > 1` and within `defendReachTiles` of its hall centre) | as today |
| Fight | `hero.TargetEntityId != 0` | as today |
| Rotate | `Lanes.Count > 1`; a lane L with `FightAt` within `rotateRange` of the hero, `FightAt` not under an unguarded enemy tower (stance not Bold), and `LaneNeed` at least `rotateMinNeedRoamer` (a roamer, any L) or `rotateMinNeedLaner` (a laner, L not its own lane, and its own lane's need ≤ 0). Best L: highest need, then lowest index. Score `optionScores[Rotate] + rotateNeedScore × need`, at most `rotateScoreCap` | `WalkTo = FightAt`; a roamer sets `h.Lane = L` |
| Group | stance not Bold and the lane walk is blocked (below); or the hero roams and no lane qualifies for Rotate | blocked: follow the own creep of its lane nearest the blocking tower (`WalkTo` its position, `FollowId` its id); none alive: `WalkTo` the own hall centre (walk back to meet the wave). Roamer: follow the nearest living non-roaming team-mate (ties lowest slot) and take its lane; none: Lane on lane 1 |
| Lane | always | Badlands: `WalkTo = LanePoint(owner, h.Lane, pos, NextEnemyStructure)`, or for focus Hunt the nearest living enemy hero within `huntSeekRange` that is not under an unguarded enemy tower (stance not Bold); no lanes: `HasWalk = false`, Goal as today |

**Blocked** (the fix for walking alone into tower fire): the point `towerLookAhead` milli-tiles from the hero toward its next step lies under an unguarded enemy tower (`HeroAi.UnderTower(UnguardedTowers(owner))`). The next step is toward `WalkTo` when the lane walk has one, else toward the centre of `FlowField.Get(owner, Goal).Next(tile)`. A Bold hero is never blocked. When the creep the hero escorts walks into the tower's range the tower stops being unguarded and the hero follows it in, behind the creeps the tower shoots first. The hero is never asked to hold still, which is what stalled the reverted variant (`ba5f78f`): with no creep to escort it walks back along the lane and kills what it meets.

**At home** (the fix for never fighting back): a withdrawing hero walks home without fighting, as the spec says; once on its plaza it is in `Heal`, stands, and shoots any enemy unit in plain range (no chase, no buildings). The plaza adds `plazaHealPercentPerMinute` of max hp a minute (remainder carried in `PlazaRemainder`) on top of zone regeneration, except for `plazaHealPauseTicks` after each hit (`PlazaPause`). The withdrawn variant (`ca4a9d9`, reverted in `0c2d945`) let a retreating hero stop and fight anywhere in its zone at its retreat hp; this one fights only from the plaza, heals fast so it is back in its lane in seconds, and cannot be healed while under fire, so a siege on the hall still lands.

**`TeamSystem.Step` order** (once a tick, after `HeroSystem`, before movement): `Abilities.CountDown`; hit tracking (a living hero whose unit's hp is below `LastHp`: `QuietTicks = 0`, `PlazaPause = plazaHealPauseTicks`, a recall channel is cancelled; else `QuietTicks = min(QuietTicks + 1, 10000)`); `LanePressure.Measure`; `HeroAi.Decide` for every living hero in index order; the recall countdown (Task 5); the plaza heal for heroes in `Heal` on their plaza (or `PlazaPause` counts down); `Abilities.Fire`; `LastHp` = current hp for every living hero.

**Movement (`MoveHero`):** returns true when it has moved the hero itself. `Recall`: stands (Task 5 adds the arrival). `Heal` on the plaza: stands; off it: Home field, no chase. `Retreat`: Home field, no chase. `Defend` and `Fight`: today's code. `Lane`, `Rotate`, `Group` with `HasWalk` and no live chase target: when `ClearApproach` from the hero to the point `walkLookAhead` toward `WalkTo` (range 0, no building) is true, a straight step at the hero's speed that stops `followGap` short of `WalkTo` for `Group` (the waypoint itself otherwise); when it is not clear, one step of the field for `GoalFor`. Without `HasWalk`, today's code with `targetId = h.Goal`.

**Existing hero tests this design changes** (every other existing test is unchanged and must pass):
- `HeroAiTests.StanceSetsTheRetreatThreshold`: first moves the hero to `Centre` (at its spawn it stands on its plaza, where a hurt hero is in `Heal`), and sets `TeamSystem.Of(s, h).QuietTicks = 0` before each `Decide` (so the hero is not safe and does not recall); every existing assertion then stands.
- `HeroAiTests.RetreatingHeroWalksHomeWithoutFighting`: for 49 ticks after the hit the hero has no target and the creep loses nothing; while its mode is `Retreat` it gets nearer its hall each tick; once `Recall` (safe after 7 tiles and 20 quiet ticks) its position stays the same. The first part (it fights the creep at full hp, turns home at 20%) is unchanged.
- `HeroTests.RegenIsSlowInTheFieldAndFastAtHome`: the home part sets the hero's stance to Bold and `Hp = 300` (above Bold's 20%, so not withdrawing and not in `Heal`; the test's heroes are frozen) and expects 840 ±1 after 600 ticks; the field part and the cap are unchanged. The plaza rate is pinned by `PlazaHealsFastAndPausesWhenHit` below.

- [ ] **Step 1: Write the failing tests** in `HeroScorerTests.cs` (calm matches as in `HeroAiTests`, enemy heroes removed unless named):
  - `HeroesWalkTheirOwnLanes`: Badlands team 5, every hero Bold, enemy team removed; after 300 ticks the Prospector, Tinkerer and Marshal are each within 4 tiles of the centre line of lane 0, 1 and 2 respectively, and each stands at least 40 tiles from its own hall centre.
  - `SteadyHeroDoesNotWalkIntoAnUnguardedTower`: Badlands team 5, keep only player 0's Prospector (Steady), placed on lane 0 eight tiles before player 1's outer tower of lane 0, no own creeps → for 200 ticks it is never within that tower's range, its mode is `Group` from the first tick, and its distance to its own hall goes down. A Bold Prospector from the same spot is within the tower's range within 100 ticks.
  - `SteadyHeroFollowsItsCreepUnderTheTower`: as above, plus a frozen own deputy with `Lane = 0` standing inside the tower's range → the hero is within the tower's range within 100 ticks and its mode is `Lane` or `Fight` when it gets there.
  - `SteadyHeroOnOneLaneMeetsItsWave`: OneLane, waves on, both heroes Steady, enemy hero removed → over 1500 ticks the hero never stands within range of an enemy lane tower while no own creep is within that tower's range.
  - `HeroAtHomeFightsBack`: ThreeLanes, the hero on its plaza at 20% hp (Steady), mode `Retreat` → next tick `Heal`; an enemy deputy (damage 0, frozen) 3 tiles off inside the zone → within 20 ticks it is the hero's target and has lost hp; the hero's position moved less than 0.5 tiles; an enemy deputy 6 tiles off instead is never targeted.
  - `PlazaHealsFastAndPausesWhenHit`: ThreeLanes, the hero in `Heal` on its plaza at 300/900, frozen, no enemies → after 100 ticks `Hp` is 300 + 90 (zone) + 270 (plaza) = 660 ±2; the same with `LastHp` set 10 above `Hp` before the first tick (a hit) → 300 + 90 + 189 = 579 ±2.
  - `HealEndsAtReady`: `Heal` at 89% stays `Heal`; at 90% the mode is `Lane` and `Goal` is the enemy town.
  - `RoamerJoinsTheFightThatNeedsIt`: Badlands team 5; player 0's Outlaw at the map centre, other own heroes far from lane 0; two enemy heroes within 12 tiles of player 0's outer tower of lane 0 → `LaneNeed(0, 0) == 6`, the Outlaw's mode is `Rotate`, its `Lane` 0; after 300 ticks it is within 6 tiles of them. With one enemy creep there instead (need 1) the Outlaw is in `Group` and its `Lane` is its nearest team-mate's.
  - `LanerRotatesOnlyForABigFight`: the Tinkerer, its own lane empty, the Prospector removed; need 3 on lane 0 → `Lane`; need 6 → `Rotate`, and its `Lane` stays 1.
  - `DefendReachesFurtherOnBadlands`: an enemy creep in player 0's zone; a hero 25 tiles from its hall → `Defend`; 35 tiles → not `Defend`. On ThreeLanes a hero outside its zone is not `Defend` (as today).
  - `GroupPicksAnotherWhenTheFollowedDies`: the blocked Steady Prospector follows deputy A; A's `Hp` set to 0 and a tick run → `FollowId` is deputy B's id; with no deputy left, `WalkTo` is the own hall centre.
  - `ScorerCopesWithNoEnemyStructure`: Badlands team 5, player 1's lane towers and hall at `Hp = 0` → `HeroAi.Decide` for every hero of player 0 does not throw.
  - `TeamOfFiveOnThreeLanesRuns`: ThreeLanes team 5, two bots, 1000 ticks without throwing; no hero ever in `Rotate`; every `LaneNeed` is 0.
  - `ScoresComeFromTheDefs`: with `optionScores[Lane]` raised to 700, a hero with a target is in `Lane`, not `Fight`.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter HeroScorerTests` — expected: compile failure (`HeroRoute` not defined).
- [ ] **Step 3: Implement** `HeroRoute`, `LanePressure`, the scorer in `HeroAi`, the `TeamSystem.Step` order and plaza heal, `MoveHero`, the `Heal`/`Recall` lines in `HeroTargets`; remove the `HeroAi.Decide` call from `HeroSystem.Step`. Update the three listed tests.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh` — expected: all pass, the ignored count unchanged; `BotTests` included (they keep their 18000 and 24000 bounds). If a `BotTests` case fails, stop and report the measured ticks; do not change a bound.
- [ ] **Step 5: Commit** `One scorer for every hero: lane walking, rotate, group; fight back from the plaza; no walking into unguarded towers`.

---

### Task 5: Recall, the bot, and the proof

**Files:**
- Create: `Assets/Game/Sim/Team/Recall.cs`
- Modify: `Assets/Game/Sim/Team/TeamSystem.cs` (recall countdown in `Step`), `Assets/Game/Sim/Hero/HeroRoute.cs` (`ArrivalPoint`), `Assets/Game/Sim/War/MovementSystem.cs` (`MoveHero` arrival), `docs/superpowers/STATUS.md` (measured ticks only; the "Built" entry is Task 7)
- Test: `Assets/Game/Sim.Tests/RecallTests.cs`, `Assets/Game/Sim.Tests/TeamMatchTests.cs` (new); `Assets/Game/Sim.Tests/BotTests.cs`

**Interfaces:**
- Consumes: the scorer's `Recall` choice and `RecallTicks` (Task 4), `TeamHero.RecallArrive`, `TeamHero.Dealt`.
- Produces:
  - `internal static void Recall.CountDown(MatchState s, GameDefs d)`: for each living hero in `Recall` with `RecallTicks > 0`, `RecallTicks--`; on reaching 0, `RecallArrive = true`. A hit (Task 4's tracking) already set `RecallTicks = 0` and the scorer then picks `Retreat`.
  - `public static Vec2i HeroRoute.ArrivalPoint(MatchState s, GameDefs d, HeroState h)`: the centre of the first tile, walking the ring 2 tiles outside the hall footprint from position `h.Slot * ringLength / TeamSize`, that holds no building and no living hero unit of its team; when none is free, the centre of `Match.BuilderStart`'s tile.
  - In `MoveHero`: a hero with `RecallArrive` is set to `ArrivalPoint`, `RecallArrive` and `TargetEntityId` are cleared, and it does not move further this tick. The next tick it is on its plaza, so the scorer picks `Heal` until ready.
- The bot: no code change. Round 0 already has it set every hero's focus to Guard while an enemy unit is in its zone, else Push, and every stance to Steady. On Badlands, with five heroes, a raid calls all five home; the scorer's Defend already pulls in the heroes within 30 tiles, so a later bot pass may want to guard with fewer. Recorded in STATUS as open.

**The ThreeLanes margin.** The scorer, recall and the bond bonus change team-of-one play on ThreeLanes, so exact end ticks move. Each case must end with a winner (vs idle: the bot) by at most 1.25 × its recorded tick, rounded down: vs idle orders 0, 1, 2 by 12046, 12835, 13759; bot vs bot seeds 1, 2, 3 by 27923, 21236, 26861; same order 0, 1, 2 by 25748, 19049, 20398 and not a draw. The existing 18000 and 24000 bounds still apply where tighter. If a case fails: one tuning pass on `recallChannelTicks`, `plazaHealPercentPerMinute` and `bondDamagePercent` only, rerun; if it still fails, stop and report the numbers to the owner. Never widen a bound.

- [ ] **Step 1: Write the failing tests:**
  - `RecallTests.HurtHeroRecallsOnceSafe`: ThreeLanes calm, enemy hero removed, the Steady hero at the map centre at 30%, `QuietTicks` full → after one tick `Recall` with `RecallTicks == 39`; after 39 ticks it still stands where it started; after 40 it is on its plaza (`HeroRoute.OnPlaza`); after 41 its mode is `Heal`.
  - `RecallTests.AHitBreaksTheChannel`: during the channel an enemy deputy (with damage) beside it hits it → mode `Retreat`, `RecallTicks == 0`, and it walks; once 7 tiles clear and 20 ticks without a hit it recalls again.
  - `RecallTests.NoRecallNearEnemiesOrTowers`: an enemy creep 6 tiles off → `Retreat`; within range of an enemy lane tower on OneLane, nobody near → `Retreat`.
  - `RecallTests.NoRecallInsideTheOwnZone`: withdrawing inside its own zone, off the plaza → `Retreat` (it walks the last stretch).
  - `RecallTests.TeamMatesArriveOnDifferentTiles`: Badlands team 5, three heroes of player 0 recall on the same tick → three different arrival tiles, none on a building tile.
  - `RecallTests.DeathClearsThePlan`: a hero killed mid-channel (`RecallTicks` 20) and one killed while following a creep → after death `RecallTicks == 0`, `RecallArrive` false, `HasWalk` false, `FollowId == 0`; after respawn its first mode is not `Recall`.
  - `TeamMatchTests.FiveAgainstFiveRuns6000Ticks`: Badlands team 5, `BotController` on both sides, seed 1, 6000 ticks without throwing; every one of the ten heroes has `Xp > 0` or `Dealt > 0`; the same match run again has the same checksum at tick 3000 and at tick 6000.
  - `TeamMatchTests.BotSetsEveryHerosStanceAndFocus`: Badlands team 5; a bot's first think issues no hero command (Push and Steady already hold); with an enemy deputy in its zone it issues five `SetHeroFocus` with `Hero` 0..4 and `Focus = Guard`; once clear, five back to `Push`.
  - `BotTests.ThreeLanesTeamOfOneStaysWithinItsMargin`: the nine cases and bounds above, each printing its end tick and winner. It replaces round 0's `ATeamOfOneOnThreeLanesStillEndsAt9637`, which this design breaks by intent.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter RecallTests` and `--filter TeamMatchTests` — expected: compile failure (`Recall` not defined).
- [ ] **Step 3: Implement** `Recall.CountDown` in the step order, `ArrivalPoint`, the arrival in `MoveHero`; delete `ATeamOfOneOnThreeLanesStillEndsAt9637`.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh` — expected: all pass. Write the nine measured ThreeLanes ticks and the 5v5 result (who had the most xp, the checksum matching) into the bot table in `STATUS.md`. EditMode run for the `.meta` files.
- [ ] **Step 5: Commit** `Recall to the hall; a 5v5 Badlands match runs; three-lane bot results within 25%`.

---

### Task 6: The roster strip, the hero panel, Space and four models

**Files:**
- Create: `Assets/Game/View/UI/RosterStrip.cs`, `Assets/Game/View/UI/HeroNames.cs`
- Modify: `Assets/Game/View/UI/HeroPanel.cs`, `Assets/Game/View/UI/HudController.cs` (one entry), `Assets/Game/View/UI/Hud.uss` (appended block), `Assets/Game/View/Art/PlaceholderModels.Hero.cs`, `Assets/Game/View/Art/PlaceholderModels.Units.cs`, `Assets/Game/View/MatchRunner.cs`
- Test: `Assets/Game/View.Tests/RosterStripTest.cs` (new); `HeroPanelTest.cs` unchanged and passing

**Interfaces:**
- Consumes: `IHudPart` (round 0), `MatchRunner.Match/HumanPlayer/Enqueue`, `Teams.At`, `TeamSystem.Of`, `HeroState.Mode/Lane/Slot`, `SetHeroStance/SetHeroFocus` with `Hero`.
- Produces:
  - `public sealed class RosterStrip : IHudPart`: `Build` adds a `VisualElement` named `roster-strip` to the HUD root with one tile per hero of the human's team (`TeamSize` tiles, slot order), each named `roster-tile-<slot>`, showing name (`roster-name`), a health bar (`roster-hp` fill), `"Lv N"` (`roster-level`), purse in whole gold (`roster-purse`), lane (`roster-lane`, from `HeroNames.Lane`) and intent (`roster-intent`, from `HeroPanel.Intent`). A click calls `HeroPanel.Select(slot)`. The selected tile has the class `selected`; a dead hero's tile has `dead`. `Refresh` writes only what changed.
  - `HeroPanel.Slot` (`int`, starts 0), `public void Select(int slot)` (ignores slots outside the team), `public void CycleNext()`: selects the next slot (wrapping) whose hero is alive and moves the camera to it; with the whole team dead it selects the next slot and leaves the camera. `Space` calls `CycleNext`. Stance and focus buttons enqueue with `Hero = Slot`; the panel shows the selected hero.
  - `public static string HeroNames.Lane(MapDef map, int lane, bool roams)`: `"Roaming"` when roams; on a map with lanes `"North trail"`, `"Main street"`, `"South trail"` for 0, 1, 2; otherwise `"Lane"`.
  - `HeroPanel.Intent(HeroState h)`: the five existing strings unchanged; `Recall` → `"Recalling to the hall"`, `Heal` → `"Healing at the hall"`, `Rotate` → `"Joining a fight"`, `Group` → `"Waiting for the creeps"`.
  - The focus button for `Push` reads `"Lane"` when the map has lanes and `"Push"` otherwise; "Take points" is hidden when the map has no points (as today).
  - `PlaceholderModels`: `PreacherId = "preacher"`, `TinkererId = "tinkerer"`, `ProspectorId = "prospector"`, `OutlawId = "outlaw"`, `public static bool IsHeroId(string id)`. Models, each at `HeroScale`, each with the team bandana: the Preacher in a black frock coat with a white collar, a wide flat-brimmed hat and a book held out; the Tinkerer short, in a leather apron with brass goggles on the hat and a coil on its back with a glowing blue tip (`glow`); the Prospector broad and bearded under a round-crowned hat, a pickaxe over the shoulder and a lantern at the belt; the Outlaw lean in a long poncho and a low wide hat, the bandana pulled up over the face and two pistols. Distinct silhouettes at the default camera height: different heights, widths and one held prop each.
  - Minimap: no change. Round 0 already draws a ring for every hero unit.

- [ ] **Step 1: Write the failing PlayMode tests** in `RosterStripTest.cs` (each loads `Match`, sets the runner's `Layout = Badlands` and restarts, unless stated):
  - `RosterShowsOneTilePerHero`: five tiles; names `"The Marshal", "The Preacher", "The Tinkerer", "The Prospector", "The Outlaw"`; lanes `"South trail", "South trail", "Main street", "North trail", "Roaming"`; levels `"Lv 1"`; on OneLane one tile with lane `"Lane"`.
  - `ClickingATileSelectsThatHero`: click tile 3 → `hero-name` reads `"The Prospector"` and tile 3 has `selected`; click Careful → after the next tick `Heroes[Teams.First + 3].Stance` is Careful and the other four are Steady.
  - `SpaceCyclesTheTeam`: three `CycleNext` calls → `Slot` 1, 2, 3, and after each the camera looks within 2 world units of that hero's unit; with slot 2's hero dead, from slot 1 it goes to 3.
  - `SpaceWithTheWholeTeamDead`: every hero of the human's team killed → `CycleNext` does not throw, `Slot` advances by one, the camera position is unchanged, every tile has `dead`.
  - `FocusReadsLaneOnBadlands`: the Push button text is `"Lane"` and Take points is hidden; on ThreeLanes `"Push"` and visible.
  - `EveryHeroHasItsOwnModel`: for each of the five ids `PlaceholderModels.Unit(id, 0)`'s renderer bounds are taller than the deputy's by at least 20% (not the fallback), and the five body meshes' vertex counts are pairwise different.
- [ ] **Step 2: Run** `unity test . --mode PlayMode --output ~/.cache/age-of-villages/playmode.xml` — expected: the new tests fail (no `roster-strip`).
- [ ] **Step 3: Implement** `HeroNames`, `RosterStrip` and its HUD entry, the `HeroPanel` slot, selection, cycle and labels, the Hud.uss block (strip docked at the top centre, tiles 120 px wide, health fill red below 35% as the panel's), the four models and `IsHeroId`, and the `MatchRunner` team size.
- [ ] **Step 4: Run** PlayMode — expected: all pass (the existing 26 and the new 6). Run EditMode and `bash Tools/sim-test.sh` once more. Then play the scene on Badlands and save a screenshot showing the strip, a selected panel, the ten minimap rings and the five models to `docs/screenshots/roster-strip.jpg`; check that the five read apart at the default zoom.
- [ ] **Step 5: Commit** `Roster strip and per-hero panel; Space cycles the team; models for four new heroes` (with the `.meta` files and the screenshot).

---

### Task 7: README and STATUS

**Files:**
- Modify: `README.md` (a new "The hero team" section only), `docs/superpowers/STATUS.md`

- [ ] **Step 1: Write the README section**: the five heroes with role, lane, ability and bond (the Task 1 table in short); what the scorer chooses and why (the options table in one line each); recall and the plaza; how bonds tell the player where to put creeps; the roster strip, the panel, `Space`; that Farm focus and camps wait for a later round and the Outlaw roams until then.
- [ ] **Step 2: Add to STATUS**: a "Built on feature/stream-b-hero-team" entry (five heroes, abilities, bonds, recall, scorer on every layout, roster strip and panel), the test counts at the last run, the two known problems marked fixed with the test that pins each (`HeroAtHomeFightsBack`, `SteadyHeroDoesNotWalkIntoAnUnguardedTower`), the parked I2 note marked covered by the Group rule, and as open: the bot calls all five heroes home on a raid; tuning of the ability numbers waits for played matches; heroes walk the main street's creeps until stream A's lane routing is merged.
- [ ] **Step 3: Run** `bash Tools/sim-test.sh` — expected: all pass (a last check that nothing moved).
- [ ] **Step 4: Commit** `Document the hero team`.
