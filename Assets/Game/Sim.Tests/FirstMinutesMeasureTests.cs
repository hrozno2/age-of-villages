using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // TEMPORARY: who takes the first trail tower, and who answers.
    public class FirstMinutesMeasureTests
    {
        static string Env(string n, string f) { var v = Environment.GetEnvironmentVariable(n); return string.IsNullOrEmpty(v) ? f : v; }

        [Test, Explicit]
        public void WhoTakesTheFirstTower()
        {
            int from = int.Parse(Env("BAL_FROM", "1")), step = int.Parse(Env("BAL_SEEDS", "1")), part = (from - 1) / step;
            string set = Environment.GetEnvironmentVariable("BAL_SET");
            var text = new StringBuilder();
            // BAL_MAPS=Badlands:4,Splitwater:2 : matches of each map on this machine.
            foreach (var pair in Env("BAL_MAPS", "Badlands:2").Split(','))
            {
                var layout = (MapLayout)Enum.Parse(typeof(MapLayout), pair.Split(':')[0]);
                int n = int.Parse(pair.Split(':')[1]), first = 1 + part * n;
                if (Env("BAL_WHO", "1") == "1")
                {
                    var lines = new string[n];
                    Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => lines[i] = Play(layout, first + i, 3000, set));
                    text.Append(string.Join("\n", lines)).Append('\n');
                }
                foreach (var (tag, level0, level1, rule) in new (string, string, string, string)[] { ("normal-on", null, null, null), ("hard-off", "hard", null, "lane.loneHeroStructurePercent=100"), ("hard-on", "hard", null, null) })
                {
                    if (!Env("BAL_RUNS", tag).Split(',').Contains(tag)) continue;
                    var spec = new BalanceHarness.Spec { Layout = layout, Seeds = n, From = first, Rules = "stream", Set = rule ?? set, Level0 = level0, Level1 = level1, Swap = true };
                    foreach (var r in BalanceHarness.Run(spec))
                        text.Append("MATCH\t").Append(string.Join("\t", layout, r.Seed, r.Winner, r.Tick, r.Sundown, r.FirstTower, r.FirstDeath, BalanceHarness.Ahead(r, 8), r.TowersLeft[0], r.TowersLeft[1], r.Deaths[0], r.Deaths[1], r.Felled, r.Error, tag)).Append('\n');
                }
            }
            var path = Environment.GetEnvironmentVariable("BAL_OUT");
            if (!string.IsNullOrEmpty(path)) System.IO.File.AppendAllText(path, text.ToString() + "\n");
        }

        static string Play(MapLayout layout, int seed, int until, string set)
        {
            var defs = SoakHarness.Defs();
            if (!string.IsNullOrEmpty(set)) BalanceHarness.Override(defs, set);
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, defs);
            var s = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var buffer = new List<Command>();
            var by = new Dictionary<int, long[]>(); // tower: hero damage, soldier damage, first hit, hp seen last
            var sb = new StringBuilder(layout + " seed " + seed);
            var alive = s.Heroes.ToDictionary(h => h, h => true);
            int firstDead = -1;
            var towers = s.Buildings.Where(b => d.buildings[b.Def].laneTier == 1).ToList();
            foreach (var t in towers) by[t.Id] = new long[4];
            var firstSoldier = new int[2];
            while (s.Tick < until && s.Winner == Winner.None)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                foreach (var h in s.Heroes) if (h.Mode == HeroMode.Dead && firstDead < 0) firstDead = s.Tick;
                foreach (var u in s.Units)
                {
                    if (!u.IsHero && u.Owner >= 0 && u.Owner < 2 && firstSoldier[u.Owner] == 0) firstSoldier[u.Owner] = s.Tick;
                    if (u.TargetEntityId == 0 || !by.TryGetValue(u.TargetEntityId, out var row) || u.Cooldown < u.CooldownTicks - 0 || u.CooldownTicks == 0) continue;
                    row[u.IsHero ? 0 : 1] += u.Damage; if (row[2] == 0) row[2] = s.Tick;
                }
                foreach (var t in towers.ToList())
                {
                    if (s.Buildings.Contains(t)) continue;
                    towers.Remove(t);
                    var near = s.Units.Where(u => u.Hp > 0 && u.Owner < 2 && u.Owner >= 0 && Geo.DistSq(u.Pos, Geo.TileCenter(t.Origin)) < 11000L * 11000).ToList();
                    var r = by[t.Id];
                    sb.Append("\n  tower p").Append(t.Owner).Append(" trail ").Append(t.Lane).Append(" down ").Append(s.Tick).Append(" first hit ").Append(r[2]).Append(" by heroes ").Append(r[0]).Append(" soldiers ").Append(r[1])
                        .Append(" | takers: ").Append(near.Count(u => u.Owner != t.Owner && u.IsHero)).Append("h ").Append(near.Count(u => u.Owner != t.Owner && !u.IsHero)).Append("s; defenders ")
                        .Append(near.Count(u => u.Owner == t.Owner && u.IsHero)).Append("h ").Append(near.Count(u => u.Owner == t.Owner && !u.IsHero)).Append("s | its heroes: ")
                        .Append(string.Join(", ", s.Heroes.Where(h => h.Owner == t.Owner).Select(h => d.heroes[h.Def].id + (TeamSystem.Of(s, h).Roams ? "*" : "") + " L" + h.Lane + " " + h.Mode)))
                        .Append(" | takers: ").Append(string.Join(", ", s.Heroes.Where(h => h.Owner != t.Owner && near.Any(u => u.Id == h.UnitId)).Select(h => d.heroes[h.Def].id + (TeamSystem.Of(s, h).Roams ? "*" : "") + " L" + h.Lane + " " + h.Mode)));
                }
            }
            return sb.Append("\n  first hero down ").Append(firstDead).Append(", first soldiers ").Append(firstSoldier[0]).Append('/').Append(firstSoldier[1]).ToString();
        }
    }
}
