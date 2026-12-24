#!/usr/bin/env bash
# The balance batch (Assets/Game/Sim.Tests/BalanceHarness.cs), without Unity: N seeded bot-against-bot matches on a
# layout and one table of numbers, printed and appended to BAL_OUT (default Tools/soak-out/balance-<date>.md).
#
# Usage:  Tools/balance.sh                       24 Badlands matches, today's bot on both seats
#   BAL_SEEDS=60 BAL_FROM=1 BAL_THREADS=6        matches, first seed, matches played at once
#   BAL_LAYOUT=Badlands BAL_TEAM=5               layout (Badlands, ThreeLanes, OneLane) and heroes a side
#   BAL_P0=newplayer BAL_P1=hard BAL_SWAP=1      each seat's bot level (defs.json "qa"; unset = today's bot);
#                                                BAL_SWAP=1 swaps the seats on odd seeds, to cancel seat bias
#                                                "normal,easy" takes turns, two seeds each; "once" is a person who
#                                                wants one of everything (StockMeasure.cs)
#   BAL_RACES=orc,human                          each seat's race id (defs.json "races"; BAL_SWAP swaps them too);
#                                                unset = no races, as before
#                                                BAL_RACES=all: two different peoples in turn, every pair in 30 seeds
#   BAL_HAND=1                                   the Sheriff's Hand, the four powers, on both seats (unset = off)
#   BAL_RULES=stream BAL_TRACE=1                  the core game; one line a minute for every match
#   BAL_SET="shopLoop.pick.markItems=2;shopLoop.paths[rawhide].signature.effects[0].full=1"
#                                                try defs changes without editing defs.json; "a=1|a=2|" plays the
#                                                same seeds with each set in turn (the last one empty: as it is)
#
# The table: wins by seat and by level; length (min / quartiles / max, histogram); lead changes (the side ahead by
# worth, by more than 5% of both sides' worth, changes; worth = hero items at their price + 100 a hero kill + 300 an
# enemy lane tower down, sampled each minute); comebacks (the side behind at minute 8 wins); snowball (how often the
# minute-8 leader's share of the worth lead is larger at minute 16, or it has won by then); first tower down; hero
# deaths; town gold banked (mean of minute samples) and unspent at the end, hero purses at the end; feasts; items per
# side at minutes 4/8/12/16/20; then per hero and per path: picks, win rate, first mark and full signature reached,
# self-picks (the hero chose because nobody did); paths never picked; one line per match.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Tools/soak-out
export BAL_OUT="${BAL_OUT:-$PWD/Tools/soak-out/balance-$(date +%Y%m%d-%H%M%S).md}"
echo "balance: ${BAL_SEEDS:-24} seeds from ${BAL_FROM:-1} on ${BAL_LAYOUT:-Badlands}, p0 ${BAL_P0:-normal} p1 ${BAL_P1:-normal} -> $BAL_OUT"
bash Tools/sim-test.sh --filter "FullyQualifiedName~BalanceTests.BalanceBatch" --logger "console;verbosity=normal" | sed -n '/^## Balance batch/,$p'
