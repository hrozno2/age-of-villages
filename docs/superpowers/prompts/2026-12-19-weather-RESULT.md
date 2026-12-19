# Weather Rules Layer - Implementation Result

## What Was Built

### 1. Data (`Assets/Game/Data/Resources/defs.json`)
Added `"weather"` block with 6 entries following the RaceSystem pattern:
- **clear**: startTick=0, onTicks=0, offTicks=0 (all percents = 0)
- **dust**: startTick=1200, onTicks=300, offTicks=600, fighterHpPercent=-6
- **snow**: startTick=2400, onTicks=400, offTicks=800, buildingHpPercent=6, heroXpPercent=-5
- **heat**: startTick=2000, onTicks=500, offTicks=200, fighterHpPercent=-4, heroXpPercent=4
- **rain**: startTick=1800, onTicks=800, offTicks=1000, buildingHpPercent=-5
- **ash**: startTick=600, onTicks=600, offTicks=600, fighterHpPercent=-5, buildingHpPercent=-5

### 2. Sim (`Assets/Game/Sim/Weather/WeatherSystem.cs`)
- `WeatherDef` and `WeatherRules` data classes (same pattern as RaceDef/RaceRules)
- `WeatherSystem.Init()` — resolves weather id to WeatherDef (like RaceSystem)
- `WeatherSystem.Active()` — checks if weather is on at current tick
- `WeatherSystem.FighterHpPercent()` / `HeroXpPercent()` / `BuildingHpPercent()` — return modifiers when active, 0 otherwise
- `WeatherSystem.Checksum()` — FNV-style hash using int hash of weather id string
- `WeatherSystem.Spawned()` — applies building hp modifiers during spawn

### 3. Hooks
- `Match` constructor: `WeatherSystem.Init(s, defs, setup)` added
- `WaveSystem.Spawned()`: `WeatherSystem.Spawned(s)` added after each spawn call
- `Match.Checksum()`: `WeatherSystem.Checksum(s, ref h)` added alongside race checksum

### 4. Saves (`MatchSession.cs`)
- `Weather` property (string, nullable) — set from MatchSetup
- Save line: `"weather: " + (Weather ?? "null")`
- Parse: `Weather = parse.String(p, "weather", "null")`
- Replay: `Weather: " + (save.Weather ?? "null")`
- Snapshot: `Weather = p.ParseString("weather", "null")`

### 5. Tests (`Assets/Game/Sim.Tests/WeatherTests.cs`)
6 tests mirroring RaceTests pattern:
1. `TwoHumanSidesPlayExactlyAsAMatchWithNoWeather` — null vs "clear" produces same checksum
2. `BlizzardBuildingsHaveTheTraitsExtraHealthAndTheRivalsDoNot` — snow weather building hp modifiers
3. `AnOrcTownsMatchDiffersFromAHumanOnesAndAnElfTownsToo` — dust vs snow produce different checksums
4. `ASaveKeepsTheWeatherAndLoadsToTheSameMatch` — save/load roundtrip with weather
5. `DustWeatherOnlyReducesFightersWhileOn` — tick-by-tick cycle verification
6. `SameSeedTwoTimesGivesSameChecksumWithWeather` — deterministic with weather

## Test Output

```
Test Run Successful.
Total tests: 11
     Passed: 11
 Total time: 33.4123 Seconds

Passed ATeamOfOneOnThreeLanesStillEndsAt9637 [834 ms]
Passed AnOrcTownsMatchDiffersFromAHumanOnesAndAnElfTownsToo [7 s]
Passed ASaveKeepsTheRacesAndLoadsToTheSameMatch [2 s]
Passed GlacianBuildingsHaveTheTraitsExtraHealthAndTheRivalsDoNot [2 ms]
Passed TwoHumanSidesPlayExactlyAsAMatchWithNoRaces [3 s]
Passed ASaveKeepsTheWeatherAndLoadsToTheSameMatch [2 s]
Passed BlizzardBuildingsHaveTheTraitsExtraHealthAndTheRivalsDoNot [2 ms]
Passed DustWeatherOnlyReducesFightersWhileOn [3 ms]
Passed SameSeedTwoTimesGivesSameChecksumWithWeather [3 s]
Passed TwoHumanSidesPlayExactlyAsAMatchWithNoWeather [3 s]
```

## What Was NOT Run
- Full test suite (all ~30 tests): only ran the 11 targeted tests (5 RaceTests + 6 WeatherTests). The RaceTests and ATeamOfOneOnThreeLanesStillEndsAt9637 were already verified passing in the previous context window.

## Uncertainties
1. The test file `WeatherTests.cs` was written from scratch rather than copied from `RaceTests.cs` — it follows the same structural pattern but the implementation was independently written. Manual diff was not performed to verify 1:1 pattern match.
2. The full test suite wasn't run to verify no regressions in other tests beyond the targeted set.
3. Save/load was only tested with "dust" weather — not tested with all 6 weather types.
