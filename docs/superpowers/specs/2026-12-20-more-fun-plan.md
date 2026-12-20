# What is missing, and the plan to make it more fun (2026-12-20)

Status: proposal, waiting for the owner. Nothing in it is built.

## The short version

We built a deep town and gave the player almost nothing to do in a fight. The great RTS and MOBA games put a
fight everyone can see coming on the clock every few minutes, and let the player do something in it. Ours does
neither today. Fix those two things first; new races and maps add variety to a loop that is not exciting yet.

## What the owner's own matches show

Three real matches (match logs of 18 Dec, two matches, and 20 Dec).

| | 20 Dec, 12 min | 18 Dec, 13 min | 18 Dec, 28 min |
|---|---|---|---|
| Orders given | 76 | 135 | 251 |
| Most common orders | 36 buildings, 10 worker changes, 8 trades | 41 buildings, 35 trades, 24 level-ups | 79 level-ups, 50 buildings, 22 trades |
| Team calls (Group up, Back off, Thunderbird) | 0 | 0 | 0 |
| Big map events seen | 0 | not checked | not checked |

On 20 Dec, minute by minute:
- 3:24 to 5:42: all five of the owner's heroes died, one after another, one of them under the train.
  No order existed that could have saved one.
- Four of those five were back in 14 seconds, the fifth in 26. A death cost nothing the player could feel.
- 3:39: the owner's first item. It cost 60 gold. (In the long match it came at 1:04, so this varies a lot.)
- The only new hero powers were item signatures, from minute 10. Levels gave numbers, no choice.

Two findings in the game itself:
- **The big contested events are switched off.** Six objectives (Payroll Train, Water Rights, Bounty Board, Dust
  Storm, First Landing Relic, Cattle Drive) and a set of surprise events are built and tested, but the setting
  defaults to "off" and no menu changes it. The owner's save confirms it: no objective.
- **The three team calls need a Telegraph Office first**, so a new player never finds them.

And one on screen: at 1920x1080 the fight can be hidden behind about a dozen panels (a busy moment from a test picture).

## What the great games do

Watched as still frames at several points, with the sound off; facts from the wikis where they could be read.

| Game | What we saw or read | What we take |
|---|---|---|
| Warcraft III | At 5:45 two heroes are already fighting inside the enemy town. Ultimate at hero level 6. Camps drop items. | Early contact. A level that changes how a hero plays. |
| League of Legends | Two countdowns to the next big fights stay in the corner. First dragon 5:00, then every 5 minutes; Baron 20:00. Gold lead always on top. Separate lines for first blood, streaks and shutdowns. | Fights by appointment. Kills that sound and pay differently. |
| SMITE 2 | 11 to 10 kills at 20 minutes, with the gold of both sides side by side at the top. | Close scores, one line to read them. |
| StarCraft II | 369 actions a minute at 9:12, by a world-class player. | Not for us. Ours should be few orders that matter. |
| Mechabellum | Nobody controls the fight. A round clock, the enemy's army in plain sight, and the question "what do I answer with?" | Watching works when you made a bet on it a moment ago. |
| Majesty | Heroes act for themselves; the player pays for spells and puts money on targets. | The town reaches into the fight, and pays for it. |
| Dota 2 | Pay to bring a dead hero back at once, with a long cooldown. | Losing a hero becomes a decision. |

Mechabellum and Majesty are our nearest relatives: both show that heroes you do not control can still grip.

## The five gaps, worst first

1. You cannot change a fight that is happening.
2. Nothing is on the clock, so no fight is bigger than another.
3. Heroes grow in numbers, not in what they can do.
4. Deaths and kills carry no weight, and there is no visible way back when behind.
5. The screen shows the paperwork, not the fight.

## The plan

### Stage 1: Make the next fight matter (smallest work, biggest change)

- **Switch the events on.** Every skirmish gets them by default, first at about 3 minutes, then about every 3.
  "Off" stays available as a house rule. Tutorial unchanged.
- **One line at the top centre:** what is next, where, and a countdown. Both sides see it.
- **One question, 30 seconds before:** "Payroll Train, middle wash. Ride for it, or hold the lanes?" Two buttons. Your
  heroes follow the choice as they do today; the rival makes its own. Riding leaves towers thin, so both hurt.
- **Team calls from the first minute.** The Telegraph Office makes them faster instead of unlocking them.

### Stage 2: The Sheriff's Hand (the player joins the fight)

Four powers on Q, W, E, R, aimed with the mouse. They are paid for by the town, so a good economy is something
you can throw at a fight.

| Key | Power | What it does | Paid with |
|---|---|---|---|
| Q | Patch Up | Heals heroes in a small circle. The save. | food |
| W | Dynamite Drop | Lands after 1.5 seconds; both sides see the mark. The skill shot. | wood |
| E | Bugle | Heroes near the mark ride to it for 8 seconds. | nothing, cooldown only |
| R | Last Round | A dead hero gets up at once. Price climbs each time. | gold |

Later your people or nation swaps one of them (the orc roar, the elves' regrow and the glacians' Deep Winter already
exist as buttons and would move here). That gives each race its own hands, not a bigger bar.

### Stage 3: Heroes worth cheering for

- **A showstopper at level 6**, one per hero, with its own look and sound. Eight heroes, eight moves.
- **A choice of two at levels 3 and 9**, asked in the same small card as the build pick. Wait and the hero picks.
- **Deaths weigh more, later:** respawn stays short early, then grows faster than today (14 seconds early, 40 at minute 28).
- **A price on heads:** three kills in a row marks a hero; ending the streak pays the team that did it. This is also
  the way back for the side behind. The Bounty Board house rule already has most of it.
- **The announcer counts:** first blood, double, triple, streak ended, posse wiped out.

### Stage 4: Show the fight, hide the paperwork

- When a fight starts, side panels fold to thin strips and come back after it. One key turns this off.
- The match opens with the first build choice within 30 seconds and the first item by about 90.
- **Fewer orders that mean nothing.** Workers and trading run themselves unless touched; repeated level-ups become one
  button. In the long match, 79 of 251 orders were level-ups.
- After each big fight, one line says why: "Won: your Preacher healed 900. The Chapel did that."

### Stage 5: Then more content

Races, maps and the bonus campaign carry on after stages 1 and 2 are played. Lanes already finished still get merged.

## What not to copy

Direct control of heroes as the normal way to play, StarCraft's speed, long item lists, or anybody's art and names.

## How we know it worked

Measured from the same match logs:

| | Today | Target |
|---|---|---|
| Orders that touch a fight | almost none | at least 1 in 4 |
| Big contested fights in 12 minutes | 0 | 3 |
| First item | 3:39 on 20 Dec, 1:04 on 18 Dec | always by 1:30 |
| Longest wait without a useful choice | 49 s without an order | under 25 s |
| Side behind at minute 8 still wins | not measured for this build | 35 to 45% |

The real test is the owner saying "one more match". Each stage is played before the next one starts.

## Risks

- **More to keep track of** was the owner's first complaint. So each stage removes or folds something as it adds.
- **Balance moves.** Stages 2 and 3 need bot batches, and the bot must use the same powers.
- **Old saves and replays** stop loading when rules change, as always. LAN needs the powers to run as normal orders.

## Not checked

Full videos were not watched end to end, and nothing was heard. Liquipedia, the SMITE, Age of Empires and Heroes of the
Storm wikis refused automated reading, so their numbers are left out. Dota's buyback is from an older news article.

## Sources

- Videos: [Grubby vs HawK](https://www.youtube.com/watch?v=Vs3EvXrSEWI), [KT vs T1, game 5](https://www.youtube.com/watch?v=357IPPkw-ow),
  [Serral vs Maru](https://www.youtube.com/watch?v=jQ0kgao7pf8), [Mechabellum final](https://www.youtube.com/watch?v=xelVf1KPuKU),
  [SMITE 2, The Match](https://www.youtube.com/watch?v=8xEU1JMJdKM), [Majesty scenario 1](https://www.youtube.com/watch?v=p8t5FZjETP8)
- Wikis: [Warcraft III heroes](https://warcraft.wiki.gg/wiki/Warcraft_III_heroes), [creeps](https://warcraft.wiki.gg/wiki/Creep),
  [League dragon pit](https://wiki.leagueoflegends.com/en-us/Dragon_pit), [Baron](https://wiki.leagueoflegends.com/en-us/Baron_Nashor),
  [announcer](https://wiki.leagueoflegends.com/en-us/Announcer), [Mechabellum](https://en.wikipedia.org/wiki/Mechabellum),
  [Majesty](https://en.wikipedia.org/wiki/Majesty:_The_Fantasy_Kingdom_Sim), [Dota buyback](https://win.gg/news/how-does-buyback-work-dota-2-lets-you-cheat-death-for-a-price/)
