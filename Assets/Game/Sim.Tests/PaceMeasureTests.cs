using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// When the bot reaches the second act with each opening, over BAL_SEEDS seeds and both seats, to minute 9 only.
    /// BAL_SET takes several variants parted by "|" ("-" is the shipped defs); BAL_TRACE=opening:seed adds one town's
    /// diary under each variant, opening:seed:1 seat 1's; with :0m or :1m both seats play that opening with the same bot. Run it with Tools/cloud-rules.sh.
    /// </summary>
    public class PaceMeasureTests
    {
        const int Until = 5400;

        [Test, Explicit("long: a measurement")]
        public void OpeningBatch()
        {
            var spec = BalanceHarness.FromEnv();
            var text = new StringBuilder();
            foreach (var set in (spec.Set ?? "-").Split('|'))
            {
                var at = new int[spec.Seeds * 4, 2];
                Parallel.For(0, spec.Seeds * 4, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, spec.Threads) }, i => Play(spec, set, spec.From + i / 4, i % 4, at, i, null));
                text.Append("\nvariant ").Append(set).Append(", seeds ").Append(spec.From).Append("..").Append(spec.From + spec.Seeds - 1).Append('\n');
                for (int o = 0; o < 4; o++)
                {
                    var x = new List<int>();
                    for (int i = 0; i < spec.Seeds * 4; i++) for (int p = 0; p < 2; p++) if (OpeningOf(spec.From + i / 4, i % 4, p) == o) x.Add(at[i, p]);
                    var seat = new[] { new List<int>(), new List<int>() };
                    for (int i = 0; i < spec.Seeds * 4; i++) for (int p = 0; p < 2; p++) if (OpeningOf(spec.From + i / 4, i % 4, p) == o) seat[p].Add(at[i, p]);
                    foreach (var one in seat) one.Sort();
                    x.Sort();
                    text.Append("  opening ").Append(o).Append(": sides ").Append(x.Count).Append(", p25 ").Append(Min(x[x.Count / 4])).Append(", median ").Append(Min(x[x.Count / 2]))
                        .Append(", p75 ").Append(Min(x[x.Count * 3 / 4])).Append(", p90 ").Append(Min(x[x.Count * 9 / 10])).Append(", by 7:00 ").Append(x.Count(t => t <= 4200) * 100 / x.Count).Append("%, median by seat ").Append(Min(seat[0][seat[0].Count / 2])).Append(" / ").Append(Min(seat[1][seat[1].Count / 2])).Append('\n');
                }
                var trace = Environment.GetEnvironmentVariable("BAL_TRACE");
                if (string.IsNullOrEmpty(trace)) continue;
                foreach (var one in trace.Split(','))
                {
                    var f = one.Split(':');
                    text.Append("diary of opening ").Append(f[0]).Append(", seed ").Append(f[1]).Append('\n');
                    Play(spec, set, int.Parse(f[1]), int.Parse(f[0]), new int[1, 2], 0, text, f.Length > 2 ? f[2][0] - '0' : 0, f.Length > 2 && f[2].EndsWith("m"));
                }
            }
            TestContext.Progress.WriteLine(text.ToString());
            var path = Environment.GetEnvironmentVariable("BAL_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, text.ToString());
        }

        static string Min(int tick) { return tick > Until ? "later" : (tick / 600.0).ToString("0.0"); }

        // Seat 0 plays the opening, seat 1 one of the other three, turn about.
        static int OpeningOf(int seed, int opening, int player) { return player == 0 ? opening : (opening + 1 + seed % 3) % 4; }

        static void Play(BalanceHarness.Spec spec, string set, int seed, int opening, int[,] at, int row, StringBuilder diary, int seat = 0, bool mirror = false)
        {
            var defs = TestWorld.PacedDefs();
            if (set != "-") BalanceHarness.Override(defs, set);
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(spec.Layout, seed), Seed = seed, TeamSize = 5 }, defs);
            var s = m.State;
            var bots = new[] { new BotController(1, seed) { Opening = mirror ? opening : OpeningOf(seed, opening, 1) }, new BotController(0, mirror ? seed : seed + 7919) { Opening = opening } };
            var buffer = new List<Command>();
            var done = new HashSet<int>();
            at[row, 0] = at[row, 1] = Until + 1;
            while (s.Tick < Until && s.Winner == Winner.None && (diary != null || at[row, 0] > Until || at[row, 1] > Until))
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear(); bot.Think(m, buffer);
                        foreach (var c in buffer) { if (diary != null && c.Player == seat) Note(diary, m, c); m.Enqueue(c); }
                    }
                m.Tick();
                for (int p = 0; p < 2; p++) if (at[row, p] > Until && TownTech.HallTier(s, p) >= 2) at[row, p] = s.Tick;
                if (diary == null) continue;
                foreach (var b in s.Buildings) if (b.Owner == seat && b.Complete && done.Add(b.Id) && s.Tick > 1) diary.Append(Min(s.Tick)).Append(" stands ").Append(defs.buildings[b.Def].id).Append('\n');
                if (s.Tick % 300 != 0) continue;
                var t = s.Players[seat];
                diary.Append("-- ").Append(Min(s.Tick)).Append(" food ").Append(t.Food / 1000).Append(" wood ").Append(t.Wood / 1000).Append(" gold ").Append(t.Gold / 1000).Append(" people ").Append(t.Population).Append('/').Append(t.PopulationCap)
                    .Append(" a minute F").Append(EconomySystem.OutputPerMinute(s, defs, seat, "Food") / 1000).Append(" W").Append(EconomySystem.OutputPerMinute(s, defs, seat, "Wood") / 1000).Append(" G").Append(EconomySystem.OutputPerMinute(s, defs, seat, "Gold") / 1000)
                    .Append(" camps paid ").Append(s.Pace.Sides[seat].CampsPaid).Append(" tier ").Append(TownTech.HallTier(s, seat)).Append(' ').Append(TownTech.CheckTier(s, defs, seat)).Append(" |");
                foreach (var b in s.Buildings) if (b.Owner == seat && defs.buildings[b.Def].workers > 0) diary.Append(' ').Append(defs.buildings[b.Def].id).Append(b.Complete ? " " : " (site) ").Append(b.Workers).Append('/').Append(defs.buildings[b.Def].workers);
                diary.Append('\n');
            }
        }

        // Only what costs the town something.
        static void Note(StringBuilder diary, Match m, Command c)
        {
            string what = c is PlaceBuilding pb ? "places " + m.Defs.buildings[pb.Def].id + " at " + (c.Player == 0 ? pb.Origin.X : m.State.Map.Width - m.Defs.buildings[pb.Def].width - pb.Origin.X) + "," + (c.Player == 0 ? pb.Origin.Y : m.State.Map.Height - m.Defs.buildings[pb.Def].height - pb.Origin.Y) : c is QueueCraft q ? "crafts " + m.Defs.shop.items[q.Item].id : c.GetType().Name;
            if (c is SetBoardSlot || c is SetWorkers || c is AutoWorkers || what.StartsWith("Set") || what.StartsWith("Move")) return;
            diary.Append(Min(m.State.Tick)).Append(' ').Append(what).Append('\n');
        }
    }
}
