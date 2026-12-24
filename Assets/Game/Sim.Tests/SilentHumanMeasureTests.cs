using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Hero-first: a "silent human" on Badlands five-against-five. The silent seat runs the normal bot's town but sends
    // no hero command at all (no focus, stance or team call); the other seat is the normal bot. Over SILENT_SEEDS seeds
    // (default 12), both seats, it reports the silent side's wins, mean hero level at minute 20, each hero's Rotate
    // share and the jungler's Jungle share.
    // Run: SILENT_OUT=/path/out.txt Tools/sim-test.sh -c Release --filter SilentHumanMeasureTests
    [Explicit("measuring harness: silent human")]
    public class SilentHumanMeasureTests
    {
        public sealed class Res
        {
            public int Seed, Silent, Tick;
            public Winner Winner;
            public bool Sundown;
            public double[] Level20 = new double[2];
            public int[] Deaths = new int[2], MaxRotate = new int[2], JungleRole = { -1, -1 }, Boss = new int[2];
            public int[] InnerLost = { -1, -1 }, SiegeTicks = new int[2];
            public long[] SiegeIn = new long[2], SiegeAlive = new long[2];
            public string Detail = "";
            public bool SilentWon { get { return Winner == (Silent == 0 ? Winner.Player0 : Winner.Player1); } }
        }

        public static bool IsHeroCommand(Command c) { return c is SetHeroFocus || c is SetHeroStance || c is TeamCall; }

        public static Res Run(int seed, int silent)
        {
            var defs = TestWorld.LoadDefs();
            // Balance3: the second seat plays the same two comps with the seats exchanged (see LoopTownMeasureTests.Mirror).
            var setup = new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, Comps = LoopTownMeasureTests.Mirror(seed, silent, defs) };
            var m = new Match(setup, defs);
            var s = m.State;
            var bots = new[] { new BotController(0, seed + (silent == 0 ? 7919 : 0)), new BotController(1, seed + (silent == 1 ? 7919 : 0)) };
            int heroes = s.Heroes.Length;
            var modes = new int[heroes, 10];
            var wasDead = new bool[heroes];
            var r = new Res { Seed = seed, Silent = silent };
            var buffer = new List<Command>();
            var inner = new[] { InnerTowers(m, 0), InnerTowers(m, 1) };
            int end = m.Defs.lane.sundownTicks + 10;
            while (s.Winner == Winner.None && s.Tick <= end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    for (int b = 0; b < 2; b++)
                    {
                        buffer.Clear();
                        bots[b].Think(m, buffer);
                        foreach (var c in buffer) if (b != silent || !IsHeroCommand(c)) m.Enqueue(c);
                    }
                m.Tick();
                for (int i = 0; i < heroes; i++)
                {
                    var h = s.Heroes[i];
                    modes[i, (int)h.Mode]++;
                    bool dead = h.Mode == HeroMode.Dead;
                    if (dead && !wasDead[i]) r.Deaths[h.Owner]++;
                    wasDead[i] = dead;
                }
                for (int p = 0; p < 2; p++)
                {
                    if (r.InnerLost[p] < 0 && InnerTowers(m, p) < inner[p]) r.InnerLost[p] = s.Tick;
                    // Town attack (fixed measure, independent of the heroes' own rules): an enemy hero, or four enemy
                    // creeps, within 24 tiles of the hall centre. Counts the side's living heroes and those in that area.
                    if (!TownAttacked(m, p)) continue;
                    r.SiegeTicks[p]++;
                    for (int slot = 0; slot < s.TeamSize; slot++)
                    {
                        var hu = HeroSystem.HeroUnit(s, Teams.At(s, p, slot));
                        if (hu == null || hu.Hp <= 0) continue;
                        r.SiegeAlive[p]++;
                        if (Geo.DistSq(hu.Pos, Defence.HallCentre(s, m.Defs, p)) <= TownR * TownR) r.SiegeIn[p]++;
                    }
                }
                if (s.Tick == 12000)
                    for (int p = 0; p < 2; p++)
                        r.Level20[p] = Enumerable.Range(0, s.TeamSize).Average(slot => Teams.At(s, p, slot).Level);
            }
            r.Tick = s.Tick; r.Winner = s.Winner; r.Sundown = s.Lane.Sundown;
            r.Boss[0] = s.Lane.BossKills[0]; r.Boss[1] = s.Lane.BossKills[1];
            if (s.Tick < 12000)
                for (int p = 0; p < 2; p++) r.Level20[p] = Enumerable.Range(0, s.TeamSize).Average(slot => Teams.At(s, p, slot).Level);
            var sb = new StringBuilder();
            for (int i = 0; i < heroes; i++)
            {
                var h = s.Heroes[i];
                int rot = modes[i, (int)HeroMode.Rotate] * 100 / Math.Max(1, r.Tick);
                int jun = modes[i, (int)HeroMode.Jungle] * 100 / Math.Max(1, r.Tick);
                if (rot > r.MaxRotate[h.Owner]) r.MaxRotate[h.Owner] = rot;
                var t = TeamSystem.Of(s, h);
                if (t != null && t.Roams) r.JungleRole[h.Owner] = Math.Max(r.JungleRole[h.Owner], jun);
                sb.Append("    p" + h.Owner + (h.Owner == silent ? "S " : "  ") + m.Defs.heroes[h.Def].id.PadRight(11) + "lv" + h.Level
                    + " deaths " + (t == null ? 0 : t.Deaths) + " dealt " + (t == null ? 0 : t.Dealt / 1000) + "k" + (t != null && t.Roams ? " (roams)" : "") + ":");
                for (int k = 0; k < 10; k++)
                {
                    int pct = modes[i, k] * 100 / Math.Max(1, r.Tick);
                    if (pct > 0) sb.Append(" " + (HeroMode)k + " " + pct + "%");
                }
                sb.Append("\n");
            }
            r.Detail = sb.ToString();
            return r;
        }

        const long TownR = 24L * Geo.Tile;

        static int InnerTowers(Match m, int p)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == p && b.Hp > 0 && m.Defs.buildings[b.Def].laneTier == 2) n++;
            return n;
        }

        static bool TownAttacked(Match m, int p)
        {
            var c = Defence.HallCentre(m.State, m.Defs, p);
            int w = 0;
            foreach (var u in m.State.Units)
                if (u.Owner != p && u.Owner != Camps.Neutral && u.Hp > 0 && Geo.DistSq(u.Pos, c) <= TownR * TownR) w += u.IsHero ? 4 : 1;
            return w >= 4;
        }

        [Test]
        public void SilentHumanAgainstTheBot()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("SILENT_SEEDS"), out var n) ? n : 12;
            int par = int.TryParse(Environment.GetEnvironmentVariable("SILENT_PAR"), out var x) ? x : 6;
            var cfg = new List<(int seed, int silent)>();
            for (int i = 0; i < seeds; i++) { cfg.Add((101 + i * 37, 0)); cfg.Add((101 + i * 37, 1)); }
            var res = new Res[cfg.Count];
            Parallel.For(0, cfg.Count, new ParallelOptions { MaxDegreeOfParallelism = par }, i => res[i] = Run(cfg[i].seed, cfg[i].silent));
            var sb = new StringBuilder();
            foreach (var r in res)
            {
                int q = 1 - r.Silent;
                sb.Append("seed " + r.Seed + " silent p" + r.Silent + ": " + (r.Tick / 600) + "m " + r.Winner + (r.Sundown ? " (Sundown)" : "")
                    + (r.SilentWon ? " SILENT WON" : "") + "; lv@20 silent " + r.Level20[r.Silent].ToString("0.0") + " bot " + r.Level20[q].ToString("0.0")
                    + "; deaths silent " + r.Deaths[r.Silent] + " bot " + r.Deaths[q]
                    + "; max rotate silent " + r.MaxRotate[r.Silent] + "% bot " + r.MaxRotate[q] + "%"
                    + "; jungler jungle silent " + r.JungleRole[r.Silent] + "% bot " + r.JungleRole[q] + "%; thunderbird silent " + r.Boss[r.Silent] + " bot " + r.Boss[q] + "\n" + r.Detail);
            }
            int decided = res.Count(r => r.Winner == Winner.Player0 || r.Winner == Winner.Player1);
            int wins = res.Count(r => r.SilentWon);
            double lvS = res.Average(r => r.Level20[r.Silent]), lvB = res.Average(r => r.Level20[1 - r.Silent]);
            sb.Append("== silent human, " + res.Length + " matches (" + seeds + " seeds x 2 seats)\n");
            sb.Append("  silent wins " + wins + "/" + res.Length + " (" + (wins * 100 / Math.Max(1, res.Length)) + "%), decided " + decided
                + ", by hall " + res.Count(r => !r.Sundown && r.Winner != Winner.None && r.Winner != Winner.Draw)
                + ", mean length " + res.Average(r => r.Tick / 600.0).ToString("0.0") + "m\n");
            sb.Append("  mean hero level at minute 20: silent " + lvS.ToString("0.00") + " bot " + lvB.ToString("0.00") + "\n");
            sb.Append("  deaths/match silent " + res.Average(r => (double)r.Deaths[r.Silent]).ToString("0.0") + " bot " + res.Average(r => (double)r.Deaths[1 - r.Silent]).ToString("0.0") + "\n");
            sb.Append("  max hero Rotate share: silent " + res.Max(r => r.MaxRotate[r.Silent]) + "% (mean " + res.Average(r => (double)r.MaxRotate[r.Silent]).ToString("0")
                + "%) bot " + res.Max(r => r.MaxRotate[1 - r.Silent]) + "% (mean " + res.Average(r => (double)r.MaxRotate[1 - r.Silent]).ToString("0") + "%)\n");
            // A comp without a roamer (the Powder Gang) has no jungler: those sides are left out.
            var jS = res.Where(r => r.JungleRole[r.Silent] >= 0).Select(r => r.JungleRole[r.Silent]).ToList();
            var jB = res.Where(r => r.JungleRole[1 - r.Silent] >= 0).Select(r => r.JungleRole[1 - r.Silent]).ToList();
            sb.Append("  jungler Jungle share (sides with a roamer): silent mean " + (jS.Count > 0 ? jS.Average() : 0).ToString("0") + "% min " + (jS.Count > 0 ? jS.Min() : 0)
                + "% (" + jS.Count + " sides); bot mean " + (jB.Count > 0 ? jB.Average() : 0).ToString("0") + "% min " + (jB.Count > 0 ? jB.Min() : 0) + "% (" + jB.Count + " sides)\n");
            sb.Append("  thunderbirds/match silent " + res.Average(r => (double)r.Boss[r.Silent]).ToString("0.0") + " bot " + res.Average(r => (double)r.Boss[1 - r.Silent]).ToString("0.0") + "\n");
            // Town attacks: for the side that lost by its hall, minutes from its first inner tower down to the end.
            var lost = res.Where(r => !r.Sundown && (r.Winner == Winner.Player0 || r.Winner == Winner.Player1)).ToList();
            var holds = lost.Select(r => { int l = r.Winner == Winner.Player0 ? 1 : 0; return r.InnerLost[l] < 0 ? -1.0 : (r.Tick - r.InnerLost[l]) / 600.0; }).Where(v => v >= 0).ToList();
            sb.Append("  loser: minutes from first inner tower lost to hall lost mean " + (holds.Count > 0 ? holds.Average() : 0).ToString("0.0") + " (" + holds.Count + " matches)\n");
            long inT = 0, aliveT = 0; int sieges = 0;
            foreach (var r in res) for (int p = 0; p < 2; p++) { inT += r.SiegeIn[p]; aliveT += r.SiegeAlive[p]; sieges += r.SiegeTicks[p]; }
            sb.Append("  town attacks: " + (sieges / 600.0 / res.Length).ToString("0.0") + " side-minutes/match; living heroes in the town area " + (inT * 100 / Math.Max(1, aliveT)) + "%"
                + " (silent " + (res.Sum(r => r.SiegeIn[r.Silent]) * 100 / Math.Max(1, res.Sum(r => r.SiegeAlive[r.Silent]))) + "%, bot "
                + (res.Sum(r => r.SiegeIn[1 - r.Silent]) * 100 / Math.Max(1, res.Sum(r => r.SiegeAlive[1 - r.Silent]))) + "%)\n");
            string text = sb.ToString();
            var path = Environment.GetEnvironmentVariable("SILENT_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.WriteAllText(path, text);
            TestContext.Out.WriteLine(text);
            Assert.That(res.All(r => r.Tick > 0));
        }
    }
}
