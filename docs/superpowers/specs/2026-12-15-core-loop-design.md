# Core loop, refined after the first playtest (2026-12-15)

Status: approved by the owner on 2026-12-15 ("Yes, build it"). Applies on Badlands.

## Why

The owner played a 26-minute match, lost, and did not know why. They out-earned the bot but their heroes ended three
levels and eleven items behind. Their words: "playing now felt confusing. theres a lot to keep track of. i think we
need to focus on the hero support more through the rts, and the defences."

The loop, in the owner's words: "it should be the shop, supporting heroes via the army, and building enough resources
to rival the enemy team, and getting passives for synergy."

The two moments the game is built around (owner): "a great minute is watching my resources ive locked down run up, and
be able to craft a bunch of items and watch the heroes get a power spike. another sweet moment is getting a bunch of
buildings and really getting a town together that works well."

## The loop

1. **Lock down resources.** Place camps (several per home spot, one per outlying spot), defend the outlying ones
   (fortify, outposts, escorts), buy what you lack at the Marketplace.
2. **Build a town that works.** Three layers of synergy, in this order of importance, each shown as a checklist so
   nothing has to be remembered:
   - *Your comp's town* (exists): the drawn comp names the town focus it wants.
   - *Liked buildings* (new): each hero likes two or three buildings; each one owned gives that hero a small passive.
   - *Sets* (new): a few named sets of buildings turn on a team-wide bonus when complete.
   - *Neighbours* (exists in part, e.g. Saloon and houses): keep to a handful of clear pairs, shown when placing.
   Passive team buildings are one upgradable building with one chosen boon per level (decided earlier today).
3. **Turn the town into hero power.**
   - *Shop: "I pick, it crafts."* Per hero you pick one of two or three build paths; the shop crafts and serves it
     automatically as resources, hall tier and workshops allow.
   - *Batch delivery: the power spike.* Crafted items wait on the shelf. They are handed out together: when heroes
     are home, or by a supply wagon the player sends out. The hand-out is a clear moment with a sound, a banner and
     the comparison strip jumping.
   - *Sidequests.* One per hero per match, on the hero's card with progress ("a Stable and 3 Riders on the board");
     finishing it gives that hero a strong permanent bonus.
4. **Support heroes with the army.** Each hero's abilities are supported by certain unit types; the hero shows its
   preference; fielding them in its lane gives the bond bonus (exists as "bonds"). Creeps arrange themselves around
   the hero in its lane according to the hero's style ("follow the hero"); the player picks unit types, not formations.
5. **Defend.** Town Wall bought and upgraded, capped stronger towers, heroes that come home and fight together when
   the town is attacked or the side is behind.

The player never commands heroes directly; a player who ignores hero commands gets heroes as good as the bot's.

## Not doing

- No piece-by-piece walls. No formation editor. No per-item hand crafting as the normal way to play (a manual queue
  stays available in the shop for a deliberate choice).
- No more new systems until this loop has been played: each addition above replaces or reshapes something that exists.

## Risk the owner should know

"All of these" for town synergy is four layers. The owner's main complaint was too much to keep track of. The answer
here is one checklist panel ("Town plan") that lists all four with ticks, and small numbers of each: one comp focus,
two or three likes per hero, three or four sets, five or six neighbour pairs. If it still feels like too much after
the next playtest, sets go first.

## Build order

1. Running now: heroes sensible by default and under pressure; Town Wall, outposts, tower cap, resource spots,
   windmills; hero-first HUD, market, building panel, shop views.
2. Next: one passive building with boons (decided).
3. Then, together: build paths per hero ("I pick, it crafts"), batch delivery with the supply wagon, liked buildings,
   one sidequest per hero, creeps following the hero's style, the Town plan checklist with sets.
4. Balance re-measured with bot matches; the bot plays the same loop.

## Left to the builder

Names, numbers, which sets and which likes per hero (must fit each hero's kit and comp), wagon timing and risk (can a
supply wagon be raided?), how the bot picks build paths.
