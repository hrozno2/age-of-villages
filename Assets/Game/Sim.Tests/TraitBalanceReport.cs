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
                var session = new MatchSession(MapLayout.ThreeLanes, seeds[i], 1, 0, defs, races: races, weather: weather, oldGame: true) { BotPlaysHuman = true };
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

        // One race trait number swept against humans, both seats: TRAIT_RACE=orc TRAIT_FIELD=fighterHpPercent
        // TRAIT_VALUES=8,6,5,4 TRAIT_SEEDS=60. Matches of a row are played at once; each has its own session.
        [Test, Explicit]
        public void RaceTraitSweep()
        {
            string race = Environment.GetEnvironmentVariable("TRAIT_RACE") ?? "orc";
            string field = Environment.GetEnvironmentVariable("TRAIT_FIELD") ?? "fighterHpPercent";
            string[] values = (Environment.GetEnvironmentVariable("TRAIT_VALUES") ?? "8,6,5,4").Split(',');
            int n = 60;
            if (int.TryParse(Environment.GetEnvironmentVariable("TRAIT_SEEDS"), out int o) && o > 0) n = o;
            var sb = new StringBuilder();
            sb.AppendLine("=== " + race + " " + field + " sweep (" + n + " seeds, both seats, ThreeLanes, team of one) ===");
            foreach (var text in values)
            {
                int v = int.Parse(text.Trim());
                var defs = TestWorld.LoadDefs();
                var def = defs.races.races.Find(r => r.id == race);
                typeof(RaceDef).GetField(field).SetValue(def, v);
                int raceWins = 0, humanWins = 0, other = 0; long ticks = 0;
                var gate = new object();
                System.Threading.Tasks.Parallel.For(0, 2 * n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 6 }, i =>
                {
                    bool raceFirst = i >= n;
                    var session = new MatchSession(MapLayout.ThreeLanes, i % n + 1, 1, 0, defs, races: raceFirst ? new[] { race, "human" } : new[] { "human", race }, oldGame: true) { BotPlaysHuman = true };
                    while (session.Match.State.Winner == Winner.None && session.Match.State.Tick < MaxTicks) session.Step();
                    var w = session.Match.State.Winner;
                    lock (gate)
                    {
                        ticks += session.Match.State.Tick;
                        if (w == Winner.Player0) { if (raceFirst) raceWins++; else humanWins++; }
                        else if (w == Winner.Player1) { if (raceFirst) humanWins++; else raceWins++; }
                        else other++;
                    }
                });
                sb.AppendLine("  " + field + " " + v + ": " + race + " " + raceWins + ", human " + humanWins + ", no winner " + other + " of " + (2 * n)
                    + " (" + (raceWins * 100 / Math.Max(1, raceWins + humanWins)) + "% of decided), avg ticks " + (ticks / (2 * n)));
            }
            TestContext.Out.WriteLine(sb.ToString());
            string outPath = Environment.GetEnvironmentVariable("REPORT_OUT");
            if (!string.IsNullOrEmpty(outPath)) System.IO.File.AppendAllText(outPath, sb.ToString());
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
