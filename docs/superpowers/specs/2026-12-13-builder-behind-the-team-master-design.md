# The builder behind the team — master design

Owner's direction, 2026-12-13. This is the master design: it says how the systems fit together and in what
order they get built. Each build stream gets its own plan written from this document. Where this document
and an older spec disagree, this one wins; section 12 lists what it replaces.

Lines marked **(call)** are the designer's choices, not the owner's; the owner can overturn any of them.

## 1. Intent

A five-against-five MOBA match plays itself on a three-lane map. The ten heroes are bots with personalities
who talk in chat. The player is not one of them. The player is the **builder**: they run a town on the side,
and everything that town does exists to support its team of five heroes.

- The **army** (lane creeps) is chosen to fit the heroes' abilities.
- **Resources** turn into items and upgrades for the heroes.
- **Buildings and layout** play to the team's strengths: shorter respawns, better healing at base, better
  items unlocked, stronger towers and creeps.

Why now: in a test match the owner filled the formation board with Sparkers, had resources and room to spare,
and had no way left to make anything stronger. The town ran out of meaningful things to buy. The owner also
found the economy to be "two pre-done plots" and the buildings to offer nothing beyond being built.

## 2. Goals, non-goals, anti-goals

**Goals**
- A bot-only 5v5 match on the three-lane map that ends with a winner in 20 to 30 minutes.
- Every town system has an effect the heroes feel. Nothing in the town is army-only or economy-only.
- There is always something worth spending on, from the first minute to the last.
- Heroes stay simple: stats, levels, one ability, one link to the army, six item slots.
- Buildings do more than exist: each one sells levels and research, Warcraft 3 style, and there are more kinds.
- Resources are gathered at points across the map; distance costs time; gatherers can be raided.

**Non-goals (not in this design)**
- Multiplayer, or a human playing a hero.
- The shop-keeping game from the older spec: setting prices, haggling, goodwill, credit, item quality, wear
  and repair, stations, the peddler, the ledger.
- The walls-and-traps defence game from the older spec: walls, gates, wire, mines, doctrines, ammunition.
- Hero mana ("grit"). Abilities run on cooldowns only. **(call)**
- Water as a fourth resource. Food, wood, gold and power stay. **(call)**
- Fog of war.
- A language model writing chat. Section 9 leaves a seam for one.

**Anti-goals (these would make it a failure even if it works)**
- The army becomes the real way to win and the heroes are decoration.
- Matches that stall with no winner. This is a known problem today on the one-lane map.
- The player waiting with nothing useful to do or buy.
- Heroes that need steering to play sensibly.

## 3. How the pieces feed each other

| The town has | It becomes | The team feels it as |
|---|---|---|
| Food, wood, gold hauled in from the map | Items crafted at the Hero Shop | Gear in six slots per hero |
| Gold and wood | Hall tiers, building levels, research | Better item tiers, tougher towers, stronger creeps |
| Military buildings | Creep tokens on the board, per lane | A wave built to fit the hero in that lane (the bond, §6) |
| Spare military buildings and a Smithy | Star fusion | Fewer, stronger creeps that survive to help in fights |
| Support buildings | Team perks | Shorter respawn, stronger base heal, catch-up xp, faster return to lane |
| Hero gold (their purse) | Payment for items | The town earns from its heroes and reinvests |

The loop the player runs: watch what the five heroes want and where they lane → gather what that needs →
build and upgrade the buildings that unlock it → craft it → set the board so each lane's creeps suit the
hero there → respond when the enemy raids the haulers or pushes a lane.

## 4. The map: the Badlands

A new layout, `MapLayout.Badlands`, becomes the default. The existing `OneLane` and `ThreeLanes` layouts and
their tests stay untouched as test beds. **(call)**

- Square, 128 tiles a side, point-symmetric. Bases in the south-west and north-east corners.
- **Three lanes** from each base: north trail and south trail along the edges, main street down the diagonal.
- **Per lane, per side:** an outer tower and an inner tower. Existing rules apply per lane: fall in order,
  75% less damage while the one in front stands, bounties, creeps first then the hero who attacks a hero.
  The hall is shielded until any one lane's inner tower has fallen. No barracks or super creeps yet. **(call)**
- **The arroyo**, a dry riverbed on the other diagonal, crosses all three lanes at their middles. Neutral
  ground and the fast way between lanes.
- **Badlands** fill the four wedges between lanes. Each wedge has two small neutral camps and one large one.
  Camps give hero xp and purse and respawn on a timer.
- **The Thunderbird**, one boss in the arroyo. The team that kills it gets a timed buff to heroes and creeps.
- **Resource points** (§7): safe small ones inside each base, richer ones just outside it, the richest in
  the badlands and beside the arroyo.
- Capture points, the stagecoach, shrines and the lookout are not on this map yet.

**Closing rule, "High noon".** From minute 20 every structure's shield weakens and creeps grow stronger each
minute, so a match cannot stall. All numbers in defs. **(call)** A live test requires bot-against-bot
matches on this map to end within a tick limit on three seeds.

## 5. The team

Five heroes per side, the same five on both sides, in team colours. Personalities and lane luck differ per
match; the roster does not, in this version. **(call)**

| Hero | Role | Usual place | Ability (cooldown, automatic) | Bond (§6) |
|---|---|---|---|---|
| The Marshal | ranged carry | south trail | Fan the hammer: burst at up to 3 targets | Lawman creeps |
| The Preacher | support | south trail, with the Marshal | Hymn: heals nearby heroes and creeps | Front-row creeps |
| The Tinkerer | burst mage | main street | Chain lightning | Sparkers |
| The Prospector | tank | north trail | Dynamite: area stun | Sharpshooter creeps |
| The Outlaw | jungler | badlands, then wherever a fight is | Ambush: big hit from out of sight | Riders |

- Each hero keeps what exists today: levels 1 to 10, a purse, respawn, stance (Bold / Steady / Careful).
  Focus becomes **Lane / Hunt / Farm / Guard**. Each hero adds **six item slots**.
- **Recall.** A hero who wants to heal or shop channels for a few seconds and appears at the hall, instead of
  walking home. Damage interrupts it. The hall's plaza heals fast.
- **Hero AI.** One small scorer per hero picks among: lane, fight, retreat, recall and shop, defend the base,
  rotate to a nearby fight or the boss, farm camps, group. It is deterministic and lives in the sim. It must
  never need the player. The two known problems with today's hero (will not fight back at home; walks alone
  into tower fire) are fixed as part of this work, with the closing rule as the safety net against stalls.
- **Team calls**, on cooldown, from the player: Group up, Back off, Take the Thunderbird. Heroes follow
  according to morale and personality.
- **Roster strip** on the HUD: one tile per hero with portrait, health, level, purse, lane, mood, and the
  item they want next. Click a tile for that hero's panel. `Space` cycles through them.

## 6. The army serves the heroes

- The formation board keeps its 3 × 6 slots. **Column pairs are lanes**: columns 1–2 north trail, 3–4 main
  street, 5–6 south trail. Where the player puts a token decides which lane it fights in. Creeps push their
  lane toward the next enemy structure; Defend recalls them. There is no "March on" choice on this map.
- **Bonds.** Each hero has a bond with one kind of creep (table above). Bonded creeps in the same lane as
  their hero get a bonus while the hero is alive and near, and the hero's ability is stronger for each bonded
  creep nearby, up to a cap. Example: Chain lightning jumps to one more target per nearby Sparker. This is
  how the player plans the army around the heroes: see who lanes where on the roster strip, then put the
  matching creeps in those columns.
- Trait thresholds (Lawman, Sharpshooter, Maverick) are counted **per lane**. **(call)**
- **Star fusion.** Three tokens of the same unit and star fuse into one of the next star: 2★ has ×1.8 health
  and damage, 3★ has ×3.2. A Fuse button appears on the board when three match; it is the player's choice,
  since a fused unit counts once for traits. Fusion needs a staffed Smithy and takes forge time; 3★ needs a
  level-2 Smithy. A fused token takes one board slot and one enlisted person. **(call)** Each time it respawns it costs 3× a 1★ at 2★ and 9× at 3★, the same as the units
  that went into it, so fusion buys power per slot, not cheaper power. A lost building takes back its tokens: loose 1★ first,
  then a fused token breaks into what is left.
- **Army research** lives on the military buildings' cards (§8).

## 7. Gathering from the map

Replaces "a producer inside the zone adds output every minute".

- **Resource points** are fixed spots on the map: gold veins, forest stands, fertile ground. Each has a
  richness (how fast it yields) and a small claim area around it where its camp may be built.
- The player's builder walks out and builds a **camp** on a point: Mine, Lumber camp or Homestead. Points
  inside the enemy's base cannot be claimed; any other point can. **(call)**
- Workers assigned to a camp are **haulers**: visible people who walk a load from the camp to the nearest
  drop-off and walk back. The town gets the resource when the load arrives. Income is workers × load ÷ trip
  time, so a far point needs more workers for the same income, exactly as the owner asked.
- **Drop-offs** are the Town Hall and the **Depot**, a new building that can be placed in any claim area.
  A Depot near a far point shortens the trip. Depots can be destroyed.
- **Raids.** Enemy heroes and creeps attack haulers and camps they meet. A hauler who is hit drops the load
  and is out of work for a while; the town does not lose the person. **(call)** A destroyed camp frees its
  point.
- Existing producers convert to this: a Farm on the fertile patch by the hall is simply a Homestead with a
  short trip. Windmill, power and adjacency bonuses still apply to yield.
- Marketplace trades stay as they are.

## 8. Town tech: tiers, levels, research, new buildings

**Hall tiers.** Town Hall → Town → Boomtown. Each costs wood, gold and time and unlocks buildings, research
and the next tier of hero items.

**Every building's card gets a Buy section** with:
- **Level 1 to 3.** More yield for camps, more housing for houses, +1 token for military buildings, damage
  for towers, a stronger perk for support buildings, and +30% health for all.
- **Research**, one to three items specific to that building. One at a time per building, paid up front,
  needs the building staffed, permanent for the match.

| Building | Sells |
|---|---|
| Smithy | Weapons I–III and Coats I–III for all creeps; star fusion; unlocks weapon and coat items in the shop |
| Sheriff's Office | Tin stars (tougher Deputies) |
| Shooting Range | Long barrels (Gunslinger range); unlocks sight items |
| Stable | Fresh horses (Rider speed); unlocks boots and horse items |
| Tesla Workshop | Overcharge (Sparker damage); unlocks gadget items |
| Watchtower | Becomes a Gatling tower (shreds creeps) or a Sharpshooter tower (hurts heroes) |
| Town Hall | Tiers; Reinforced lane towers; Hauler carts (bigger loads) |
| Camps | Level only |

**New buildings (about eight).**

| Building | Tier | What it does for the team |
|---|---|---|
| Hero Shop | pre-built | crafts hero items (§9); cannot be moved |
| Depot | I | drop-off for haulers |
| Doc's Office | I | shorter hero respawn, more per level |
| Saloon (exists) | I | stronger healing at base; unlocks whiskey and other consumables |
| Training Yard | II | slow xp for heroes who are behind the team's best |
| Stagecoach Station | II | heroes leave base at a gallop: faster return to lane |
| Telegraph Office | II | unlocks team calls; shows camp and boss timers |
| Bank | III | pays interest on stored gold, capped; somewhere for a rich town to put money to work |

The Smithy's old "+20% damage to an adjacent military building" stays. Layout bonuses keep working through
the existing modifier rows; each new building arrives with its own rows.

## 9. The Hero Shop, kept simple

- Pre-built beside the hall. Takes one to three workers; more workers craft faster.
- **Recipes** in defs: about 6 basic items (resources only), 6 mid items (two basics plus resources), 5 big
  items (two mid or basic plus a lot). Item tiers need the hall tier; item families need their building (§8).
- The player queues crafts. Finished items sit on a shelf with limited slots. One toggle, **Craft what the
  team wants**, follows the heroes' wish lists.
- Each hero has a **wish list** set by role. A hero recalls to buy when the next item is on the shelf and the
  purse covers its fixed price. The payment goes to the town's gold.
- **Serving order.** A list of the five heroes the player can reorder: when two want the same item, the
  higher one gets it.
- An empty shelf means the hero goes without, and says so in chat.

## 10. Personalities and chat

- Each hero draws one of five personalities from the seed: Tryhard, Tilter, Ego carry, Chill veteran, Troll.
- **Morale**, −100 to +100, moves with events and with the player's **Praise** and **Flame** buttons (one
  hero or the whole team). It nudges damage and how well the hero follows stance, focus and team calls.
  Effects are small; this is flavour with a light touch on play.
- **Chat** shows lines from both teams and system messages. Lines are **written in advance** and stored in a
  data file, keyed by personality and event, with fill-in slots (hero, item, lane, enemy, number) and
  conditions (winning or losing, who died to what, what is missing from the shelf). Selection is
  deterministic with per-event cooldowns so it never spams. Heroes also react to each other. PG, salty, not
  abusive.
- Chat is display only. It reads sim events and never feeds back into the sim.
- **Seam for later:** the view asks one interface for "the line to show for this event". The scripted
  picker is its only implementation now. A small local language model could later rewrite a picked line in
  character, falling back to the scripted line when no model is running. Not built in this design.

## 11. The bot builder

The enemy town plays the same rules with simple lists: a build order with tiers and levels, research when
affordable, camps on the nearest free points with a Depot when a trip is long, the board weighted to its
heroes' bonds, the shop on "craft what the team wants". It does not need to be clever; it needs to use every
system so that both teams grow at a similar pace and matches end.

## 12. What this replaces

- `2026-12-13-moba-tropes-design.md`: §10 (shop-keeping) and §9 (base defence) are out of scope here. §4 and
  §8 are replaced by §9 above. §11 and §12 are replaced by §4 and §5 above. §2 and §3 stand, with slots and
  conditions added to chat. §13's districts, roads and overlay are not in this design.
- `2026-12-13-water-upgrades-snowball-design.md`: building levels and Blacksmith research return, as §8.
  Water, irrigation, point taper and hall abilities are not in this design.
- `2026-12-13-hero-and-walls-design.md`: the hero core stands. Walls are not in this design. "Take points"
  becomes "Farm".

## 13. Approaches considered for building it

1. **Everything in parallel on the new map, behind agreed contracts (chosen by the owner).** One short
   serial round fixes the shared shapes; then independent streams run at once in separate worktrees.
   Fastest to a full game. Risk: the streams meet late, so the contracts round and merge order matter.
2. **Prove each piece on the one-lane map first**, as the earlier workflow said. Safest per piece, but slow,
   and the one-lane map is where matches stall today.
3. **One thin slice through everything** (one lane, two heroes, three items), then widen. Good early feel,
   but most of it would be rebuilt for three lanes and five heroes.

## 14. Build order

Constraints from `docs/superpowers/CONSTRAINTS.md` bind every stream. Only one Unity process can run per
project folder; sim tests need no Unity. Each stream works in its own git worktree on its own files.

**Round 0 — contracts (serial, small).** The shared shapes every stream codes against, with tests:
- `MapLayout.Badlands` with a `Lanes` list (waypoints and tower order per lane) and a `ResourcePoints` list;
  an empty but valid map that the old systems can run on.
- Heroes as a team: `HeroState[]` per player becomes five per player, with role, lane, item slots.
- A `TeamPerks` lookup (respawn, base heal, xp trickle, return speed) that hero code reads and town code writes.
- defs.json schema additions and command ids reserved for every stream; checksum order agreed.

**Round 1 — four streams in parallel.**
- **A. Map:** Badlands terrain, lanes, six towers a side, camps, the Thunderbird, resource points, High noon.
- **B. Team:** five heroes, abilities, roles and lanes, recall, the scorer AI, bonds, roster strip.
- **C. Town tech:** hall tiers, building levels, research, star fusion, tower upgrades, the Buy section.
- **D. Gathering:** camps, haulers, Depot, raids, conversion of the old producers.

**Round 2 — three streams in parallel.**
- **E. Hero Shop:** recipes, queue, shelf, wish lists, buying, serving order, shop panel.
- **F. Support buildings and team calls:** Doc's Office, Training Yard, Stagecoach Station, Telegraph, Bank.
- **G. Personalities and chat:** morale, praise and flame, the line file, the chat box.

**Round 3 — serial.** The bot builder plays everything; bot matches measured and tuned until they end in
20 to 30 minutes; README and STATUS; the owner plays it.

**Any time, separately:** swapping placeholder models for free western art, if the owner approves the
downloads.

Merges happen one stream at a time into the round's branch, with the full test suites after each. Shared
files (`defs.json`, `Match.cs`, `MatchState.cs`, `HudController`, `MatchSceneBuilder`) are where conflicts
will land.

## 15. Left to the builder

- Every number: costs, times, multipliers, ranges, cooldowns, richness, load sizes. All in defs.json.
- Exact tile positions on the Badlands map, within the layout described.
- The item list and recipes, within the counts and families given.
- Chat line wording, within the register described.
- Class and file names inside each stream's own folder.
- How each new building and hero looks as a placeholder model.

## 16. Tests

Every sim rule test-first; checksum coverage for all new state; each refusal case for each new command;
PlayMode tests for each new panel. Chat: every personality × event has a line, and selection is
deterministic. The headline tests: three seeds of bot against bot on Badlands end with a winner inside the
tick limit, and the same seed twice gives the same checksum.

## 17. How it meets today's code (all designer's calls)

A reviewer read this design against the code. These answers settle what it found.

- **One pool of people.** Haulers, shop crafters, building staff and enlisted creeps all draw on Population,
  as today. A camp's assigned workers are its haulers. A hauler who was hit still counts as assigned while out
  of work. The board does not grow.
- **Haulers are real units**: positions, health, targetable, in the checksum, moved by MovementSystem. They
  never fight. The builder stays untargetable and walks to far points as it walks today.
- **Lane on the unit.** Every creep gets a lane id at spawn, from its slot's column pair. "Same lane" for
  bonds, traits and abilities means that id. Creeps fight anything in aggro range on the way, as today; when
  their lane's towers are gone they walk on to the hall. On Badlands the single march target is unused except
  for Defend.
- **The shield becomes per lane.** An outer tower shields only its own lane's inner tower. The hall is
  shielded while all three inner towers stand. This is a rewrite of LaneShield keyed by lane, with the old
  one-ladder behaviour kept for OneLane.
- **Team size is a match setting.** Badlands uses five; OneLane and ThreeLanes keep one (the Marshal), so
  their tests stand. Round 0 adds a hero index to HeroState and Unit and migrates every caller. A hero keeps
  the same index and state across respawns.
- **Focus values.** Push, Hunt, Points and Guard keep their values; Farm is added. The Badlands panel shows
  Push as "Lane" and hides Points.
- **One hero AI.** The scorer replaces today's HeroAi on every layout. Retreat stays (walk out of danger),
  then recall once safe. Existing hero tests are kept where the behaviour is unchanged and rewritten in
  stream B where this design changes it.
- **Traits and research.** Lane traits are counted at spawn, as today. Research and building levels apply to
  living creeps and new ones.
- **Shop money.** An item's price is a little above what it cost to craft. The town earning from its heroes
  is intended (it was the owner's direction in the hero design); the bot tuning in round 3 checks it does not
  run away.
- **Ending.** High noon keeps escalating, so a match must end. As a backstop, at minute 40 the side with more
  structure health left wins ("Sundown").
