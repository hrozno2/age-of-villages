# Later — the parking list

Two rules (owner, 2026-12-13), to keep the game feasible:

1. **Park it.** A new idea goes on this list, not into the round being built. Nothing is added to a round
   once it has started.
2. **Play before adding.** No new system starts until the owner has played the previous round and bot
   matches on the Badlands map end with a winner.

The destination is `specs/2026-12-13-builder-behind-the-team-master-design.md`. The first cut builds only:
the shared shapes (round 0), then the Badlands map with the ending rule, the team of five heroes, and town
tech with star fusion and research.

## North star (owner, 2026-12-13)

"Ultimately everything should be in service of the hero. The waves set up to support his abilities, the economy
funnelled into items for his build, the defence structures and mana pools and various buildings to help the
heroes win."

Use this to judge every system: if a building, unit or number does not visibly help a hero win, it does not earn
its place. What it implies for what exists and what is planned (none of it started; each is a later round):
- **Waves serve abilities.** The army board should be chosen for what it sets up for the heroes (creeps that
  hold enemies in place for a stun, soak tower shots for a dive, group enemies for a splash), and the game should
  show which hero a wave composition helps. Today the board only decides lane strength.
- **Economy funnels into the build.** The Hero Shop is the main sink for resources; town buildings matter because
  they unlock or cheapen items. The player should see each hero's build path and what it still needs.
- **Buildings help heroes directly.** Defence structures protect heroes and give them somewhere to fight from;
  support buildings (Doc's Office, Training Yard, Stagecoach, Telegraph, Bank) are judged by what they do for a hero.
- **Mana pools.** Hero mana ("grit") moves from "parked" to wanted: abilities cost it, and town buildings or map
  points refill it. Needs a design.
- Answered by the owner the same day: it is the team, not one star. "Each hero team should have a comp and the
  town design should have to take its hero team into account."
- **The owner named this the core loop** (2026-12-13): read your team's comp, build the town that serves it, watch
  the heroes win or lose because of it, adjust. It is named, not yet built or played: the prototype's job now is
  to prove this loop is fun, so it goes ahead of everything else on the "Next" list after the Hero Shop.
- **Town focuses** (owner, 2026-12-13): "you can choose to build a defensive town and then turrets and jungle
  might suffer, or you can choose to build a more aggressive town to focus on towers, or a healer focused town
  that focuses on keeping champs alive, or a town focused on jungle bonuses to get items quicker to win." A town
  is a specialisation with a price: Defensive, Aggressive, Healer, Jungle (and more later). Going deep on one
  must cost the others. Also from the owner: walls, gates and layout pieces, because "the town layout should be
  really important for the hero and defenses against the enemy team. That could change the end game."
- **Team comps.** A side's five heroes form a composition with an identity (for example dive, siege, sustain,
  pick-off), drawn or chosen before the match from a roster larger than five. Bonds already hint at this; a comp
  should name what the team is good at, what it lacks, and when in the match it is strongest.
- **The town answers the comp.** The right town differs by comp: which buildings to build first, what to research,
  which creeps to field and fuse, which items to craft, where to put defence. The same build order should not be
  best for every team. The game has to show the player their comp and what it wants (a short "your team wants…"
  read-out), and the enemy's comp so the town can also be built against it.
- Needs: more than five heroes, comp definitions in defs, building/research/creep/item tags that comps care about,
  and the bot choosing its town by its comp. A design round of its own, before the support buildings.

## Next, in this order (already designed in the master design)
0. DONE 2026-12-13 (prototype mode, not reviewed): Badlands camps, the Thunderbird boss and the Outlaw as a jungler.
   Left out: team calls ("Take the Thunderbird"), the announcement line; camp rewards are hero xp and purse only
   until gathering exists. To check in play: the Thunderbird buff may be too decisive (halls fall 5 to 10 minutes
   after it is taken); only the Outlaw clears ordinary camps.
1. The Hero Shop: recipes, queue, shelf, wish lists, serving order (§9).
2. Gathering from the map: resource points, camps, haulers, Depot, raids (§7).
3. Support buildings and team calls: Doc's Office, Training Yard, Stagecoach Station, Telegraph Office, Bank (§8, §5).
4. Personalities, morale, praise and flame, scripted chat with slots and conditions (§10).
5. The bot builder plays every system; tuning to 20–30 minute matches (§11).

## Parked ideas (not designed in detail, or deliberately left out)
- A small local language model that rephrases a picked chat line in character, with the scripted line as the fallback.
- Free western art in place of the placeholder models (candidates: the itch.io "Low Poly Wild West" pack,
  the OpenGameArt western props pack, KayKit and Quaternius characters). Licences to be confirmed and the
  downloads approved by the owner first.
- Barracks and super creeps; the payroll stagecoach; shrines; the Lookout post.
- More heroes than five, and drawing the team at random from a larger roster.
- Walls, gates, traps, defence doctrines, tower ammunition (older base-defence design).
- Shop-keeping: price-setting, haggling, goodwill, credit, item quality, wear and repair, the peddler.
- Water and irrigation; hall abilities (bell, volley); districts, roads and the layout overlay.
- Hero mana ("grit"): now wanted, see the north star above.
- Several builders per side, and multiplayer.

## Playtest notes, 2026-12-13 (owner played the first cut; notes only, nothing changed)

Owner's verdict on the screen: "this visually is incoherent." From the owner's screenshot (top left of the HUD,
hero panel, roster column, Town Hall card open):

- **Panels overlap.** The roster column of five hero tiles sits on top of the building info card: it covers the
  card's right half, hiding the values for Health, Workers, Housing and Power and the end of the subtitle line.
  The info card itself starts under the hero panel and runs beneath the roster.
- **Three different panel looks in one corner.** The hero panel is dark wood with gold text; the roster tiles are
  dark, semi-transparent and flat; the info card is pale, translucent and washed out. They do not read as one HUD.
- **Text is clipped or collides.** "Lv 2" runs off the selected roster tile; "Waiting for the creeps" is cut at the
  tile edge; lane name and gold touch with no gap ("Main street320 gold"); the Buy row "Become a Town — 200 wood,
  250 go…" is cut off; a red "Busy: …" note overlaps the row's right edge.
- **Buy section is hard to read.** Disabled rows are pale grey on a pale card; the progress line ("Becoming a
  Town — 28%") repeats the row beneath it; "Reinforced lane towers" is listed although it needs Town.
- **No layout plan for the left side.** Hero panel, roster, info card and Buy section all want the same corner.
  Needs one decision: where each lives, what collapses when another opens, and a single panel style
  (colours, opacity, type sizes, spacing) applied to all of them. A proper HUD layout pass, with a mockup first.
- Earlier known items for the same pass: the Smithy card has seven buttons and may run off a short screen; star
  and pip symbols may not be in the font; the four new hero models have not been checked.

## Save, load and match logs: DONE 2026-12-13

F5 quick save, F9 quick load, autosave every 2 match-minutes and on quit, Save/Load in the Esc menu. A save is a
replay, so it stops loading when rules or numbers change. Logs: one JSON-lines file per match. Both under
`~/Library/Application Support/DefaultCompany/age of villages/`. Report: `bash Tools/match-report.sh <.sav or .jsonl>`.

## Order of work after the full-game wave (added 2026-12-18)

Adopted from the outside audit, minus its first phase (the thirteen lanes are already merged and green).

1. Make skirmish sing, by numbers: first marks by minute 8 to 10 and full signatures by 16 to 20; every path and
   faction inside 40 to 60% on 60 seeds; hero gold spent, not hoarded; objectives that are not coin-flips; a
   Hardcase bot that is harder. Fix "unit stuck on its own new building" if the soak still shows it.
2. Clarity and feel, with a person: play a full match; if town synergy still feels like too much, sets go first
   (as the core-loop design said). The HUD must answer "what does my hero team need next, and what changed in the
   fight because I built it". Label the team-call buttons, uncover the resource bar in the tutorial. Listen to the
   score, watch every cutscene.
3. Then the campaign map screen, the skirmish replay hooks (matchup preview, post-match takeaway), and a release:
   smoke-test Windows and Linux builds on real machines before tagging.

## After the full-game wave (added 2026-12-18)

- Campaign map screen behind `ICampaignScreen`, then tune the campaign AI and length.
- Terrain round two: wood as sparse groves with open sand between, fix the blocky red ground, a real Low path.
- Hero gold: about 14,000 unspent a side at the end; give late gold something to buy or speed up unlocks.
- A harder Hardcase bot (needs bot code, not numbers): in the core game it plays exactly like Regular.
- Faction tuning (Saints weak), Bitter Flats leaning east.
- Cinematics: fix frame capture, then look at every scene.
- Sound: cache generated clips on disk; listen to the score.
- HUD: one alerts column, minimap lanes and pings, thin out the left roster.

## Replayability (owner, 2026-12-16: "im also worried about replayability... variety for more matches so it doesnt just feel the same after one match")
Proposed plan, awaiting the owner's pick of what to build first:
1. Match set-up variety: the enemy comp and both drafts shown before the match; pick your comp (or random); enemy bot gets one of several "town styles" (rush, greedy, fortress, raider).
2. Map variety on one Badlands: resource points rolled per match (richness and kind), two or three jungle layouts, one of several map events per match instead of always train + Thunderbird.
3. A "frontier card" per match: one rule twist drawn from a small deck (drought, gold rush, dust storm, long noon).
4. More content over time: a fourth and fifth comp using Sapper, more build paths, more Meeting House boons, a second map.
5. Between matches: a match summary with one suggestion, and a simple record of comps and cards played.

## Playtest 4 (owner, 2026-12-18, Badlands seed 85260, lost at 28 min): not fixed yet

Fixed the same day: heroes swinging in place behind their own wall or tower, the wood dead end, map text over its
tags, alert chips over open panels, research icons all the same, Report a bug. Still open, in the owner's order:

1. Defence: "when defending everyone focuses on the town hall, but the walls and other builds get hurt". Defenders
   should go to what is being hit (wall section, tower, gate), not to guard spots round the hall.
2. Hero teamwork in lanes: "heroes dont cooperate, dont save each other, they just swap the healthy one for the
   damaged one". Wanted: peel for a retreating ally, focus one target, do not trade one hero in as another leaves.
3. Double-click a building to select every copy of it, and upgrade them all at once.
4. Buildings that refuse to be built must say why in the build bar; a building with an invisible benefit must show
   it when it pays (Courthouse: gold on an enemy hero's death, with no sign of it on screen).
5. Research buttons: the label under a button cuts its price off ("125w 1...").
6. The alert chips need a home that no panel covers (they now sit under panels).

## Playtest 5 (2026-12-18): fog of war, built 2026-12-20 (branch feature/fog-of-war)

A picture only: the rules, the bots and the checksums are as they were. Who sees what is one plain class
(`Assets/Game/Sim/Sight/Sight.cs`, numbers in `Assets/Game/Data/Resources/sight.json`); everything drawn asks
`FogOfWar` (`Assets/Game/View/World/Fog/`). Never seen: black and white, with only the halls and lane towers standing
there in their starting look. Seen before: muted, buildings as last seen. In sight: as it is. No fog in the tutorial, a
training mission that does not ask for it (`FogOfWar.Mission`, `MissionAsks`), cutscenes, replays and a finished match;
the switch is `SkirmishSetup.FogOfWar` (on).

The player's own heroes that went missing on the minimap lay under the objectives' marks, or exactly on each other.
Fixed on the same branch: marks go under the heads, and heads that stand together fan out.

The skirmish setup has the switch (Fog of war, On or Off). Still open: bots that play blind too (a rules change); what was seen before is not kept in a save;
the enemy's roads and the Lattice's wires show only while in sight and are not remembered.

## Owner's asks of 2026-12-18 (after the races pass)

- **Race looks.** Figures done 2026-12-19 (skin, build, one head feature a race; orc pistols throw a fist). Still
  open: buildings per race, elves reading more clearly, race-specific hats or clothes, hero portraits by race.
- **Landscape maps.** Skirmish maps with the cowboy theme across Vitroseau's landscapes, from the regional map
  (`docs/superpowers/reference/vitroseau-regional.webp`): Bomyardia's dry south and marsh, Ingen woodland, Qiaatia
  dark forest, Cantia mining craters, Alalbata's red desert, Loshia and Boria snow forest, the ice mountains of the
  south-west, the volcanic south-east.
- **Weather with its own mechanics.** Done 2026-12-19 as timed spells that change fighter health, building health
  and hero experience (in data, deterministic), per region in the campaign and as a pick in a skirmish. Still open:
  nothing is drawn (no dust, snow or rain on screen), and dust and ash swing bot results; untuned.
- **Campaign on the world map.** Merged 2026-12-19 with its screen; see `STATUS.md`. History: handed to Gemini: brief in `docs/superpowers/prompts/2026-12-18-gemini-campaign.md`,
  worktree `.worktrees/gemini-campaign`, branch `gemini/campaign`. Reviewed and merged here afterwards.
  Owner, 2026-12-18: the white lands are unconquered; the campaign is about conquering the unknown and the story is what is found on the way (a told campaign on a territory map). The left land is Kade; the far right is the Outer Cabals, a continent ruled by magic, a mix of everything.
- Owner, 2026-12-18: all three Vitroseau maps (political, regional, Outer Cabals) are the owner's own work and may be used in the game as the campaign board.
- Owner, 2026-12-19: LAN PvP on either side, triangle and square multi-base maps, and teams. Planned in `docs/superpowers/specs/2026-12-17-full-game-roadmap.md` (last section); not started.

## Polish wave (owner, 2026-12-20), to start once the LAN, weather and maps wave is merged

The owner's words: "after all that, do a full pass on ui, graphics add detail (some animations paly when game is
pause), ui needs to be more premium and nice, the game needs to scale well to different monitors and wide screen
monitors and small screens too. do a pass on the buildings dn races, lets give thema all a distinct look, relook at
the selection screen in the skirmish so its easy to understand things, features, buffs and play styles, so it looks
super good and has a lot of cowboy vibes. the maps need an overhaul design wise in terms of graphics and cool ideas.
lets get a volcano map, and a blizzard map, and a snowed in map, and a night map with scary creepy jungle monsters,
or a wizard of oz inspired hurricane in kansas map. take a look a tthe best maps in rts history to get inspired, but
then make them moba friendly, or moba like. relook at hero designs, they need to be recognizable, and have more
detail. for the cutscenes, the opening cuscene is sweet, but camera sometimes doesnt land where it should. for other
cutscenes lets replace them with replays, so like you can watch a sweet hero kill in a cutscene, same for high noon,
it should be declared and the killing blow should have a special high noon style cutscene battle. all optional
clickable cutscenes by the way. in some maps lets add more obstacles, maybe lightning strikes, maybe icy ground,
lava flows, and the town needs to adapt to it with gear and strategy and various minions. lets make it creative
and fun."

Split into lanes (mine, not the owner's):

1. Bug: animations keep playing while the match is paused. Find every view clock that ignores `MatchRunner.Paused`.
2. Screen sizes: HUD and menus at 1280x720, 1366x768, 1920x1080, 2560x1080 and 3440x1440 (ultrawide), 3456x2234;
   safe margins, no stretched panels on ultrawide, nothing cut off on small screens. Extend the layout tests.
3. UI look: one premium Western style across HUD and menus (leather, brass, paper, wood), consistent spacing and type.
4. Skirmish setup: each choice shows what it does in play (features, buffs, play style) at a glance; cowboy feel.
5. Races and buildings: every people distinct in figures and buildings (building looks started 2026-12-20).
6. Heroes: recognisable silhouettes and more detail per hero.
7. Maps, look and ideas: volcano, blizzard, snowed-in, a night jungle with creepy monsters, a twister prairie
   (inspired by the hurricane-in-Kansas idea; original names and creatures only, nothing taken from that story).
   Study well-loved RTS map shapes for ideas, then make them lane-and-hero friendly.
8. Map hazards as rules: lightning strikes, icy ground, lava flows; and town answers to them (gear, strategy,
   minion types). Needs a design note before building.
9. Cutscenes: fix the opening scene's camera landing; replace the other scenes with replays of what just happened
   (a hero kill, the High noon declaration and its killing blow in a showdown style); every scene optional and
   started by a click.

## Content wave from the owner's idea lists (2026-12-20)

The owner sent long lists of map and race ideas and a campaign direction (nations race for the treasures of the
unknown lands; the Glacians and ancient elves are found halfway and become playable; then unite the nations by force
or diplomacy against the Glacians, ancient elves and hags; a bonus campaign from the other side). Word for word in
`docs/superpowers/reference/2026-12-20-owner-ideas-maps-races.md`. Verdicts, original names, a signature mechanic per
people, the campaign acts and the build order in lanes are in
`docs/superpowers/specs/2026-12-20-content-wave-design.md`. Not yet approved by the owner; its last section lists the
questions only the owner can answer. Nothing owned by another game, film, book or published setting ships.

## Farmland and woods without rectangles (2026-12-20, after the graphics pass)

The owner, word for word: "lets addres the idea of the preset rectanlges of trees and land for food production. i wanna
turn land into crops and cut down trees from the map, not predetermined rectangles. i think that's an important
change, but we can save that for later when the graphics pass is done."

Already built on `feature/land`, not merged (Badlands-style maps only): every tree holds wood, is cut one by one and leaves open
ground to build on; a Lumber camp stands anywhere beside trees; veins and wild food run out.

Still to design and build:
- Fields the player lays out on open ground in the town or an Outpost (not only on the map's marked fertile patch),
  worked by people, with the ground itself turning to furrows and crops in an uneven shape.
- Woods that grow in natural shapes on every map, thick in the middle and thin at the edge, in place of blocks of trees.
- No fixed circle around wood or food: hovering shows what people would reach from there.
- Old maps keep their checksums; new shapes need the new maps' checksums pinned again.

## Decided 2026-12-20 (the owner: "Use your judgement to update master plan and the game")

- Dwarves, gnomes and goblins as peoples of their own: parked. Seven peoples is enough for now.
- The hags' homeland as a region of its own in southern Bomyardia on the campaign map: after the living map is merged.
- The Long Winter: four or five battles.
- Spare hero gold flowing to the town by itself: only if 60 matches still show more than 4,000 left over a side.

## Fog of war, open questions for the owner (20 Dec, night)
- Should bots play blind too? (rules change; tonight they still see everything)
- Keep the enemy town's zone outline on the minimap? (kept for now)
- Scoreboard gold of the enemy shown as "?" (kept for now)
- Where the fog switch goes in match setup (on by default; no button yet; proposal: Rules step of Skirmish)
- Seen-before buildings are not kept in a save

## Wood pack (CC0, loafbrr), parked on feature/wood-pack
The owner found the pack's whole houses worse than our own buildings with photo textures (20 Dec, 21:50). Kept for parts:
the two-storey false front with a gallery (pack Build_5) could become a saloon or hotel variant. Credit it again if any part ships.

## Next up: the lessons as one match (owner, 21 Dec 2026)

The owner's words: "rework tutorials where i just watch, lets make all the tutorials one after another as a part of a standard match."

Draft, to be agreed before building:
- One guided match on Badlands against the gentlest bot. It is a normal match with the normal screen; it can be won.
- The deputy brings up one thing at a time, when the match gives a reason for it: hero and orders, workers, Sheriff's Office and board, the wave clock, a raid that is really coming (wall and tower), items and a build, the push on the enemy hall.
- No scene resets the town, nothing is staged to be lost, and nobody waits for a scene: while something is on its way there is always something to do.
- A panel appears when it is first needed and then stays.
- Skip one tip, skip all tips, and stop at any time; the match goes on as a normal one. A save remembers how far the tips are.
- The eight short lessons go, or stay as a list to look things up (owner decides).
- Test: a clumsy newcomer bot finishes the match; no stretch longer than ten seconds without something to do.

## Found while playing (owner, 21 Dec 2026), first after the weekly reset

1. **The corner gates cannot be defended.** The building area is round (`TownGrowth`, `Placement` OutOfZone), the Town Wall a square around it: in its corners there is ground inside your own wall where no tower may stand. Proposal: everything inside your own standing Town Wall counts as town ground for towers and wall work, and the ground marks show it. On Badlands only (golden rows of the old layouts stay); bots learn it; balance check over 120 seeds.
2. **Star badges hide the soldiers.** Eight soldiers in a gate are a pile of star plates. Proposal: small stars without a plate, one shared badge for a close group ("6 x 2 stars"), full badges only for the one under the pointer.
3. **The peoples screen (Skirmish) is redone** (owner, 21 Dec: "we need locked races locked for campaign, and the icons and design here is really bad. we need to redo this tomorrow").
   - Glacians, Ancient Elves and Hag Covens stay locked until the campaign opens them, and look it: a dark silhouette, a lock, one line on how to open them, nothing about their powers yet. To confirm with the owner: does "locked for campaign" also mean the campaign itself must not offer them before?
   - Portraits: the flat clip-art heads go. Use the real figures and buildings of each people, rendered by the game in its own light (as the building cards do).
   - Text: one sentence a people and three short points (icon and a few words) in place of a paragraph; details on hover.
   - Use the width: large picture of the chosen people with its town, small cards for the rest. Check at 1366x768, 1920x1080 and 3440x1440.
4. **Ten peoples** (owner, 21 Dec: "lets do 4 in base, add undead, then another 4 unlock throughout campaign, and two are unlocked by playing a couple skirmish matches"). This replaces "seven peoples is enough for now" of 20 December.
   - From the start (4): Humans, Elves, Orcs, **Undead** (new).
   - Through the campaign (4): Glacians, Ancient Elves, Hag Covens, **one new**.
   - By playing skirmishes (2, new): say two matches for the first, five for the second; won or lost.
   - Draft for the four new ones, from the owner's own list, to be agreed: Undead (the dead of the Dust Calamity: fallen fighters rise again); campaign: Brass Precursors (golems woken from the old machines, few and dear, they come back repaired); skirmish: Dwarves (Ingen engineers: rails, walls, digging) and Horned Folk or Goblins (contracts and gambling, or scrap and swarms). Names and looks original, no other game's.
   - Every people: one resource twist, one map power, buildings and figures of its own, bot rules, sounds, texts, a lesson tip, balance 45 to 55% over 120 seeds against each other one. That is the largest piece of the list: one people at a time, Undead first, after the seat lean is fixed.
   - Unlocks are kept on the player's own computer; the screen shows how far one is ("1 of 2 matches").
   - Decided by the owner (21 Dec): Undead, golems (campaign), dwarves and goblins (skirmish) as drafted. The owner will send the Vitroseau lore for peoples and heroes later. Until then: working names only, all names and texts in the data files, and no story, portraits or voices for them yet, so that the lore can still shape them.

## What the owner's own match shows (21 Dec 2026, Badlands seed 30765, orcs, 0.3.1, lost at 17:42; "really confused on how to play")

| What happened | What the game should have done |
|---|---|
| First soldiers at 5:51; the enemy had them before 2:00. Two towers fell at 6:53 and 6:58. | Say by 1:30: "No soldiers yet. A Sheriff's Office sends three." Light the card. |
| 10:00 to the end: 1,200 to 3,000 gold unspent, 15 of 18 board places empty, 53 to 72 people. Three soldiers all match, the enemy nine. | One line that is always there: the most useful next step, with a button ("3,000 gold idle: raise the Sheriff's Office"). |
| Four training buildings gave three soldiers in all: three were fused into one three times, the Tesla Workshop had no power. A fused soldier uses up its building's three places; nobody says so. | The Fuse button says what it costs: "3 become 1 stronger. This building sends no more." The board says which building could fill the empty places. |
| Town hall raised only at 10:15. | As above, once it can be paid. |
| 14:00 food at 0, four farms and camps lost outside the wall. | Warn before it is empty, and say why. |
| "Send match log" sent an empty form: the file has to be dragged in by hand. | Put the gist (Tools/log-short.py) into the form by itself. |

So the guided first match (above) comes first, and the "next step" line belongs in every match for new players, not only in the lessons.
## First of all: less (owner, 21 Dec 2026)

"i think we have too much going on. the resources ran out quickly in town for me, and then i panicked because i didnt know how to keep building."

The full wording, with the factory idea and the order of work, is in `GAME-PLAN.md`, sections 1, 2 and 21.

Before any new people, map or system, the base match gets clear. Agreed by the owner on 21 Dec ("most of this is fine, except the fog. keep that"):
- **Simple match, the standard:** town, people, soldiers on the board, five heroes whose builds pick themselves, wall and towers, three trails, **and fog**. Town sites do not run dry. Three alike soldiers do not merge.
- **Full game, by a switch:** land that runs out, the places round an Outpost, weather with effects, objectives, the four powers, provisions, discounts, bounties, escorts. For new players one of these comes in after each match, with a sentence of its own.
- **A next-step line** in every match until it is switched off: what helps most now, and a button for it.
- **No alarm without an answer:** "Mine empty. You still have 2,300 gold. A new mine can stand here." and the place lights up.
- Measure: somebody who has never played says after ten minutes what they are doing and why.

## Set aside, may come back: the great monsters and the relics (24 Dec 2026)

Taken out because a match had too much going on. They come back only if the slower match leaves the player room to look around.

- **What:** the Tombstone Flyer (from 5:00) and the Red Ghost (from 15:00), their feather and saddle, the three brews made from camp ingredients, and the relics heroes carry home to the Monastery.
- **Where it still works, whole:** branch `archive/great-monsters` (rules, data, models, sounds, films, tests). Never delete it. Newer looks for both monsters: branch `lane/monsters`.
- **Houses of cut buildings:** the models of the Magic Workshop, University and Monastery are in commit 1e823fa3 (`PlaceholderModels.OwnHouses.cs`).
- **To bring back:** take the parts from there one at a time, the Flyer first; one monster, one clear reward, announced on the minimap.
- **Before that:** a player of a full match says they had time to spare, and noticed when a tower fell.
