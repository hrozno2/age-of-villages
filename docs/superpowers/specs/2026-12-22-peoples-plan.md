# Peoples for the core game: what the reference games do, and a plan

Report of 22 December 2026, for the owner. **No longer on hold (owner, 24 December): built out in `2026-12-24-races-design.md`.** No game code changed.

**Your words:** look at how the games we keep naming make their sides different, plan peoples from that, keep passive stat changes to a
minimum, focus on playstyle.

**The short answer:**

- The best side differences change **what you do**, not **how big the numbers are**. Night Elf buildings walk. Undead build only on blight.
  Necrons pay no requisition. Huns build no houses. Each one changes a decision you make every minute.
- The core game already has the right hooks: soldier buildings that stream down trails, workshops, upgrades, heroes, buffs, walls, towers,
  the carrier, hawks, and "everything onto one trail".
- The cheapest strong difference for us is **how a people's soldiers reach the fight**: when, from where, and what happens when they
  survive. That touches one system (the stream), the bot can learn it, and it shows on the map.
- Plan: four peoples. Humans stay the measure. **Orcs first**: their mechanic already exists in code, and they are the furthest from Humans.
- In the core game a side picks **one** thing: its people. The nations' stat passives (cheaper houses, +40% building health, scrip) stay in
  the Full game. Each people gets at most one small passive, and three of the four get none.

---

## 1. What the reference games do, by mechanism

Facts were checked on the web on 22 December 2026 (sources at the end). Where a source was thin, the line says so.

### How they build

| Game | Side | What is different |
|---|---|---|
| Warcraft III | Undead | Acolytes summon a building and walk away; it builds itself. Buildings stand only on blight, dark ground that spreads from other Undead buildings. |
| Warcraft III | Night Elves | Wisps build by turning into the building. The big "ancients" are living trees. |
| Warcraft III | Humans | Several peasants can work on one building and finish it sooner. |
| Age of Empires II | Huns | Need no houses at all. Saves wood and clicks early, but leaves less to wall with. |

**Lesson:** a different way to place or finish buildings changes the opening and where your town can grow.

### How they gather

| Game | Side | What is different |
|---|---|---|
| Warcraft III | Night Elves | Wisps take wood from a tree without cutting it down. Gold needs the mine "entangled" by a Tree of Ages first. |
| Warcraft III | Undead | The gold mine must be haunted first. Acolytes stand by it and the gold just arrives; no carrying. |
| Dawn of War (Dark Crusade) | Necrons | Use power only. Their units cost no requisition, so they do not have to hold the capture points the others fight over. |
| Age of Empires II | many | Small gathering bonuses (for example, a town centre that works a little faster each age for the Persians). |

**Lesson:** strong, but a gathering change moves every other number in the match. It is also the hardest thing to teach the bot.

### How they expand

| Game | Side | What is different |
|---|---|---|
| Dawn of War | Eldar | Webway gates raise the squad cap, let infantry jump from gate to gate, and can be moved across the map. |
| Age of Empires II | Cumans | Can build a second town centre an age earlier than anyone else. One rule, a whole new opening. |
| Warcraft III | Undead | Must spread blight to grow, so an expansion needs a building there first. |

**Lesson:** "where you are allowed to be" makes big differences with one rule.

### How they heal and recover

| Game | Side | What is different |
|---|---|---|
| Warcraft III | Night Elves | Moon wells refill health and mana near home. |
| Warcraft III | Undead | Units heal while standing on blight. |
| Dawn of War (Dark Crusade) | Necrons | A beaten army phases out and is rebuilt at home; Tomb Spyders make scarabs by paying with their own health. |

**Lesson:** where and how a side recovers decides whether it fights forward or falls back. Cheap to show, easy for the bot.

### How they move

| Game | Side | What is different |
|---|---|---|
| Warcraft III | Night Elves | Ancients uproot and walk. While walking they lose their building armour, so moving has a real price. |
| Dawn of War | Eldar | Buildings relocate; infantry teleports between gates. |
| Desperados | the gang | Only one member climbs, another carries two bodies, another lures with a bottle. Who goes where is the puzzle. |

**Lesson:** a movement rule changes the map for that side alone. It needs a clear price (the ancients' armour), or it is just better.

### How they use buildings

| Game | Side | What is different |
|---|---|---|
| Warcraft III | Orcs | The burrow is a house that turns into a defence when workers climb in and shoot. |
| Warcraft III | Humans | Workers can be turned into militia for a short time when the town is hit. |
| Warcraft III | Night Elves | Ancients fight in place and can walk to the front. |

**Lesson:** one building with a second job adds a decision without adding a building.

### How they upgrade

| Game | Side | What is different |
|---|---|---|
| Age of Empires II | every civilisation | The biggest difference is the **gaps** in the tech tree: what a civilisation cannot build or research. Then one or two unique units, two unique techs, and a few bonuses that are mostly small. |
| Dawn of War (Dark Crusade) | Tau | Commit to one of two branches of allies (Kroot or Vespid lines). I could not confirm the exact names or costs. |
| Dawn of War | Orks | Waaagh banners raise the Ork army size; Orks grow by building banners and by fighting. |

**Why AoE2 keeps bonuses small:** with dozens of civilisations on the same rules, a big number decides matches by itself. Small numbers plus
gaps let every civilisation stay in the 45 to 55% band while still feeling different. The feel comes from the gaps and the unique unit,
not from the percentages.

### How they fight

| Game | Side | What is different |
|---|---|---|
| Dawn of War | Space Marines | Few, slow, expensive squads that rarely break. |
| Dawn of War | Imperial Guard | Many cheap squads; leaders attached to squads keep them in the fight. (Commissar details not confirmed by my searches.) |
| Dawn of War | Orks | The more they fight, the stronger the Waaagh gets. |
| League of Legends, Dota 2 | roles | Roles are a share of the gold. Dota names them 1 to 5 by who farms first. A team's style is who it chooses to make rich. |

**Lesson for us:** a people can favour a role, so "who do I carry?" has a different best answer for each people. The nations already do a
little of this with favoured heroes.

### Which mechanisms give the most difference for the least risk

| Mechanism | How different it feels | Balance risk | Bot work | Our verdict |
|---|---|---|---|---|
| **How soldiers reach the fight** (when, from where, what survives) | high | low to middle: one system | low: one rule per people | **Best. Lead with it.** |
| **Gaps and swaps** (a people lacks one building and has its own instead) | high | low: like AoE2, the rest stays the same | low: a changed build order | **Best. Every people gets one.** |
| **Buildings with a second job or that move** | high | middle: needs a price | middle | Good, one a people |
| **How they heal and recover** | middle | low | low | Good |
| **What upgrades cost or unlock** | middle | middle | low | Use once |
| **How they gather** | very high | high: moves every number | high | Avoid in the core game |
| **Flat stat bonuses** | low | low, but they add up | none | At most one small one a people |

### Where each mechanism hooks into the core game today

| Mechanism | Hook that already exists | File or block |
|---|---|---|
| How soldiers arrive | soldier buildings send one soldier about every 3.6 s down the trail you pick; everything onto one trail | `defs.json` `houseRules.stream` (`everyTicks`, `kinds`, `allTicks`) |
| Gaps and swaps | each soldier kind has its own building; ten kinds today | `stream.kinds`, `stream.botOrder` |
| Upgrades | 29 upgrades, each tied to a building | `stream.upgrades` |
| Workshops | Smithy, Magic Workshop, Church | `stream.workshops` |
| Heroes and roles | five heroes, soldiers help the hero of their trail | `stream.kinds[].heroes`, `helpPercent` |
| Buffs | brews from camp ingredients, the legendary item | `stream.brews`, `stream.legend` |
| Walls and towers | ten turrets, broken wall stays open, University | `towerCap`, `brokenWallTicks`, `places` |
| Peoples' own mechanics | Supply Line, the Ruckus, Standing Groves, Ice Galleries already written for the Full game | `defs.json` `peoples`, `groves`, `galleries`; `Assets/Game/Sim/Peoples` |
| Race per seat | race in the setup and save; the balance tool already takes a race per seat | `races`, `BAL_RACES` in `Tools/balance.sh` |

**Good news:** four of the mechanics below already exist in some form. The work is to point them at the stream, not to invent them.

---

## 2. The plan: four peoples

### The owner's decisions (22 December)
"Lets pick one style of game per race." So each people gets **one central mechanic**, and the extras listed below are cut back to what serves it.
- **Humans: vanilla and versatile.** The measure for the others. Every building, no gap, no special stream. They're strong because they can answer anything, not because of one trick. The Iron Road hold-and-release is dropped.
- **Orcs: rage.** The Ruckus is the whole people: fighting fills it, and when it's full the stream speeds up for a while. Scrap and banners stay only if they feed rage.
- **Elves: open.** The central mechanic isn't chosen yet. Choices are below.
- **Glacians: tunnels.** Good but powerful, so it must not break the game. Guards (my proposal, to test by batch):
  - only one trail's stream goes underground at a time
  - a Gallery Mouth is visible to the enemy, and it shows a warning a few seconds before soldiers come up
  - soldiers that surface are dazed for 2 seconds
  - a mouth can be attacked like any building, and closing it ends the tunnel
  - pass mark: Glacians win 40–60% against Humans over 60+ bot matches, and no comeback rate under 30%.

**Elves, owner's choice: the living forest, made small.** "i like the living forest but its a huge change. lets do the same idea but smaller."
- One new building, the **Grove**: cheap, planted by a trail inside your town's reach, at most 3.
- Elf soldiers walking past a Grove heal a little each second. That is all it does: no slowing, no building-next-to-trees rule, no regrowth.
- A Grove is a normal building that enemy soldiers and heroes can attack. Fights happen over it.
- The bot plants one Grove behind its outer tower on each trail it uses.
- Elves have no Church (no Medic), so their healing comes only from Groves.
- Later, only if it's fun: Groves grow with time (bigger heal radius), felled woods regrow.

**Idea from the owner (23 December):** "maybe one of the races is super about electricity as their main thing." Economy catch-up: one mechanic per people.

(Earlier choices, kept for reference.)
**Choices for the Elves' central mechanic:**
1. **Veterans** (my pick): few soldiers who come back. Each soldier that survives a trip walks home and returns stronger. Quality over numbers, and fewer figures on screen helps the frame rate.
2. **The living forest:** the town grows into trees. Groves feed and heal soldiers, and felled woods regrow. Close to what Elves have in the full game today.
3. **The moving camp:** soldier buildings pack up and roll forward along a trail. The stream starts closer to the fight, but stops while moving.

All names are the owner's own world (Vitroseau) or plain words. No names, units or creatures from the reference games.

**One rule for all four:** every people keeps the same three materials, the same shop, the same heroes, the same towers. Each one changes
**how its stream works**, **swaps one or two buildings**, and adds **one power**. That keeps 80% of the game shared and the bot mostly the
same.

### Humans: the Iron Road

**Plays like:** steady and planned. You bank your stream and land it as one hard push.

**Mechanics (no stat bonuses):**

1. **Muster.** Instead of "everything onto one trail", Humans hold their stream in town for up to 30 seconds, then release it all at once
   on one trail as a single wave. Big punch, but nothing walks the trails while you hold.
2. **Railhead.** One forward building near your outer tower on a trail. Soldier buildings joined to it by the existing Supply Line road
   send their soldiers from the Railhead, not from town. An enemy on the road cuts it, and soldiers walk from home again.
3. **Militia bell.** When the town is hit, ring the bell: workers take up guns for 30 seconds and stop gathering. (The idea comes from WC3;
   ours is a bell and a long wait.)
4. **Gap:** no Magic Workshop. Their Sparkers can only be made at the Tesla Workshop, without magic upgrades. Their strength is bodies and guns.

**Own buildings and soldiers:** Railhead (building). **Rail Gang**: a slow, tough soldier that mends towers and walls it passes.

**Town and stream:** the town grows along roads. The stream is lumpy on purpose: quiet, then a wave.

**Bot:** roads to every soldier building, a Railhead on its main trail after minute 5, musters 20 seconds before it means to push a tower.

**Passive:** none. Humans are the measure.

### Orcs: the Fistgun Gangs

**Plays like:** always fighting. The stream grows by brawling and shrinks if it waits.

**Mechanics:**

1. **The Ruckus** (exists). Blows landed and taken fill a meter. Full, the town roars. In the core game the roar does one thing you can see:
   every Orc soldier building sends twice as often for 20 seconds.
2. **Brawl Banners.** Cheap posts at the side of a trail. Each banner raises how many Orc soldiers may be on the field at once, and fills the
   Ruckus while a fight is near it. No banners, small army. (The idea of growing the army by planting markers comes from DoW Orks; ours are
   scrap posts, built with the existing Scrap-Sling.)
3. **Loot, not research.** Orc soldier upgrades cost **scrap**, which drops from enemy soldiers your side kills, plus wood. They buy no
   upgrades with gold. Gold goes to the shop and the heroes.
4. **Gap:** no Church and no Medic. Orc soldiers mend a little when they kill. They never heal from behind.

**Own buildings and soldiers:** Brawl Banner. **Knuckleduster**: a front soldier whose fist-gun knocks enemies back a step. **Boom Barrow**:
a cart that runs at a tower and blows up.

**Town and stream:** the town is small and loud; the trails are where it grows. The stream is fast when winning and thin when quiet.

**Bot:** banners on its main trail and at the trail being pushed, all-in when the Ruckus is full, spends scrap at once.

**Passive:** none. Today's "Thick Hide" (fighters +4% health) can be dropped, because loot and banners already reward fighting.

### Elves: the Long Trail

**Plays like:** few soldiers who live long, and a town that moves.

**Mechanics:**

1. **Soldiers come home.** An Elf soldier that drops under a third of its health walks back to the nearest grove instead of fighting to
   the death, and comes back later with a veteran mark. Elf buildings send half as often. Fewer figures, more that last.
2. **Strike camp** (exists for support buildings). In the core game any Elf soldier building may pack up and roll to a new spot; its
   soldiers then start nearer the front. While rolling it sends nothing and has half its health. This is the price, as with WC3's walking
   ancients.
3. **Standing Groves** (exists). Trees left standing near an idle camp pay wood. Cutting the forest is a choice, not a habit.
4. **Regrow** (exists). Grow thicket beside a trail. Enemies walk slower through it.
5. **Gap:** no Hawk House. Elves see with **Watchers**: one soldier left still in a grove becomes hidden eyes until it moves.

**Own buildings and soldiers:** Grove Lodge (a soldier building that can always move). **Pathfinder**: a long-range soldier that hits harder
from a thicket.

**Town and stream:** the town follows the fight. The stream is slow and steady, and the same soldiers come back.

**Bot:** keeps most trees standing, moves one soldier building forward after the first enemy tower falls, regrows on the trail it defends.

**Passive:** none. Today's "Long Memory" (+8% hero experience) can stay as the one small passive if the owner likes it; the plan works without it.

### Glacians: the Deep Folk

**Plays like:** a slow fortress that appears where you do not expect it. Locked in the campaign, as today.

**Mechanics:**

1. **Ice Galleries** (exists). Dig mouths in town and where your heroes held their ground. In the core game a soldier building can send its
   stream **under the ice** to a mouth instead of down a trail start. The enemy sees soldiers come up, not walk in.
2. **Cold start.** Glacian buildings cost no wood but take longer to carve. The early game is slow; walls and towers are their first buildings.
3. **Frozen walls.** Glacian walls mend themselves while no enemy is near. A broken wall still stays open for the usual time.
4. **Deep Winter** (exists). Snow on one enemy trail for a short time: their soldiers slow down.
5. **Gap:** no Stable, no Riders. Speed comes from tunnels, not horses.

**Own buildings and soldiers:** Gallery Mouth. **Icebreaker**: a slow, very tough soldier that hits walls hard.

**Town and stream:** the town digs down instead of out. The stream is hidden until it surfaces.

**Bot:** walls first, a mouth beside its outer tower on each trail, sends one stream under the ice to the trail the enemy defends least.

**Passive:** "Built to Last" (buildings +10% health) can stay, the one passive in the plan. Their weak start needs it.

### Side by side

| | Humans | Orcs | Elves | Glacians |
|---|---|---|---|---|
| Stream | held, then a wave | faster while fighting | half as many, they come back | surfaces from tunnels |
| Moves by | road and Railhead | banners on the trail | buildings that roll | galleries under the ice |
| Lacks | Magic Workshop | Church, Medic | Hawk House | Stable, Riders |
| Power | Muster | Roar | Regrow | Deep Winter |
| Passive | none | none | none (or +8% hero xp) | buildings +10% health |
| Carry best | tank and shooter | jungle and roamer | mage and shooter | tank and siege |
| Bot rule | muster before a push | all-in at full Ruckus | move forward after a tower | tunnel to the weak trail |

### Which to build first, and why

1. **Orcs.** The Ruckus and Scrap-Sling exist in rules and bot already. They are the clearest contrast to Humans (fight early and often
   against bank and push), so one match shows whether peoples are worth it. The bot rule is the simplest. The figures need orc looks; until
   then they can borrow today's figures, as the Medic did.
2. **Elves.** Strike camp and Groves exist. "Soldiers come home" also **lowers** the number of figures on the map, which helps the 60 fps
   target. It needs one new rule in the stream.
3. **Humans' Muster and Railhead.** Humans today are the baseline. Giving them their own mechanic waits until Orcs and Elves are tested, so
   there is a fixed measure to test against.
4. **Glacians.** Last: tunnels change paths, which is the riskiest code, and they are locked in the campaign anyway.

### How this meets your other asks

- **Global redirect and the board of all soldier buildings:** every people's special route (Railhead, banners, a moved Lodge, a Gallery
  Mouth) must show as one more target on that board, not as a new window.
- **Double-click and drag to upgrade:** the swapped buildings must be the same "kind" as what they replace, so a double-click selects them
  all. Orc scrap prices must show on the same button.

---

## 3. Risks and what to test

### Risks

| Risk | How bad | What we do |
|---|---|---|
| **A people is simply stronger**, because a mechanic has no price | high | each mechanic has a price written beside it (Muster: empty trails; Strike camp: no soldiers while rolling; tunnels: slow start) |
| **The bot does not use the mechanic**, so balance tables lie | high | count each use in the batch output (musters, banners, moves, mouths); a people whose bot uses it under once a match is not judged |
| **Orc snowball**: winning fills the Ruckus, which wins more | high | the roar runs out; banners are cheap to kill; comebacks must stay 40 to 60% |
| **Elf soldiers never die**, matches stall | middle | a soldier comes home once only; then it fights to the end |
| **Glacian tunnels break paths** | middle | soldiers from a mouth join the trail's flow field at the nearest point; a rules test for each map |
| **Too much to learn** | middle | one card a people, four lines; only Humans in the first match, as the core game plan says |
| **Figures**: Orcs and Glacians need new looks | middle | borrow today's figures first; looks after the owner says it is fun |
| **The pin moves** | low | a match with no race set must play exactly as today; `BotTests.ATeamOfOneOnThreeLanesStillEndsAt9637` holds |

### What to test, in order

Following the "fun first" rule: a playable version for the owner first, one balance pass after, reliability last.

1. **Rules tests**, one per mechanic, written failing first: a mustered wave leaves at once; banners raise the field cap; scrap drops on a
   kill; an Elf soldier walks home once; a rolling building sends nothing; a tunnel stream comes up at the mouth.
2. **The owner plays** Orcs against Humans, then Elves against Humans. Go on only if each feels different within five minutes.
3. **Balance by batch** with the race per seat the tool already takes, 60 seeds or more, seats swapped:
   `BAL_SEEDS=60 BAL_SWAP=1 BAL_THREADS=6 BAL_RACES=orc,human bash Tools/balance.sh`

   | Check | Healthy |
   |---|---|
   | Each people against Humans, same bot level | 40 to 60% on 60+ seeds |
   | Mirror (Orcs against Orcs) by seat | within noise of 50% |
   | Comeback from behind at minute 8 | 40 to 60% |
   | Median length | 20 to 25 minutes, few ended by Sundown |
   | Mechanic used by the bot | at least a few times a match |
   | Hard bot against normal, each people | 65 to 75% |

   Try changes with `BAL_SET` first, one change per variant, and edit `defs.json` only for a variant the table supports.
4. **Frame rate:** 200 soldiers at 60 fps on Medium with Orcs (most figures) and with Elves (most coming and going).
5. **Pictures:** each new building and soldier, from the same camera, before and after, judged against the style pictures.

### Open questions for the owner

1. Is one choice (the people) right for the core game, with nations left for the Full game? Suggestion: yes.
2. Should Elves keep +8% hero experience? Suggestion: drop it first and see if they miss it.
3. Orcs first? Suggestion: yes, for the reasons above.

---

## Sources

Checked 22 December 2026. Short facts only; nothing quoted at length.

- Warcraft III races and workers: [warcraft.wiki.gg, Warcraft III units](https://warcraft.wiki.gg/wiki/Warcraft_III_units),
  [classic.battle.net races](https://classic.battle.net/war3/races.shtml), [Warcraft III manual](https://warcraft.wiki.gg/wiki/Warcraft_III:_Reign_of_Chaos_Game_Manual)
- Night Elf ancients uprooting: [Liquipedia, Night Elves](https://liquipedia.net/warcraft/Night_Elves),
  [Ancient of War](https://warcraft.wiki.gg/wiki/Ancient_of_War_(Warcraft_III)), [classic.battle.net Night Elf advanced](https://classic.battle.net/war3/nightelf/advanced.shtml)
- Dawn of War Necrons, Tau, Dark Crusade: [Wikipedia, Dark Crusade](https://en.wikipedia.org/wiki/Warhammer_40,000:_Dawn_of_War_%E2%80%93_Dark_Crusade),
  [GameSpot preview of Necrons and Tau](https://www.gamespot.com/articles/warhammer-40000-dawn-of-war-dark-crusade-profile-preview-the-necrons-and-the-tau/1100-6158332/),
  [Dawn of War wiki, Tau](https://dawnofwar2.wiki.gg/wiki/Dark_Crusade/Tau_Empire)
- Dawn of War Eldar webway gates: [Dawn of War wiki, Webway Gate](https://dawnofwar2.wiki.gg/wiki/Dawn_of_War/Webway_Gate),
  [StrategyWiki, Eldar](https://strategywiki.org/wiki/Warhammer_40,000:_Dawn_of_War/Eldar)
- Dawn of War Orks and Waaagh banners: [TV Tropes, Dawn of War](https://tvtropes.org/pmwiki/pmwiki.php/GameBreaker/DawnOfWar)
- Age of Empires II civilisations: [AoE wiki, Huns](https://ageofempires.fandom.com/wiki/Huns),
  [AoE wiki, Persians](https://ageofempires.fandom.com/wiki/Persians_(Age_of_Empires_II)),
  [AoE forum, Huns and houses](https://forums.ageofempires.com/t/small-suggestion-for-huns-lack-of-houses/221769)
- Desperados: [StrategyWiki, characters](https://strategywiki.org/wiki/Desperados:_Wanted_Dead_or_Alive/Characters),
  [Desperados wiki](https://desperados.fandom.com/wiki/Desperados:_Wanted_Dead_or_Alive)

Not confirmed by my searches, so worded loosely above: the exact Tau branch names, Imperial Guard commissar rules, the exact size of
current AoE2 bonuses. Dota and League roles are from general knowledge.
