# Stream C — Town Tech Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** There is always something worth spending on: hall tiers, building levels 1 to 3, research, a one-way watchtower upgrade and star fusion, each bought on a card, and bought by the bot too.

**Architecture:** Every new rule lives in `Assets/Game/Sim/Tech/` behind round 0's `TechSystem`. State sits in `TechState`: one `TechPlayer` per player (hall tier, research done, a star per board slot, the forge) and one `BuildingTech` per building that has a level above 1 or a job running. Numbers sit in `TechRules` (the `"tech"` block of defs.json) plus a few fields on `BuildingDef`. Effects are read through one lookup class, `TownTech`, from the places that already compute each number (housing, output, tokens, spawn stats, tower shots, unit range and speed). With nothing bought every number is exactly what it is today, so `OneLane` and `ThreeLanes` results do not move. A watchtower upgrade swaps the building's `Def` for a tower def marked `upgradeOf`, so range, cooldown, hero avoidance and the model follow from the def with no extra lookups.

**Tech Stack:** Unity 6000.7.0f1, plain C# simulation in `Assets/Game/Sim` (no Unity types), NUnit tests in `Assets/Game/Sim.Tests` run by `bash Tools/sim-test.sh [--filter Name]`, UI Toolkit view in `Assets/Game/View`, PlayMode tests in `Assets/Game/View.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-13-builder-behind-the-team-master-design.md` (§6 "Star fusion" and "Army research", §8 without the new support buildings, §17), built on `docs/superpowers/plans/2026-12-13-round0-shared-shapes.md` (all four tasks assumed done).

**Not in this stream:** the support buildings (Depot, Doc's Office, Training Yard, Stagecoach Station, Telegraph Office, Bank), hero items and the Hero Shop, Hauler carts, gathering, hero and lane rules. **Traits stay counted as today**: over the whole board's active slots, read once per wave at spawn. Per-lane trait counting waits.

## Global Constraints

From `docs/superpowers/CONSTRAINTS.md`, verbatim:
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

For this stream:
- Commit messages end with `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>`. Never `git add -A`; add files by name.
- Do not commit `Assets/Settings/*RPAsset.asset` or anything under `Assets/Game/View/Art/Generated/`.
- New `.cs` files get their `.meta` from a Unity run (`unity test . --mode EditMode --output ~/.cache/age-of-villages/editmode.xml`); never write a `.meta` by hand. Only one Unity process may run per project folder; this worktree has its own.
- Existing tests on `OneLane` and `ThreeLanes` keep passing, including the pinned bot results (`ThreeLanes` bot vs idle, order 0, ends at tick 9637).
- Tests first for every sim rule; each refusal case of each new command; checksum coverage for all new state; one PlayMode test per new panel or control.
- All state goes in `TechState`; all command handling in `TechSystem.Apply`, per-tick work in `TechSystem.Step`, checksum in `TechSystem.Checksum`, defs checks in `TechSystem.Validate`, HUD in `IHudPart` classes.

## Shared-file edits

Each is additive or a single marked line, for the hand merge:
- `Sim/Core/Commands.cs` — at the end, under `// Stream C`: `BuyHallTier`, `BuyLevel`, `StartResearch`, `UpgradeTower`, `FuseTokens`, `MoveBoardToken`.
- `Sim/Core/MatchState.cs` — three fields on `Unit`: `Star`, `PlainMaxHp`, `PlainDamage` (checksummed in `TechSystem.Checksum`, not in `Match.Checksum`).
- `Sim/Core/Match.cs` — `SetSlot`'s body becomes one call, `Board.Place(State, Defs, player, slot, unitDef)`. Nothing else.
- `Sim/Defs/GameDefs.cs` — on `BuildingDef`: `int hallTier`, `string upgradeOf`, `int towerCreepBonusPercent`, `int towerHeroBonusPercent`, `bool towerPrefersHeroes`. Fields on round 0's `TechRules` (in `Sim/Tech/`, not shared).
- `Assets/Game/Data/Resources/defs.json` — the `"tech"` block; two new building entries (`gatlingtower`, `sharpshootertower`). No existing entry changes.
- `Sim/War/WaveSystem.cs` — inside `SpawnWave` only: star cost multiplier, the stat lines, three new unit fields.
- `Sim/War/CombatSystem.cs` — inside `TowerTurn` the damage line becomes `TownTech.TowerDamage(...)`; inside `TowerTarget` the tier line gains the `towerPrefersHeroes` case. Nothing outside those two methods.
- `Sim/War/UnitStats.cs` — `Of` returns `TownTech.UnitDefOf(...)` for a creep (heroes unchanged).
- `Sim/Bot/BotController.cs` — `public bool? BuysTech`, `public bool BuysTechOn(MatchState)`, one call `BuyTech(s, d, output)` at the end of `Think`, the new private method, and `Board.TokensPlaced` call site in `FillBoard` moved to the new signature.
- `View/UI/HudController.cs` — three entries in the stream C line of the `IHudPart[] parts` array (`BuyPanel`, `LevelPips`, `StarBadges`); in `FillInfoCard` the hp, housing and tower damage lines read `TownTech`; one `case PlacementResult.NeedsTier` in the refusal text switch.
- `View/Art/PlaceholderModels.Buildings.cs` — two `case` lines (`gatlingtower`, `sharpshootertower`) and their two model methods.
- `View/UI/Hud.uss` — one block at the end under `/* Stream C */`.

Stream C's own files (A and B do not edit them): `Sim/Tech/*`, `Sim/War/Board.cs`, `Sim/Town/*` (here `Placement.cs`, `PopulationSystem.cs`, `EconomySystem.cs`), `View/UI/BoardPanel.cs`, `View/UI/WaveTimer.cs`, `View/UI/OutputText.cs`, `View/UI/BuildBar.cs`, `View/World/BuildingViews.cs`, `View/World/OverlayView.cs` (hp bar only), `View/World/UnitViews.cs` (scale at create only), new view files.

**Note for the merger:** `HeroAi.UnderTower` already reads `d.buildings[tower.Def].towerRange`, so an upgraded tower's range reaches stream B's hero code with no edit.

## Review Focus

1. **A power cut on a Tesla Workshop counts as losing it** (today's rule for tokens), so fused Sparkers break by the take-back rule. That is harsh but predictable. When power comes back, the tokens return as 1★. Pinned by `UnpoweredWorkshopsTakeBackFusedSparkers` in Task 3.
2. **Fusing while the three creeps are alive.** The two emptied slots' creeps stay on the field and stay enlisted until they die, as a cleared slot's creep does today, and the kept slot fields nothing until the forge is done. Pinned by `FusingLeavesLivingCreepsOnTheField` in Task 3.
3. **A building lost mid-job.** Its job and level go with it, with no refund. A Smithy lost mid-forge pauses the forge; it does not cancel it. Pinned by `ALostBuildingTakesItsJobAndLevel` (Task 1) and `ForgePausesWithoutAStaffedSmithy` (Task 3).
4. **Research landing on wounded creeps** raises their max hp and their hp by the same amount, never above the new max. Heroes are untouched. A test-spawned unit with no plain stats is treated as having none bought. Pinned by `ResearchReachesLivingCreeps` (Task 2).
5. **Two purchases in one tick on one building.** The second is refused as `Busy` and charges nothing. Pinned by `ASecondJobOnABusyBuildingIsRefused` (Task 2).

## Board rules with stars (decided here; Tasks 3, 4 and 6 build them)

- **Storage.** `PlayerState.BoardSlots[slot]` keeps the unit def index (or −1). The star is kept apart, in `TechState.Players[p].Stars[slot]` (1, 2 or 3; 1 for an empty slot). `Board.Star(s, p, slot)` reads it. A k★ token has **weight** `fuseCount^(k−1)`: 1, 3, 9. It stands for that many tokens.
- **Owned vs placed.** `TokensOwned` stays per building: `tokensPerMilitaryBuilding + levelTokens × (level − 1)` for each complete unlocking building (powered when it needs power). `TokensPlaced` becomes the **sum of weights** of the slots holding that unit. The rule "placed ≤ owned" is unchanged, so placing, the tray and the bot keep working with the new signature `TokensPlaced(MatchState s, GameDefs d, int player, int unitDef)`. The old `TokensPlaced(PlayerState, int)` is removed so every caller is found by the compiler.
- **Auto-enlist.** Unchanged. Gained tokens are counted in 1★ tokens and go on as 1★ (their slot's star is set to 1). `HeldBack` is clipped to `owned − placed` (weighted), as today.
- **Enlisting and slots.** Unchanged. A filled, active slot needs one recruit whatever its star, so a fused token takes one slot and one person. A slot whose token is **forging** is inactive: no recruit, no spawn.
- **Respawn and wave cost.** A slot spawns when it is active and has no living unit, as today. It pays `weight × costFood` and `weight × costGold`. Without both it waits, unpaid, as today.
- **Stats.** `starPercent[k−1]` (100, 180, 320) multiplies hp and damage at spawn (formula in Task 2 and Task 3). The creep's `Unit.Star` is set.
- **Traits.** They count active slots, as today, so a fused token counts once.
- **Fusing** (`FuseTokens { Slot }`). The slot's token (unit u, star k < 3, not forging) plus the two other slots holding u at star k (taken from the highest slot index down) make one token of star k+1 in the named slot. The other two slots are emptied. Their living creeps stay. The kept slot forges for `fuseTicks[k]` ticks. The forge needs a complete, staffed Smithy of level ≥ `fuseSmithyLevel[k]` (1 for 2★, 2 for 3★) and pauses without one. A player forges one token at a time.
- **Moving** (`MoveBoardToken { From, To }`). Swaps the two slots' unit and star. `SlotUnitId` stays with the slot, as today's clear-and-set did. The view's drag uses it in place of the three `SetBoardSlot` commands. `SetBoardSlot` with −1 on a fused slot empties it, and its weight returns as spare 1★ tokens (the fusion is lost). `SetBoardSlot` with a unit places a 1★. A forging slot refuses both commands.
- **Take-back** (in `Board.Refresh`, when placed > owned for a unit). While there is excess: clear the highest-index 1★ slot of that unit (excess − 1). With no 1★ left, take its fused slot with the lowest star, highest index first. Clear it. If its weight w is more than the excess, put `w − excess` back as pieces, largest star first (weight 6 gives 2★ + 2★, weight 2 gives 1★ + 1★): the first piece into the same slot, the rest into `EmptySlot` order for the unit's preferred row. A piece with no empty slot is not placed, and its tokens stay spare. If the broken slot was forging, the forge is cancelled.

## Starting numbers (all in defs.json "tech" unless marked)

| What | Value |
|---|---|
| `maxLevel` | 3 |
| `levelCostPercent` / `levelTicksPercent` (entry L−1 is the price of level L, of the def's own cost and buildTicks) | [0, 75, 125] / [0, 100, 150] |
| `levelHpPercent`, `levelOutputPercent`, `levelHousingPercent`, `levelTokens`, `levelTowerDamagePercent` (per level above 1) | 30, 25, 40, 1, 25 |
| A level L needs hall tier ≥ L | (rule) |
| `hallTiers` (name, wood, gold, ticks) | Town Hall 0/0/0; Town 200/250/900; Boomtown 400/500/1200 |
| `starPercent`, `fuseCount`, `fuseTicks`, `fuseSmithyLevel` | [100,180,320], 3, [0,300,600], [0,1,2] |
| Weapons I/II/III (smithy, CreepDamage all +15 each, tier 1/2/3) | 60w 80g 300t / 100w 160g 450t / 150w 260g 600t, each requires the previous |
| Coats I/II/III (smithy, CreepHp all +15 each) | same prices and tiers as Weapons |
| Tin stars (sheriff, CreepHp deputy +25, tier 1) | 60w 100g 400t |
| Long barrels (range, CreepRange gunslinger +25, tier 1) | 60w 120g 400t |
| Fresh horses (stable, CreepSpeed rider +25, tier 1) | 80w 140g 400t |
| Overcharge (teslaworkshop, CreepDamage sparker +25, tier 2) | 80w 200g 500t |
| Reinforced lane towers (townhall, LaneTowerHp +40, tier 2) | 150w 200g 600t |
| `gatlingtower` (building def): upgradeOf watchtower, hallTier 2 | 80w 150g, buildTicks 200, hp 600, range 4500, damage 8, cooldown 4, creep +50, hero −50 |
| `sharpshootertower` (building def): upgradeOf watchtower, hallTier 2 | 80w 180g, buildTicks 200, hp 550, range 8000, damage 45, cooldown 30, creep −25, hero +100, prefersHeroes |

Both tower defs: category `Defence`, 1×1, workers 0, the watchtower's `TowerDamage`/`Powered` modifier row. Every existing building keeps `hallTier` 0 (no gate), so no build order changes. Research and levels need staffing only on a building whose def takes workers. Overcharge's "needs power" follows from that: an unpowered Tesla Workshop has 0 workers.

---

### Task 1: Hall tiers and building levels

**Files:**
- Create: `Assets/Game/Sim/Tech/TechDefs.cs` (`HallTierDef`, `ResearchDef`), `Assets/Game/Sim/Tech/TownTech.cs`, `Assets/Game/Sim/Tech/TechJobs.cs`
- Modify: `Assets/Game/Sim/Tech/TechSystem.cs`, `Assets/Game/Sim/Defs/GameDefs.cs` (`BuildingDef.hallTier`), `Assets/Game/Sim/Core/Commands.cs`, `Assets/Game/Sim/Town/Placement.cs`, `Assets/Game/Sim/Town/PopulationSystem.cs`, `Assets/Game/Sim/Town/EconomySystem.cs`, `Assets/Game/Sim/War/Board.cs` (`TokensOwned`), `Assets/Game/Sim/War/CombatSystem.cs` (`TowerTurn` damage line), `Assets/Game/Data/Resources/defs.json`
- Test: `Assets/Game/Sim.Tests/TechLevelTests.cs` (new)

**Interfaces:**
- Consumes: round 0's `TechState`, `TechRules`, `TechSystem.{Init,Step,Apply,Checksum,Validate}`, `MatchState.Tech`, `GameDefs.tech`.
- Produces:
  - `TechState { public TechPlayer[] Players; public List<BuildingTech> Buildings; }` (Buildings in order of first purchase).
  - `TechPlayer { public int HallTier = 1; public bool[] Done; public int[] Stars; public int ForgeSlot = -1, ForgeTicks, ForgeTotal; internal UnitDef[] Effective; }`. `Done` is sized to the research list, `Stars` to the board (all 1). `Effective` is derived from `Done` and left out of the checksum (Task 2 fills it).
  - `public enum TechJob : byte { None, Level, Research, Upgrade, Tier }`; `BuildingTech { public int BuildingId, Level = 1; public TechJob Job; public int JobWhat, JobTicks, JobTotal; }`. JobWhat is the target level, research index, target def or target tier.
  - `public enum TechResult : byte { Ok, Unknown, NotOwned, Unfinished, NoLevels, MaxLevel, NeedsTier, NeedsStaff, Busy, CannotAfford, AlreadyDone, NeedsResearch, InProgressElsewhere, WrongBuilding, NotATower, NotAnUpgrade, MaxTier, NoToken, MaxStar, TooFew, NeedsSmithy, NeedsSmithyLevel, Forging }`
  - `public struct TechPrice { public int Wood, Gold, Ticks; }` (whole units).
  - `TechRules` fields: `int maxLevel, levelHpPercent, levelOutputPercent, levelHousingPercent, levelTokens, levelTowerDamagePercent; List<int> levelCostPercent, levelTicksPercent; List<HallTierDef> hallTiers;`. `HallTierDef { string name; int costWood, costGold, ticks; }`.
  - Commands: `BuyHallTier { }` and `BuyLevel { int BuildingId; }`.
  - `public static class TownTech`: `int HallTier(MatchState s, int player)`; `int MaxTier(GameDefs d)` (hallTiers count, or 1); `BuildingTech Entry(MatchState s, int buildingId)` (null when none); `int Level(MatchState s, Building b)` (1 when none); `bool Levels(GameDefs d, Building b)` (a player-placed building: not the hall, laneTier 0); `TechPrice TierPrice(GameDefs d, int tier)`; `TechPrice LevelPrice(GameDefs d, int buildingDef, int level)`; `TechResult CheckTier(MatchState s, GameDefs d, int player)`; `TechResult CheckLevel(MatchState s, GameDefs d, int player, int buildingId)`; `int MaxHp(MatchState s, GameDefs d, Building b)`; `int Housing(MatchState s, GameDefs d, Building b)`; `int LevelOutputPercent(MatchState s, GameDefs d, Building b)`; `int TokensOf(MatchState s, GameDefs d, Building b)`; `int TowerDamage(MatchState s, GameDefs d, Building b, Unit target)`.
  - `PlacementResult.NeedsTier` (appended last).

Rules: `CheckTier` checks, in order, `MaxTier`, `Busy` (the hall has a job), `CannotAfford`. `CheckLevel` checks, in order, `Unknown`, `NotOwned`, `Unfinished`, `NoLevels`, `MaxLevel`, `NeedsTier`, `NeedsStaff`, `Busy`, `CannotAfford`. A job is paid in full when it starts. It gains one tick per `TechSystem.Step` while the building is complete and (its def takes no workers, or `Workers > 0`). It completes on the step where `JobTicks` reaches `JobTotal`. Completing a level sets `Level` and adds `def.hp × levelHpPercent / 100` to `Hp`. Completing a tier sets `HallTier`. `TechSystem.Step` first drops entries whose building is no longer in `s.Buildings`. `MaxHp = def.hp × (100 + levelHpPercent × (Level − 1)) / 100`. Task 2 adds the lane tower term. Housing, output and tower damage use the same "× (100 + percent × (Level − 1)) / 100" shape. `TowerDamage = def.towerDamage × (100 + Modifiers TowerDamage + levelTowerDamagePercent × (Level − 1)) / 100`, never below 0. `EconomySystem.OutputPercent` adds `LevelOutputPercent`. `PopulationSystem` adds `Housing` in place of `def.housing`. `Board.TokensOwned` sums `TokensOf`. `Placement.Validate` returns `NeedsTier` when `def.hallTier > HallTier`, checked after `UnknownBuilding` and before `OutOfMap`.

- [ ] **Step 1: Write the failing tests** in `TechLevelTests.cs` (OneLane, `TestWorld.NoHeroes`, `Population` set to 30 where workers are needed):
  - `ANewTownIsTier1WithNoJobs`: `HallTier` 1 for both; `Tech.Buildings.Count == 0`; `Level(hall) == 1`; `Stars` all 1, length 18; `Done.Length == defs.tech.research.Count`.
  - `BuyingTownTakesWoodGoldAndTime`: `TestWorld.Give(m, 0, 500, 500, 500)`, enqueue `BuyHallTier`; after 1 tick Wood 300000 and Gold 250000 (no producers, so the stock moves only by the purchase); after 899 ticks `HallTier == 1`; after 900, `== 2`, and the hall's entry `Job == None`.
  - `TierRefusals`: `MaxTier` with `HallTier = 3`; `Busy` while the tier job runs (a second `BuyHallTier` charges nothing); `CannotAfford` with gold 249. Each asserts `CheckTier` returns the result and that wood and gold are unchanged one tick after the command.
  - `LevelTwoNeedsTown`: a complete house; `CheckLevel == NeedsTier` at tier 1. At tier 2, `BuyLevel` costs 30 wood and 0 gold, and `Level` is 2 after 100 ticks; level 3 (at tier 3) costs 50 wood and takes 150 ticks.
  - `LevelRefusals`, each with stocks unchanged: `Unknown` (id 9999), `NotOwned` (the enemy's house), `Unfinished` (a house with `Complete = false`), `NoLevels` (the hall; a lane tower), `MaxLevel` (entry at level 3), `NeedsStaff` (sheriff after `SetWorkers` to 0), `Busy` (a level job running), `CannotAfford`.
  - `ALevelJobPausesWhileUnstaffed`: sheriff level 2 job (150 ticks); after 50 ticks set workers to 0; 100 more ticks leave `JobTicks` at 50; staffed again, it completes 100 ticks later.
  - `LevelsRaiseHousing`: house at level 2 makes `PopulationCap` 8 + 7 = 15; at level 3, 17.
  - `LevelsRaiseOutput`: a fully staffed, unpowered farm with no windmill: `BuildingOutputPerMinute` 60000 at level 1, 75000 at level 2, 90000 at level 3.
  - `LevelsAddTokens`: sheriff `TokensOwned(deputy)` 3, then 4, then 5; after the level-2 job the fourth deputy is on the board by auto-enlist.
  - `LevelsRaiseTowerDamage`: an unpowered watchtower's shot takes 12 hp off an enemy deputy at level 1, 15 at level 2, 18 at level 3.
  - `LevelsAddThirtyPercentHealth`: a sheriff at full hp (600) is at 780 with `MaxHp` 780 after level 2; one damaged to 500 is at 680.
  - `ALostBuildingTakesItsJobAndLevel`: a level-2 sheriff with a level-3 job running; set `Hp = 0` and tick twice; no entry with its id; stocks not refunded.
  - `ATierGateRefusesPlacement`: with `defs.buildings[stable].hallTier = 2` on a defs copy, `Placement.Validate` gives `NeedsTier` at tier 1 and `Ok` at tier 2.
  - `TierAndLevelsAreInTheChecksum`: two identical matches; changing `HallTier`, an entry's `Level` or `JobTicks` in one gives different checksums.
  - `TechDefsValidate`: the shipped defs give no errors. A `levelCostPercent` of the wrong length, a first entry above 0, a `hallTiers[0]` with a cost, or a building with `hallTier` 4 each give one error.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter TechLevelTests`. Expected: compile failure (`TownTech` not defined).
- [ ] **Step 3: Implement** the types, `TechSystem.Init` (sizes the arrays), `Apply` for the two commands (`Check*` then `TechJobs.StartTier`/`StartLevel`), `Step` (prune, then `TechJobs.Step`), `Checksum` (per player: `HallTier`, `Done` length and values, `Stars` length and values, `ForgeSlot`, `ForgeTicks`, `ForgeTotal`; then `Buildings.Count` and each entry's six fields), `Validate`, the four Town/War read sites, and the defs.json `tech` block with the levels and `hallTiers` from the table.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored as before (the 9637 test among them).
- [ ] **Step 5: Commit** `TechLevelTests.cs`, the three new `Sim/Tech` files, and the modified files by name: `Add hall tiers and building levels`.

---

### Task 2: Research and watchtower upgrades

**Files:**
- Modify: `Assets/Game/Sim/Tech/TechDefs.cs`, `TownTech.cs`, `TechJobs.cs`, `TechSystem.cs`; `Assets/Game/Sim/Core/Commands.cs`, `Assets/Game/Sim/Core/MatchState.cs` (`Unit.PlainMaxHp`, `Unit.PlainDamage`), `Assets/Game/Sim/Defs/GameDefs.cs` (the four tower fields), `Assets/Game/Sim/War/WaveSystem.cs` (`SpawnWave` stat lines), `Assets/Game/Sim/War/UnitStats.cs`, `Assets/Game/Sim/War/CombatSystem.cs` (`TowerTurn`, `TowerTarget`), `Assets/Game/Sim/Town/Placement.cs`, `Assets/Game/Data/Resources/defs.json`
- Test: `Assets/Game/Sim.Tests/TechResearchTests.cs`, `Assets/Game/Sim.Tests/TowerUpgradeTests.cs` (new)

**Interfaces:**
- Consumes: Task 1's `TownTech`, `TechJobs`, `BuildingTech`, `TechResult`, `TechPrice`.
- Produces:
  - `ResearchDef { string id, name, building, requires, stat, unit; int hallTier, costWood, costGold, ticks, amount; }`, where stat is `CreepHp`, `CreepDamage`, `CreepRange`, `CreepSpeed` or `LaneTowerHp`, unit "" means every creep, and amount is a percent. `TechRules.research` (`List<ResearchDef>`).
  - Commands `StartResearch { int BuildingId; int Research; }` (an index into `tech.research`) and `UpgradeTower { int BuildingId; int Into; }` (a building def index).
  - `TownTech`: `bool Done(MatchState s, int player, int research)`; `int ResearchIndex(GameDefs d, string id)`; `int ResearchPercent(MatchState s, GameDefs d, int player, string stat, int unitDef)` (sum of done amounts with that stat and unit "" or that unit's id; unitDef −1 for lane towers); `TechPrice ResearchPrice(GameDefs d, int research)`; `TechResult CheckResearch(MatchState s, GameDefs d, int player, int buildingId, int research)`; `void ResearchSoldBy(GameDefs d, int buildingDef, List<int> into)`; `TechPrice UpgradePrice(GameDefs d, int intoDef)`; `TechResult CheckUpgrade(MatchState s, GameDefs d, int player, int buildingId, int intoDef)`; `void UpgradesOf(GameDefs d, int buildingDef, List<int> into)`; `UnitDef UnitDefOf(MatchState s, GameDefs d, int owner, int unitDef)`.
  - `BuildingDef.upgradeOf` (a building id, or ""), `towerCreepBonusPercent`, `towerHeroBonusPercent`, `towerPrefersHeroes`.
  - `Unit.PlainMaxHp`, `Unit.PlainDamage`: the creep's hp and damage before research.

Rules:
- `CheckResearch` order: `Unknown` (index out of range), `NotOwned`, `Unfinished`, `WrongBuilding` (def id ≠ research building), `AlreadyDone`, `InProgressElsewhere` (any building of the player researching it), `NeedsResearch`, `NeedsTier`, `NeedsStaff`, `Busy`, `CannotAfford`.
- `CheckUpgrade` order: `Unknown`, `NotOwned`, `Unfinished`, `NotATower` (the def is not the `upgradeOf` of any def), `NotAnUpgrade` (`Into` is not a def whose `upgradeOf` is this def's id), `NeedsTier` (the into def's `hallTier`), `Busy`, `CannotAfford`.
- Completing research sets `Done`, rebuilds that player's `Effective`, and rescales every living, non-hero unit of the player: `newMax = max(1, Plain × (100 + ResearchPercent(CreepHp, def)) / 100)`, `Hp += newMax − MaxHp`, `MaxHp = newMax`, `Damage = max(1, PlainDamage × (100 + CreepDamage%) / 100)`. A unit with `PlainMaxHp == 0` first takes `PlainMaxHp = MaxHp` and `PlainDamage = Damage`. `LaneTowerHp` adds `def.hp × amount / 100` to each standing own lane tower (laneTier 1 or 2). `MaxHp` gains that term for lane towers.
- Spawn stats in `SpawnWave` (star 1 until Task 3). `plainHp = max(1, Scale(Scale(Scale(def.hp, 100 + traitHp), starPercent), creepPercent))`, `MaxHp = max(1, Scale(plainHp, 100 + ResearchPercent(CreepHp)))`. Damage is the same with `100 + traitDamage + unlocker` and `CreepDamage`. With nothing bought this is exactly today's value.
- `UnitDefOf` returns `d.units[unitDef]` itself unless the player has done research with stat `CreepRange` or `CreepSpeed` for it. It then returns the player's cached copy in `Effective` with `range` and `speed` scaled by `(100 + percent) / 100`, the other fields copied. `UnitStats.Of` uses it for every non-hero, so CombatSystem and MovementSystem pick up range and speed with no edit.
- Completing an upgrade sets `b.Def = Into` and `Hp += intoDef.hp − oldDef.hp` (at least 1). Level and cooldown are kept.
- `TowerDamage` adds the target-kind bonus: `base × (100 + (target.IsHero ? towerHeroBonusPercent : towerCreepBonusPercent)) / 100`, never below 0. In `TowerTarget`, a tower with `towerPrefersHeroes` (not a lane tower) ranks every hero tier 0 and every creep tier 1.
- `Placement.Validate` returns `UnknownBuilding` for a def with `upgradeOf` set.
- Validate: research ids unique, building known, requires empty or known, stat in the set, unit empty or known, `hallTier` 0..MaxTier, ticks and amount ≥ 0. `upgradeOf` empty or a known def with no `upgradeOf` of its own, the same width and height, and `towerDamage > 0`.

- [ ] **Step 1: Write the failing tests.** In `TechResearchTests.cs` (OneLane, `NoHeroes`, Population 30, a complete staffed Smithy, sheriff, range, stable, generator plus Tesla Workshop as needed):
  - `ResearchIsPaidUpFrontAndTakesTime`: Weapons I takes 60000 wood and 80000 gold on the first tick; `Done` after 300 ticks, not after 299.
  - `ResearchRefusals`, each with stocks unchanged: `Unknown` (−1 and `Count`), `NotOwned`, `Unfinished`, `WrongBuilding` (Weapons I at the sheriff), `AlreadyDone`, `InProgressElsewhere` (a second Smithy), `NeedsResearch` (Weapons II without I, at tier 2), `NeedsTier` (Weapons II at tier 1 with I done), `NeedsStaff`, `Busy` (a level job on the Smithy), `CannotAfford`.
  - `ASecondJobOnABusyBuildingIsRefused`: Weapons I and Coats I enqueued for one Smithy in the same tick; only Weapons I runs and only 60 wood and 80 gold are taken.
  - `CoatsRaiseNewDeputies`: a lone deputy spawns at `MaxHp` 96 with nothing bought; 110 after Coats I; 134 after Coats I and Tin stars; `PlainMaxHp` 96 in all three.
  - `ResearchReachesLivingCreeps`: a living deputy with `MaxHp` 96, `Hp` 50; when Coats I completes, `MaxHp` 110 and `Hp` 64. The enemy's deputy and both heroes (in a match with heroes) are unchanged. A `TestWorld.SpawnUnit` deputy is rescaled from its own `MaxHp`.
  - `WeaponsRaiseDamage`: a gunslinger's `Damage` is 8; after Weapons I it is 9, both for the living one and for the next one spawned.
  - `LongBarrelsLengthenGunslingerRange`: `UnitStats.Of` for player 0's gunslinger has range 5000, player 1's 4000, and `defs.units[gunslinger].range` is still 4000. Before the research `UnitStats.Of` returns the same reference as `defs.units[gunslinger]`.
  - `FreshHorsesSpeedUpRiders`: speed 275.
  - `OverchargeNeedsAPoweredWorkshop`: `NeedsStaff` while the workshop is unpowered. Once powered and staffed, research runs and a sparker's `Damage` goes from 9 to 11.
  - `ReinforcedLaneTowers`: at tier 2, the hall's research raises each of player 0's lane towers by 2000 (outer) and 2800 (inner) hp, `MaxHp` 7000 and 9800. Player 1's towers are unchanged.
  - `ResearchIsInTheChecksum`: changing one `Done` flag, a unit's `PlainMaxHp` or a unit's `PlainDamage` changes the checksum.

  In `TowerUpgradeTests.cs` (tier 2 unless stated):
  - `AWatchtowerBecomesAGatlingTower`: an upgrade into `gatlingtower` takes 80 wood and 150 gold; `Def` is still the watchtower after 199 ticks and the gatling after 200. Undamaged it is at 600 hp; damaged to 400 before, it is at 500. A level-2 watchtower stays level 2.
  - `GatlingShredsCreepsAndTicklesHeroes`: `TowerDamage` 12 against a deputy, 4 against a hero, and one real shot takes 12 off a deputy.
  - `SharpshooterPrefersHeroesAndHitsHard`: with a creep nearer and a hero farther, both in range, `TowerTarget` picks the hero. Damage is 90 against the hero and 33 against the creep. It hits a hero 7.5 tiles away.
  - `UpgradeRefusals`, each with stocks unchanged: `Unknown`, `NotOwned`, `Unfinished`, `NotATower` (a house; a gatling tower), `NotAnUpgrade` (`Into` = watchtower, outertower, house, −1), `NeedsTier` (tier 1), `Busy`, `CannotAfford`.
  - `UpgradeDefsCannotBePlaced`: `Placement.Validate` gives `UnknownBuilding` for both upgrade defs.
  - `UpgradeAndResearchDefsValidate`: an unknown `upgradeOf`, a 2×2 upgrade of the 1×1 watchtower, a research with an unknown building, an unknown `requires`, stat `"Mana"` or unit `"ghost"` each give one error.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter "TechResearchTests|TowerUpgradeTests"`. Expected: compile failure.
- [ ] **Step 3: Implement** the defs, lookups, checks, jobs and the read sites above. `TechSystem.Checksum` gains `s.Units.Count` and, per unit, `PlainMaxHp` and `PlainDamage`. Add the research list and the two tower defs to defs.json.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored.
- [ ] **Step 5: Commit** the two test files and the modified files by name: `Add research and watchtower upgrades`.

---

### Task 3: Star fusion on the board

**Files:**
- Create: `Assets/Game/Sim/Tech/Fusion.cs`
- Modify: `Assets/Game/Sim/War/Board.cs`, `Assets/Game/Sim/Tech/TechSystem.cs`, `Assets/Game/Sim/Tech/TechDefs.cs`, `Assets/Game/Sim/Core/Commands.cs`, `Assets/Game/Sim/Core/MatchState.cs` (`Unit.Star`), `Assets/Game/Sim/Core/Match.cs` (`SetSlot` body), `Assets/Game/Sim/War/WaveSystem.cs` (`SpawnWave`), `Assets/Game/Sim/Bot/BotController.cs` (`TokensPlaced` call site), `Assets/Game/View/UI/BoardPanel.cs` (`TokensPlaced` call sites only, so the view compiles), `Assets/Game/Data/Resources/defs.json`
- Test: `Assets/Game/Sim.Tests/FusionTests.cs` (new)

**Interfaces:**
- Consumes: Task 1's `TechPlayer.Stars`/`Forge*`, `TownTech.Level`, `TechResult`; Task 2's spawn formula.
- Produces:
  - `TechRules`: `int fuseCount; List<int> starPercent, fuseTicks, fuseSmithyLevel;` (index = star − 1).
  - Commands `FuseTokens { int Slot; }` and `MoveBoardToken { int From, To; }`.
  - `Board`: `int Star(MatchState s, int player, int slot)`; `int Weight(GameDefs d, int star)`; `int TokensPlaced(MatchState s, GameDefs d, int player, int unitDef)` (replaces the old one); `int Matches(MatchState s, int player, int slot)` (other slots with the same unit and star, not forging); `void Place(MatchState s, GameDefs d, int player, int slot, int unitDef)` (today's `SetSlot` rule, plus star 1 and the forging refusal); `bool Move(MatchState s, GameDefs d, int player, int from, int to)`. `Refresh` gains the take-back rule and forging slots are inactive.
  - `public static class Fusion`: `TechResult Check(MatchState s, GameDefs d, int player, int slot)` (order: `Unknown`, `NoToken`, `Forging` (a forge runs), `MaxStar`, `TooFew`, `NeedsSmithy`, `NeedsSmithyLevel`); `bool Forging(MatchState s, int player, int slot)`; `int StarPercent(GameDefs d, int star)` (100 when the list is missing). Internal: `Start` and `Step` (called from `TechSystem.Step` after the jobs).
  - `Unit.Star` (1 to 3 for a wave creep; 0 for anything else).
  - Wave cost: `weight × costFood` and `weight × costGold`. Stats use `StarPercent`.

The rules are in "Board rules with stars" above. `TechSystem.Checksum` adds `Star` to the per-unit loop Task 2 started.

- [ ] **Step 1: Write the failing tests** in `FusionTests.cs`. Use OneLane, `NoHeroes`, Population 40 and plenty of stock, sheriffs for tokens, and a complete, staffed Smithy unless stated. Where a test needs a fused token or a level as a starting point, it may write `Stars`, `BoardSlots` or a `BuildingTech` entry's `Level` directly.
  - `WeightsAreOneThreeNine`: `Weight` 1, 3, 9.
  - `ThreeDeputiesFuseIntoATwoStar`: deputies in slots 0, 1 and 2; `FuseTokens { Slot = 1 }` leaves slot 1 a deputy at star 2 that is forging, slots 0 and 2 empty, `TokensPlaced` 3 and `ForgeTotal` 300. The forge is done after 300 ticks (`ForgeSlot == -1`).
  - `FuseTakesTheOtherMatchesFromTheBack`: two sheriffs, deputies in slots 0, 1, 2, 6 and 7. Fusing slot 0 empties 7 and 6 and leaves 1 and 2.
  - `FuseRefusals`, each leaving the board and the forge unchanged: `Unknown` (−1, 18), `NoToken`, `TooFew` (only two matching tokens on the board), `MaxStar`, `Forging` (a second fuse during a forge), `NeedsSmithy` (none; one unstaffed), `NeedsSmithyLevel` (three 2★ with a level-1 Smithy).
  - `AForgingTokenDoesNotFightOrEnlist`: while forging the slot is inactive, no unit spawns from it and `Enlisted` leaves it out. After the forge, the next wave spawns a 2★ deputy with `Star` 2, `MaxHp` 172, `Damage` 10, and takes 12 food and 18 gold.
  - `AThreeStarCostsNineAndHits320`: a 3★ deputy spawns with `MaxHp` 307 and `Damage` 19, paying 36 food and 54 gold. With 35 food it waits and pays nothing.
  - `ForgePausesWithoutAStaffedSmithy`: `ForgeTicks` stops while the Smithy has 0 workers and while it is destroyed; it resumes with a staffed Smithy.
  - `AFusedTokenTakesOneSlotAndOnePerson`: one 2★ slot with no living unit gives `Enlisted` 1.
  - `AFusedUnitCountsOnceForTraits`: a 2★ gunslinger alone gives Lawman 0%; with a 1★ gunslinger as well, 15%.
  - `AutoEnlistAddsOneStars`: after a fusion, the sheriff's level-2 token goes on as 1★ in the first empty front slot.
  - `HeldBackCountsByWeight`: with owned 6 and a 2★ plus three 1★ placed, `HeldBack` is clipped to 0.
  - `LostBuildingTakesLooseOnesFirst`: two sheriffs, a 2★ in slot 0 and 1★ in slots 1 to 3. Destroying one sheriff empties slots 3, 2 and 1 and keeps slot 0 at 2★.
  - `AFusedTokenBreaksIntoWhatIsLeft`: a level-3 sheriff plus a level-1 sheriff (8 tokens), 2★ in slots 0 and 1, 1★ in slots 2 and 3. Destroying the level-1 sheriff leaves slot 0 2★, slot 1 1★, slot 2 1★, the rest empty, placed 5.
  - `AThreeStarBreaksIntoTwoTwoStars`: three sheriffs and a 3★ in slot 0. Destroying one leaves 2★ in slot 0 and 2★ in slot 1.
  - `BreakingTheForgingTokenCancelsTheForge`: the forging 2★'s only sheriff is destroyed; `ForgeSlot == -1` and the slot is empty.
  - `UnpoweredWorkshopsTakeBackFusedSparkers`: three powered workshops and a 3★ sparker. Wood 0 stops the generator and the slot is emptied. With wood back, nine 1★ sparkers return by auto-enlist (empty slots and workers allowing).
  - `FusingLeavesLivingCreepsOnTheField`: three living deputies from slots 0 to 2, fused into slot 0. All three still live and `Enlisted` is 3. After they die, `Enlisted` is 0 while forging and 1 once the forge is done.
  - `MoveSwapsTokensWithTheirStars`: a 2★ deputy in slot 0 and a 1★ rider in slot 5. `Move(0, 5)` leaves slot 5 deputy 2★ and slot 0 rider 1★, and `SlotUnitId` is unchanged. It is refused (no change) for `From == To`, out of range, an empty `From`, or a forging slot at either end.
  - `SetBoardSlotOnAFusedSlotUnfuses`: clearing a 2★ leaves `TokensPlaced` 0. Placing a deputy there gives star 1. A forging slot refuses `SetBoardSlot`, with −1 and with a unit.
  - `AFusedCreepTakesItsSlotsLane`: on Badlands, a 2★ deputy from a column-4 slot spawns with `Lane == 2`.
  - `FusionIsInTheChecksum`: changing a `Stars` entry, `ForgeTicks` or a unit's `Star` changes the checksum.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter FusionTests`. Expected: compile failure.
- [ ] **Step 3: Implement** `Fusion`, the `Board` changes, the two commands in `TechSystem.Apply`, the `Match.SetSlot` call, the wave cost and stats, the defs, and the call sites in `BotController.FillBoard` and `BoardPanel` (signature only).
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored (existing `BoardTests`, `AutoEnlistTests` and `WaveTests` unchanged).
- [ ] **Step 5: Commit** `FusionTests.cs`, `Fusion.cs` and the modified files by name: `Add star fusion to the formation board`.

---

### Task 4: The bot buys tech

**Files:**
- Modify: `Assets/Game/Sim/Bot/BotController.cs`
- Test: `Assets/Game/Sim.Tests/BotTechTests.cs` (new)

**Interfaces:**
- Consumes: `TownTech.CheckTier/CheckResearch/CheckLevel`, `TownTech.ResearchIndex`, `Fusion.Check`, `Board.Matches`.
- Produces: `public bool? BuysTech;` (null: buy on maps with lanes, so OneLane and ThreeLanes results stand) and `public bool BuysTechOn(MatchState s)`. Constants `TechReserveWood = 100` and `TechReserveGold = 100`.

What the bot does each `Think`, after `FillBoard`, when `BuysTechOn(s)`:
1. **Fuse:** the lowest-index slot whose token has `Matches ≥ 2` and `Fusion.Check == Ok` gets `FuseTokens`. Fusing costs no resources, so this does not count as the purchase.
2. **One purchase**, the first in this list whose check is `Ok` and which leaves at least the reserve of wood and gold:
   - the next hall tier;
   - Weapons I, Coats I, Weapons II, Coats II, Weapons III, Coats III, on its first complete Smithy in building order;
   - a level on a military building (one that unlocks a unit): the lowest level first, then the earliest in building order.

The bot buys no other research, no levels on other buildings and no tower upgrades in this cut.

- [ ] **Step 1: Write the failing tests** in `BotTechTests.cs`:
  - `BotBuysNoTechOnTheOldMaps`: `ThreeLanes`, bot vs idle, order 0, `BuysTech` null; after 6000 ticks, `HallTier` 1, no `Done`, `Tech.Buildings.Count == 0`. The existing 9637 test still passes.
  - `BotThinkWithTechNeverChangesTheState`: with `BuysTech = true`, the checksum before and after `Think` is equal at ticks 3000 and 6000.
  - `BotKeepsAReserve`: Town affordable but wood 250 (under 200 + 100) gives no `BuyHallTier`; wood 300 and gold 350 give one.
  - `BotFusesWhenThreeMatch`: three deputies in slots 2, 4 and 9 and a staffed Smithy; the output holds `FuseTokens { Slot = 2 }`.
  - `BotFollowsItsList`: at tier 2 with Weapons I done and enough stock, the purchase is Coats I. With all six done, it is a level on the lowest-level military building.
  - `BothBotsGrowAlike`: `ThreeLanes`, bot vs bot, seed 1, both with `BuysTech = true`, run to tick 15000 or a winner. Each side has `HallTier ≥ 2`, at least 2 research done and a military building at level ≥ 2, and the done counts differ by at most 2.
  - `BotBuysTechOnBadlandsByDefault`: `BuysTechOn` is true for a Badlands state and false for OneLane and ThreeLanes.
- [ ] **Step 2: Run** `bash Tools/sim-test.sh --filter BotTechTests`. Expected: compile failure.
- [ ] **Step 3: Implement** `BuysTech`, `BuysTechOn` and `BuyTech` in `BotController`, and update its class summary.
- [ ] **Step 4: Run** `bash Tools/sim-test.sh`. Expected: all pass, 3 ignored.
- [ ] **Step 5: Commit** `BotTechTests.cs` and `BotController.cs`: `Let the bot buy tiers, research, levels and fusions`.

---

### Task 5: The Buy section on the building card, and level pips

**Files:**
- Create: `Assets/Game/View/UI/BuyPanel.cs`, `Assets/Game/View/UI/LevelPips.cs` (both `IHudPart`)
- Modify: `Assets/Game/View/UI/HudController.cs` (parts line, `FillInfoCard`, refusal text), `Assets/Game/View/UI/OutputText.cs` (a "+25% from level 2" line), `Assets/Game/View/World/OverlayView.cs` (hp bar full = `TownTech.MaxHp`), `Assets/Game/View/World/BuildingViews.cs` (rebuild a view whose `Def` changed), `Assets/Game/View/Art/PlaceholderModels.Buildings.cs` (two tower models), `Assets/Game/View/UI/BuildBar.cs` (skip defs with `upgradeOf`), `Assets/Game/View/UI/Hud.uss`
- Test: `Assets/Game/View.Tests/BuySectionTest.cs` (new)

**Interfaces:**
- Consumes: everything in `TownTech`; `PlacementController.SelectedBuildingId`; `BuildingViews.TryGet`; round 0's `IHudPart { void Build(VisualElement root, MatchRunner runner); void Refresh(); }`.
- Produces:
  - `BuyPanel : IHudPart`. It appends a `VisualElement` named `buy-section` to `info-card`, shown for the human's own complete selected building when it has anything to buy. It refreshes every 5 ticks while shown. Rows:
    - level row: `buy-level` button, for example "Buy level 2 — 30 wood · 10 s", with the effect ("+2 housing, +30% health"; "+1 Deputy token, +30% health"; "+25% output…"; "+25% damage…") and a 3-pip level display;
    - hall: `buy-tier` button, "Become a Town — 200 wood, 250 gold · 90 s", or "Boomtown" (the tier's name from defs), with the current tier's name shown;
    - research: one row per `ResearchSoldBy`, button `buy-research-<id>` with name, effect, cost and time;
    - watchtower: buttons `buy-upgrade-<defid>`, one per `UpgradesOf`, with range, damage, rate and the hero or creep bias;
    - a running job: `buy-job` label ("Researching Weapons I — 40%") and a `buy-job-fill` bar.

    A refused item's button is disabled and its `buy-reason` label shows `BuyPanel.Reason`.
  - `public static string BuyPanel.Reason(TechResult r, MatchState s, GameDefs d, int player, ...)`. The texts: `NeedsTier` "Needs Town" (or the tier's name); `NeedsResearch` "Needs Weapons I"; `NeedsStaff` "Needs workers"; `Busy` "Busy: <job name>"; `CannotAfford` "Needs 40 more gold" (the larger shortfall, both when both); `AlreadyDone` "Done"; `InProgressElsewhere` "Under way at another Smithy"; `MaxLevel` "Top level"; `MaxTier` "Top tier".
  - `LevelPips : IHudPart`: a world label with class `level-pips` (filled and empty pips, for example "◆◆◇") over every complete building of either side at level ≥ 2, pooled like `ShortStaffMarkers` and drawn just below its markers.
  - Info card: hp reads `TownTech.MaxHp`, housing `TownTech.Housing`, tower damage `TownTech.TowerDamage` against a creep (with "vs heroes N" when the bias differs). The refusal text for `NeedsTier` is "Needs " plus the tier name.
  - Models: `gatlingtower` (the watchtower with a multi-barrel drum) and `sharpshootertower` (taller, with a long rifle rest), the same footprint and height class.

- [ ] **Step 1: Write the failing PlayMode tests** in `BuySectionTest.cs`. They use the Match scene on OneLane. A test may set stock and `HallTier` on `runner.Match.State` directly to arrange a case, and buys only through the buttons.
  - `BuySectionBuysALevelAndThePipsShowIt`: tier 2, a finished house selected; `buy-level` reads "Buy level 2 — 30 wood · 10 s". Clicked, `buy-job` shows; after 101 ticks the house is level 2, `info-hp` reads "520 / 520", `info-output` reads "7 people", and a visible `level-pips` element sits over the house.
  - `ResearchRowsShowCostAndReason`: a finished, staffed Smithy selected; `buy-research-weapons1` is enabled and contains "60 wood, 80 gold"; `buy-research-weapons2`'s `buy-reason` reads "Needs Weapons I". Clicking Weapons I shows `buy-job` with "Weapons I", and after 301 ticks the Weapons I row reads "Done".
  - `HallCardSellsTheTier`: the hall selected; `buy-tier` contains "Become a Town". Clicked, after 901 ticks `HallTier` is 2 and the button contains "Boomtown".
  - `WatchtowerCardOffersTwoUpgrades`: tier 2, a finished watchtower selected; both upgrade buttons are shown. Clicking the gatling one makes `Def` the gatling def after 201 ticks; the `BuildingViews` view for that id has the new `Def`; `info-name` reads "Gatling tower"; the build bar has no button for either upgrade def.
  - Each test ends with `LogAssert.NoUnexpectedReceived()`.
- [ ] **Step 2: Run** `unity test . --mode PlayMode --output ~/.cache/age-of-villages/playmode.xml`. Expected: the four new tests fail (no `buy-section`); the existing ones pass.
- [ ] **Step 3: Implement** the two parts, the HUD line and the other view edits above. Styles go in the `/* Stream C */` block of `Hud.uss`.
- [ ] **Step 4: Run** `unity test . --mode EditMode --output ~/.cache/age-of-villages/editmode.xml` and the PlayMode run. Expected: both pass (all existing PlayMode tests plus 4). `bash Tools/sim-test.sh` still passes.
- [ ] **Step 5: Commit** the new `.cs` files with their Unity-made `.meta`, the test with its `.meta`, and the modified files by name: `Add the Buy section to the building card and level pips`.

---

### Task 6: Fuse control and stars on the board and on creeps

**Files:**
- Create: `Assets/Game/View/UI/StarBadges.cs` (`IHudPart`)
- Modify: `Assets/Game/View/UI/BoardPanel.cs`, `Assets/Game/View/UI/WaveTimer.cs` (`WaveForecast`), `Assets/Game/View/World/UnitViews.cs` (scale at create), `Assets/Game/View/UI/HudController.cs` (parts line), `Assets/Game/View/UI/Hud.uss`
- Test: `Assets/Game/View.Tests/BoardFusionTest.cs` (new)

**Interfaces:**
- Consumes: `Board.Star`, `Board.Matches`, `Board.Weight`, `Board.TokensPlaced` (new signature), `Fusion.Check`, `Fusion.Forging`, `TechPlayer.ForgeTicks/ForgeTotal`, `BuyPanel.Reason` (for the Fuse tooltip).
- Produces:
  - On each slot token: a `slot-stars` label ("★★" or "★★★", hidden at 1★). A `slot-fuse` button shown while the token has `Matches ≥ 2`, enabled when `Fusion.Check == Ok`, else disabled with the reason as tooltip. A click sends `FuseTokens { Slot }`. While forging the slot gets class `forging` and a `slot-forge` fill at `ForgeTicks / ForgeTotal`.
  - `DropOn` from a slot sends one `MoveBoardToken` (nothing when the target holds the same unit at the same star). From the tray it still sends `SetBoardSlot`.
  - The tray reads "placed / owned" by weight. A slot's tooltip names the star and its cost per wave.
  - `WaveForecast.For` adds `weight × cost` per slot and skips forging slots, so the board's cost line and the wave timer agree with `SpawnWave`.
  - `UnitViews.Create` sets the root scale to 1.0, 1.2 or 1.4 by `Unit.Star` (view-only constants).
  - `StarBadges : IHudPart`: a pooled world label with class `star-badge` ("★★" or "★★★") over every living 2★ or 3★ creep of either side.

- [ ] **Step 1: Write the failing PlayMode tests** in `BoardFusionTest.cs` (Match scene, OneLane; stock, Population and buildings arranged with `runner.Enqueue(PlaceBuilding)` and fast-forward, or by direct state writes where the existing tests do the same):
  - `FuseButtonAppearsWhenThreeMatchAndForges`: two deputies on the board show no `slot-fuse`. With a third, the button shows on each of the three. Clicking slot 0's makes it `forging` with two stars, and the other two slots are empty. After 301 ticks it is no longer forging.
  - `DraggingAFusedTokenKeepsItsStars`: `Pick(deputy, 0)` then `DropOn(5)` leaves slot 5 a 2★ deputy and slot 0 empty, through one `MoveBoardToken`.
  - `WaveCostCountsStars`: one 2★ deputy waiting makes the board's cost line show 12 food and 18 gold.
  - `TwoStarCreepIsBiggerAndShowsItsStars`: after the forge and a wave, the 2★ deputy's `UnitView` root scale is 1.2 (±0.01) and a visible `star-badge` reading "★★" is near its screen position.
  - Each test ends with `LogAssert.NoUnexpectedReceived()`.
- [ ] **Step 2: Run** the PlayMode suite. Expected: the four new tests fail, the existing ones pass (`BoardPanelPlacesADeputy` and `MovingATokenOntoTheSameUnitKeepsBoth` among them).
- [ ] **Step 3: Implement** the board changes, `StarBadges`, the forecast and the unit scale.
- [ ] **Step 4: Run** EditMode and PlayMode. Expected: both pass. `bash Tools/sim-test.sh` passes.
- [ ] **Step 5: Commit** the new files with their `.meta` and the modified files by name: `Show stars and the Fuse control on the board, and bigger fused creeps`.

---

### Task 7: Document town tech

**Files:**
- Modify: `README.md` (a new "Town tech" section only, plus a line in "Controls" for the Buy section and Fuse), `docs/superpowers/STATUS.md` (a "Built" entry)

- [ ] **Step 1: Write the README section:** hall tiers and what each unlocks; building levels and what a level gives per kind; the research table (building, effect, tier); the two watchtower upgrades; star fusion (weights 1/3/9, ×1.8 and ×3.2, forge time, level-2 Smithy for 3★, one slot and one person, respawn at 3× and 9×, how a lost building takes tokens back, and that a workshop without power counts as lost); that traits are still counted over the whole board; what the bot buys and that it buys only on Badlands unless told.
- [ ] **Step 2: Add to STATUS.md** under a "Built on feature/first-cut — stream C" heading: the features in one line each, the test counts from the last runs (Sim, EditMode, PlayMode), and known gaps (the bot buys no tower upgrades and no other research; the levels' rounding at small creep damage; per-lane traits not yet).
- [ ] **Step 3: Run** `bash Tools/sim-test.sh`. Expected: all pass (documentation only, as a guard).
- [ ] **Step 4: Commit** `README.md` and `docs/superpowers/STATUS.md`: `Document town tech`.
