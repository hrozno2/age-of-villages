using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The levels of the computer opponent against each other in the core game, on maps with their own weather, as a player
    /// meets them: one line a match with what each side went through. In the cloud, 64 matches a pair and map:
    /// Tools/cloud-rules.sh BRANCH --filter "FullyQualifiedName~LevelBatch" --parts 16 --set "BAL_SEEDS=4
    /// BAL_PAIRS=easy:newplayer,hard:normal BAL_LAYOUT=Badlands,Splitwater"; then Tools/level-table.py FOLDER sums it up.
    /// Odd seeds swap the chairs. BAL_SET tries defs changes, several parted by "|", as in Tools/balance.sh.
    /// </summary>
    public class LevelBatch
    {
        static readonly int[] Minutes = { 3, 5, 8, 10, 15, 20 };

        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }

        sealed class Side
        {
            public int TowerHit = -1, TowerLost = -1, HeroFell = -1, InTown = -1, SoldierInTown = -1, Town = -1, Boomtown = -1, Falls;
            public readonly int[] Soldiers = new int[Minutes.Length], Sent = new int[Minutes.Length], Posts = new int[Minutes.Length], Deaths = new int[Minutes.Length], Gold = new int[Minutes.Length], Wood = new int[Minutes.Length], People = new int[Minutes.Length], Items = new int[Minutes.Length], HeroLevels = new int[Minutes.Length], Levels = new int[Minutes.Length], Towers = new int[Minutes.Length];
        }

        static bool LaneTower(GameDefs d, Building b) { return d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].id != Placement.TownHallId; }

        // What the side has gone through by now: the first of everything, and a count at each of the minutes.
        static void Watch(MatchState s, GameDefs d, int p, Side x, int towers)
        {
            if (x.TowerHit < 0 && s.Buildings.Exists(b => b.Owner == p && LaneTower(d, b) && b.Hp < TownTech.MaxHp(s, d, b))) x.TowerHit = s.Tick;
            if (x.TowerLost < 0 && s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && LaneTower(d, b)) < towers) x.TowerLost = s.Tick;
            x.Falls = s.Heroes.Where(h => h.Owner == p).Sum(h => KillCredit.Deaths(s, h));
            if (x.HeroFell < 0 && x.Falls > 0) x.HeroFell = s.Tick;
            if (x.InTown < 0 && Defence.EnemyInZone(s, d, p, out _)) x.InTown = s.Tick;
            if (x.SoldierInTown < 0 && s.Units.Exists(u => !u.IsHero && u.Hp > 0 && u.Owner == 1 - p && Defence.InZone(s, d, p, u.Pos))) x.SoldierInTown = s.Tick;
            if (x.Town < 0 && TownTech.HallTier(s, p) >= 2) x.Town = s.Tick;
            if (x.Boomtown < 0 && TownTech.HallTier(s, p) >= 3) x.Boomtown = s.Tick;
            for (int k = 0; k < Minutes.Length; k++)
            {
                if (s.Tick > Minutes[k] * 600) continue; // a match that ends sooner keeps its last count there
                x.Soldiers[k] = s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0);
                x.Sent[k] = s.HouseRules.BoardSent[p];
                x.Posts[k] = s.HouseRules.Posts.Count(o => s.Buildings.Any(b => b.Id == o.Building && b.Owner == p));
                x.Deaths[k] = x.Falls;
                x.Gold[k] = s.Players[p].Gold / 1000;
                x.Wood[k] = s.Players[p].Wood / 1000;
                x.People[k] = s.Players[p].Population;
                x.Items[k] = s.Heroes.Where(h => h.Owner == p).Sum(h => h.Items.Sum(i => StreamItems.Total(d, i)));
                x.HeroLevels[k] = s.Heroes.Where(h => h.Owner == p).Sum(h => h.Level);
                x.Levels[k] = StreamOrders.SoldierBuildings(s, p).Sum(id => TownTech.Level(s, s.Buildings.Find(b => b.Id == id)));
                x.Towers[k] = s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && LaneTower(d, b));
            }
        }

        static string Heads(string who)
        {
            return string.Join("\t", new[] { "style", "team", "towerHit", "towerLost", "heroFell", "inTown", "soldierInTown", "town", "boomtown", "towersLeft" }.Concat(new[] { "soldiers", "sent", "posts", "deaths", "gold", "wood", "people", "items", "heroLevels", "levels", "towers" }.SelectMany(n => Minutes.Select(m => n + m))).Select(n => who + "." + n));
        }

        static string Line(MatchState s, GameDefs d, int p, Side x, int towersLeft)
        {
            string style = d.houseRules.stream.board.builds[Math.Max(0, BuildBoard.BuildOf(s, p))].id, team = d.houseRules.stream.squads.Find(q => s.Heroes.All(h => h.Owner != p || d.heroes[h.Def].id == q.heroes[h.Slot].hero)).id;
            return style + "\t" + team + "\t" + string.Join("\t", new[] { x.TowerHit, x.TowerLost, x.HeroFell, x.InTown, x.SoldierInTown, x.Town, x.Boomtown, towersLeft }.Concat(x.Soldiers).Concat(x.Sent).Concat(x.Posts).Concat(x.Deaths).Concat(x.Gold).Concat(x.Wood).Concat(x.People).Concat(x.Items).Concat(x.HeroLevels).Concat(x.Levels).Concat(x.Towers));
        }

        static string Play(string set, string a, string b, MapLayout map, int seed)
        {
            var d = TestWorld.LoadDefs();
            if (set.Length > 0) BalanceHarness.Override(d, set);
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(map, seed), Seed = seed, TeamSize = 5, Weather = d.maps.weather.Find(w => w.map == map.ToString())?.weather }, d);
            var s = m.State;
            int chair = seed % 2; // the first level's
            var bots = new[] { new BotController(1, seed) { Level = chair == 1 ? a : b }, new BotController(0, seed + 7919) { Level = chair == 0 ? a : b } };
            var sides = new[] { new Side(), new Side() };
            int Towers(int p) { return s.Buildings.Count(x => x.Owner == p && x.Hp > 0 && LaneTower(d, x)); }
            int[] atStart = { Towers(0), Towers(1) };
            var orders = new List<Command>();
            int met = -1;
            while (s.Winner == Winner.None && s.Tick < 30000)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                {
                    foreach (var bot in bots) { orders.Clear(); bot.Think(m, orders); foreach (var c in orders) m.Enqueue(c); }
                    for (int p = 0; p < 2; p++) Watch(s, d, p, sides[p], atStart[p]);
                    if (met < 0 && s.Units.Exists(u => u.Owner == 0 && !u.IsHero && s.Units.Exists(v => v.Owner == 1 && !v.IsHero && Geo.DistSq(u.Pos, v.Pos) < 25L * Geo.Tile * Geo.Tile))) met = s.Tick;
                }
                m.Tick();
            }
            string won = s.Winner == Winner.Player0 ? (chair == 0 ? "a" : "b") : s.Winner == Winner.Player1 ? (chair == 1 ? "a" : "b") : "-";
            return string.Join("\t", set, a, b, map, seed, chair, won, s.Tick, s.Lane.Sundown ? 1 : 0, met, Line(s, d, chair, sides[chair], Towers(chair)), Line(s, d, 1 - chair, sides[1 - chair], Towers(1 - chair)));
        }

        [Test, Explicit("long: bot matches, see the class")]
        public void LevelsAgainstEachOther()
        {
            int seeds = int.Parse(Env("BAL_SEEDS", "4")), from = int.Parse(Env("BAL_FROM", "1"));
            var jobs = new List<Func<string>>();
            foreach (var set in Env("BAL_SET", "").Split('|'))
                foreach (var pair in Env("BAL_PAIRS", "easy:newplayer,normal:newplayer,hard:normal").Split(','))
                    foreach (var map in Env("BAL_LAYOUT", "Badlands").Split(','))
                        for (int k = from; k < from + seeds; k++)
                        {
                            string levels = pair, change = set; int seed = k;
                            var on = (MapLayout)Enum.Parse(typeof(MapLayout), map);
                            jobs.Add(() => Play(change, levels.Split(':')[0], levels.Split(':')[1], on, seed));
                        }
            var lines = new string[jobs.Count];
            Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = int.Parse(Env("BAL_THREADS", "2")) }, i => lines[i] = jobs[i]());
            string text = "set\ta\tb\tmap\tseed\tchair\twon\tticks\tsundown\tmet\t" + Heads("a") + "\t" + Heads("b") + "\n" + string.Join("\n", lines) + "\n";
            string file = Env("BAL_OUT", null);
            if (file != null) File.AppendAllText(file, text); else TestContext.Out.WriteLine(text);
        }
    }
}
