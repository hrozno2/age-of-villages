# Gemini Campaign — RESULT Log

## Slice 1: CampaignScreen skeleton (committed b4d5cb0)
- Created `Assets/Game/View/Campaign/CampaignScreen.cs` implementing `ICampaignScreen`.
- Shows "CAMPAIGN" heading with a Back button that calls back.
- `Hide()` removes the card from hierarchy.
- Registered via `[RuntimeInitializeOnLoadMethod]` in `CampaignScreenBoot`: resets Factory at SubsystemRegistration, sets it to `() => new CampaignScreen()` at AfterSceneLoad.
- Pattern matches FactionPicker/FrontendSeams: NoAutoStaticsCleanup, RuntimeInitializeOnLoadMethod.
|- Ran: `git add` + `git commit` — committed successfully.

## Slice 2: CampaignFactionPick (committed 93750aa)
- Created `Assets/Game/View/Campaign/CampaignFactionPick.cs` implementing `ICampaignScreen`.
- Shows four faction cards (compact, saints, kin, dominion) with FactionEmblem, name and blurb from campaign-text.json.
- `SelectedFaction` static field set on pick; Back button calls back().
- Loads campaign-text.json via Resources.Load<TextAsset>("campaign-text"), parses with JsonUtility.
- Pattern matches FrontendSeams/FactionCatalog: uses FactionEmblem element, MenuUi.Box/Text/Button helpers.
- Ran: `bash Tools/sim-test.sh --filter "FullyQualifiedName~Campaign"` — 17 passed, 0 failed.

## Slice 3: CampaignMapScreen (committed 72a2754)
- Created `Assets/Game/View/Campaign/CampaignMapScreen.cs` implementing `ICampaignScreen`.
- Shows campaign-map.jpg as background (loaded from Resources).
- One marker element per territory placed at x/y percent, tinted by owner via USS classes (`--compact`, `--saints`, etc.).
- Capitals marked with `campaign-map__marker--capital` class.
- Links drawn between linked regions as rotated line elements in a links layer behind markers.
- Markers built once in Show(); on state change only classes are updated (UpdateMarkers).
- Updated `CampaignScreen.cs`: added `CampaignFlow` class that chains faction pick → game creation → map screen.
- Copied `docs/superpowers/reference/vitroseau-political.jpg` to `Assets/Game/View/Campaign/Resources/campaign-map.jpg`.
- Ran: `bash Tools/sim-test.sh --filter "FullyQualifiedName~Campaign"` — 17 passed, 0 failed.
