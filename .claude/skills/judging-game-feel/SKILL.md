---
name: judging-game-feel
description: Use when an agent reports art, HUD, terrain, animation, cinematics or sound for this game as done, when deciding whether visual or audio work meets what was asked, or before telling the user that something looks or sounds good
---

# Judging game feel

Passing tests say the code runs. They say nothing about whether it looks like a desert, reads at a glance, or sounds good. Look at the frames yourself, compare against what was asked in the user's words, and say what nobody has checked.

## For every visual hand-back

1. Open the before and after shots from the same camera. No same-camera pair: ask for one.
2. Hold the after shot against the request, not against the before shot. "Better than it was" and "what was asked" are different verdicts; give both.
3. Check at the play camera. A sky or mountain range that only shows from a low vista shot is not in the game the player sees.
4. Check readability at 1366x768 and at 1920x1080: faint labels, panels covering the battlefield, text cut off.
5. Send the user the one or two frames that carry the verdict.

## What to look for

| Area | Question |
|---|---|
| Terrain | Does it read as the intended biome from the play camera? Dense resource props (trees) can repaint a desert as a forest |
| Tiles | Is a grid or maze pattern showing through the ground? |
| Factions | Can two towns be told apart in one glance, without reading? |
| HUD | Does it answer "what does my hero team need next" without opening a panel? How much of the fight does it cover? |
| Characters the game writes | Every glyph must be on the game's font sheets, or the player sees a box |
| Cutscenes | Skippable, give the camera back, never leave time scale changed, never take control during a raid |

A hand-back that misses what was asked goes back to its agent with the frame and the sentence that says why; it is not merged as done. The user has the final say on look and sound.

## Sound and motion

Nobody has heard a clip or watched a cutscene until a person has. Checks on peak, loudness, loop points and tuning are worth doing and prove none of "it sounds good". Report such work as "passes its checks, not listened to" and ask the user to listen.

## Words for the report

Say "looked at" only for frames actually opened. Say "by code, not seen" for anything else. Name what was left out by the agent in the same message as what it delivered.
