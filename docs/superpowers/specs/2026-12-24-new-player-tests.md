# New-player tests (owner, 24 Dec)

Owner: "run some kind of new player tests or something, that'll help us determine where and on what a new player might be confused or stuck."

## The question
Where does somebody who has never seen the game stop knowing what to do, and why?

## Who plays
Test players who know nothing about the code or the plans. They see pictures of the screen and may only use the mouse and the keyboard.
Four kinds: a MOBA player who never played a strategy game; a strategy player who never played a MOBA; a casual player who skips text;
somebody whose English is basic.

## Three tests, cheapest first
1. **Names and icons.** Only the name (or the picture), no help: "what do you think this does?" Compared with what it really does.
   For the 18 builds, the items, the buildings and the perks. A name that most readers get wrong is changed.
2. **Five seconds.** One screen, a short look: "what is this, what would you do next, what do you not understand?" For every main screen.
3. **The first match, thinking aloud.** From the title screen on, up to 20 minutes of play. At every step the player writes down: what I see,
   what I want, what I press, what I expected, what happened, and how sure I am (0 lost, 3 sure). Play stands still while they think, but
   every step costs a few seconds of match time, as for a person.

## What counts as a finding
- Stuck: three steps in a row without knowing what to do next, or pressing the same thing again to no effect.
- Wrong idea: the player believes something untrue about a rule for more than a minute.
- Missed: something important (build pick, first soldier building, hall upgrade, shop, trails) not found in the time a person would give it.
- Each with the picture, the minute, the player's own words, how many players hit it, and the smallest fix. Mistakes only a machine would make
  (missing a small button by a few pixels) are left out.

## Rounds
- **Round one** on today's merged game: names, five seconds, first match. The top findings are fixed.
- **Round two** on the finished game, tonight or right after, with fresh players: did the fixes work, and what is new?
- **People:** test players of this kind find unclear words, missing hints and dead ends well. They do not show whether it is fun, nor how a hand
  finds a key. So there is a one-page sheet for the owner's friends (`docs/new-player-sheet.md`): play one match without help, then five questions.
