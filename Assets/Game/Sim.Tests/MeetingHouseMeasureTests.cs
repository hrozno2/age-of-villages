using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Meeting House round: the normal bot against itself on Badlands five-against-five, MH_SEEDS seeds (default 12) x
    // both seat orders = 24 matches. Reports the share ended by a hall, mean length, wins per seat, and how many support
    // boons (or, before the round, distinct support buildings) each side had working at minute 25.
    // Run: MH_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter MeetingHouseMeasureTests
    [Explicit("measuring harness: meeting house")]
    public class MeetingHouseMeasureTests
    {
        sealed class Res { public int Seed, Tick; public Winner Winner; public bool Sundown; public int[] At25 = new int[2], Picks25 = new int[2]; }

        static int Supports(MatchState s, GameDefs d, int p)
        {
            int n = 0;
            foreach (var id in SupportSystem.Ids) if (SupportSystem.LevelOf(s, d, p, id) > 0) n++;
            return n;
        }

        static Res Run(int seed, int swap)
        {
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5 };
            var m = new Match(setup, TestWorld.LoadDefs());
            var s = m.State;
            var bots = new[] { new BotController(0, seed + swap), new BotController(1, seed + 1 - swap) };
            var buffer = new List<Command>();
            var r = new Res { Seed = seed };
            int end = m.Defs.lane.sundownTicks + 10;
            r.At25[0] = r.At25[1] = -1;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var b in bots) { buffer.Clear(); b.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                if (s.Tick == 15000) for (int p = 0; p < 2; p++) { r.At25[p] = Supports(s, m.Defs, p); r.Picks25[p] = SupportSystem.Picks(s, p).Count; }
            }
            if (r.At25[0] < 0) for (int p = 0; p < 2; p++) { r.At25[p] = Supports(s, m.Defs, p); r.Picks25[p] = SupportSystem.Picks(s, p).Count; }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            return r;
        }

        [Test]
        public void BotAgainstBotWithSupport()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("MH_SEEDS"), out var n) ? n : 12;
            var cfg = new List<(int seed, int swap)>();
            for (int i = 0; i < seeds; i++) { cfg.Add((101 + i * 37, 0)); cfg.Add((101 + i * 37, 1)); }
            var res = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = 6 }, i => res[i] = Run(cfg[i].seed, cfg[i].swap));
            var sb = new StringBuilder();
            foreach (var r in res)
                sb.Append("seed " + r.Seed + ": " + (r.Tick / 600) + "m " + r.Winner + (r.Sundown ? " (Sundown)" : "") + "; supports at 25m p0 " + r.At25[0] + " p1 " + r.At25[1] + "; boons picked p0 " + r.Picks25[0] + " p1 " + r.Picks25[1] + "\n");
            int hall = res.Count(r => !r.Sundown && (r.Winner == Winner.Player0 || r.Winner == Winner.Player1));
            sb.Append("== " + res.Length + " matches: ended by hall " + hall + "/" + res.Length + " (" + hall * 100 / res.Length + "%), mean length "
                + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m, p0 wins " + res.Count(r => r.Winner == Winner.Player0)
                + ", p1 wins " + res.Count(r => r.Winner == Winner.Player1) + ", other " + res.Count(r => r.Winner != Winner.Player0 && r.Winner != Winner.Player1) + "\n");
            var all = res.SelectMany(r => r.At25).ToList();
            sb.Append("  supports working at minute 25 (or the end): mean " + all.Average().ToString("0.00") + ", sides with 3+ " + all.Count(v => v >= 3) + "/" + all.Count + "\n");
            var picks = res.SelectMany(r => r.Picks25).ToList();
            sb.Append("  boons picked by minute 25 (or the end): mean " + picks.Average().ToString("0.00") + ", sides with 3 " + picks.Count(v => v >= 3) + "/" + picks.Count + "\n");
            string text = sb.ToString();
            var path = Environment.GetEnvironmentVariable("MH_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.WriteAllText(path, text);
            TestContext.Out.WriteLine(text);
            Assert.That(res.All(r => r.Tick > 0));
        }
    }
}
