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

## Job 4 — Per-terrain weather

- **What changed:**
  - `Assets/Game/Data/Resources/campaign.json`: added `"weather"` to terrains: badlands=dust, woodland=rain, darkforest=rain, marsh=rain, reddesert=heat, snowforest=snow, icemountains=snow, cabals_woods=rain, cabals_autumn=rain, cabals_redwood=rain, cabals_snow=snow, volcano=ash; `craters` and `ruins` intentionally have no field (null weather).
  - `Assets/Game/Sim/Campaign/CampaignDefs.cs`: `TerrainDef.Weather` parsed with `StringOr("weather", null)`.
  - `Assets/Game/Sim/Campaign/BattleSetup.cs`: added public field `Weather` and pass it into `MatchSetup.Weather` in `ToMatchSetup`.
  - `Assets/Game/Sim/Campaign/CampaignGame.cs`: `MakeBattle` fills `Weather` from the territory's terrain def.
  - `Assets/Game/Sim/Campaign/CampaignSave.cs`: a loaded pending battle derives `Weather` from its territory's terrain def (save text and checksum shape unchanged).
  - `Assets/Game/Sim.Tests/CampaignTests.cs`: four tests — every terrain weather is null or a known defs.json weather id; every weather-bearing terrain carries its weather into `MakeBattle`/`ToMatchSetup` and a snowforest battle starts a `Match` with snow; craters/ruins yield null weather in both setup and match; campaign save/load mid-battle keeps rain weather with identical save text.
- **Exact test result line:** `Passed!  - Failed:     0, Passed:    40, Skipped:     0, Total:    40, Duration: 19 s - SimTests.dll (net8.0)` (`--filter "FullyQualifiedName~Campaign|FullyQualifiedName~Weather"`).
- **Not run:** Full sim suite after this change; Unity EditMode/PlayMode.
- **Unsure of:** The weather mapping is my reading of the brief's landscape parenthetical; the brief did not prescribe exact ids for every terrain. Craters and ruins omit `weather` deliberately to exercise the null path. The save's battle line does not carry a weather field; loading derives it from the terrain, which assumes the defs' terrain weather does not change between save and load.

## Job 5 — Race and weather balance report

- **What changed:**
  - Added `Assets/Game/Sim.Tests/TraitBalanceReport.cs` (+ `.meta`): an `[Explicit]` measuring test `RaceAndWeatherBalanceReport` on `ThreeLanes`, team of one, bot-played on both sides (`BotPlaysHuman = true`), 30 fixed seeds 1–30, cap 30,000 ticks. Part A runs human vs elf, orc and glacian, each race in both seats (60 games per race); Part B runs human vs human with no weather and then each weather id in `defs.json` against the same seeds, reporting wins, unfinished games, average ticks and how many seeds changed winner/ticks versus no weather. It writes to `REPORT_OUT` when set and supports `TRAIT_SEEDS` for a quick smoke run (default 30). No Sim code or balance numbers were changed.
  - Added `docs/superpowers/prompts/trait-balance-report.md` with the full report and five plain sentences.
- **Exact test result line:** `Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 13 m 37 s - SimTests.dll (net8.0)` (`REPORT_OUT=/tmp/trait-report.txt bash Tools/sim-test.sh --filter "FullyQualifiedName~TraitBalanceReport"`, 30 seeds). A 2-seed smoke run first passed with the same harness (`Passed!  - Failed:     0, Passed:     1, Skipped:     0, Total:     1, Duration: 54 s`).
- **Not run:** Full sim suite after adding this explicit test (it is skipped by default, so it should not change the count); Unity EditMode/PlayMode.
- **Unsure of:** This is a bot-only harness on one layout, so the race gaps (orc strongest, elf slightly ahead, glacian even) and weather effects are signals from bot play, not a human balance verdict. `MatchSession` bots use one race-agnostic build/attack plan, and unfinished games (3–5 per race matchup) count at the 30,000-tick cap in the averages. `defs.json`'s `clear` weather plays identically to none as designed. Bot seed choices are deterministic per seed, so weather rows differ only through the weather rules.

## Job 6 — Campaign-screen read-only self-check

- **What changed:** No code changed. Added `docs/superpowers/prompts/view-selfcheck.md` with the read-only findings on `Assets/Game/View/Campaign/*.cs`, `Assets/Game/View.Tests/CampaignScreenTest.cs`, the campaign data and styles against Sim definitions and section 3 of `2026-12-18-gemini-campaign.md`.
- **Key findings recorded in the report:**
  - The view does not compile: references to nonexistent `FactionDef.Name/Leader/Fate/FirstWaveCost`, `TerrainDef.Name`, `TerritoryDef.Name`, `SpecialDef.Name`; invalid `Length`/`Pixel`/`StyleTranslate`/`StyleRotate` usage in `CampaignMapScreen`; `CampaignScreenTest.cs` uses `FindAnyObjectByType` on plain classes, a missing `MapRoot`, a duplicate `[SetUpFixture]` in the same namespace as `SaveLoadTest`, and queries a nonexistent `campaign-host` element (`MainMenu` names it `menu-center`).
  - `CampaignFactionPick` expects a `factions` array but `campaign-text.json` stores an object keyed by id without `id` fields, so names/blurbs are empty; no view code loads `campaign-text.json` names or discoveries.
  - No `Campaign.uss` and no styling for any campaign-specific class; link geometry in `CampaignMapScreen` is wrong; there are no `.meta` files for the campaign view files, map texture, folders or test.
  - `CampaignRegionPanel` and `CampaignSidePanel` are never instantiated; markers unconditionally open the attack card; the region panel's spine lock test is wrong (`Spine > game.Player` instead of `SpineLocked`), its Attack enable condition is inverted, and its buttons never call `Attack`/`Fortify`.
  - Attack card recomputes the seed instead of calling `Attack`, so `State.Pending` is never set and `Resolve` returns `NotYourTurn`; "Settle it" changes no owner. "Fight it" stays disabled as instructed. No UI handles incoming AI attacks during `EndTurn` (`Phase == Battle`, `PlayerAttacks == false`).
  - Events panel is filled after `EndTurn` clears events and then hidden; discovery card is inside that hidden panel and repeats the last discovery each turn; journal/card read the wrong `Special` text.
  - Diplomacy panel's buy conditions are inverted and it has no diplomacy action buttons; Continue is never offered (`HasSave` unused; any faction pick auto-loads a save); `ReturnToMenu` deletes the save and `CampaignFlow.Hide` immediately re-saves it; victory/defeat are only checked after End turn; map Back returns to faction pick without hiding the map.
  - PlayMode tests do not exercise the required scenarios and the committed `2026-12-18-gemini-campaign-RESULT.md` ends at Slice 3.
- **Exact test result lines:** None — read-only job, no test run.
- **Not run:** Unity Editor compilation, EditMode and PlayMode tests; all view findings are from reading source. No Sim changes made.
- **Unsure of:** A few UI Toolkit API errors (e.g. exact overload acceptance of `StyleTranslate`/`StyleRotate` with `Vector3`/`Quaternion`) need Unity to confirm; the missing-member errors, bad `Length.Percent`/`Pixel` identifiers, test `FindAnyObjectByType` constraints, `MapRoot`, duplicate `SetUpFixture` and `campaign-host` mismatch are definite from the source/definitions. I did not open the map image to verify it is the political map. Fixing these is a substantial view implementation task, not a small patch.

## Job 7 — Story text tightening

- **What changed:** Edited only `Assets/Game/Data/Resources/campaign-text.json` (36 string replacements; JSON validated; all keys, region names, titles, leaders and quote keys unchanged):
  - Replaced the old world name "Caldera" with "Vitroseau" in the Dominion blurb and one Dominion lose line.
  - Tightened the four faction blurbs and 16 of the 24 territory blurbs for shorter, plainer frontier phrasing.
  - Tightened all 13 discovery texts to two or three concrete sentences and added effect clues where the old text had none: t27 mentions the stone-silled ford (`fords`), t29 mentions full granaries (`discoveryFood`), t30 mentions heaps of scrap (`scrapHeaps`), t31 mentions glaring glassy conduits (`glassGlare`), t28 and t32 mention crates/strongboxes of loot (`discoveryGold`). All discovery titles and keys unchanged.
  - Toned down two Saints quote lines that implied the Ninth Engine waking as a certainty; left the rest of the faction quotes untouched apart from the Caldera line. No prophecy, chosen-one language or published-setting names were introduced (checked by grep).
  - No Sim code, rules, names, ids or JSON shapes changed.
- **Exact test result line:** `Passed!  - Failed:     0, Passed:    27, Skipped:     0, Total:    27, Duration: 1 s - SimTests.dll (net8.0)` (`bash Tools/sim-test.sh --filter "FullyQualifiedName~Campaign"`).
- **Not run:** Full sim suite after the text edit (run in Job 8); Unity EditMode/PlayMode (the campaign view does not compile as recorded in Job 6); the Cine text reader was not exercised because it lives in View tests.
- **Unsure of:** The effect clues in discovery texts are my reading of each territory's `discoveryModifier`/`discoveryGold`/`discoveryFood`; the brief only requires at most one effect and does not require prose clues. I did not remove the "Ninth Engine" religious flavour from the Saints' other quotes because it is faction belief, not narrator prophecy. No test asserts story prose, so only JSON validity and Campaign Sim tests prove the edit safe.
