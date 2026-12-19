# Campaign view self-check (read-only)

Read-only check of `Assets/Game/View/Campaign/*.cs`, `Assets/Game/View.Tests/CampaignScreenTest.cs` and the campaign data/styles against the Sim definitions and section 3 of `docs/superpowers/prompts/2026-12-18-gemini-campaign.md`. No code was changed. Unity was not started, so the view code was **not compiled** and **not run**; everything below is from reading the source.

## Compile blockers (the view has never compiled)

1. **Missing faction/terrain/territory/discovery names in Sim types.** `CampaignDefs` has no name text at all; names and descriptions live in `campaign-text.json`.
   - `CampaignScreen.cs:212` `defs.Factions[game.Player].Name` — `FactionDef` has only `Id, Capital, Temperament, Start`.
   - `CampaignRegionPanel.cs:99-102` `t.Name`, `game.Defs.Terrain(t.Terrain).Name`, `Factions[owner].Name` — `TerritoryDef` and `TerrainDef` have no `Name`.
   - `CampaignDiplomacyPanel.cs:79-80,86,193` `fd.Name`, `fd.Leader`, `fd.Fate`, `fd.FirstWaveCost` — none exist on `FactionDef`.
   - `CampaignEventsPanel.cs:121,139` `special.Name` — `SpecialDef` has `Id, FreeBuilding, Gold, Food, StartGold, WavePercent, Value`, no `Name`; discovery titles/text are under `campaign-text.json` `discoveries` keyed by territory id (e.g. `t24`), not `special`.
2. **UI Toolkit style code in `CampaignMapScreen.cs`.**
   - Lines 92-93, 151-153: `new Length(t.X, Length.Percent)` / `new Length(length, Length.Percent)` — `Length.Percent` is a static method, the second argument must be a `LengthUnit` (`Length.Percent(t.X)` is the shorthand).
   - Lines 97-98: `new Length(-8, Pixel)` — `Pixel` is undefined (`LengthUnit.Pixel` or a plain float).
   - Line 156: `new StyleTranslate(new Vector3(cx, cy, 0))` — `StyleTranslate` takes a `Translate`, not a `Vector3`, and the values are percent coordinates being used as a translation.
   - Line 160: `new StyleRotate(new Quaternion(0, 0, angle, 1))` — a Z-angle rotation is not a quaternion with `(0, 0, angle, 1)`; use `Rotate(new Angle(angle, AngleUnit.Degree))`.
3. **`CampaignScreenTest.cs` does not compile.**
   - Lines 85, 109: `Object.FindAnyObjectByType<ICampaignScreen>()` and `FindAnyObjectByType<CampaignMapScreen>()` — `CampaignScreen`, `CampaignFlow`, `CampaignFactionPick`, `CampaignMapScreen` are plain classes, not `UnityEngine.Object`; `FindAnyObjectByType<T>` requires `T : Object` (CS0311).
   - Line 118: `mapScreen.MapRoot` — no such member; `root` is private and there is no public root accessor.
   - Line 16: `[SetUpFixture]` `TemporaryCampaignFolder` duplicates `[SetUpFixture]` `TemporarySaveFolder` in `SaveLoadTest.cs:11` in the same namespace `AgeOfVillages.View.Tests`; NUnit allows one set-up fixture per namespace and rejects this at discovery.
   - Line 22-27 creates a temp `folder` but never redirects saves to it. `CampaignSaveSystem` writes to `Application.persistentDataPath` with no override hook, so the tearDown deletes an unrelated empty folder and tests would touch the real campaign slot.

## Faction pick

- `CampaignFactionPick.cs:48-52` parses `campaign-text.json` with `JsonUtility.FromJson<CampaignTextRoot>` expecting `factions` to be an array of `{ id, name, blurb }`. The file's `factions` is an **object** keyed by `compact`, `saints`, `kin`, `dominion`, and the values have `name, leader, title, blurb, quotes` with no `id`. The parse therefore yields no entries and every card shows the raw id and no blurb. (Even if it were an array, the id would be null.)
- No other view file loads `campaign-text.json`; region names, terrain names, discovery titles/text and journal text are never read.
- `campaign-faction-grid`, `campaign-faction-card` and related classes have no USS rules anywhere (`Frontend.uss` only has `.fe-campaign`, `.fe-campaign__body`, `.fe-campaign__map`, `.fe-campaign__words`, `.fe-note`; there is no `Campaign.uss`).

## Map screen

- There is **no `Campaign.uss`** and no stylesheet loading one. Every campaign-specific class used by the view (`campaign-map`, `campaign-map__bg`, `campaign-map__links`, `campaign-map__markers`, `campaign-map__marker`, `campaign-map__marker--compact/saints/kin/dominion/neutral/capital/hidden`, `campaign-map__link`, `campaign-region-panel`, `campaign-attack-card`, `campaign-side-panel`, `campaign-events-panel`, `campaign-diplomacy-panel`, `campaign-victory-card`, `campaign-defeat-card`, etc.) is unstyled. Owner tint, capital mark, hidden marker and marker/layer positioning therefore do nothing visually.
- `CampaignMapScreen.cs:35` calls `host.Clear()` — clearing the main menu's `center` element is fine for showing, but see the Back flow below.
- `CampaignMapScreen.cs:42-46`: `campaign-map__bg` has no position/size; `Resources.Load<Texture2D>("campaign-map")` matches the file at `Assets/Game/View/Campaign/Resources/campaign-map.jpg` (which has no `.meta`).
- `DrawLink` (lines 132-163): sets `left/top` in percent to the midpoint, then a width computed as a percent (`length` in percent units) with fixed 2px height, and translates by raw pixel values `(cx, cy)`; link lines will be misplaced/wrong length. Also `line.style.width` is percent of the links layer, not the map.
- `CampaignMapScreen.UpdateMarkers` toggles the owner/capital/hidden classes correctly against `Game.Owner`/`IsDiscovered`, but nothing styles them.
- Marker click handler (lines 101-104) fires for every marker. `CampaignFlow.OnMarkerClick` (`CampaignScreen.cs:171-178`) hides sub-panels and unconditionally opens the attack card — including the player's own regions, non-adjacent regions and locked spine regions. There is no region selection opening the region panel.
- **`CampaignRegionPanel` is never instantiated** anywhere; **`CampaignSidePanel` is never instantiated** anywhere (grep finds no callers outside their own files).

## Region panel (dead code, wrong rules)

- `CampaignRegionPanel.cs:144-148` `IsSpineLocked` compares `Spine > game.Player` (spine order against faction index) instead of `game.SpineLocked(territory, out _)`.
- Line 122 enables Attack when `owns && borders && !locked` — inverted: `CampaignGame.Attack` requires **not** owning the target, bordering it, not locked, no attack already made this turn, and enough food/gold (`fs.Attacks >= 1`, `Food < AttackFood`, `Gold < AttackGold`). Fortify toggle (line 133) ignores `FortifyMax` and gold (`FortifyGold`).
- Reasons are ad-hoc strings (lines 150-166: "not adjacent", "spine locked", "not yours"), not the `ActionResult` refusal reasons (`NotYourTurn, Unknown, OwnTerritory, NotNeighbour, Locked, AlreadyActed, CannotAfford, NotYours, AtMax`).
- `OnAttack`/`OnFortify` (`lines 168-178`) only call `backToMap()`; they never call `game.Attack` or `game.Fortify`, and the flow never passes a callback that would.
- `ShowFor` line 104 calls `game.Income(game.Player, out gold, out food)` (the player's total income), not the selected region's income (`t.Gold`/`t.Food`).
- `AddRow("Territory", nameLabel, grid)` (line 61) overwrites `nameLabel`'s reference, so the header label stays blank and the territory name appears in the grid row. Close button has empty text (line 44). Classes unstyled.

## Side panel and diplomacy

- `CampaignSidePanel` only has Gold/Food/Turn/End turn. It shows `game.Income(game.Player, ...)` rather than treasury `game.Gold`/`game.Food`; it is never added to the flow and never refreshed handler-side. It lacks the other factions' stance/relation, pending offers with Accept/Decline, diplomacy actions, and Buy options that the brief's side panel calls for (some are in the diplomacy panel, not this one).
- `CampaignDiplomacyPanel`: compile errors listed above. Beyond those:
  - No diplomacy action buttons at all: `OfferTrade`, `ProposePact`, `ProposePeace`, `BreakPact`, `AskHelp` have no UI anywhere.
  - Buy buttons (lines 178-204) invert the affordability test: StartGold is added only when `Gold(player) < price` (so only when unaffordable); FirstWave uses `firstWaveCost <= 0 || Gold >= price` with a nonexistent faction field; FreeBuilding is always added. No button is disabled with an `ActionResult` reason, and `game.Buy(...)` return values are ignored. StartGold label prints the price for both the amount and the price instead of `BuyGoldAmount`.
  - Offers Accept/Decline ignore `ActionResult`; `Offer.Expires <= State.Turn` is used for expiry; trade offers display territory ids (lines 146, 150).
  - `memory` is read but unused; relation is shown as a bare integer; stance words are custom (`Pact`/`War`/`Peace`).
  - `Refresh` is called from the flow after actions, but the panel itself is never made visible (`display = None` in `CampaignFlow.ShowMapAndPanels` and no code ever sets it to `Flex`).

## Attack card

- `CampaignAttackCard.ShowFor` (lines 56-67) recomputes `seed = (int)(game.State.Rng & 0x7fffffff)` and calls `MakeBattle(Player, territory, seed, -1, -1)` directly. It does **not** call `game.Attack(territory)`, so the rules are never asked and `State.Pending`/`Phase = Battle` are never set. (`StartAttack` also advances RNG via `NextRng`, deducts food/gold, sets `Attacks++`, and handles war/betray/allies; the card's pre-view seed is not the seed `Attack` would choose.)
- `OnSettle` (lines 69-79) calls `AutoResolve(setup)` and then `game.Resolve(result)`; `CampaignGame.Resolve` returns `NotYourTurn` when `State.Pending == null` or `Phase != Battle` (`CampaignGame.cs:519-521`), so **"Settle it" changes no owner**. It also never shows the battle's setup details (start gold, wave percent, free buildings, modifiers); only region name and `AttackChance` formatted from tenths of a percent.
- "Fight it" is a disabled button labelled "Fight it (not built yet)" (lines 49-51) — no `MatchLaunch`/`MatchRunner` skirmish is started and no winner is reported back through `Resolve`. This is a deviation from section 3 of the original campaign brief, left disabled as instructed for this review.
- There is no UI for the other `Battle` phase case: an AI attack on the player during `EndTurn` stops with `Phase = Battle` and `State.Pending.PlayerAttacks == false`; the marker/card code only models player attacks and never offers to resolve an incoming attack.
- Card and panel classes are unstyled; `attackCard` is added directly to `host` (the main menu center) outside the map root.

## Events, discoveries and journal

- `ShowDiscovery`/`UpdateJournal` use `Defs.Special(t.Special).Name` (compile error) and never read `campaign-text.json` discovery titles/text; discovery effects from `campaign.json` (`discoveryGold`, `discoveryFood`, `discoveryModifier`) are not shown.
- `CampaignFlow.OnEndTurn` (`lines 187-238`) calls `game.EndTurn()` (which clears `State.Events` at the start), then `ShowEvents(game.Events)` (only AI events from the run remain; the player's own turn events are gone), then immediately sets `eventsPanel.style.display = DisplayStyle.None` (line 200), so the event log is never visible. There is no toggle/button to open it.
- `ShowDiscovery(game.Discoveries[Count - 1])` is called after every End turn whenever any discovery exists, not when a new one is found; and the discovery card lives inside `eventsPanel`, which is `display: None`, so it is not visible either. Settling a battle in-turn via `OnBattleResult` does not show a discovery card.
- `ShowEvents` formats raw faction/territory ids instead of names.

## Save, Continue, victory/defeat, navigation

- Save slot path is `Application.persistentDataPath/Save/campaign_save.json` (`CampaignSaveSystem.cs:17-21`), one slot, written in `OnEndTurn` and `CampaignFlow.Hide` — that part matches "one campaign slot under `Application.persistentDataPath`".
- **Continue is never offered**: `CampaignSaveSystem.HasSave` has no callers. Instead `CampaignFlow.OnFactionPicked` (`CampaignScreen.cs:101-108`) silently loads the existing save whichever faction card was clicked, ignoring the chosen faction; a new campaign cannot start while a save exists.
- `CampaignFlow.ReturnToMenu` (`lines 240-251`) calls `CampaignSaveSystem.DeleteSave()` and then `backToTitle()`; `MainMenu.ShowTitle` calls `CloseCampaign` → `CampaignFlow.Hide()` → `CampaignSaveSystem.Save(game)` while `game` is still non-null, which recreates the save just deleted.
- Victory/defeat cards are only checked in `OnEndTurn` (lines 206-225), not after a battle resolution in `OnBattleResult`, so a campaign that ends on the player's own attack never shows them. Victory card construction hits the `Factions[player].Name` compile error. "Play again" goes back to the title, not a fresh campaign.
- `Esc`: `MainMenu.Back()` (`MainMenu.cs:116-123`) maps `Screen.Campaign` to `ShowTitle`, so Esc does return to the title via the menu. The faction pick Back button calls `back()` → `OnFactionPicked` with no selection → `backToTitle()` (works). The map's Back button calls `OnBackFromMap` (`CampaignScreen.cs:155-160`), which goes to the faction pick **instead of** the `back` callback to the title, and does not call `mapScreen.Hide()` or clear `host`, so the map root remains in `host` underneath the new faction-pick card; picking again can load or recreate a game while the old game is still held until `Hide()`/`ShowMapAndPanels`.
- `CampaignFlow.Hide` saves the game whenever `game != null`, including after victory/defeat as above.
- No `.meta` files are committed for any of the nine `Assets/Game/View/Campaign/*.cs`, `Assets/Game/View/Campaign/Resources/campaign-map.jpg`, the `Campaign`/`Resources` folders, or `Assets/Game/View.Tests/CampaignScreenTest.cs`. The brief allows leaving metas to the reviewer only if stated in the final note; `2026-12-18-gemini-campaign-RESULT.md` ends at Slice 3 and does not mention them (nor does it mention slices 4-9 that exist in git history).

## PlayMode tests

- `CampaignScreenTest.cs` has two tests; neither exercises the required flows (faction picked, region selected, "Settle it" changes an owner, End turn advances the turn, save loads back). There are no tests for the attack card, events/journal, diplomacy, save/load or victory/defeat.
- The factory is overridden with `() => new CampaignScreen()` (the skeleton card), not the boot-registered `CampaignFlow`; the assertions then look for `campaign-host` (line 82, 113), but `MainMenu` creates its center as `menu-center` (`MainMenu.cs:71`) and no element named `campaign-host` exists.
- Because `CampaignFlow` is internal and plain C#, the test assembly cannot obtain it through `FindAnyObjectByType`; the tests as written cannot see the real flow even if the compile errors are fixed.
- `TemporaryCampaignFolder` does not redirect `CampaignSaveSystem`, which has no test override (unlike `SaveSlots.RootOverride`).

## Summary

The campaign view is a set of unstyled, uncompiled panels. It names Sim members that do not exist, never loads the text data it needs, never wires the region or side panels, never calls `Attack`/`Fortify`, does not make "Settle it" change an owner, hides its own event/discovery log, never offers Continue, re-creates a deleted save on leaving, and its PlayMode test file does not compile or test the required flows. "Fight it" remains disabled as instructed.
