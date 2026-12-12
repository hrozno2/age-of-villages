# MOBA tropes: heroes with personalities, a stocked shop, and the lane furniture — design

Extends `2026-12-13-hero-and-walls-design.md`. Owner's direction (2026-12-13): lean into MOBA tropes; the
economy works toward crafting and stocking the items the hero buys; two or three heroes picked at random,
each with a random AI personality; the player can praise or flame the hero, with effects that depend on the
personality; the hero talks in chat about how good or bad the builder is.

The joke of the game: you are the support player nobody thanks. Tone is affectionate parody, PG: salty, not
abusive — no slurs, no real-world insults.

Everything numeric lives in defs.json; chat lines live in a separate data file. All of it is deterministic
from the match seed.

## 1. Three heroes, picked at random

Each side's hero is drawn from the seed (the two sides may match). All use the hero rules already designed.

| Hero | Role trope | Kit |
|---|---|---|
| **The Marshal** | ranged carry, weak early, scales with gear | revolver; *Fan the hammer* burst |
| **The Prospector** | tanky bruiser / initiator | pickaxe melee; *Dynamite* area stun; tough, slow |
| **The Tinkerer** | burst mage, squishy | arc pistol; *Chain lightning*; stronger near powered buildings |

Each hero prefers different shop buildings (carry: Blacksmith and Range; bruiser: Blacksmith coats and
Saloon; mage: Tesla Workshop and Generator), so the right town differs by draw.

## 2. Personalities, morale, praise and flame

Each hero also draws a **personality** from the seed, hidden at first and revealed on the hero panel after
the player's third praise/flame ("Looks like you've got a Tilter").

The hero has **morale** from −100 to +100, starting at 0, drifting toward 0. Morale changes with events
(kills, deaths, level-ups, getting the item they wanted, finding the shop empty, the town starving) and with
the player's two buttons: **Praise** and **Flame**, sharing a 45-second cooldown.

Morale effects (all scaled by defs): attack speed and damage from −10% to +10%; how closely the hero follows
the player's stance/focus/route preferences; at very low morale the hero may "go AFK" at the fountain for a
few seconds or refuse to group; at very high morale, overconfident dives for some personalities.

| Personality | Praise | Flame | Quirk |
|---|---|---|---|
| **Tryhard** | small boost | plays more carefully, slight boost | types "focus" a lot |
| **Tilter** | steadies | morale crashes, plays reckless | blames the builder first |
| **Ego carry** | overconfident: dives towers | ignores your preferences for 60 s ("muted") | demands items |
| **Chill veteran** | tiny boost | shrugs it off | hard to move either way, steady |
| **Troll** | gets lazy | plays better out of spite | random emotes |

Commands `PraiseHero` and `FlameHero`; morale, personality and cooldowns are checksummed sim state.

## 3. Chat

A chat box in the HUD shows lines from your hero, the enemy hero (all-chat banter) and system messages.
Lines are canned, chosen deterministically from a data file keyed by personality × event, with variety and a
per-event cooldown so it never spams. Events include: match start, first blood, hero death (and under
tower), kill, level up, wanted item out of stock / no such building, got the item, town starving or out of
water, tower lost, point captured, praised, flamed, winning hard, losing hard ("ff at 15"), victory, defeat.

Examples of the register: "builder no boots??", "shop empty again. unbelievable", "ok that blacksmith is
actually huge", "gg builder diff", "? ? ?", "report my town planner". Pings ("?" on the minimap) come with some.
The chat is view-only flavour driven by sim events; it never feeds back into the sim.

## 4. The economy stocks the shop

Replaces "the hero buys if the building exists" with real stock.

- Each shop building has **shelves**. The player queues items to craft there; crafting takes workers'
  time and resources (wood, gold, food, water as fits the item), and the finished item sits in stock.
  Shelf space grows with building level. An **auto-restock** toggle per item keeps one in stock.
- The hero buys from stock with their purse; the payment goes to the town. An empty shelf means the hero
  goes without — and says so.
- Consumables give the town repeat business: Saloon whiskey (heal), canteen (water → sustain in lane),
  rations (food → regeneration), dynamite sticks.
- The hero panel shows the hero's wish list (next items on their route) with a "stock it" shortcut, so the
  loop is: watch what your hero wants → make sure the town can make it → keep it stocked.
- Raw resources therefore matter through items: farms and wells feed consumables, mines and wood feed gear,
  power feeds gadgets.

## 5. Lane furniture and trope buildings

On the one-lane map, both sides get the classic layout, built from the existing building/unit systems:

- **Nexus:** the town hall, by another name in chat only.
- **Fountain:** the hall's plaza heals the hero quickly and zaps enemies who dive it. The hero **recalls**
  (a short channel, interrupted by damage) instead of walking the whole way home.
- **Outer and inner lane towers** (already designed), plus a **Barracks** per side between inner tower and
  town: while it stands, normal creeps; when it falls, the attacker's waves include a tough **super
  creep**. It respawns after a few minutes.
- **Jungle camps** off the lane (coyote den, bandit camp): neutral monsters giving xp and purse. A hero
  with focus "farm" clears them between waves. Camps respawn.
- **Boss pit** (the Thunderbird): a strong neutral; the side whose hero lands the kill gets a timed buff
  to creeps and hero. Heroes argue about it in chat.
- **Shrines** on the lane edges: brief speed/heal pickups.
- **General Store** (new town building): consumables and the cheap starter items.
- **Lookout post** (new town building): extends the minimap's view of jungle and boss timers, and gives
  the hero the sense to retreat earlier when outnumbered. (There is no fog of war in this version; this is
  the "buy wards" trope turned into a building.)
- **Training yard** (new town building): slowly gives the hero xp while they are dead or at home —
  catch-up for a hero who is behind.
- Trope items in the shop tables: boots first, a big damage item with an absurd price, a "ten-gallon hat"
  for the mage, a revive token.

New focus option for the hero: **Farm the jungle**. A hero losing badly proposes surrender in chat at 15
minutes; only the player can actually resign.

## 6. Build order (each a reviewed round; earlier rounds stay playable)

1. Hero core, lane towers, creep scaling, hero panel and the three preference dials (previous design).
2. Shop stock and crafting, wish list, General Store, consumables.
3. Three heroes, personalities, morale, praise/flame, chat.
4. Fountain and recall, barracks and super creeps, jungle camps, boss, shrines, Lookout, Training yard.
5. Walls and gates; then building levels, water and irrigation, point taper.
6. Bot plays the full loop (stocks its shop, uses all buildings); balance pass on the one-lane map.

Tests follow the existing pattern: every sim rule test-first, checksum coverage for all new state, bot
matches finishing on the one-lane map, PlayMode tests for each new panel. Chat gets a test that every
personality × event has at least one line and that selection is deterministic.

## 7. Strategic points become towers (owner, 2026-12-13)

On the one-lane map there are no capture points. The lane is held by towers instead:

- The two outer points become each side's **outer tower**; each side also has an **inner tower** at the
  edge of its zone (as already designed). The centre of the lane is neutral ground, later home to the
  shrines and the boss pit.
- Towers are tough, shoot creeps first and the hero when the hero attacks their hero under them (the classic
  aggro rule), cannot be rebuilt, and must fall in order: outer, then inner, then barracks, then the hall.
  A structure takes 75% less damage while the one in front of it stands.
- Point income is gone on this map. The town earns from its mines, the marketplace and the hero's shopping;
  destroying an enemy tower pays the town a one-off bounty (150 gold) and the hero purse (80).
- Creeps no longer need a "March on" choice here: they push the lane toward the next enemy structure. The
  target bar shrinks to **Push** and **Defend**.
- The three-lane map keeps its capture points and its target bar unchanged, as the older mode.
- The "points pay less over time" rule from the earlier design applies only to the three-lane map.

This is built in round 1 of the build order above, together with the hero core.

## 8. The Hero Shop and item recipes (owner, 2026-12-13) — replaces section 4's "shelves in each shop building" and the gear table in the hero design

- Every town starts with a **Hero Shop** (the hero's own blacksmith) beside the hall, already built. It is
  separate from the **Blacksmith** building, which stays an army building (creep damage for adjacent
  military buildings). The Hero Shop cannot be built, moved or sold; it can be destroyed only after the
  inner tower falls and is rebuilt free after a delay. It takes workers (1–3): more workers craft faster.
- **All hero items are crafted at the Hero Shop from recipes.** A recipe lists resources (food, water,
  wood, gold) and, for bigger items, component items — the MOBA build tree:
  - basics (resources only): Boots, Iron sights, Leather vest, Canteen, Whiskey, Dynamite stick;
  - mid items (two basics + resources): e.g. Spurred boots = Boots + Leather vest + 80 gold;
  - big items (two mid/basic + a lot): e.g. Peacemaker, Ten-gallon hat, Thunder coil, Revive token.
  About 6 basics, 6 mid and 5 big items in the first version, all in defs.json.
- The player queues crafts at the Hero Shop; each takes time scaled by its workers. Finished items sit on
  the shop's shelf (limited slots, more with shop level). **Auto-craft** can be toggled per item, and
  "craft what my hero wants next" is a single toggle that follows the hero's wish list.
- Some recipes need a town building to exist: Tesla Workshop (powered) for electric items, Stable for the
  horse, Saloon for whiskey, a Well for the canteen. So the town still decides what the shop can make.
- The hero buys finished items from the shelf with their purse (payment to the town), combining components
  they already carry as in any MOBA; six inventory slots; consumables stack.
- **The heroes play as a normal MOBA player would:** lane, last-hit creeps for purse, trade with the enemy
  hero, back off under tower, recall to buy when they can afford the next item and it is in stock, return
  to lane, rotate to jungle camps and the boss, group to push after a won fight. The player's stance, focus
  and route preferences, and morale, lean those decisions but never replace them.
- The gear previously listed under individual buildings (Blacksmith revolvers and coats, Stable horse,
  Range dead eye, Sheriff ability, Tesla arc pistol) moves into the Hero Shop's recipe tree; hero abilities
  come from the hero's own kit and levels, not from buildings.

## 9. Base defence as a design game (owner, 2026-12-13)

The player lays out the base so the enemy hero and creeps have a hard time getting through. The enemy bot
does the same against the player's hero. Structure kinds are drawn from the range of defensive buildings
across the MOBA genre (lane turrets with plating, forts and keeps with healing wells, walls and gates,
barracks, shrines, fighting cores, fortification glyphs, mercenary camps, backdoor protection), renamed and
re-themed for the Wild West; nothing is copied by name or look.

### What the player can build (Defence tab)

| Structure | Genre trope | What it does |
|---|---|---|
| **Palisade wall / Gate** | walls and gates | blocks; gate lets own side through. Reinforce to adobe, then stone |
| **Barbed wire** | slowing terrain | cheap; slows and lightly hurts enemies crossing it |
| **Dynamite mine / Tar pit** | traps | hidden one-shot burst / lasting slow patch; re-armed by a worker |
| **Watchtower** | basic turret | all-round shots |
| **Gatling tower** | anti-wave turret | fast, low damage, shreds creeps, weak against heroes |
| **Sharpshooter tower** | anti-hero turret | long range, slow, hits heroes hard, ignores creeps unless alone |
| **Mortar pit** | siege/splash | lobs over walls, splash, cannot hit close targets |
| **Tesla coil** | powered turret | chain lightning; only works inside generator range |
| **Stockade** | fort / keep | big anchor: tough, has its own gun, strengthens walls joined to it, garrison point for militia |
| **Water trough** | healing / mana well | own hero drinks to restore health and grit; long cooldown; can be destroyed |
| **Bell tower** | fortification glyph | active: all own structures take no damage for 5 s; long cooldown |
| **Carpenter's yard** | repair | workers walk out and repair damaged structures for wood |
| **Hired-guns post** | mercenary camp | pay gold to add bandits or a cannon wagon to the next wave |
| **Lookout post** | vision / wards | (already designed) |

Lane towers, the barracks and the hall are pre-placed and follow the fall-in-order rule already designed.
Added to them: **plating** (early on, towers have armour plates; each one broken pays the attacker a small
bounty, and all plates drop at 8 minutes), **backdoor protection** (structures take much less damage when no
enemy creeps are nearby), and a **fighting core** (once the inner tower falls, the hall shoots back and has a
slowly regenerating shield).

### Reinforcing and focus

- **Reinforce** any defensive structure on its card, levels 1–3, for wood/gold (and stone-grade walls need
  the Carpenter's yard). Each level adds health and one perk per kind (walls: thorns; gates: murder holes
  that shoot; towers: range).
- **Defence doctrine**, chosen at the hall, one at a time, switchable on a long cooldown — the "focus" the
  owner asked for:
  - **Masons:** walls cheaper, tougher and self-repairing.
  - **Gatekeepers:** gates shoot, close faster, and slow enemies near them.
  - **Gunners:** towers gain range and fire rate; ammunition lasts longer.
  - **Well-keepers:** troughs recharge faster and also heal nearby creeps.
- **Ammunition:** towers draw on a town ammunition stock crafted from wood and gold (a worker job at the
  Blacksmith). Out of ammunition, towers fire at a third of their rate. This ties defence to the economy and
  keeps turtling from being free.

### Grit (hero mana)

Hero abilities cost **grit**, which regenerates slowly, faster in the fountain, and from Water troughs and
canteens. This gives troughs and the Well-keeper doctrine their purpose.

### Keeping it a contest, not a stalemate

- A **defence allowance** (structure points) that grows with time and hall level caps how much can be built.
- Every third wave brings a **cannon wagon** creep that outranges towers and targets structures.
- Heroes play structures like a MOBA player: wait for the wave before hitting a tower, never dive a fresh
  one, go around or through the weakest wall segment, target troughs and carpenters first. Stance and morale
  shift how patient they are.
- The bot designs its base from a few templates varied by seed (wall-heavy, tower-heavy, trap-heavy), picks
  a doctrine to match, and its hero has to solve the player's layout in turn.

### Build order

After the hero, shop and personalities: walls/gates and the four tower kinds; reinforce and doctrines;
traps, wire and troughs with grit; stockade, bell tower, carpenter, hired guns; plating, backdoor
protection and the fighting core; then the bot's base templates.

## 10. Shopkeeping mechanics for the Hero Shop (owner, 2026-12-13)

Borrowed in spirit from the shopkeeping-for-adventurers genre (item-shop sims where you price, haggle,
craft to order, read customers' reactions and gear up heroes who go out and fight) and adapted to a shop
with exactly one, very opinionated customer. Mechanics only; no names, art or text are taken.

- **You set the price.** Each item has a base value; the player picks a price on a slider (50%–200%). The
  hero has a sense of what it is worth, which depends on personality and how badly they need it.
  - Overpriced: the hero refuses, grumbles in chat, loses a little morale, and may come back later.
  - Fair: buys.
  - Cheap: buys at once, morale up, the town earns less.
  The hero's reaction (an emote over their head and a chat line) is how the player discovers the right
  price; the panel remembers the last reaction per item.
- **Haggling on big items.** For big items the hero makes a counter-offer. The player answers with one of
  three choices — hold firm, meet halfway, give a discount — and the outcome depends on personality (an Ego
  carry walks out if you hold firm twice; a Chill veteran always meets halfway). One short exchange, not a
  minigame.
- **Goodwill.** Discounts build a goodwill meter; surcharges and refusals spend it. High goodwill makes the
  hero accept higher prices later and follow your preferences more; at zero they shop grudgingly. This sits
  beside morale: morale is how the match is going, goodwill is how they feel about *you*.
- **Urgent requests.** The hero sometimes asks for something specific with a timer ("need armour, their
  Marshal is fed"). Having it on the shelf in time gives morale, goodwill and a tip; missing it gets you
  flamed.
- **On the tab.** A hero short on purse can ask for credit. If you agree they take the item now and pay
  from future bounties, with a little interest; a hero who keeps dying pays slowly.
- **Quality.** A crafted item rolls common, fine or masterwork from the shop's level, its workers and
  optional extra materials. Better quality means better stats and a higher price the hero will accept.
- **Blueprints.** Only basics are known at the start. New recipes are unlocked by crafting enough of their
  components, by Hero Shop levels, and by **trophies** the hero brings home.
- **Loot and trophies.** Jungle camps and the boss drop materials (coyote pelt, bandit iron, thunderbird
  feather). The hero carries them home and sells them to the shop — the player decides what to pay — and
  rare recipes need them.
- **Display case.** One featured slot: the hero looks there first and will stretch their budget for it.
- **Wear and repair.** Dying dents the hero's gear, reducing its stats until the shop repairs it (a quick
  job that costs a little wood or gold and a worker's time). Before a big fight the hero may ask for a
  "tune-up": a short timed buff.
- **Stations and specialists.** The Hero Shop has three stations — gunsmith, tailor, tinkerer — and the
  workers assigned to each decide which kinds of item craft quickly.
- **The peddler.** A travelling peddler visits now and then selling a rare component or material to the
  town for gold, first come first served between the two builders.
- **The ledger.** A small end-of-match and mid-match summary: income from the hero, items sold, items
  refused, goodwill, "customer satisfaction".

The bot's builder uses the same rules with simple policies (fair prices, meets halfway, gives credit to a
hero who is ahead).

Build order within the shop work: recipes, crafting queue and shelf → pricing with reactions and goodwill →
urgent requests and the tab → quality, blueprints, loot → haggling, wear and repair, stations, peddler,
ledger.

## 11. The three-lane map, refreshed as the main map (owner, 2026-12-13)

The three-lane map becomes the main map, rebuilt around the hero, towers, jungle and base defence. The
one-lane map stays as the small tuning map (same rules, one lane, no jungle).

### Layout (square, larger than today's 96 — about 128 tiles a side, point-symmetric)

- **Bases in opposite corners** (south-west and north-east). Each base is the town's build zone: hall and
  fountain at the back corner, the Hero Shop beside it, fertile soil, gold veins and a forest edge inside.
- **Three lanes** leave each base through three gaps: the **north trail** and **south trail** run along the
  map edges and turn the far corner; the **main street** runs straight down the diagonal. The base's walls,
  gates and towers are designed around those three approaches — a real choice about which side to
  fortify.
- **Each lane, each side:** outer tower, inner tower, then a barracks at the base gap. Fall-in-order,
  plating, backdoor protection and super creeps as designed, per lane. The hall is open to attack once any
  one lane's barracks has fallen.
- **The arroyo** (a dry riverbed) crosses the map on the other diagonal, cutting all three lanes at their
  middles. It is neutral ground and the fastest way between lanes.
- **Badlands (the jungle)** fill the four wedges between lanes: winding paths, coyote dens, bandit camps,
  and one big camp per wedge. Camps respawn; a hero with focus "farm" clears them between waves.
- **Two big objectives in the arroyo**, one toward each side lane:
  - the **Thunderbird** (boss): the side that kills it gets a timed buff to hero and creeps;
  - the **Payroll stagecoach**: appears every few minutes and rolls along the arroyo; the hero who robs it
    brings a lump of gold home to the town.
- **Shrines** where the arroyo meets each lane; a **Lookout post** reveals the timers for the nearest
  objective.
- **Claims:** a few gold veins and fertile patches lie just outside each base, in the near badlands — richer
  than those inside, but outside the walls. Building there is allowed in small "claim" zones and is how the
  town expands; they are what the enemy hero raids.

### Creeps and the hero on three lanes

- Military buildings send a wave down every lane. The formation board's column pairs map to lanes
  (north, main, south), so the player chooses how to weight the lanes by where recruits are placed — the
  earlier "split by column" idea returns here as the normal way the map works.
- The hero picks a lane like a MOBA player (their role's usual lane first), then rotates to fights,
  objectives and the lane under pressure. A new preference, **Lane** (north / main / south / roam), leans
  that choice.
- "Defend" recalls creeps and hero to the base; the under-attack alert names the lane.

### Teams

The map is built for up to three towns a side (one per lane, each with its own builder and hero), matching
the original goal of team multiplayer. The first version is still one builder and one hero against one bot;
allied bot builders and real multiplayer come later, and the layout already has room for them.

### Build order

The refreshed three-lane map is built after the hero works on the one-lane map (hero core, towers, shop),
so the hero's lane behaviour is proven on the simple map first; then lanes ×3, arroyo and badlands, camps,
the two objectives, claims.

## 12. A team of heroes per town: 3v3 and 5v5 (owner, 2026-12-13)

Each town supports a whole team, not one hero. The player's job becomes managing several needy customers at
once. This replaces "one hero per town" everywhere above; the one-hero rules apply per hero.

- **Team size** is a match setting: **3v3** (default) or **5v5** on the three-lane map; 1v1 or 3v3 on the
  one-lane tuning map.
- **Roster of five**, drawn at random without repeats within a team, each with their own random personality:
  - The Marshal — ranged carry
  - The Prospector — tank / initiator
  - The Tinkerer — burst mage
  - **The Preacher** — support: heals and shields allies, weak alone
  - **The Outlaw** — jungler / assassin: lives in the badlands, ganks lanes, steals objectives
- **They play as a team like MOBA players do:** roles take their usual lanes (3v3: one per lane, or two
  lanes and a jungler by draw; 5v5: solo, mid, duo with support, jungler), they rotate, group for
  objectives, and team-fight. Each hero keeps their own level, purse, six item slots, grit, morale and
  goodwill.
- **Managing their needs is the game:**
  - A **roster strip** on the HUD shows every hero: portrait, health, level, purse, mood face, and what
    they want next. Clicking one opens their panel (dials, praise/flame, tab, haggling).
  - **One shop, many customers.** Shelf space and crafting time are shared, so the player decides who gets
    geared first: a **serving order** list, plus per-item "reserved for" tags. Two heroes wanting the same
    item argue about it in chat; the one who loses out takes a morale hit.
  - Wish lists differ by role (carry: damage; tank: coats; support: cheap utility and wards-equivalents;
    jungler: early boots and a hunting item), so the town's buildings and stations must cover several
    recipe families, not one.
  - Urgent requests can overlap; fulfilling one may mean failing another.
  - Praise and flame target one hero, or the whole team at once (weaker, and personalities react
    differently to being singled out versus shouted at as a group).
- **Team chemistry.** Heroes also react to each other: a fed carry lifts the team's morale; a Tilter drags
  down neighbours; an Ego carry and a Troll on one team bicker. Team morale is the average with these
  pulls, and it affects how well they group and whether they follow calls. Chat shows the squabbles
  ("who took my kill", "support has more gold than me") alongside the complaints about the builder.
- **Team calls.** Besides per-hero dials, the player has a few team-level calls on cooldown, in the spirit
  of pings: **Group up**, **Take the objective**, **Back off**, **Split push**. Heroes follow them
  according to morale, goodwill and personality — a call ignored is itself feedback.
- **Fountain and Hero Shop** serve everyone; recall timing is staggered by the heroes so they don't all
  leave lane at once (unless morale is low).
- **Scaling:** hero bounties, respawn timers and creep strength are per team size in defs.json, so 3v3 and
  5v5 both land in the 20–30 minute range.
- **Bot:** the enemy builder runs its team the same way with simple policies; its heroes have their own
  personalities and bicker in all-chat.
- The earlier note about several builders per side (team multiplayer) still stands as a later mode: allied
  builders would each run part of the team.

Build order change: the hero core is still proven with one hero on the one-lane map; then the roster of
five and team behaviour (lanes, rotations, team fights); then the roster strip, serving order and team
calls; then chemistry and the squabbling chat.

## 13. The home base stays the centre of the game (owner, 2026-12-13)

With heroes, shop and lanes added, the base must remain a big design problem in its own right: where things
go matters for the economy, for defence and for the heroes. The existing synergy engine (data-driven
modifiers: adjacency, radius, terrain, power; shown as a preview while placing) is kept and widened.

### Layout synergies (all in defs.json, all shown in the placement preview)

- **Economy (existing, kept):** windmill beside farms; sawmill near forest; houses near a saloon; houses
  dislike industry; power boosts producers.
- **Economy (new):** well beside farms and irrigation; marketplace near houses trades faster; storage
  sheds beside producers raise their stock cap; a road tile network makes workers and the builder faster
  and extends "adjacent" by one tile along the road.
- **Hero Shop:** stations work faster next to their matching building — gunsmith by the Blacksmith, tailor
  by the Stable/ranch, tinkerer by a powered Tesla Workshop; a storage shed beside the shop adds shelf
  slots; a saloon within reach raises goodwill gained per sale.
- **Heroes at home:** fountain strength grows with houses and wells around the plaza; a Training yard by
  the barracks shortens respawn; a Lookout by a gate warns earlier.
- **Defence:** towers joined to a wall line gain range ("firing step"); a Stockade strengthens every wall
  segment connected to it; a gate between two towers closes faster; a Tesla coil chains through wet ground
  (troughs, irrigation) for extra targets; a Carpenter's yard repairs faster the closer it is; ammunition
  reaches towers faster along roads; barbed wire in front of a wall multiplies thorns damage.
- **Negative synergies / risks:** industry and military next to houses slow growth; a generator or powder
  store explodes when destroyed and hurts neighbours; clustered buildings share mortar and dynamite splash;
  everything outside the walls (claims) produces more but is exposed.

### Districts

When enough buildings of one family sit together they form a **district** with a named bonus and a visible
ground tint: Farm quarter, Mining camp, Main Street (houses, saloon, market), Barracks row, Workshop yard
(Hero Shop, Blacksmith, Tesla Workshop). District bonuses are larger than pairwise ones, which rewards
planning zones rather than sprinkling.

### Protection layers

The base has rings the attacker must work through, and the player decides how thick each is and on which of
the three approaches: outer claims → wire and traps → wall line with gates and towers → inner yard (shop,
barracks, fountain) → hall with its shield. Buildings can be marked **Protect first**, which is where
militia, the bell and carpenters go first. The zone is tight enough that not everything fits behind walls:
economy outside is richer but raided; economy inside is safe but crowds out defences.

### What makes layouts differ from match to match

The hero draw (which stations and items matter), the enemy team (anti-hero towers versus anti-wave), the
doctrine chosen, the seed's placement of veins, soil and forest in the zone, and which lane the enemy
pressures. The end-of-match ledger includes a base report: damage absorbed per structure, synergy and
district bonuses earned, what the enemy heroes died to.

### Readability

A layout overlay (hold a key): synergy links drawn between buildings, district tints, tower ranges, wall
integrity, weakest approach highlighted. The existing green/red ghost and bonus labels extend to all of
the above.

Built incrementally: each new building arrives with its synergy rows; districts, roads, the overlay and
"Protect first" come with the base-defence rounds.
