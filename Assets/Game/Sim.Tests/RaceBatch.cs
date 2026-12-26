using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// Every people against every other in the core game, the same bot on both chairs: one line a match. In the cloud, 16
    /// matches a pair: Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~RaceBatch" --parts 16 --set "BAL_SEEDS=1";
    /// then Tools/race-table.py FOLDER sums it up. Odd seeds swap the chairs; the faction is each side's own draw.
    /// BAL_PAIRS=elf:orc,hag:human plays only those; BAL_SET tries defs changes, several parted by "|".
    /// </summary>
    public class RaceBatch
    {
        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        static string Play(string set, string a, string b, MapLayout map, int seed)
        {
            var d = TestWorld.LoadDefs();
            if (set.Length > 0) BalanceHarness.Override(d, set);
            int chair = seed % 2; // a's
            var ms = new MatchSession(map, seed, 5, 0, d, races: chair == 0 ? new[] { a, b } : new[] { b, a }, houseRules: Stream.Id, weather: d.maps.weather.Find(w => w.map == map.ToString())?.weather) { BotPlaysHuman = true };
            var s = ms.Match.State;
            var hurt = new[] { -1, -1 }; // the last tick each Town Hall was whole
            var people = new int[2]; var gold = new int[2]; var soldiers = new int[2];
            while (s.Winner == Winner.None && s.Tick < 45000)
            {
                ms.Step();
                foreach (var h in s.Buildings) if (d.buildings[h.Def].id == Placement.TownHallId && h.Hp >= TownTech.MaxHp(s, d, h)) hurt[h.Owner] = s.Tick;
                if (s.Tick == 9000) for (int p = 0; p < 2; p++) { people[p] = s.Players[p].Population; gold[p] = s.Players[p].Gold / 1000; soldiers[p] = s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0); }
            }
            string won = s.Winner == Winner.None ? "-" : (s.Winner == Winner.Player0) == (chair == 0) ? "a" : "b";
            int loser = s.Winner == Winner.Player0 ? 1 : 0;
            string Side(int p) { return d.houseRules.stream.board.builds[Math.Max(0, BuildBoard.BuildOf(s, p))].id + "\t" + people[p] + "\t" + gold[p] + "\t" + soldiers[p] + "\t" + s.Heroes.Where(h => h.Owner == p).Sum(h => KillCredit.Deaths(s, h)) + "\t" + s.Players[p].Gold / 1000; }
            return string.Join("\t", set, a, b, map, seed, chair, won, s.Tick, s.Tick - hurt[loser], Side(chair), Side(1 - chair));
        }

        [Test, Explicit("long: bot matches, see the class")]
        public void PeoplesAgainstEachOther()
        {
            int seeds = int.Parse(Env("BAL_SEEDS", "1")), from = int.Parse(Env("BAL_FROM", "1"));
            var races = TestWorld.LoadDefs().races.races.Select(r => r.id).ToList();
            string all = string.Join(",", races.SelectMany((r, i) => races.Skip(i + 1).Select(q => r + ":" + q)));
            var jobs = new List<Func<string>>();
            foreach (var set in Env("BAL_SET", "").Split('|'))
                foreach (var pair in Env("BAL_PAIRS", all).Split(','))
                    foreach (var map in Env("BAL_LAYOUT", "Badlands").Split(','))
                        for (int k = from; k < from + seeds; k++)
                        {
                            string who = pair, change = set; int seed = k;
                            var on = (MapLayout)Enum.Parse(typeof(MapLayout), map);
                            jobs.Add(() => Play(change, who.Split(':')[0], who.Split(':')[1], on, seed));
                        }
            var lines = new string[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("BAL_THREADS", "2")) }, i => lines[i] = jobs[i]());
            string heads = string.Join("\t", new[] { "a", "b" }.SelectMany(w => new[] { "style", "people15", "gold15", "soldiers15", "deaths", "goldEnd" }.Select(n => w + "." + n)));
            string text = "set\ta\tb\tmap\tseed\tchair\twon\tticks\thallFell\t" + heads + "\n" + string.Join("\n", lines) + "\n";
            string file = Env("BAL_OUT", null);
            if (file != null) File.AppendAllText(file, text); else TestContext.Out.WriteLine(text);
        }
    }
}
