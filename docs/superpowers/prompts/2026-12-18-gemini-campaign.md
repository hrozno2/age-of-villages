# Brief: build the campaign on the Vitroseau world map

You are working in a git worktree of "Age of Villages", a Unity 6 (6000.7, URP, UI Toolkit) Wild West
strategy game. Your branch is `gemini/campaign`. Work only in this folder. Commit to this branch as you go.
Do not push, do not merge, do not touch any other folder or branch. Your work will be reviewed by another
engineer before it is merged, so leave it easy to review: small commits, each with a plain message.

## What exists

- Campaign rules, finished and tested, with no screen: `Assets/Game/Sim/Campaign/` (about 2,000 lines).
  `CampaignGame` is the whole surface: `New(defs, seed, playerFaction)`, `Attack`, `Fortify`, `Buy`,
  `OfferTrade`, `ProposePact`, `ProposePeace`, `BreakPact`, `AskHelp`, `AcceptOffer`, `DeclineOffer`,
  `EndTurn`, `MakeBattle`, `AutoResolve`, `Resolve(BattleResult)`, `Save()`, plus read-only queries
  (`Owner`, `Gold`, `Food`, `StanceOf`, `Targets`, `Income`, `Events`, `Offers`). Read it before writing anything.
- Its data: `Assets/Game/Data/Resources/campaign.json` (rules, 4 factions, temperaments, terrains, specials,
  modifiers, 24 territories with `x`, `y`, `terrain`, `gold`, `food`, `links`) and `campaign-text.json`.
- Its tests: `Assets/Game/Sim.Tests/CampaignTests.cs`.
- The seam for the screen: `ICampaignScreen` and `CampaignScreens.Factory` in
  `Assets/Game/View/Menu/FrontendSeams.cs`. While `Factory` is null the Campaign button on the title is grey
  and `CampaignPlaceholder` shows.
- How a battle becomes a match: `BattleSetup`, `CampaignMatchHook` (sim), and `MatchLaunch` / `MatchRunner`
  (view) for how a skirmish is started and how its winner is known.
- The world: `docs/superpowers/specs/2026-12-18-vitroseau-races-design.md` (which faction is which nation,
  the four races) and the owner's two maps in `docs/superpowers/reference/`
  (`vitroseau-political.jpg` for borders, `vitroseau-regional.webp` for landscape). Look at both images.

## What to build

### 1. The territories redrawn onto Vitroseau (data only)

Replace the 24 invented territories in `campaign.json` with regions of the real map. Keep the file's shape
and every rule number; change only `territories`, each faction's `capital` and `start`, and add terrains
where the map needs them.

- Nations on the political map: Bomyardia, Ingen, Qiaatia, Cantia, Cadia, Estig, Alalbata, Loshia, Boria,
  Ruiz, Acostia. Large nations get several regions (Alalbata and Bomyardia 3 to 4, small ones 1 to 2).
  Estig, Ruiz, Cadia and Cantia hold land in more than one place; give each separate piece its own region.
- The white unclaimed lands are the unknown, and conquering them is what the campaign is about. The long
  south-western continent with the islands west of it is **Kade**, the frontier. The south-eastern land with
  the volcano is the **Outer Cabals**: a continent ruled by magic, a mix of every landscape, the hardest and
  last. Split Kade into 8 to 10 regions and the Outer Cabals into 5 (below); they start neutral.
- The owner's close map of the Outer Cabals is `docs/superpowers/reference/outer-cabals.webp`; look at it.
  It shows five lands walled off from each other by dark blue barriers, which is why they open one at a time:
  a green western land of woods with a harbour on its south tip (the landing), a lighthouse and a red
  whirl in the ground; a golden autumn middle around one enormous tree; a snow land to the north ending in an
  ice cave; a small volcanic land beyond it with a black tower; and an eastern land of red trees and brown
  earth with a ruined wall on its south coast. Off the north-west coast hang storm-wrapped floating islands,
  and a castle stands alone in the western sea. Use these five as the Outer Cabals regions, in an order the
  barriers suggest (the green land first, the volcanic tower last), and take the discoveries there from what
  the map shows. Each region's battles use the landscape of its land.
- The settled nations are home ground: fewer regions there (1 to 2 each, 3 for Alalbata and Bomyardia).
- 26 to 32 regions in total. `x` and `y` are percentages of the map image (0 to 100, origin top left) at the
  centre of the region. Links join regions that share a border, and a few sea lanes join the nearest coasts
  so that no region is cut off. The link graph must be connected and symmetric.
- Landscape from the regional map decides `terrain`: Bomyardia's south is dry badlands with a marsh on its
  western tip; Ingen is light woodland; Qiaatia dark forest; Cantia grey mining craters; Alalbata a huge red
  desert; Loshia and Boria snow forest; the south-west continent ice mountains with a dry northern coast; the
  south-east has a volcano. Each terrain needs a `layout` (one of the existing `MapLayout` names) and may
  reuse existing modifiers.
- The four playable factions start in their home nations as the design spec says. Everything else starts neutral.
- Region names are short and plain ("South Bomyardia", "The Red Waste"). Text goes in `campaign-text.json`.
- Extend `CampaignTests` to check the new data: connected, symmetric links, every capital and start exists,
  every terrain and layout resolves, 100 seeded auto-played campaigns (`CampaignAutoPlayer`) all end.

### 2. The story: what is found along the way (data and a little sim)

The owner's picture: the territory map of a conquest campaign, with a told story like a classic mission
campaign layered on it. The four factions race into the unknown lands, and the story is what they find there.

- Each unknown region has a **discovery**: a title, two or three sentences, and at most one effect from the
  existing modifiers or a one-off gain of gold or food. It shows once, to the faction that first takes the
  region. All of it in `campaign-text.json` / `campaign.json`; the sim records which discoveries were made
  (saved with the campaign, covered by tests, deterministic).
- A spine of 6 to 8 discoveries forms one story in order: landing in Kade, what the earlier settlers left,
  signs of the Outer Cabals, the crossing, the magic that rules there, and an ending at its heart. A spine
  region can only be attacked once the one before it has been found by anyone. Winning the campaign needs the
  last one as well as the existing territory count; put the rule's numbers in `rules`.
- Outer Cabals regions defend harder (data) and their battles may use any layout.
- Write the story yourself in a dry frontier voice: short, concrete, no prophecy, no chosen one. Magic there is
  strange and practical. Use no names from published settings.
- Keep the existing diplomacy and economy as they are.

### 3. The campaign screen (view)

A new folder `Assets/Game/View/Campaign/`, plugged in through `CampaignScreens.Factory`.

- UI Toolkit in code, in the style of `Assets/Game/View/Menu/` (see `MainMenu.Skirmish.cs` and
  `Frontend.uss`; reuse its classes, add `Campaign.uss` for the rest). No UXML is required.
- The map: the political image as background (copy it to a `Resources` folder under the new folder as a
  texture), a marker per region at its `x`/`y` tinted by owner, lines for links, capitals marked.
- Start: pick one of the four factions, then the map.
- A region panel: name, terrain, owner, income, fort level, and the actions the rules allow there (Attack,
  Fortify) with their price, greyed out with the reason when `ActionResult` refuses.
- A side panel: gold, food, turn, each other faction with stance and relation, pending offers with Accept and
  Decline, the diplomacy actions, the three Buy options, End turn.
- Attack opens a card showing `MakeBattle`'s setup and `AttackChance`, with two buttons: "Fight it" starts a
  skirmish on the region's layout with the battle's bonuses and reports the winner back through `Resolve`;
  "Settle it" calls `AutoResolve`. After either, the map shows again.
- An event log of the turn from `Events`.
- A discovery card when the player finds one, and a journal that lists those found so far in order.
- Save on every End turn to one campaign slot under `Application.persistentDataPath`, and offer Continue
  when a save exists. Victory and defeat cards when `Over`.
- Esc and a Back button return to the title through the `back` callback.
- PlayMode tests in `Assets/Game/View.Tests/` : the screen opens from the title, a faction can be picked, a
  region can be selected, "Settle it" changes an owner, End turn advances the turn, a save loads back.

## Rules that are not negotiable

- The simulation (`Assets/Game/Sim`) is plain deterministic C#: no `UnityEngine` types beyond what is there
  already, no floats where the code uses integers, no `System.Random` without a seed, no wall-clock time.
  Do not change skirmish rules. The test `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` must still pass.
- Do not change existing public signatures in `Assets/Game/Sim/Campaign` unless a bug forces it; say so in
  the commit message when it does.
- Every tunable number lives in JSON, not in code.
- Original Western look. No downloaded assets, no generated images, nothing copied from another game.
- Names: use only the nation names listed above and plain invented region names. No names from published
  role-playing settings (gods, organisations, races) even if a note in the repository mentions one.
- No network calls, no analytics, no secrets, no new packages.
- New scripts need their `.meta` files committed (Unity creates them; if you cannot run Unity, say so in
  your final note and leave them to the reviewer).
- 60 frames per second on a low-end machine: the map screen allocates nothing per frame.

## How to check your work

- Sim tests: `bash Tools/sim-test.sh --filter "FullyQualifiedName~Campaign"` then the whole suite
  `bash Tools/sim-test.sh` (about 15 minutes; 750 pass today, 3 skipped).
- Do not start Unity if another Unity is already running on this folder. If you cannot run the PlayMode
  tests, write them anyway and say they were not run.

## When you finish

Write `docs/superpowers/prompts/2026-12-18-gemini-campaign-RESULT.md`: what you built, the region list with
the nation each belongs to, what you ran and its result, what you did not run, every place you deviated
from this brief and why, and open questions for the owner. Be exact about what is untested.
