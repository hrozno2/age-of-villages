---
name: balancing-by-batch
description: Use when changing a number in defs.json, factions.json or objectives.json, when judging whether a hero path, faction, map, bot level or objective is too strong or too weak, or when a balance claim rests on one match or one seed
---

# Balancing by batch

One match proves nothing: which hero finishes a build depends on how that match happened to go. A balance change is a before table and an after table.

## The loop

1. State the target as a number before running anything (for example: easy wins 25 to 35% against normal). When the request has no number ("a bit stronger"), pick one, say it is your pick, and carry on.
2. Before: `BAL_SEEDS=60 BAL_SWAP=1 BAL_THREADS=6 bash Tools/balance.sh` with `BAL_P0`/`BAL_P1` for bot levels and `BAL_LAYOUT` for the map.
3. Try the change without editing data: `BAL_SET="qa.levels[easy].soldiersFromTicks=1500"` (several joined with `;`).
4. Change ONE thing per variant. A variant that changes three things cannot say which one mattered.
5. Edit the data file only for a variant the table supports, rerun the pinned test and `BalanceTests`, and put both numbers in the commit message.

## Reading the table

| Signal | Healthy | Means trouble |
|---|---|---|
| Wins by seat, mirror match | within noise of 50% | a map or spawn bias; rerun with more seeds first |
| Path or faction win rate | 40 to 60% | outside the band on 60+ seeds |
| A stronger bot level against the next one down | 65 to 75% | 50% (no stronger) or 90% (a wall) |
| Median length | 20 to 25 min | many ended by Sundown at 40 |
| Comeback from behind at minute 8 | 40 to 60% | under 30% is a snowball |
| First mark / full signature reached | marks by minute 8 to 10, full by 16 to 20 | full signatures rare: the pick has no payoff |
| Hero purses unspent at the end | small | thousands unspent: gold is not becoming items |

## Sample size

40 matches: 5 wins against 10 is a hint. Treat anything under 60 seeds as direction only, and say the count every time a percentage is quoted. A surprising result (26 of 40 for one seat) gets 100 more seeds before it gets a fix.

## Not a numbers problem

When a level is meant to be stronger and no data setting makes it stronger (hard wins 50% against normal), the lever is missing in code. One single-change variant per setting is enough to show it; then say so and stop turning numbers.

## Cost

Batches use CPU only. Run them yourself on a quiet machine; they need no agent. A loaded machine makes timing tests fail, never balance results, since the sim is deterministic.
