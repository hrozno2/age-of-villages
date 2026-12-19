using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Explicit measuring harness: race and weather balance over seeded bot matches on ThreeLanes with a team of one.
    // Both sides are bots (BotPlaysHuman); the same seeds drive the same bot build orders/choices in every row.
    // Run with REPORT_OUT set to write the report to a file.
    public class TraitBalanceReport
    {
        const int MaxTicks = 30000;
        const int DefaultSeeds = 30;

        struct SeedResult
        {
            public Winner Winner;
            public int Ticks;
        }

        sealed class Tally
        {
            public int P0, P1, Draws, Unfinished, TotalTicks, WinnerChanges, TickChanges;
            public int AvgTicks(int n) { return n <= 0 ? 0 : TotalTicks / n; }
        }

        static SeedResult[] PlayAll(GameDefs defs, string[] races, string weather, int[] seeds)
        {
            var results = new SeedResult[seeds.Length];
            for (int i = 0; i < seeds.Length; i++)
            {
                var session = new MatchSession(MapLayout.ThreeLanes, seeds[i], 1, 0, defs, races: races, weather: weather) { BotPlaysHuman = true };
                while (session.Match.State.Winner == Winner.None && session.Match.State.Tick < MaxTicks) session.Step();
                results[i] = new SeedResult { Winner = session.Match.State.Winner, Ticks = session.Match.State.Tick };
            }
            return results;
        }

        static Tally Summarize(SeedResult[] results, SeedResult[] baseline = null)
        {
            var t = new Tally();
            for (int i = 0; i < results.Length; i++)
            {
                var r = results[i];
                switch (r.Winner)
                {
                    case Winner.Player0: t.P0++; break;
                    case Winner.Player1: t.P1++; break;
                    case Winner.Draw: t.Draws++; break;
                    default: t.Unfinished++; break;
                }
                t.TotalTicks += r.Ticks;
                if (baseline != null)
                {
                    if (r.Winner != baseline[i].Winner) t.WinnerChanges++;
                    if (r.Ticks != baseline[i].Ticks) t.TickChanges++;
                }
            }
            return t;
        }

        [Test, Explicit]
        public void RaceAndWeatherBalanceReport()
        {
            var defs = TestWorld.LoadDefs();
            int n = DefaultSeeds;
            if (int.TryParse(Environment.GetEnvironmentVariable("TRAIT_SEEDS"), out int overrideSeeds) && overrideSeeds > 0) n = overrideSeeds;
            var seeds = new int[n];
            for (int i = 0; i < n; i++) seeds[i] = i + 1;

            var sb = new StringBuilder();
            sb.AppendLine("=== Race and Weather Balance Report (" + n + " seeds, ThreeLanes, team of one, cap " + MaxTicks + " ticks) ===");
            sb.AppendLine();

            // Part A: human vs each other race, both seat positions.
            sb.AppendLine("Part A — races (both sides bot-played; same seeds and bot seeds in every row):");
            var raceIds = new[] { "elf", "orc", "glacian" };
            foreach (var race in raceIds)
            {
                var humanP0 = PlayAll(defs, new[] { "human", race }, null, seeds);
                var raceP0 = PlayAll(defs, new[] { race, "human" }, null, seeds);
                var a = Summarize(humanP0);
                var b = Summarize(raceP0);
                sb.AppendLine("  human (P0) vs " + race + " (P1): human wins " + a.P0 + ", " + race + " wins " + a.P1 + ", draws " + a.Draws + ", unfinished " + a.Unfinished + ", avg ticks " + a.AvgTicks(n));
                sb.AppendLine("  " + race + " (P0) vs human (P1): " + race + " wins " + b.P0 + ", human wins " + b.P1 + ", draws " + b.Draws + ", unfinished " + b.Unfinished + ", avg ticks " + b.AvgTicks(n));
                int raceWins = a.P1 + b.P0, humanWins = a.P0 + b.P1;
                int draws = a.Draws + b.Draws, unfinished = a.Unfinished + b.Unfinished;
                int avg = (a.TotalTicks + b.TotalTicks) / (2 * n);
                sb.AppendLine("  " + race + " total: " + race + " wins " + raceWins + "/" + (2 * n) + ", human wins " + humanWins + "/" + (2 * n) + ", draws " + draws + ", unfinished " + unfinished + ", avg ticks " + avg);
                sb.AppendLine();
            }

            // Part B: both human, each weather id against no weather on the same seeds.
            sb.AppendLine("Part B — weather (both human; same seeds, each weather id vs no weather):");
            var baseline = PlayAll(defs, new[] { "human", "human" }, null, seeds);
            var none = Summarize(baseline);
            sb.AppendLine("  none (baseline): P0 wins " + none.P0 + ", P1 wins " + none.P1 + ", draws " + none.Draws + ", unfinished " + none.Unfinished + ", avg ticks " + none.AvgTicks(n));
            var weatherIds = new List<string>();
            if (defs.weather != null && defs.weather.weather != null)
                foreach (var w in defs.weather.weather) if (w != null && !weatherIds.Contains(w.id)) weatherIds.Add(w.id);
            foreach (var id in weatherIds)
            {
                var results = PlayAll(defs, new[] { "human", "human" }, id, seeds);
                var t = Summarize(results, baseline);
                sb.AppendLine("  " + id + ": P0 wins " + t.P0 + ", P1 wins " + t.P1 + ", draws " + t.Draws + ", unfinished " + t.Unfinished + ", avg ticks " + t.AvgTicks(n)
                    + " (vs none: winner changed " + t.WinnerChanges + "/" + n + ", ticks changed " + t.TickChanges + "/" + n + ")");
            }
            sb.AppendLine();

            string report = sb.ToString();
            TestContext.Out.WriteLine(report);
            string outPath = Environment.GetEnvironmentVariable("REPORT_OUT");
            if (!string.IsNullOrEmpty(outPath)) System.IO.File.WriteAllText(outPath, report);
        }
    }
}
