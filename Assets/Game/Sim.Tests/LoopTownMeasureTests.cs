using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Loop-town round: bot against bot on Badlands five-against-five, comps drawn from the seed, LOOP_SEEDS seeds
    // (default 12) x 2 seats. Reports how matches end, seat wins, and how long a wave takes to reach the enemy outer
    // tower of its lane (creeps spawned in the first ten minutes, while that tower stands).
    // Run: LOOP_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter LoopTownMeasureTests
    [Explicit("measuring harness: loop town")]
    public class LoopTownMeasureTests
    {
        public sealed class Res
        {
            public int Seed, Swap, Tick;
            public Winner Winner;
            public bool Sundown;
            public long[] WaveTicks = new long[2];
            public int[] Waves = new int[2];
            public long CreepTicks, FormationTicks;
            // Balance3: creep-ticks in a lane where a living hero of the creep's side stands in Lane or Fight mode,
            // those in formation, and those that had a target (fighting) there.
            public long HeroLaneTicks, HeroLaneFormation, HeroLaneFighting;
            public long[] HeroModes = new long[12];
            // Town plan, at minute 25 (or the end, if sooner): sidequests done, sets on, likes owned, per side.
            public int[] Quests = new int[2], Sets = new int[2], Likes = new int[2];
        }

        static void Plan(MatchState s, Res r)
        {
            if (s.Plan == null) return;
            for (int p = 0; p < 2; p++)
            {
                r.Quests[p] = r.Sets[p] = r.Likes[p] = 0;
                if (p < s.Plan.Sides.Length) foreach (var on in s.Plan.Sides[p].Sets) if (on) r.Sets[p]++;
            }
            for (int i = 0; i < s.Plan.Heroes.Length; i++)
            {
                var ph = s.Plan.Heroes[i];
                int p = s.Heroes[i].Owner;
                if (ph.Done) r.Quests[p]++;
                foreach (var on in ph.Likes) if (on) r.Likes[p]++;
            }
        }

        const long ReachRange = 7000;

        /// <summary>
        /// Balance3: seat-fair pairs. Swap 0 plays the comps the seed draws; swap 1 the same two comps with the seats
        /// exchanged (pinned), so a seat's wins are not the comp draw's. LOOP_MIRROR=0: the old pairs (only the bots'
        /// seeds swap). Null: draw from the seed.
        /// </summary>
        public static string[] Mirror(int seed, int swap, GameDefs d)
        {
            if (swap == 0 || Environment.GetEnvironmentVariable("LOOP_MIRROR") == "0" || d.comps == null || d.comps.comps == null) return null;
            var drawn = new MatchSetup { OldGame = true, Seed = seed };
            return new[] { d.comps.comps[TeamComps.Draw(drawn, d, 1)].id, d.comps.comps[TeamComps.Draw(drawn, d, 0)].id };
        }

        public static Res Run(int seed, int swap)
        {
            var defs = TestWorld.LoadDefs();
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = Mirror(seed, swap, defs) };
            // LOOP_NOPLAN=1: the town plan off (as before the round); LOOP_NOFORM=1: the plan on, formations off.
            if (Environment.GetEnvironmentVariable("LOOP_NOPLAN") == "1") defs.plan = null;
            else if (Environment.GetEnvironmentVariable("LOOP_NOFORM") == "1") defs.plan.leash = 0;
            var m = new Match(setup, defs);
            var s = m.State;
            var bots = new[] { new BotController(0, seed + (swap == 0 ? 7919 : 0)), new BotController(1, seed + (swap == 1 ? 7919 : 0)) };
            // LOOP_NOBOTPLAN=1: the plan on, the bots not building toward it.
            if (Environment.GetEnvironmentVariable("LOOP_NOBOTPLAN") == "1") foreach (var bot in bots) bot.FollowsPlan = false;
            var r = new Res { Seed = seed, Swap = swap };
            var buffer = new List<Command>();
            var born = new Dictionary<int, int>();
            var arrived = new HashSet<int>();
            int end = m.Defs.lane.sundownTicks + 10;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    for (int b = 0; b < 2; b++)
                    {
                        buffer.Clear();
                        bots[b].Think(m, buffer);
                        foreach (var c in buffer) m.Enqueue(c);
                    }
                m.Tick();
                Waves(m, r, born, arrived);
                if (s.Tick <= 15000) Plan(s, r);
            }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            return r;
        }

        // Each creep's first tick on the field; the first tick it comes within ReachRange of the standing enemy outer
        // tower of its lane counts its travel time.
        static void Waves(Match m, Res r, Dictionary<int, int> born, HashSet<int> arrived)
        {
            var s = m.State;
            foreach (var u in s.Units)
            {
                if (u.IsHero || u.Hp <= 0 || (u.Owner != 0 && u.Owner != 1)) continue;
                r.CreepTicks++;
                bool inForm = Formations.PlaceOf(s, u, out _);
                if (inForm) r.FormationTicks++;
                if (LaneHasHero(s, u.Owner, u.Lane))
                {
                    r.HeroLaneTicks++;
                    if (inForm) r.HeroLaneFormation++;
                    if (u.TargetEntityId != 0) r.HeroLaneFighting++;
                }
                if (!born.TryGetValue(u.Id, out int t0)) { born[u.Id] = s.Tick; continue; }
                if (t0 > 6000 || arrived.Contains(u.Id)) continue;
                foreach (var b in s.Buildings)
                {
                    if (b.Owner != 1 - u.Owner || b.Hp <= 0 || b.Lane != u.Lane || m.Defs.buildings[b.Def].laneTier != 1) continue;
                    if (Geo.DistSq(Nearest(m.Defs, b, u.Pos), u.Pos) > ReachRange * ReachRange) continue;
                    arrived.Add(u.Id);
                    r.WaveTicks[u.Owner] += s.Tick - t0;
                    r.Waves[u.Owner]++;
                    break;
                }
            }
        }

        static bool LaneHasHero(MatchState s, int owner, int lane)
        {
            foreach (var h in s.Heroes)
            {
                if (h.Owner != owner || h.Lane != lane || (h.Mode != HeroMode.Lane && h.Mode != HeroMode.Fight)) continue;
                var hu = HeroSystem.HeroUnit(s, h);
                if (hu != null && hu.Hp > 0) return true;
            }
            return false;
        }

        [Test]
        public void LoopTownIsMeasured()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("LOOP_SEEDS"), out var n) ? n : 12;
            int par = int.TryParse(Environment.GetEnvironmentVariable("LOOP_PAR"), out var x) ? x : 6;
            var cfg = new List<(int seed, int swap)>();
            for (int i = 0; i < seeds; i++) { cfg.Add((101 + i * 37, 0)); cfg.Add((101 + i * 37, 1)); }
            var res = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => res[i] = Run(cfg[i].seed, cfg[i].swap));
            var sb = new StringBuilder();
            foreach (var r in res)
                sb.Append("seed " + r.Seed + " swap " + r.Swap + ": " + (r.Tick / 600) + "m " + r.Winner + (r.Sundown ? " (Sundown)" : " (hall)")
                    + "; by 25m quests " + r.Quests[0] + "/" + r.Quests[1] + " sets " + r.Sets[0] + "/" + r.Sets[1] + " likes " + r.Likes[0] + "/" + r.Likes[1]
                    + "; wave to outer tower p0 " + Avg(r.WaveTicks[0], r.Waves[0]) + " p1 " + Avg(r.WaveTicks[1], r.Waves[1]) + " ticks\n");
            int halls = res.Count(r => !r.Sundown && (r.Winner == Winner.Player0 || r.Winner == Winner.Player1));
            sb.Append("== loop town, " + res.Length + " matches\n");
            sb.Append("  ended by hall " + halls + "/" + res.Length + ", mean length " + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m\n");
            sb.Append("  seat wins p0 " + res.Count(r => r.Winner == Winner.Player0) + " p1 " + res.Count(r => r.Winner == Winner.Player1)
                + " draws " + res.Count(r => r.Winner == Winner.Draw || r.Winner == Winner.None) + "\n");
            long wt = res.Sum(r => r.WaveTicks[0] + r.WaveTicks[1]);
            int wn = res.Sum(r => r.Waves[0] + r.Waves[1]);
            sb.Append("  wave to enemy outer tower: mean " + Avg(wt, wn) + " ticks over " + wn + " creeps\n");
            sb.Append("  creep-ticks in formation " + (100.0 * res.Sum(r => r.FormationTicks) / Math.Max(1, res.Sum(r => r.CreepTicks))).ToString("0.0") + "%"
                + "; in lanes with a hero laning or fighting " + (100.0 * res.Sum(r => r.HeroLaneFormation) / Math.Max(1, res.Sum(r => r.HeroLaneTicks))).ToString("0.0") + "%"
                + " (those lanes hold " + (100.0 * res.Sum(r => r.HeroLaneTicks) / Math.Max(1, res.Sum(r => r.CreepTicks))).ToString("0") + "% of creep-ticks, "
                + (100.0 * res.Sum(r => r.HeroLaneFighting) / Math.Max(1, res.Sum(r => r.HeroLaneTicks))).ToString("0") + "% of them fighting)\n");
            sb.Append("  by minute 25, per side: sidequests done " + (res.Average(r => r.Quests[0] + r.Quests[1]) / 2).ToString("0.00")
                + " of 5, sets on " + (res.Average(r => r.Sets[0] + r.Sets[1]) / 2).ToString("0.00")
                + ", likes owned " + (res.Average(r => r.Likes[0] + r.Likes[1]) / 2).ToString("0.0") + "\n");
            string text = sb.ToString();
            var path = Environment.GetEnvironmentVariable("LOOP_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.WriteAllText(path, text);
            TestContext.Out.WriteLine(text);
            Assert.That(res.All(r => r.Tick > 0));
        }

        // The point of the building's footprint nearest p.
        static Vec2i Nearest(GameDefs d, Building b, Vec2i p)
        {
            var def = d.buildings[b.Def];
            int x0 = b.Origin.X * Geo.Tile, y0 = b.Origin.Y * Geo.Tile;
            return new Vec2i(Math.Min(Math.Max(p.X, x0), x0 + def.width * Geo.Tile), Math.Min(Math.Max(p.Y, y0), y0 + def.height * Geo.Tile));
        }

        static string Avg(long sum, int n) { return n == 0 ? "-" : (sum / n).ToString(); }
    }
}
