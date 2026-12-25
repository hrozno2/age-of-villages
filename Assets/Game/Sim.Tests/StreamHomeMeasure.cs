using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// How much the Home order is worth. Each seed is played three times by the same bots: nobody may call soldiers home;
    /// only the town that would call first; both. Until the first call the three are the same match.
    /// Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~StreamHomeMeasure" --parts 16 --set "SOAK_SEEDS=4"
    /// </summary>
    public class StreamHomeMeasure
    {
        sealed class Result { public int Winner, Ticks, First = -1, Town = -1, HallAt, Calls, HomeTicks, Later = -1, Towers; }

        static int Hall(Match m, int p) { var b = m.State.Buildings.FirstOrDefault(x => x.Owner == p && m.Defs.buildings[x.Def].id == Placement.TownHallId); return b == null ? 0 : Math.Max(0, (int)(100L * b.Hp / TownTech.MaxHp(m.State, m.Defs, b))); }

        // may: whose calls are carried out. The first call made is noted either way.
        static Result Play(int seed, Func<int, bool> may)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, SoakHarness.Defs());
            var s = m.State;
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var r = new Result();
            var buffer = new List<Command>();
            while (s.Winner == Winner.None && s.Tick < 60000)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots)
                    {
                        buffer.Clear();
                        bot.Think(m, buffer);
                        foreach (var c in buffer)
                        {
                            if (c is ComeHome h)
                            {
                                if (h.On && r.First < 0) { r.First = s.Tick; r.Town = h.Player; r.HallAt = Hall(m, h.Player); r.Towers = SumTowers(m, h.Player) - SumTowers(m, 1 - h.Player); }
                                if (!may(h.Player)) continue;
                                if (h.On) r.Calls++;
                            }
                            m.Enqueue(c);
                        }
                    }
                m.Tick();
                for (int p = 0; p < 2; p++) if (Stream.IsHome(s, p)) r.HomeTicks++;
                if (r.First >= 0 && s.Tick == r.First + 1800) r.Later = Hall(m, r.Town);
            }
            r.Ticks = s.Tick;
            r.Winner = s.Winner == Winner.Player0 ? 0 : s.Winner == Winner.Player1 ? 1 : -1;
            if (r.First >= 0 && r.Later < 0) r.Later = r.Winner == r.Town ? 100 : 0;
            return r;
        }

        static int SumTowers(Match m, int p) { return m.State.Buildings.Count(b => b.Owner == p && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier > 0); }

        [Test]
        public void HowOftenHomeSavesATown()
        {
            if (Environment.GetEnvironmentVariable("SOAK_SEEDS") == null) Assert.Ignore("SOAK_SEEDS is not set");
            int seeds = int.Parse(Environment.GetEnvironmentVariable("SOAK_SEEDS")), from = int.Parse(Environment.GetEnvironmentVariable("SOAK_FROM") ?? "1");
            int threads = int.Parse(Environment.GetEnvironmentVariable("SOAK_THREADS") ?? "2");
            Parallel.For(from, from + seeds, new ParallelOptions { MaxDegreeOfParallelism = threads }, seed =>
            {
                var none = Play(seed, p => false);
                var one = none.First < 0 ? none : Play(seed, p => p == none.Town);
                var both = none.First < 0 ? none : Play(seed, p => true);
                TestContext.Progress.WriteLine("HOME seed " + seed + " first " + none.First + " town " + none.Town + " hall " + none.HallAt + " towers " + none.Towers
                    + " | none won " + none.Winner + " ticks " + none.Ticks + " later " + none.Later
                    + " | one won " + one.Winner + " ticks " + one.Ticks + " later " + one.Later + " calls " + one.Calls + " home " + one.HomeTicks
                    + " | both won " + both.Winner + " ticks " + both.Ticks + " calls " + both.Calls + " home " + both.HomeTicks);
            });
        }
    }
}
