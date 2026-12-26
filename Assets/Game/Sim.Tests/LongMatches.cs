using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// What keeps a long match going: bot matches as in RaceBatch, and from minute BAL_WATCH (30) on one line a side and minute.
    /// A match that ended before leaves only its last line. Every line is written at once: a match without an END line was cut short.
    /// Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~LongMatches" --parts 16 --set "BAL_SEEDS=1 BAL_THREADS=4".
    /// </summary>
    public class LongMatches
    {
        const int Minute = 600, Second = 10;
        static readonly string[] Names = { "trained", "diedHome", "diedMiddle", "diedThere", "there", "atUnits", "atHall", "atPosts", "atWall", "atOther", "atNothing", "heroesUp", "heroesThere", "hallHurt", "hallMended" };
        static readonly object Pen = new object();

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        static void Write(string text)
        {
            string file = Env("BAL_OUT", null);
            lock (Pen) { if (file != null) File.AppendAllText(file, text); else TestContext.Out.Write(text); }
        }

        static void Play(string set, string a, string b, int seed, int from, int until)
        {
            var d = TestWorld.LoadDefs();
            if (set.Length > 0) BalanceHarness.Override(d, set);
            var races = seed % 2 == 0 ? new[] { a, b } : new[] { b, a };
            var ms = new MatchSession(MapLayout.Badlands, seed, 5, 0, d, races: races, houseRules: Stream.Id, weather: d.maps.weather.Find(w => w.map == "Badlands")?.weather) { BotPlaysHuman = true };
            var s = ms.Match.State;
            while (s.Winner == Winner.None && s.Tick < from) ms.Step();
            string name = set + "\t" + a + ":" + b + "\t" + seed;
            var last = new Dictionary<int, (int owner, Vec2i pos)>();
            foreach (var u in s.Units) if (!u.IsHero && u.Owner >= 0 && u.Owner < 2) last[u.Id] = (u.Owner, u.Pos);
            var sum = new long[2, Names.Length];
            var hall = new int[2];
            for (int p = 0; p < 2; p++) hall[p] = Hall(s, d, p);
            while (s.Winner == Winner.None && s.Tick < until)
            {
                ms.Step();
                var now = new Dictionary<int, (int owner, Vec2i pos)>(last.Count);
                foreach (var u in s.Units)
                {
                    if (u.IsHero || u.Hp <= 0 || u.Owner < 0 || u.Owner > 1) continue;
                    now[u.Id] = (u.Owner, u.Pos);
                    if (!last.ContainsKey(u.Id)) sum[u.Owner, 0]++;
                }
                foreach (var e in last)
                    if (!now.ContainsKey(e.Key)) sum[e.Value.owner, Defence.InZone(s, d, e.Value.owner, e.Value.pos) ? 1 : Defence.InZone(s, d, 1 - e.Value.owner, e.Value.pos) ? 3 : 2]++;
                last = now;
                for (int p = 0; p < 2; p++) { int hp = Hall(s, d, p); if (hp < hall[p]) sum[p, 13] += hall[p] - hp; else sum[p, 14] += hp - hall[p]; hall[p] = hp; }
                if (s.Tick % Second == 0) Look(s, d, sum);
                if (s.Tick % Minute == 0) { for (int p = 0; p < 2; p++) Write(name + "\t" + s.Tick / Minute + "\t" + p + "\t" + races[p] + "\t" + Side(s, d, p) + "\t" + string.Join("\t", Enumerable.Range(0, Names.Length).Select(k => sum[p, k] / (k >= 4 && k <= 12 ? Minute / Second : 1))) + "\n"); sum = new long[2, Names.Length]; }
            }
            Write("END\t" + name + "\t" + s.Tick + "\t" + s.Winner + "\n");
        }

        static int Hall(MatchState s, GameDefs d, int p) { foreach (var b in s.Buildings) if (b.Owner == p && d.buildings[b.Def].id == Placement.TownHallId) return Math.Max(0, b.Hp); return 0; }

        // Who stands in the other town, and what they go at.
        static void Look(MatchState s, GameDefs d, long[,] sum)
        {
            var units = new HashSet<int>(); var at = new Dictionary<int, int>();
            foreach (var u in s.Units) units.Add(u.Id);
            foreach (var b in s.Buildings) at[b.Id] = d.buildings[b.Def].id == Placement.TownHallId ? 6 : s.HouseRules.Posts.Exists(x => x.Building == b.Id) ? 7 : Walls.IsPieceDef(s, b.Def) ? 8 : 9;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || u.Owner < 0 || u.Owner > 1) continue;
                bool there = Defence.InZone(s, d, 1 - u.Owner, u.Pos);
                if (u.IsHero) { sum[u.Owner, 11]++; if (there) sum[u.Owner, 12]++; continue; }
                if (!there) continue;
                sum[u.Owner, 4]++;
                sum[u.Owner, units.Contains(u.TargetEntityId) ? 5 : at.TryGetValue(u.TargetEntityId, out int k) ? k : 10]++;
            }
        }

        static string Side(MatchState s, GameDefs d, int p)
        {
            var pl = s.Players[p];
            int style = Math.Max(0, BuildBoard.BuildOf(s, p));
            int towers = s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && d.buildings[b.Def].laneTier > 0);
            int posts = s.HouseRules.Posts.Count(x => s.Buildings.Exists(b => b.Id == x.Building && b.Owner == p && b.Hp > 0));
            return string.Join("\t", d.houseRules.stream.board.builds[style].id, s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0), Hall(s, d, p), towers, posts,
                s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && !Walls.IsPieceDef(s, b.Def)), Walls.Enclosed(s, d, p) ? 1 : 0, pl.Gold / 1000, pl.Wood / 1000, pl.Stone / 1000, pl.Food / 1000, pl.Population,
                s.Heroes.Where(h => h.Owner == p).Sum(h => KillCredit.Deaths(s, h)));
        }

        [Test, Explicit("long: bot matches, see the class")]
        public void WhatKeepsThemGoing()
        {
            int seeds = int.Parse(Env("BAL_SEEDS", "1")), from = int.Parse(Env("BAL_FROM", "1"));
            int watch = int.Parse(Env("BAL_WATCH", "30")) * Minute, until = int.Parse(Env("BAL_UNTIL", "90")) * Minute;
            var races = TestWorld.LoadDefs().races.races.Select(r => r.id).ToList();
            string all = string.Join(",", races.SelectMany((r, i) => races.Skip(i).Select(q => r + ":" + q)));
            var jobs = new List<Action>();
            for (int k = from; k < from + seeds; k++)
                foreach (var set in Env("BAL_SET", "").Split('|'))
                    foreach (var pair in Env("BAL_PAIRS", all).Split(',')) { string x = set, w = pair; int seed = k; jobs.Add(() => Play(x, w.Split(':')[0], w.Split(':')[1], seed, watch, until)); }
            Write("set\tpair\tseed\tminute\tside\trace\tstyle\tsoldiers\thall\ttowers\tposts\tbuildings\tclosed\tgold\twood\tstone\tfood\tpeople\theroDeaths\t" + string.Join("\t", Names) + "\n");
            Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("BAL_THREADS", "2")) }, j => j());
        }
    }
}
