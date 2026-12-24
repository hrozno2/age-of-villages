using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Loop-shop: build paths, the shelf and the supply wagon, measured on Badlands five-against-five. Two sets of
    // LOOP_SEEDS (default 24) matches: bot against bot, and a silent human (the bot's town, no hero, path or wagon
    // command) against the bot, half the matches in each seat. Reports ended-by-hall share, mean length, seat wins,
    // items per side at minutes 10 and 20, the mean seconds an item waits on the shelf, wagons sent and lost.
    // Run: LOOP_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter LoopShopMeasureTests
    [Explicit("measuring harness: loop shop")]
    public class LoopShopMeasureTests
    {
        sealed class Res
        {
            public int Seed, Silent = -1, Tick;
            public Winner Winner;
            public bool Sundown;
            public int[] Purse20 = new int[2], Shelf20 = new int[2], Queue20 = new int[2], Gold20 = new int[2];
            public int[] Items10 = new int[2], Items20 = new int[2], Sent = new int[2], Lost = new int[2], SentE = new int[2], LostE = new int[2];
            public long[] WaitTicks = new long[2];
            public int[] Waits = new int[2];
            public bool SilentWon { get { return Silent >= 0 && Winner == (Silent == 0 ? Winner.Player0 : Winner.Player1); } }
        }

        static bool SilentDrops(Command c) { return SilentHumanMeasureTests.IsHeroCommand(c) || LoopCommand(c); }

        static bool LoopCommand(Command c) { return c is SetBuildPath || c is SendSupplyWagon; }

        static Res Run(int seed, int silent, int swap = 0)
        {
            var defs = TestWorld.LoadDefs();
            // Balance3: a silent match in seat 1 plays the same two comps as its seat-0 twin with the seats exchanged.
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = silent == 1 || swap == 1 ? LoopTownMeasureTests.Mirror(seed, 1, defs) : null };
            var m = new Match(setup, defs);
            var s = m.State;
            var bots = new[] { new BotController(0, seed + (silent == 0 ? 7919 : 0)), new BotController(1, seed + (silent == 1 ? 7919 : 1)) };
            var r = new Res { Seed = seed, Silent = silent };
            var buffer = new List<Command>();
            var finished = new[] { new List<(int item, int tick)>(), new List<(int item, int tick)>() };
            int seen = 0;
            int end = m.Defs.lane.sundownTicks + 10;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    for (int b = 0; b < 2; b++)
                    {
                        buffer.Clear();
                        bots[b].Think(m, buffer);
                        foreach (var c in buffer) if (b != silent || !SilentDrops(c)) m.Enqueue(c);
                    }
                m.Tick();
                var sh = s.Shop;
                for (; seen < sh.Total; seen++)
                {
                    var e = sh.Events[seen - sh.Dropped];
                    if (e.Player < 0 || e.Player > 1) continue;
                    if (e.Kind == ShopEventKind.Finished) finished[e.Player].Add((e.Item, e.Tick));
                    else if (e.Kind == ShopEventKind.Bought)
                    {
                        int at = finished[e.Player].FindIndex(x => x.item == e.Item);
                        if (at < 0) continue;
                        r.WaitTicks[e.Player] += e.Tick - finished[e.Player][at].tick;
                        r.Waits[e.Player]++;
                        finished[e.Player].RemoveAt(at);
                    }
                }
                if (s.Tick == 6000 || s.Tick == 12000)
                    for (int p = 0; p < 2; p++)
                    {
                        int n = 0;
                        for (int k = 0; k < s.TeamSize; k++) n += Teams.At(s, p, k).Items.Count;
                        if (s.Tick == 6000) r.Items10[p] = n; else r.Items20[p] = n;
                        if (s.Tick == 12000)
                        {
                            for (int k = 0; k < s.TeamSize; k++) r.Purse20[p] += Teams.At(s, p, k).Purse / 1000;
                            var shp = ShopSystem.Of(s, p);
                            if (shp != null) { r.Shelf20[p] = shp.Shelf.Count; r.Queue20[p] = shp.Queue.Count; }
                            r.Gold20[p] = s.Players[p].Gold / 1000;
                        }
                    }
            }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            for (int p = 0; p < 2; p++)
            {
                int n = 0;
                for (int k = 0; k < s.TeamSize; k++) n += Teams.At(s, p, k).Items.Count;
                if (s.Tick < 6000) r.Items10[p] = n;
                if (s.Tick < 12000) r.Items20[p] = n;
                WagonCounts(s, p, out r.Sent[p], out r.Lost[p]);
                var ws = SupplyWagons.Of(s, p);
                if (ws != null) { r.SentE[p] = ws.SentEscorted; r.LostE[p] = ws.LostEscorted; }
            }
            return r;
        }

        static void WagonCounts(MatchState s, int p, out int sent, out int lost)
        {
            sent = lost = 0;
            var w = SupplyWagons.Of(s, p);
            if (w == null) return;
            sent = w.Sent; lost = w.Lost;
        }

        static string Summary(string title, Res[] res, bool silent)
        {
            var sb = new StringBuilder();
            int byHall = res.Count(r => !r.Sundown && (r.Winner == Winner.Player0 || r.Winner == Winner.Player1));
            sb.Append("== " + title + ", " + res.Length + " matches\n");
            sb.Append("  ended by hall " + byHall + "/" + res.Length + " (" + byHall * 100 / Math.Max(1, res.Length) + "%), mean length "
                + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m; seat wins p0 " + res.Count(r => r.Winner == Winner.Player0)
                + " p1 " + res.Count(r => r.Winner == Winner.Player1) + " draws/none " + res.Count(r => r.Winner != Winner.Player0 && r.Winner != Winner.Player1) + "\n");
            if (silent)
            {
                int wins = res.Count(r => r.SilentWon);
                sb.Append("  silent wins " + wins + "/" + res.Length + " (" + wins * 100 / Math.Max(1, res.Length) + "%)\n");
                sb.Append("  items at 10m silent " + res.Average(r => (double)r.Items10[r.Silent]).ToString("0.0") + " bot " + res.Average(r => (double)r.Items10[1 - r.Silent]).ToString("0.0")
                    + "; at 20m silent " + res.Average(r => (double)r.Items20[r.Silent]).ToString("0.0") + " bot " + res.Average(r => (double)r.Items20[1 - r.Silent]).ToString("0.0") + "\n");
                sb.Append("  shelf wait s silent " + Wait(res, r => r.Silent) + " bot " + Wait(res, r => 1 - r.Silent)
                    + "; wagons sent/lost per match silent " + res.Average(r => (double)r.Sent[r.Silent]).ToString("0.0") + "/" + res.Average(r => (double)r.Lost[r.Silent]).ToString("0.0")
                    + " bot " + res.Average(r => (double)r.Sent[1 - r.Silent]).ToString("0.0") + "/" + res.Average(r => (double)r.Lost[1 - r.Silent]).ToString("0.0") + "\n");
            }
            else
            {
                sb.Append("  items per side at 10m " + res.Average(r => (r.Items10[0] + r.Items10[1]) / 2.0).ToString("0.0")
                    + " (p0 " + res.Average(r => (double)r.Items10[0]).ToString("0.0") + " p1 " + res.Average(r => (double)r.Items10[1]).ToString("0.0") + ")"
                    + "; at 20m " + res.Average(r => (r.Items20[0] + r.Items20[1]) / 2.0).ToString("0.0")
                    + " (p0 " + res.Average(r => (double)r.Items20[0]).ToString("0.0") + " p1 " + res.Average(r => (double)r.Items20[1]).ToString("0.0") + ")\n");
                sb.Append("  at 20m per side: hero purses " + res.Average(r => (r.Purse20[0] + r.Purse20[1]) / 2.0).ToString("0") + " gold, shelf " + res.Average(r => (r.Shelf20[0] + r.Shelf20[1]) / 2.0).ToString("0.0")
                    + ", queue " + res.Average(r => (r.Queue20[0] + r.Queue20[1]) / 2.0).ToString("0.0") + ", town gold " + res.Average(r => (r.Gold20[0] + r.Gold20[1]) / 2.0).ToString("0") + "\n");
                sb.Append("  shelf wait s p0 " + Wait(res, r => 0) + " p1 " + Wait(res, r => 1)
                    + "; wagons sent/lost per match per side " + res.Average(r => (r.Sent[0] + r.Sent[1]) / 2.0).ToString("0.0") + "/" + res.Average(r => (r.Lost[0] + r.Lost[1]) / 2.0).ToString("0.0") + "\n");
                int sent = res.Sum(r => r.Sent[0] + r.Sent[1]), lost = res.Sum(r => r.Lost[0] + r.Lost[1]);
                int sentE = res.Sum(r => r.SentE[0] + r.SentE[1]), lostE = res.Sum(r => r.LostE[0] + r.LostE[1]);
                sb.Append("  wagons lost " + lost + " of " + sent + " (1 in " + (lost > 0 ? (sent / (double)lost).ToString("0.0") : "-") + "); with escorts " + lostE + " of " + sentE
                    + ", without " + (lost - lostE) + " of " + (sent - sentE) + "\n");
            }
            return sb.ToString();
        }

        static string Wait(Res[] res, Func<Res, int> side)
        {
            long t = 0; int n = 0;
            foreach (var r in res) { t += r.WaitTicks[side(r)]; n += r.Waits[side(r)]; }
            return (t / 10.0 / Math.Max(1, n)).ToString("0") + " (" + n + " items)";
        }

        [Test]
        public void LoopShopIsMeasured()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("LOOP_SEEDS"), out var n) ? n : 24;
            int par = int.TryParse(Environment.GetEnvironmentVariable("LOOP_PAR"), out var x) ? x : 8;
            var opts = new ParallelOptions { MaxDegreeOfParallelism = par };
            var bot = new Res[seeds];
            Parallel.For(0, seeds, opts, i => bot[i] = Run(201 + (i / 2) * 31, -1, i % 2)); // balance3: seat-fair pairs
            var sil = new Res[seeds];
            Parallel.For(0, seeds, opts, i => sil[i] = Run(101 + (i / 2) * 37, i % 2));
            var sb = new StringBuilder();
            foreach (var r in bot) sb.Append("bot seed " + r.Seed + ": " + r.Tick / 600 + "m " + r.Winner + (r.Sundown ? " (Sundown)" : "") + " items10 " + r.Items10[0] + "/" + r.Items10[1] + " items20 " + r.Items20[0] + "/" + r.Items20[1] + " wagons " + r.Sent[0] + "/" + r.Sent[1] + " lost " + r.Lost[0] + "/" + r.Lost[1] + "\n");
            foreach (var r in sil) sb.Append("silent seed " + r.Seed + " p" + r.Silent + ": " + r.Tick / 600 + "m " + r.Winner + (r.SilentWon ? " SILENT WON" : "") + " items20 " + r.Items20[0] + "/" + r.Items20[1] + "\n");
            sb.Append(Summary("bot against bot", bot, false));
            sb.Append(Summary("silent human against bot", sil, true));
            string text = sb.ToString();
            var path = Environment.GetEnvironmentVariable("LOOP_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.WriteAllText(path, text);
            TestContext.Out.WriteLine(text);
            Assert.That(bot.All(r => r.Tick > 0) && sil.All(r => r.Tick > 0));
        }
    }
}
