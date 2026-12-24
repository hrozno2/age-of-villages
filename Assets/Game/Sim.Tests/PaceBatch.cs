using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// When things happen in a core match: every offered map and every pair of peoples in turn, bots on both seats, one line
    /// of JSON a match, read by Tools/pace-table.py. In the cloud: Tools/cloud-rules.sh BRANCH --filter
    /// "FullyQualifiedName~PaceBatch" --parts 8 --set "BAL_SEEDS=4". BAL_P0, BAL_P1 (the levels), BAL_SWAP, BAL_TICKS and
    /// BAL_SET ("a=1;b=2|a=3": the same seeds with each set; p0=easy in one is that side's level) as in Tools/balance.sh; BAL_LAYOUT for one map only.
    /// </summary>
    public class PaceBatch
    {
        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }
        static int Int(string name, int fallback) { return int.Parse(Env(name, fallback.ToString())); }

        // The sets being compared at the moment, when BAL_SET names none; the first is the pace of the campaign's battles.
        const string Today = "houseRules.stream.pace.everyTicks=0|houseRules.stream.pace.noonStepTicks=1200|houseRules.stream.pace.leadPercent=25|houseRules.stream.pace.noonStepTicks=600;houseRules.stream.pace.leadPercent=20|houseRules.stream.pace.structurePercent=900;houseRules.stream.pace.leadPercent=20|houseRules.stream.pace.allTicks=1200;houseRules.stream.pace.leadPercent=20|houseRules.stream.pace.structurePercent=900;houseRules.stream.pace.noonStepTicks=600;houseRules.stream.pace.leadPercent=30|p1=easy|p0=newplayer;p1=easy";

        [Test, Explicit("long: in the cloud")] public void PlaysTheBatch()
        {
            int from = Int("BAL_FROM", 1), errors = 0;
            foreach (var set in Env("BAL_SET", Today).Split('|'))
            {
                var lines = new string[Int("BAL_SEEDS", 4)];
                Parallel.For(0, lines.Length, new ParallelOptions { MaxDegreeOfParallelism = Int("BAL_THREADS", 4) }, i =>
                {
                    try { lines[i] = Play(from + i, set); }
                    catch (Exception e) { lines[i] = "ERROR seed " + (from + i) + " " + e; System.Threading.Interlocked.Increment(ref errors); }
                });
                foreach (var line in lines) { TestContext.Progress.WriteLine(line); File.AppendAllText(Env("BAL_OUT", "Tools/soak-out/pace.md"), line + "\n"); }
            }
            Assert.AreEqual(0, errors, "matches threw");
        }

        static string Play(int seed, string set)
        {
            var defs = SoakHarness.Defs();
            var parts = set.Split(';').ToLookup(x => x.StartsWith("p0=") || x.StartsWith("p1="));
            string only = string.Join(";", parts[false]);
            if (only.Length > 0) BalanceHarness.Override(defs, only);
            // 150 seeds meet every map with every pair of two different peoples.
            var maps = defs.maps.offered; var ids = defs.races.races;
            int k = seed % (maps.Count * 30), pair = (k / maps.Count + k % maps.Count * 6) % 30, a = pair / 5;
            var races = new[] { ids[a].id, ids[(a + 1 + pair % 5) % 6].id };
            string map = Env("BAL_LAYOUT", maps[k % maps.Count]);
            bool swap = Int("BAL_SWAP", 1) != 0 && seed % 2 == 1;
            var levels = new[] { Env("BAL_P0", "normal"), Env("BAL_P1", "normal") };
            foreach (var x in parts[true]) levels[x[1] - '0'] = x.Substring(3);
            if (swap) Array.Reverse(levels);
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), map);
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Weather = MapCatalog.Weather(defs, layout), Seed = seed, TeamSize = 5, Races = races, HouseRules = Stream.Id }, defs);
            var s = m.State; var d = m.Defs;
            var bots = new[] { new BotController(1, seed) { Level = levels[1] }, new BotController(0, seed + 7919) { Level = levels[0] } };
            var see = new Eyes(s, d);
            var buffer = new List<Command>();
            int end = Int("BAL_TICKS", 40000);
            while (s.Winner == Winner.None && s.Tick < end)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
                see.Look();
            }
            return "PACE {\"seed\":" + seed + ",\"set\":\"" + set + "\",\"map\":\"" + map + "\",\"races\":[\"" + races[0] + "\",\"" + races[1] + "\"],\"levels\":[\"" + levels[0] + "\",\"" + levels[1] + "\"],\"ticks\":" + s.Tick
                + ",\"winner\":" + (s.Winner == Winner.Player0 ? 0 : s.Winner == Winner.Player1 ? 1 : -1) + ",\"sundown\":" + (s.Lane.Sundown ? 1 : 0) + see.Line() + "}";
        }

        // What happened when, taken off the state after every tick. Two numbers in a row: seat 0, seat 1.
        sealed class Eyes
        {
            readonly MatchState s; readonly GameDefs d;
            readonly int[] style = new int[2], town = new int[2], boom = new int[2], topHeroes = new int[2], lastItem = new int[2], lastBought = new int[2], had = new int[2];
            int firstSoldier, firstCrossing;
            // Towers and halls: health last tick, when the present attack began and when it was last hit (an attack ends after ten quiet seconds).
            readonly Dictionary<int, int[]> hp = new Dictionary<int, int[]>();
            readonly List<int[]> fell = new List<int[]>(); // owner, tier, tick, ticks it stood under attack; the hall: ticks since it had nine tenths
            readonly List<string> minutes = new List<string>();
            // The ticks at which a town was asked something: it paid for a building, a level, an upgrade or a hall level, picked on the board, or lost a building.
            readonly List<int>[] asks = { new List<int>(), new List<int>() };
            readonly int[] paid = new int[2];

            public Eyes(MatchState s, GameDefs d) { this.s = s; this.d = d; }

            long Far(Unit u, int town) { return Geo.ISqrt(Geo.DistSq(u.Pos, Geo.TileCenter(s.Map.TownHalls[town]))); }

            // Everything the town has bought or picked, as one number that only grows.
            int Bought(int p)
            {
                int n = BuildBoard.BuildOf(s, p) >= 0 ? 1 : 0;
                for (int step = 0; step < 2; step++) if (BuildBoard.BranchOf(s, p, step) >= 0) n++;
                n += BuildBoard.PerkCount(s, p) + 2 * TownTech.HallTier(s, p);
                foreach (var b in s.Buildings) if (b.Owner == p) n += TownTech.Level(s, b);
                for (int u = 0; u < d.houseRules.stream.upgrades.Count; u++) if (StreamUpgrades.Done(s, p, u)) n++;
                return n;
            }

            public void Look()
            {
                int t = s.Tick;
                if (firstSoldier == 0 && s.Units.Exists(u => !u.IsHero && u.Owner >= 0 && u.Owner < 2)) firstSoldier = t;
                if (firstCrossing == 0)
                    foreach (var u in s.Units)
                        if (u.IsHero && u.Hp > 0 && u.Owner < 2 && Far(u, 1 - u.Owner) + 3 * Geo.Tile < Far(u, u.Owner)) { firstCrossing = t; break; }
                foreach (var b in s.Buildings)
                {
                    if (d.buildings[b.Def].laneTier == 0) continue;
                    if (!hp.TryGetValue(b.Id, out var h)) hp[b.Id] = h = new[] { b.Hp, t, -1000, b.Owner, d.buildings[b.Def].laneTier, t };
                    if (b.Hp < h[0]) { if (t - h[2] > 100) h[1] = t; h[2] = t; }
                    if (b.Hp * 10L >= TownTech.MaxHp(s, d, b) * 9L) h[5] = t;
                    h[0] = b.Hp;
                }
                foreach (int id in hp.Keys.ToList())
                    if (!s.Buildings.Exists(b => b.Id == id && b.Hp > 0)) { var h = hp[id]; fell.Add(new[] { h[3], h[4], t, h[4] >= 3 ? t - h[5] : t - h[1] }); hp.Remove(id); if (h[3] < 2) asks[h[3]].Add(t); }
                for (int p = 0; p < 2; p++)
                {
                    if (style[p] == 0 && BuildBoard.BuildOf(s, p) >= 0) style[p] = t;
                    if (town[p] == 0 && TownTech.HallTier(s, p) >= 2) town[p] = t;
                    if (boom[p] == 0 && TownTech.HallTier(s, p) >= 3) boom[p] = t;
                    if (topHeroes[p] == 0 && s.Heroes.All(h => h.Owner != p || h.Level >= d.rules.heroLevelXp.Count)) topHeroes[p] = t;
                    int items = s.Heroes.Where(h => h.Owner == p).Sum(h => h.Items.Count);
                    if (items != had[p]) { had[p] = items; lastItem[p] = t; }
                    if (t % 10 != 0) continue;
                    int now = Bought(p);
                    if (now != paid[p]) { asks[p].Add(t); lastBought[p] = t; paid[p] = now; }
                }
                if (t % 600 != 0) return;
                minutes.Add("[" + string.Join(",", Enumerable.Range(0, 2).SelectMany(p => new[] {
                    s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0), s.Players[p].Gold / 1000, s.Players[p].Wood / 1000, s.Players[p].Food / 1000, s.Players[p].Population,
                    s.Heroes.Where(h => h.Owner == p).Sum(h => h.Level), had[p], s.Buildings.Count(b => b.Owner == p) })) + "]");
            }

            static string List(IEnumerable<int> xs) { return "[" + string.Join(",", xs) + "]"; }

            public string Line()
            {
                return ",\"soldier\":" + firstSoldier + ",\"crossing\":" + firstCrossing + ",\"style\":" + List(style) + ",\"town\":" + List(town) + ",\"boom\":" + List(boom) + ",\"top\":" + List(topHeroes)
                    + ",\"item\":" + List(lastItem) + ",\"bought\":" + List(lastBought) + ",\"fell\":[" + string.Join(",", fell.Select(f => List(f))) + "],\"asks\":[" + List(asks[0]) + "," + List(asks[1]) + "],\"minutes\":[" + string.Join(",", minutes) + "]";
            }
        }
    }
}
