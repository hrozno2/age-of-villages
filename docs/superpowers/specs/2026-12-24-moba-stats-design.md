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
