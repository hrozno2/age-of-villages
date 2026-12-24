using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Economy catch-up round: bot against bot and a silent human against the bot on Badlands, ECON_SEEDS seeds
    // (default 24) in both seats (the second seat plays the same two comps exchanged). Reports ended-by-hall share and
    // length, seat wins, town bank and income at minutes 10 and 20, items and item value per side at minute 20, hero
    // gold a minute, how long each side had the catch-up discount on and how the side that used it did, and whether the
    // side ahead at minute 15 still won. ECON_SAVE=<file.sav> also replays a save's human commands through this build
    // (the bot thinks live) and reports the same town numbers for it. ECON_OUT appends the text to a file;
    // ECON_SEED_LIST="542,635" runs just those seeds.
    // Run: ECON_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter EconomyMeasureTests
    [Explicit("measuring harness: economy and catch-up")]
    public class EconomyMeasureTests
    {
        public sealed class Res
        {
            public int Seed, Swap, Silent = -1, Tick;
            public Winner Winner;
            public bool Sundown;
            public string[] Comp = new string[2];
            public int[,] Bank10 = new int[2, 3], Bank20 = new int[2, 3], Rate10 = new int[2, 3], Rate20 = new int[2, 3];
            public int[] Items20 = new int[2], Value20 = new int[2], Earned20 = new int[2], NoGoldMinutes = new int[2], Bought = new int[2];
            public double[] Level15 = new double[2], Level20 = new double[2];
            public int[] DiscountTicks = new int[2], DiscountMax = new int[2], CapTicks = new int[2];
            public bool[] Tesla = new bool[2], WantsTesla = new bool[2];
            public int Ahead15 = -1;
            public int WinnerSide => Winner == Winner.Player0 ? 0 : Winner == Winner.Player1 ? 1 : -1;
        }

        static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) ? v : fallback;

        /// <summary>The shipped defs, with ECON_POINT="f,w,g" (point yields) and ECON_STORE="hall1,hall2,hall3" overriding the econ block for a sweep.</summary>
        public static GameDefs Defs()
        {
            var d = TestWorld.LoadDefs();
            var point = Environment.GetEnvironmentVariable("ECON_POINT");
            if (d.econ != null && !string.IsNullOrEmpty(point)) d.econ.storage.pointPerMinute = point.Split(',').Select(int.Parse).ToList();
            var store = Environment.GetEnvironmentVariable("ECON_STORE");
            if (d.econ != null && !string.IsNullOrEmpty(store)) d.econ.storage.hall = store.Split(',').Select(int.Parse).ToList();
            if (Environment.GetEnvironmentVariable("ECON_OFF") == "1") d.econ = null;
            return d;
        }

        public static Res Run(int seed, int swap, int silent)
        {
            var defs = Defs();
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = LoopTownMeasureTests.Mirror(seed, swap, defs) };
            var m = new Match(setup, defs);
            var bots = new[] { new BotController(0, seed + (silent == 0 ? 7919 : 0)), new BotController(1, seed + (silent == 1 ? 7919 : 0)) };
            var r = new Res { Seed = seed, Swap = swap, Silent = silent };
            var buffer = new List<Command>();
            int end = defs.lane.sundownTicks + 10;
            var s = m.State;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    for (int b = 0; b < 2; b++)
                    {
                        buffer.Clear();
                        bots[b].Think(m, buffer);
                        foreach (var c in buffer) if (b != silent || !SilentHumanMeasureTests.IsHeroCommand(c)) m.Enqueue(c);
                    }
                m.Tick();
                Sample(m, r);
            }
            Finish(m, r);
            return r;
        }

        /// <summary>Per tick: the minute-10/15/20 snapshots and the running tallies.</summary>
        public static void Sample(Match m, Res r)
        {
            var s = m.State; var d = m.Defs;
            for (int p = 0; p < 2; p++)
            {
                int pct = DiscountOf(s, d, p);
                if (pct > 0) { r.DiscountTicks[p]++; r.DiscountMax[p] = Math.Max(r.DiscountMax[p], pct); }
                if (CapOf(s, d, p)) r.CapTicks[p]++;
                if (s.Tick % 600 == 0 && s.Tick >= 3000 && s.Tick <= 12000 && s.Players[p].Gold < 1000) r.NoGoldMinutes[p]++;
            }
            if (s.Tick == 6000) Snap(m, r.Bank10, r.Rate10);
            if (s.Tick == 9000) { for (int p = 0; p < 2; p++) r.Level15[p] = AvgLevel(s, p); r.Ahead15 = r.Level15[0] > r.Level15[1] + 0.5 ? 0 : r.Level15[1] > r.Level15[0] + 0.5 ? 1 : -1; }
            if (s.Tick == 12000)
            {
                Snap(m, r.Bank20, r.Rate20);
                for (int p = 0; p < 2; p++)
                {
                    r.Level20[p] = AvgLevel(s, p);
                    var sp = ShopSystem.Of(s, p);
                    long earned = sp != null ? sp.Paid : 0;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var h = Teams.At(s, p, slot);
                        earned += h.Purse;
                        r.Items20[p] += h.Items.Count;
                        foreach (var it in h.Items) r.Value20[p] += d.shop.items[it].price;
                    }
                    r.Earned20[p] = (int)(earned / 1000);
                }
            }
        }

        public static void Finish(Match m, Res r)
        {
            var s = m.State; var d = m.Defs;
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            int tesla = DefIndex.Building(d, "teslaworkshop"), tinkerer = -1;
            for (int i = 0; i < d.heroes.Count; i++) if (d.heroes[i].id == "tinkerer") tinkerer = i;
            for (int p = 0; p < 2; p++)
            {
                var cs = s.Team.Comp.Sides; r.Comp[p] = p < cs.Length && cs[p].Comp >= 0 ? d.comps.comps[cs[p].Comp].id : "-";
                var sp = ShopSystem.Of(s, p);
                r.Bought[p] = sp != null ? sp.Sold : 0;
                r.Tesla[p] = s.Buildings.Any(b => b.Owner == p && b.Def == tesla && b.Complete);
                for (int slot = 0; slot < s.TeamSize; slot++) if (Teams.At(s, p, slot).Def == tinkerer) r.WantsTesla[p] = true;
            }
        }

        /// <summary>The catch-up discount percent a side has on now (0 before the round).</summary>
        public static Func<MatchState, GameDefs, int, int> DiscountOf = EconSystem.DiscountPercent;
        /// <summary>Whether a side's stock of any resource sits at its storage limit now (false before the round).</summary>
        public static Func<MatchState, GameDefs, int, bool> CapOf = EconSystem.AnyFull;

        static double AvgLevel(MatchState s, int p)
        {
            double sum = 0;
            for (int slot = 0; slot < s.TeamSize; slot++) sum += Teams.At(s, p, slot).Level;
            return sum / s.TeamSize;
        }

        static void Snap(Match m, int[,] bank, int[,] rate)
        {
            var s = m.State; var d = m.Defs;
            for (int p = 0; p < 2; p++)
            {
                var pl = s.Players[p];
                bank[p, 0] = pl.Food / 1000; bank[p, 1] = pl.Wood / 1000; bank[p, 2] = pl.Gold / 1000;
                rate[p, 0] = (int)(EconomySystem.RatePerMinute(s, d, p, "Food") / 1000);
                rate[p, 1] = (int)(EconomySystem.RatePerMinute(s, d, p, "Wood") / 1000);
                rate[p, 2] = (int)(EconomySystem.RatePerMinute(s, d, p, "Gold") / 1000);
            }
        }

        static string Fwg(IEnumerable<Res> rs, Func<Res, int[,]> f, int p)
        {
            var list = rs.ToList();
            if (list.Count == 0) return "-";
            return string.Join("/", Enumerable.Range(0, 3).Select(k => (list.Sum(r => (long)f(r)[p, k]) / list.Count).ToString()));
        }

        static void Report(StringBuilder sb, string title, Res[] res)
        {
            sb.Append("== " + title + ", " + res.Length + " matches\n");
            int w0 = res.Count(r => r.Winner == Winner.Player0), w1 = res.Count(r => r.Winner == Winner.Player1);
            sb.Append("  seat wins p0 " + w0 + " p1 " + w1 + " other " + (res.Length - w0 - w1)
                + "; ended by hall " + res.Count(r => !r.Sundown && r.WinnerSide >= 0) + "/" + res.Length
                + "; mean length " + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m\n");
            if (res.Any(r => r.Silent >= 0))
                sb.Append("  silent side won " + res.Count(r => r.Silent >= 0 && r.WinnerSide == r.Silent) + "/" + res.Length + "\n");
            for (int p = 0; p < 2; p++)
                sb.Append("  p" + p + " bank F/W/G 10m " + Fwg(res, r => r.Bank10, p) + " 20m " + Fwg(res, r => r.Bank20, p)
                    + " | income/min 10m " + Fwg(res, r => r.Rate10, p) + " 20m " + Fwg(res, r => r.Rate20, p) + "\n");
            sb.Append("  per side at 20m: items " + res.Average(r => (r.Items20[0] + r.Items20[1]) / 2.0).ToString("0.0")
                + ", item value " + res.Average(r => (r.Value20[0] + r.Value20[1]) / 2.0).ToString("0")
                + ", hero gold/min per hero " + res.Average(r => (r.Earned20[0] + r.Earned20[1]) / 2.0 / 5 / 20).ToString("0.0")
                + ", avg level " + res.Average(r => (r.Level20[0] + r.Level20[1]) / 2).ToString("0.0") + "\n");
            int ahead = res.Count(r => r.Ahead15 >= 0), aheadWon = res.Count(r => r.Ahead15 >= 0 && r.WinnerSide == r.Ahead15);
            sb.Append("  ahead by >0.5 levels at 15m: " + ahead + " matches, ahead side won " + aheadWon + "\n");
            var used = res.SelectMany(r => new[] { 0, 1 }.Where(p => r.DiscountTicks[p] > 0).Select(p => (r, p))).ToList();
            sb.Append("  discount on: " + used.Count + " sides in " + res.Count(r => r.DiscountTicks[0] + r.DiscountTicks[1] > 0) + " matches, mean "
                + (used.Count > 0 ? used.Average(x => x.r.DiscountTicks[x.p] / 600.0).ToString("0.0") : "0") + " min on, top step "
                + (used.Count > 0 ? used.Max(x => x.r.DiscountMax[x.p]) : 0) + "%; those sides won " + used.Count(x => x.r.WinnerSide == x.p) + "\n");
            sb.Append("  storage full: mean " + res.Average(r => (r.CapTicks[0] + r.CapTicks[1]) / 2.0 / 600).ToString("0.0") + " min per side\n");
            sb.Append("  sides with under 1 gold at 5 or more of the minute marks 5..20: " + res.Sum(r => (r.NoGoldMinutes[0] >= 5 ? 1 : 0) + (r.NoGoldMinutes[1] >= 5 ? 1 : 0))
                + "; sides that bought 0 items: " + res.Sum(r => (r.Bought[0] == 0 ? 1 : 0) + (r.Bought[1] == 0 ? 1 : 0)) + "\n");
            sb.Append("  Tinkerer sides that built a Tesla Workshop: " + res.Sum(r => (r.WantsTesla[0] && r.Tesla[0] ? 1 : 0) + (r.WantsTesla[1] && r.Tesla[1] ? 1 : 0))
                + "/" + res.Sum(r => (r.WantsTesla[0] ? 1 : 0) + (r.WantsTesla[1] ? 1 : 0)) + "\n");
            sb.Append("  results:");
            foreach (var r in res) sb.Append(" " + r.Seed + (r.Swap == 1 ? "s" : "") + (r.WinnerSide >= 0 ? r.WinnerSide.ToString() : "d"));
            sb.Append('\n');
        }

        [Test]
        public void EconomyIsMeasured()
        {
            int seeds = Env("ECON_SEEDS", 24), par = Env("ECON_PAR", 9);
            var sb = new StringBuilder();
            var cfg = new List<(int seed, int swap)>();
            var list = Environment.GetEnvironmentVariable("ECON_SEED_LIST"); // e.g. "542,635": just these seeds
            var chosen = string.IsNullOrEmpty(list) ? Enumerable.Range(1, seeds).ToList() : list.Split(',').Select(int.Parse).ToList();
            foreach (int i in chosen) { cfg.Add((i, 0)); cfg.Add((i, 1)); }
            var bots = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => bots[i] = Run(cfg[i].seed, cfg[i].swap, -1));
            Report(sb, "bot against bot", bots);
            var silent = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => silent[i] = Run(cfg[i].seed, cfg[i].swap, cfg[i].swap));
            Report(sb, "silent human against the bot", silent);
            var save = Environment.GetEnvironmentVariable("ECON_SAVE");
            if (!string.IsNullOrEmpty(save) && File.Exists(save)) { Owner(sb, save, false); Owner(sb, save, true); }
            Write(sb.ToString());
        }

        /// <summary>The save's human commands through this build (commands that no longer fit are refused), the bot live.</summary>
        static void Owner(StringBuilder sb, string path, bool discount)
        {
            var defs = Defs();
            var file = SaveFile.Parse(File.ReadAllText(path));
            var replay = new Replay(file, defs);
            var m = replay.Session.Match;
            var r = new Res { Seed = file.Seed };
            // The same build order, with the catch-up discount turned on from the start (it opens only while behind).
            if (discount) m.Enqueue(new SetDiscount { Player = file.HumanPlayer, On = true });
            var minutes = new StringBuilder();
            while (!replay.Done)
            {
                replay.Advance(1);
                Sample(m, r);
                var s = m.State;
                if (s.Tick % 1200 == 0)
                {
                    minutes.Append("   " + (s.Tick / 600).ToString().PadLeft(2) + "m");
                    for (int p = 0; p < 2; p++)
                    {
                        var pl = s.Players[p];
                        minutes.Append("  p" + p + " bank " + pl.Food / 1000 + "/" + pl.Wood / 1000 + "/" + pl.Gold / 1000 + " rate "
                            + EconomySystem.RatePerMinute(s, defs, p, "Food") / 1000 + "/" + EconomySystem.RatePerMinute(s, defs, p, "Wood") / 1000 + "/" + EconomySystem.RatePerMinute(s, defs, p, "Gold") / 1000
                            + " lv " + AvgLevel(s, p).ToString("0.0") + " disc " + DiscountOf(s, defs, p));
                    }
                    minutes.Append('\n');
                }
            }
            Finish(m, r);
            sb.Append("== owner's save replayed through this build" + (discount ? ", discount turned on" : "") + ": stopped at " + (r.Tick / 600) + "m, winner " + r.Winner + "\n");
            for (int p = 0; p < 2; p++)
                sb.Append("  p" + p + " bank 10m " + Fwg(new[] { r }, x => x.Bank10, p) + " 20m " + Fwg(new[] { r }, x => x.Bank20, p)
                    + " | income 10m " + Fwg(new[] { r }, x => x.Rate10, p) + " 20m " + Fwg(new[] { r }, x => x.Rate20, p)
                    + " | items 20m " + r.Items20[p] + " value " + r.Value20[p] + " lv20 " + r.Level20[p].ToString("0.0") + " discount on " + (r.DiscountTicks[p] / 600.0).ToString("0.0") + "m, storage full " + (r.CapTicks[p] / 600.0).ToString("0.0") + "m\n");
            sb.Append(minutes);
        }

        static void Write(string text)
        {
            var path = Environment.GetEnvironmentVariable("ECON_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text);
            TestContext.Out.WriteLine(text);
        }
    }
}
