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
