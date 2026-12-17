# Hero paths: implementation plan

Spec: `docs/superpowers/specs/2026-12-17-hero-paths-design.md`. Badlands only (the shop exists only there, so
OneLane and ThreeLanes never see a path; every hook below returns the old value when a hero has no path).
10 ticks a second.

## Data (defs.json, `shopLoop`)

- `shopLoop.pick { askTicks 1200, timeoutTicks 900, lockItems 3, markItems 3, botPickTicks 1200, bannerTicks 50 }`.
- Each path gains `home` (building id) and `signature { name, text, effects[] }`.
- Effect: `{ kind, mark, full, stat, ticks, radius, unit }`; `mark`/`full` are the number at each stage.
  Kinds: `Targets` (+targets), `Radius`, `Range`, `Damage`, `Heal`, `Splash` (+percent), `Cooldown` (percent cut),
  `Stun` (+ticks, or a stun of that length on every target of an ability that has none), `FirstStun`, `FirstHit`
  (+percent on the first target), `HealOnHit` (percent of max hp per hit), `VsHeroes`, `VsBuildings` (+percent),
  `ExtraTarget` (Lasso: a second target at this percent power; 100 also pulls it), `ResetOnKill` (percent of the
  cooldown refunded on a kill), `SelfBuff` / `AllyBuff` (stat `Armor`|`Speed`|`Damage`, percent, ticks; allies in
  `radius`, 0 = the ability's own area, optional `unit` filter).
- Path item lists reworked: per hero the three paths share the starter and at most one other item and end in three
  different tier-3 items (checked by a sim test).

## State (all saved by reflection; checksummed in ShopSystem.Checksum)

- `ShopPlayer`: `AskedAt[]` (tick the pick was asked, -1 none), `PickedBy[]` (0 none, 1 hand, 2 bot... command,
  3 self), `Stage[]` (0/1/2), `MarkAt[]`, `FullAt[]` (tick reached, -1 none).
- `ShopState.Buffs`: list of `PathBuff { UnitId, Stat, Percent, Ticks }`.
- `ShopState.Casts` (not saved, not checksummed): this tick's signature casts for the view.
- New `ShopEventKind`s: `PathAsked`, `PathPicked`, `SignatureMark`, `SignatureFull` (events are out of the checksum).

## Code

- `Assets/Game/Sim/Shop/Signatures.cs` (new): stage per hero, tuned ability def cache, effect lookups, buffs
  (count down, Soften, speed copy for UnitStats, damage), pick ask/timeout step, home gate.
- `BuildPaths.cs`: defs classes, `Starter`, `Home`, `Locked`, validation.
- `ShopSystem.cs`: start with no path; SetBuildPath lock rule; starter-only crafting with no path; capstone gate in
  CraftTarget / Claim / Serve; checksum.
- `Abilities.cs`: use the tuned def; hooks for the non-number kinds; buffs after firing; reset on kill.
- `CombatSystem.cs`: damage buff beside the Feast line; Soften beside TownPlan.Soften. `UnitStats.cs`: speed buff.
- `MoraleSystem.cs` / `ChatVoice.cs`: ask for the home building when the capstone waits on it; chat lines for the
  pick ask and the self-pick (`{path}`).
- `BotShop.cs`: pick at botPickTicks by comp (comp items, then a home the team already has or picked), the survival
  re-path only while unlocked. The home building comes through the existing building asks the bot answers.
- `MatchStats.cs`, `MatchLog.cs`: picks and stages for the end screen and the log.

## Tasks (test-first, one commit each)

1. Defs shape + path lists + effect kinds. Tests: path list rule; every path has home + signature with known kinds;
   each kind changes its ability at mark and full (Burst targets, heal on hit, first stun, hymn buff, chain stun, first
   hit, vs buildings, self buff, vs heroes, reset on kill, ally buff to riders, lasso second target, splash, heal).
2. Pick rules. Tests: no path at start and only the starter crafted; ask at starter or 2:00; self-pick after 90 s;
   lock at three items; capstone not crafted without home, crafted once it stands; home ask; save/load mid-path
   keeps stage and buffs; determinism.
3. Bot. Tests: bot picks at 2:00 on Badlands; bot reaches a full signature in a long match; ThreeLanes pin holds.
4. View: pick panel (three cards) in the shop panel, posse row path name and six pips, hero panel signature line,
   banner on a stage, cast visuals (tuned rings/targets, lasso lines, buff tints), end-summary row. PlayMode smoke
   tests at 1366x768 and 1920x1080 (no overlap, text probes) and screenshots.
5. Soak/fuzz/save coverage (paths in the soak result line), Badlands bot batch before/after, balance numbers.
