# Argon Review & Completion Log (2026-12-19)

## Job 1 — Baseline

- **What changed:** Created this result log and recorded the clean baseline on `gemini/campaign` at `850f129`. No code or data changed.
- **Exact test result line:** `Passed!  - Failed:     0, Passed:   758, Skipped:     3, Total:   761, Duration: 13 m 42 s - SimTests.dll (net8.0)`
- **Not run:** Unity EditMode and PlayMode suites (View code not compiled).
- **Unsure of:** Nothing for the baseline run.

## Job 2 — Weather review and balance report accounting

- **What changed:**
  - `Assets/Game/Sim/Weather/WeatherSystem.cs`: `Init` clears state first, ignores unknown ids and weathers with no effect (so `"clear"`, an empty block and an effectless def all play identically), and treats a null `MatchSetup` safely; `ActiveAt` uses `long` math and rejects non-positive on/off cycles; `Spawned` scales `PlainMaxHp`, `MaxHp` and sets `Hp = MaxHp`; added `Xp`; added `AdvanceTick` (called from `Match.Tick` before the tick increments) which rescales standing buildings' health when weather turns on or off (skipping wall pieces) so health stays within the max the save check allows.
  - `Assets/Game/Sim/Core/MatchState.cs`: `Weather` is `[NotSaved]`, rebuilt from the save's weather id on restore; `Snapshot.Restore` now passes `save.Weather`; `Match.cs` calls `AdvanceTick`; `HeroRewards` and `TownTech` use the new `Xp` and `MaxHpWith` helpers.
  - `Assets/Game/Sim.Tests/WeatherTests.cs`: added 7 tests (parity of no-weather/clear/absent/effectless blocks; zero-length cycle never active; snow flip scales both players and stays within max health; dust spawn scales `PlainMaxHp`; hero xp scales only while on; rain save/load while on; determinism). Existing 6 weather tests kept.
  - `Assets/Game/Sim.Tests/CampaignTests.cs`: fixed `CampaignBalanceReport` to count real ownership changes (snapshots owners before `PlayTurn`, parses surviving `Captured` events and infers the player's own capture hidden by `EndTurn` clearing events, never counts `Defended`), and to use the pre-`PlayTurn` turn for spine discovery turns/intervals. No gameplay rules changed.
  - `docs/superpowers/prompts/campaign-balance-report.md`: regenerated from the corrected report and updated the five-sentence summary.
- **Exact test result lines:**
  - Full suite after weather changes (before the report-only edit): `Passed!  - Failed:     0, Passed:   765, Skipped:     3, Total:   768, Duration: 13 m 32 s - SimTests.dll (net8.0)`
  - `CampaignBalanceReport` after the accounting fix: `Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 425 ms - SimTests.dll (net8.0)`
  - Campaign filter after the report edit: `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 993 ms - SimTests.dll (net8.0)`
- **Not run:** Full suite after the CampaignTests.cs report-only edit; Unity EditMode/PlayMode (View not compiled).
- **Unsure of:** The weather save is rebuilt through the normal constructor path in `Snapshot.Restore`; passive restore of an old fake snapshot string is not exercised by a test (the previous `2026-12-19-weather-RESULT.md` committed before this review claimed a Snapshot weather parser that does not exist in the code — treat that claim as unverified). Whether an unknown weather id should warn rather than silently clear; I chose to ignore it so it plays like no weather. Building hp rescale uses integer truncation (min 1); this matches max-hp scaling but can leave one point below full on small buildings.

## Job 3 — Discovery tests

- **What changed:** Added five focused tests to `Assets/Game/Sim.Tests/CampaignTests.cs`:
  1. `SpineOpensForAnyoneOnceTheEarlierSpineIsDiscovered` — spine 2/3 lock and unlock via `DiscoveredBy` set by rival factions, including `Targets` and `Attack`.
  2. `DiscoveringIronpassPaysItsGoldOnce` — t24 pays its 120 discovery gold once and nothing on retake, with no discovery food.
  3. `SaveAndLoadPreservesDiscoveryOrder` — captures t21, t20, t25 in non-index order, saves and loads, checks `discoveredOrder`, discoverers, checksum and that a retake after load does not reorder or re-pay.
  4. `HoldingEnoughTerritoriesWithoutFinalSpineDoesNotWin` — 18+ extra regions without the final spine do not win even with every earlier spine found; adding t32 wins.
  5. `SameSeedAndActionsGiveSameDiscoveriesOnSameTurns` — two seeded auto-played campaigns record the same discoveries on the same pre-`PlayTurn` turn numbers with equal checksums.
- **Exact test result line:** `Passed!  - Failed:     0, Passed:    23, Skipped:     0, Total:    23, Duration: 1 s - SimTests.dll (net8.0)` (`--filter "FullyQualifiedName~Campaign"`). One intermediate run failed on a typo in the new spine test (`Assert.IsFalse` where `Assert.IsTrue` was meant); the assertion was corrected, no sim code changed.
- **Not run:** Full sim suite after this test-only edit; Unity EditMode/PlayMode.
- **Unsure of:** The determinism test uses seed 42, saints, 40 turns of auto-play (it discovered at least one region). The discovery turn in that test is the state turn before `PlayTurn`, consistent with the report fix in Job 2.
