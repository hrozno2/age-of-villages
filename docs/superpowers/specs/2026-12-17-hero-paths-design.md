# Hero build paths: one real pick per hero

Date: 2026-12-17. Status: approved 2026-12-17.

## Why

Playtest feedback: "the shop is too automatic" and "I don't see differences between the shop paths."
The data agrees:

- The three paths of a hero share most items. All three Marshal paths end in Hangman's Rifle; all three
  Wrangler paths end in Pony Express Saddle.
- Every item is a plain number (damage, health, speed, attack speed, regen, cooldown). Nothing changes how a
  hero fights, so a "Damage" and a "Survival" path look the same on screen.
- In the analysed match the shop queued 39 of 41 crafts by itself and the player never picked a path.

The core loop says the town exists to serve the heroes and the town design has to take the hero team into
account. The build path is the natural place for that decision, and today it is not a decision.

## Goals

1. Each hero gets one clear pick per match, with a payoff the player can see in a fight.
2. The pick asks something of the town, so town layout and hero builds are tied together.
3. The shop keeps doing the busywork. The player decides direction, not every craft.

Non-goals: new items with buttons to press, a manual item shop, more than three paths per hero, changes to
OneLane or ThreeLanes (they keep today's paths so the pinned results hold).

Anti-goal: a pick that is still only numbers. If the player cannot tell two Wranglers on different paths
apart by watching them, this has failed.

## Approaches considered

- **A. A signature per path (chosen).** Each path keeps six items but ends in its own signature: a change to
  the hero's ability. The player picks one of three cards per hero. Small amount of new sim (ability
  modifiers and a few timed effects), one new piece of UI, and it reuses the shop, wagon and asks that exist.
- **B. Unique top items with their own effects.** 24 new items, each with rules and art. More content, more
  UI, and the difference still lives in the item list the player already doesn't read.
- **C. Drop paths, let the player buy every item by hand.** Fixes "too automatic" by adding chores. Works
  against heroes being their own people who ask the town for things.

A is chosen: it puts the difference where the player looks (the fight) and keeps the pick to one moment.

## Design

### The pick

- A hero starts the match with no path. The shop crafts its **starter** (the hero's first item, the same in
  all three of its paths) as today.
- When the starter is delivered, or at 2:00 if it has not been, the hero asks: the posse row shows
  "Pick a build" and a panel opens with three cards. The match does not pause.
- A card shows: path name, one line saying what changes ("Lasso jumps to a second target"), the building it
  needs ("Needs a Stable"), and the six items as small icons.
- If the player has not picked after 90 seconds, the hero picks its team's default path and says so in chat.
  The game never stalls on this.
- The path can be changed until the hero owns three items of it. After that it is locked for the match.
- The bot picks by its team (comp) at 2:00, deterministically.

### Signatures

- Each path has a signature with two stages. **First mark** at three path items owned (about half strength).
  **Full** when the sixth item, the capstone, is owned.
- The capstone can only be crafted while the town has the path's **home building** (Smithy, Stable, Shooting
  Range, Sheriff's Office, Tesla Workshop or Chapel/Doc, per path). This is the tie to the town: five heroes
  on five different home buildings is a real cost, a team that shares two is cheap.
- When a stage arrives there is a banner ("The Wrangler: Lasso Hand") and the effect is visible in play
  (second lasso line, larger blast ring, glow on buffed allies).

Signatures (full stage; first mark is the same effect at about half the number):

| Hero | Path | Signature |
|---|---|---|
| Marshal | Deadeye | Fan the hammer hits 5 targets instead of 3 |
| | Lawman's Iron | Each fan hit heals him 4% of max health |
| | Quick Draw | Fan cooldown 35% shorter; first shot stuns 0.5 s |
| Preacher | Steadfast | Allies healed by Hymn take 20% less damage for 4 s |
| | Long Sermon | Hymn radius +50%, cooldown 25% shorter |
| | Circuit Rider | Allies in the Hymn move 30% faster for 4 s |
| Tinkerer | Live Wire | Chain lightning jumps to 2 more targets |
| | Insulated | Chain lightning stuns each target 0.8 s |
| | Long Range | Range +40%; the first target takes double |
| Prospector | Rockfall | Dynamite deals triple damage to towers and buildings |
| | Bedrock | Stun 1 s longer; he takes 25% less damage for 4 s after throwing |
| | Mule Train | Blast radius +50%, cooldown 25% shorter |
| Outlaw | Getaway | 40% faster for 4 s after an Ambush |
| | Bushwhacker | Ambush deals 75% more damage to heroes |
| | Ambusher | Ambush stuns 1.5 s; a kill resets its cooldown |
| Wrangler | Stampede | After a Lasso, nearby Riders get +30% speed and damage for 5 s |
| | Rawhide | Stun 1 s longer; he takes 25% less damage for 4 s |
| | Lasso Hand | Lasso jumps to a second target |
| Sapper | Demolition | Powder keg +60% damage to towers |
| | Short Fuse | Powder keg cooldown 35% shorter |
| | Powder Monkey | The keg's splash on troops is tripled |
| Sawbones | House Calls | Field surgery radius +50% |
| | Field Kit | Field surgery heals 60% more |
| | Rider Doc | Healed allies move 30% faster for 4 s |

All numbers are starting values in `defs.json`.

### Items

- Path item lists are reworked so that, within a hero, the three paths share the starter and at most one
  other item, and end in three different tier-3 items. No new items are needed for this.
- Items stay plain numbers. The signature carries the identity.

### Automation

- "Craft what the team wants" stays, on by default, and crafts along each picked path.
- It crafts only the starter for a hero without a path.
- It does not craft a capstone whose home building is missing; the hero asks for that building instead,
  through the asks that exist.
- Manual queueing stays as it is.

### What the player sees

- Posse row: path name and six pips, the third and sixth marked as signature stages.
- Hero panel: the signature line, greyed until earned, with "needs a Stable" while the capstone is blocked.
- Shop panel: the three-card pick, reachable any time until the path locks.
- End-of-match summary gets one row: paths picked and signatures reached, both sides.

## Rules for the builder

- Badlands only. OneLane and ThreeLanes keep today's paths and results; the pinned test holds.
- Sim stays deterministic and integer; new state is in the checksum and in saves.
- Signatures are data: a path entry gets `home`, `signature { name, text, effects[] }`, each effect a kind
  plus numbers for both stages. Kinds needed: ability number change (targets, radius, range, cooldown,
  damage, heal, stun), heal-on-hit, bonus against heroes or against buildings, extra target, cooldown reset
  on kill, and a timed buff on self or on allies in a radius (damage taken, speed, damage). The Feast work
  adds a timed hero buff; reuse it.
- Bot must use the system fully (pick, home building, capstone), or bot matches stop testing it.

## Calls I made (say if you want them different)

1. Unpicked heroes choose for themselves after 90 seconds.
2. A path locks at three owned items.
3. The home building gates only the capstone, not the earlier items.
4. No new items; identity comes from signatures.
5. Two signature stages (three items and six items), so the pick pays off by mid-game, not only at the end.

## Testing

- Sim: every effect kind, both stages, lock rule, self-pick timeout, capstone gate, save and load mid-path,
  determinism, soak with the new command in the fuzzers.
- Bot batch before and after: match length and win split should not swing; no path should win or lose far
  more than the others for a hero.
- View: the pick panel, posse pips and banners at 1366 and 1920, text probes, no overlap.
