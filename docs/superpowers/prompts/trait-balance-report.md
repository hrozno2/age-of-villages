=== Race and Weather Balance Report (30 seeds, ThreeLanes, team of one, cap 30000 ticks) ===

Part A — races (both sides bot-played; same seeds and bot seeds in every row):
  human (P0) vs elf (P1): human wins 13, elf wins 15, draws 0, unfinished 2, avg ticks 20584
  elf (P0) vs human (P1): elf wins 16, human wins 12, draws 0, unfinished 2, avg ticks 20316
  elf total: elf wins 31/60, human wins 25/60, draws 0, unfinished 4, avg ticks 20450

  human (P0) vs orc (P1): human wins 7, orc wins 22, draws 0, unfinished 1, avg ticks 20358
  orc (P0) vs human (P1): orc wins 15, human wins 13, draws 0, unfinished 2, avg ticks 20866
  orc total: orc wins 37/60, human wins 20/60, draws 0, unfinished 3, avg ticks 20612

  human (P0) vs glacian (P1): human wins 17, glacian wins 10, draws 0, unfinished 3, avg ticks 21839
  glacian (P0) vs human (P1): glacian wins 18, human wins 10, draws 0, unfinished 2, avg ticks 21405
  glacian total: glacian wins 28/60, human wins 27/60, draws 0, unfinished 5, avg ticks 21622

Part B — weather (both human; same seeds, each weather id vs no weather):
  none (baseline): P0 wins 17, P1 wins 11, draws 0, unfinished 2, avg ticks 21783
  clear: P0 wins 17, P1 wins 11, draws 0, unfinished 2, avg ticks 21783 (vs none: winner changed 0/30, ticks changed 0/30)
  dust: P0 wins 14, P1 wins 14, draws 0, unfinished 2, avg ticks 19391 (vs none: winner changed 16/30, ticks changed 29/30)
  snow: P0 wins 17, P1 wins 12, draws 0, unfinished 1, avg ticks 20275 (vs none: winner changed 8/30, ticks changed 29/30)
  heat: P0 wins 15, P1 wins 13, draws 0, unfinished 2, avg ticks 20110 (vs none: winner changed 13/30, ticks changed 29/30)
  rain: P0 wins 17, P1 wins 10, draws 0, unfinished 3, avg ticks 21855 (vs none: winner changed 2/30, ticks changed 28/30)
  ash: P0 wins 20, P1 wins 8, draws 0, unfinished 2, avg ticks 20382 (vs none: winner changed 12/30, ticks changed 29/30)

Over 60 bot-played games per race matchup (30 seeds, both seats), the orc wins 37 against the human's 20, the elf wins 31 against 25, and the glacian is nearly even at 28 against 27. The orc is the clearest outlier in this harness, taking 22 of 30 games as P1 and 15 of 30 as P0 against the same seeds. Weather moves most games: dust changed the winner in 16/30 games, heat in 13/30, ash in 12/30, snow in 8/30 and rain in only 2/30, while "clear" is identical to no weather as expected. Weather also moves average length, with dust shortening matches from 21,783 to 19,391 ticks while rain leaves the average nearly unchanged at 21,855. The baseline has a small P0 edge (17 wins to 11, 2 unfinished), and 3 to 5 games per race matchup hit the 30,000-tick cap unfinished, so these are bot results only and no number was changed on their strength.
