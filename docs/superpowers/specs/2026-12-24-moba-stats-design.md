# MOBA stats, mana and items (owner, 24 Dec)

## Why

The owner wants magic units and wants the MOBA side to feel familiar to League of Legends players. Stats, damage math, mana and the roles of items should work the way such a player expects. Names stay our own.

Owner, verbatim: "keep standard names so its not confusing. hero mana makes sense with wells also." and "make it so a player can easily connect our item to the league item, and that it's effect is somewhat similar, so it's not conusing."

## The line we keep

- Standard genre stat words are used as they are.
- Item, hero and ability names are original and Western, and never a parody or near-copy of League's names.
- An item "connects" because it does the same job, gets the same stat kinds in similar proportions, and has the same place in the recipe tree. Its in-game text says plainly what it does, for example "Heals you for 12% of the physical damage you deal". Nothing in the game names League.

## Stats (every hero, soldier and tower)

Health, Health Regen, Mana, Mana Regen (heroes only), Attack Damage, Ability Power, Armor, Magic Resist, Attack Speed, Ability Haste, Move Speed, Range, Armor Penetration, Magic Penetration, Life Steal.

- Every attack and ability is **physical**, **magic** or **true** damage. Guns, fists and blades are physical. Sparkers, airships and the magic abilities are magic.
- **Damage taken** = damage × 100 / (100 + resist − penetration). A resist at or below zero means full damage. All integer math with fixed scaling, deterministic.
- **Toughness** (the flat %, capped at 65) goes away; armor and magic resist replace it.
- **Ability Haste:** cooldown = base × 100 / (100 + haste).
- Each soldier kind gets armor and magic resist that suits it: an iron wagon has high armor, low magic resist; a medic has some of both.
- **Towers and the town hall** get armor and magic resist. A tower's shots at the same hero hit harder each time, up to a cap, and reset when it switches target.

## Mana and wells

- Hero abilities cost mana and still have cooldowns.
- Mana regenerates slowly. Heroes refill health and mana quickly at home and at the wells. The wells today restore health and "grit"; mana replaces grit.
- The hero AI goes to a well or home when its health **or mana** runs low (today's well-seeking uses health and grit).

## Items

- About 30 items in three tiers:
  - starter and basic components (single stats);
  - mid components;
  - completed items with a stat package and, often, one unique effect, as League's completed items have.
- Boots get their own family, with Armor, Magic Resist, Attack Speed and Ability Haste versions.
- Reuse the 17 items where a role fits (retune and rename), add the rest.
- Effects that must be covered: life steal, anti-heal (cuts healing), armor and magic penetration, a spell shield (blocks one enemy ability every so often), a burst Ability Power item, damage reflected to attackers, short untargetable stasis on use, mana with Ability Haste, an attack speed item that adds magic damage on hit, a shield when hurt badly.
- The build board's shop lists are re-made from the new items: each build sells its leaning (Iron Horse: Attack Damage and penetration; Open Range: Attack Speed, Move Speed and life steal; Medicine Show: Ability Power, mana and healing), plus all components and boots.
- Hero paths (marks and full builds) are re-made from the new items.

## Out

No crit (random spikes make fights harder to read).

## Numbers and pins

- Every number is in `defs.json`.
- The core game's fights change, so its own pins and recorded rows are re-recorded on purpose, with this file named beside them. The old game's pins (GoldenChecksum, `ATeamOfOne…9637`) must still hold.
- One batch pass afterwards: no hero above 60% wins on 60 seeds, and no build above 60%.

## Order

1. Stat model, damage kinds, resists, towers, mana and wells (rules and view).
2. Items and hero paths, with the shop lists.
3. The batch pass.

## Groups or Nonstop (owner, 24 Dec: "let the player switch between groups and all the time")

New players watched their soldiers arrive one by one and die to a single hero. So each town has one switch (beside "All soldiers", key N) for all its trails, free and at any time.

- **Nonstop**: every soldier walks straight on, as before.
- **Groups**: a new soldier walks to the front of its trail and waits; every 30 seconds all who wait set off together, on every trail at once. Who is still walking there goes with the next group.
- **The place**: the spot won from the enemy, else the trail's point nearest to the town's foremost tower, else just outside the town. Never inside the land its wall can close in, so with only the inner tower left the group stands in front of it.
- Who waits fights whatever comes within 9 tiles of the place and does not run farther. Switching to Nonstop sends everyone who waits; nobody on the way is called back.
- What charges by its own rule goes at once: rider and wagon charges, tunnels, the train, summoned soldiers, "All here".
- A person's new match and the computer's towns start in Groups. An old save goes on as Nonstop.

Numbers: `houseRules.stream` in `defs.json`: `groupTicks` 300, `groupReach` 9000, `botGroups` true. Code: `StreamGroups.cs`.

Measured on Badlands, the computer (normal, Western towns) on both seats:

| | matches | Groups : Nonstop | median | to Sundown | comebacks | soldiers lost to heroes |
|---|---|---|---|---|---|---|
| both Nonstop (before) | 32 | | 17 min | 0 | 11 of 23 | 18% |
| both in Groups, 30 s | 32 | | 17 min | 1 | 12 of 17 | 14% |
| one each, 20 s | 64 | 21 : 42, 1 draw | 16 min | 2 | 27 of 43 | 15% : 19% |
| one each, 30 s | 64 | 22 : 42 | 17 min | 0 | 20 of 44 | 15% : 18% |
| one each, 40 s | 64 | 23 : 41 | 17 min | 0 | 26 of 45 | 14% : 18% |

Groups feeds the heroes less but loses to Nonstop two times in three, whatever the seconds: over the 60% we want. So the seconds stay at 30, and the computer uses Groups too, so that a new player and the computer play alike. A player who switches to Nonstop has the edge for now.
