using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Throw-away check of lane/trial-night: pace and fairness, one line of JSON a match. Not for merging.</summary>
    public class CheckPaceBatch
    {
        static string Env(string name, string fallback) { var v = Environment.GetEnvironmentVariable(name); return string.IsNullOrEmpty(v) ? fallback : v; }
        static int Int(string name, int fallback) { return int.Parse(Env(name, fallback.ToString())); }

        [Test, Explicit("long: in the cloud")] public void PlaysTheBatch()
        {
            int from = Int("BAL_FROM", 1), errors = 0;
            var gate = new object();
            Parallel.For(0, Int("BAL_SEEDS", 4), new ParallelOptions { MaxDegreeOfParallelism = Int("BAL_THREADS", 4) }, i =>
            {
                string line;
                try { line = Play(from + i); }
                catch (Exception e) { line = "ERROR seed " + (from + i) + " " + e.ToString().Replace("\n", " | "); System.Threading.Interlocked.Increment(ref errors); }
                lock (gate) { TestContext.Progress.WriteLine(line); File.AppendAllText(Env("BAL_OUT", "Tools/soak-out/check.md"), line + "\n"); }
            });
            Assert.AreEqual(0, errors, "matches threw");
        }

        // Who gets past the middle in the opening, and how: steps of its own, wind, or one big jump. 8 seeds on each map.
        [Test, Explicit("a minute")] public void TheOpening()
        {
            var out_ = new List<string>();
            foreach (var map in SoakHarness.Defs().maps.offered)
                for (int seed = 1; seed <= Int("BAL_SEEDS", 8); seed++)
                {
                    var defs = SoakHarness.Defs();
                    var layout = (MapLayout)Enum.Parse(typeof(MapLayout), map);
                    var ids = defs.races.races;
                    var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Weather = MapCatalog.Weather(defs, layout), Seed = seed, TeamSize = 5, Races = new[] { ids[seed % 6].id, ids[(seed + 1 + seed / 6) % 6].id } }, defs);
                    var s = m.State; var d = m.Defs;
                    var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
                    var buffer = new List<Command>();
                    var was = new Dictionary<int, Vec2i>(); var worst = new Dictionary<int, int[]>(); var told = new HashSet<int>();
                    int open = d.houseRules.stream.pace.openingTicks, windy = 0;
                    Func<Unit, int> past = u => (int)(Geo.ISqrt(Geo.DistSq(u.Pos, Defence.HallCentre(s, d, u.Owner))) - Geo.ISqrt(Geo.DistSq(u.Pos, Defence.HallCentre(s, d, 1 - u.Owner))));
                    while (s.Tick < open)
                    {
                        if (s.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                        m.Tick();
                        bool wind = WeatherSystem.WindX(s) != 0 || WeatherSystem.WindY(s) != 0;
                        if (wind) windy++;
                        foreach (var u in s.Units)
                        {
                            if (!u.IsHero || u.Hp <= 0 || u.Owner > 1) { continue; }
                            int now = past(u);
                            if (!worst.TryGetValue(u.HeroIndex, out var w)) worst[u.HeroIndex] = w = new[] { -99999, 0, 0, 0, 0 }; // farthest, tick, gained while past the middle by jumps, with wind, else
                            if (now > w[0]) { w[0] = now; w[1] = s.Tick; }
                            if (now > 0 && was.TryGetValue(u.Id, out var from))
                            {
                                var here = u.Pos; int by = (int)Geo.ISqrt(Geo.DistSq(from, here)); u.Pos = from; int before = past(u); u.Pos = here;
                                int gain = now - Math.Max(0, before);
                                if (gain > 0) w[by > 600 ? 2 : wind ? 3 : 4] += gain;
                                if (by > 600 && gain > 300) out_.Add("JUMP " + map + " seed " + seed + " tick " + s.Tick + " " + d.heroes[s.Heroes[u.HeroIndex].Def].id + " seat " + u.Owner + " by " + by + " to " + now + " past, stunned " + u.StunTicks + ", casts near: " + string.Join(" ", s.Heroes.Where(h => h.Owner != u.Owner && HeroSystem.HeroUnit(s, h) is Unit e && Geo.DistSq(e.Pos, here) < 144000000L).Select(h => d.heroes[h.Def].id + "(" + TeamSystem.Of(s, h)?.AbilityCooldown + ")")));
                            }
                            was[u.Id] = u.Pos;
                        }
                    }
                    foreach (var w in worst.Where(x => x.Value[0] > 1000)) out_.Add("PAST " + map + " seed " + seed + " " + d.heroes[s.Heroes[w.Key].Def].id + " seat " + s.Heroes[w.Key].Owner + " farthest " + w.Value[0] + " at " + w.Value[1] + "; gained past the middle by jumps " + w.Value[2] + ", in wind " + w.Value[3] + ", else " + w.Value[4] + "; windy ticks " + windy);
                    out_.Add("DONE " + map + " " + seed);
                }
            File.WriteAllLines(Env("BAL_OUT", "Tools/soak-out/opening.md"), out_);
        }

        static string Js(IEnumerable<int> xs) { return "[" + string.Join(",", xs) + "]"; }
        static string Jj(IEnumerable<int[]> xs) { return "[" + string.Join(",", xs.Select(x => Js(x))) + "]"; }

        // The same seeds, maps and pairs as PaceBatch: 150 seeds meet every map with every ordered pair of two different peoples.
        static string Play(int seed)
        {
            var defs = SoakHarness.Defs();
            if (Env("BAL_SET", "") != "") BalanceHarness.Override(defs, Env("BAL_SET", ""));
            var maps = defs.maps.offered; var ids = defs.races.races;
            int k = seed % (maps.Count * 30), pair = (k / maps.Count + k % maps.Count * 6) % 30, a = pair / 5;
            var races = new[] { ids[a].id, ids[(a + 1 + pair % 5) % 6].id };
            string map = Env("BAL_LAYOUT", maps[k % maps.Count]);
            var levels = new[] { Env("BAL_P0", "normal"), Env("BAL_P1", "normal") };
            if (Int("BAL_SWAP", 0) != 0 && (seed / 150 + seed) % 2 == 1) Array.Reverse(levels);
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), map);
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Weather = MapCatalog.Weather(defs, layout), Seed = seed, TeamSize = 5, Races = races }, defs);
            var s = m.State;
            var bots = new[] { new BotController(1, seed) { Level = levels[1] }, new BotController(0, seed + 7919) { Level = levels[0] } };
            var see = new Eyes(s, m.Defs);
            var buffer = new List<Command>();
            while (s.Winner == Winner.None && s.Tick < 40000)
            {
                if (s.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) { if (c is SendAll sa) see.sends.Add(new[] { c.Player, s.Tick, sa.Lane }); m.Enqueue(c); } }
                m.Tick();
                see.Look();
            }
            return "CHECK {\"seed\":" + seed + ",\"map\":\"" + map + "\",\"races\":[\"" + races[0] + "\",\"" + races[1] + "\"],\"levels\":[\"" + levels[0] + "\",\"" + levels[1] + "\"],\"ticks\":" + s.Tick
                + ",\"winner\":" + (s.Winner == Winner.Player0 ? 0 : s.Winner == Winner.Player1 ? 1 : -1) + ",\"sundown\":" + (s.Lane.Sundown ? 1 : 0) + see.Line() + "}";
        }

        sealed class Stand { public int Player, Building, Tier, Lane, Start, Last, Sum, Most, Foes, N, HpStart, HpLow, HpEnd, Shielded, Ours; }

        sealed class Eyes
        {
            readonly MatchState s; readonly GameDefs d;
            public readonly List<int[]> sends = new List<int[]>();
            readonly int[] style = new int[2], town = new int[2], boom = new int[2];
            readonly Dictionary<int, int[]> hp = new Dictionary<int, int[]>(); // id: hp, first hit of this attack, last hit, owner, tier, last at nine tenths, lane
            readonly List<int[]> fell = new List<int[]>();       // owner, tier, tick, ticks since the first hit of the last attack, ticks since nine tenths, lane
            readonly List<int[]> hallHits = new List<int[]>();   // owner, first hit, last hit, lowest percent: one row for each attack with a minute's quiet between
            readonly List<int[]> zone = new List<int[]>();       // owner, from, to, most enemy soldiers in town: ten quiet seconds part two of them
            readonly Dictionary<long, Stand> now = new Dictionary<long, Stand>();
            readonly List<Stand> stands = new List<Stand>();
            readonly List<string> minutes = new List<string>();
            // Opening: farthest past the middle (milli-tiles nearer the enemy's hall) of heroes and soldiers, and the biggest jump of a hero in one tick.
            readonly int[] past = new int[2], pastAt = new int[2], pastWho = { -1, -1 };
            int jump, jumpAt, jumpWho = -1, jumpDist;
            readonly Dictionary<int, Vec2i> was = new Dictionary<int, Vec2i>();

            public Eyes(MatchState s, GameDefs d) { this.s = s; this.d = d; }

            int Towers(int p) { return s.Buildings.Count(b => b.Owner == p && b.Hp > 0 && (d.buildings[b.Def].laneTier == 1 || d.buildings[b.Def].laneTier == 2)); }
            int Hall(int p) { foreach (var b in s.Buildings) if (b.Owner == p && d.buildings[b.Def].laneTier >= 3) return Pc(b); return 0; }
            int Pc(Building b) { return b.Hp <= 0 ? 0 : Math.Max(1, (int)(100L * b.Hp / TownTech.MaxHp(s, d, b))); }
            int Worth(int p) { int w = 0; foreach (var h in s.Heroes) if (h.Owner == p) { foreach (var it in h.Items) w += d.shop.items[it].price; w += 100 * KillCredit.Kills(s, h); } return w; }

            public void Look()
            {
                int t = s.Tick;
                foreach (var b in s.Buildings)
                {
                    int tier = d.buildings[b.Def].laneTier;
                    if (tier == 0) continue;
                    if (!hp.TryGetValue(b.Id, out var h)) hp[b.Id] = h = new[] { b.Hp, t, -1000, b.Owner, tier, t, b.Lane };
                    if (b.Hp < h[0])
                    {
                        if (t - h[2] > 100) h[1] = t;
                        if (tier >= 3)
                        {
                            var row = hallHits.LastOrDefault(x => x[0] == b.Owner);
                            if (row == null || t - row[2] > 600) hallHits.Add(row = new[] { b.Owner, t, t, 100 });
                            row[2] = t; row[3] = Math.Min(row[3], Pc(b));
                        }
                        h[2] = t;
                    }
                    if (b.Hp * 10L >= TownTech.MaxHp(s, d, b) * 9L) h[5] = t;
                    h[0] = b.Hp;
                }
                foreach (int id in hp.Keys.ToList())
                    if (!s.Buildings.Exists(b => b.Id == id && b.Hp > 0)) { var h = hp[id]; fell.Add(new[] { h[3], h[4], t, t - h[1], t - h[5], h[6] }); hp.Remove(id); Close(id); }
                for (int p = 0; p < 2; p++)
                {
                    if (style[p] == 0 && BuildBoard.BuildOf(s, p) >= 0) style[p] = t;
                    if (town[p] == 0 && TownTech.HallTier(s, p) >= 2) town[p] = t;
                    if (boom[p] == 0 && TownTech.HallTier(s, p) >= 3) boom[p] = t;
                }
                if (t < d.houseRules.stream.pace.openingTicks) Opening(t);
                if (t % 10 == 0) Second(t);
                if (t % 600 == 0)
                    minutes.Add(Js(Enumerable.Range(0, 2).SelectMany(p => new[] { Towers(p), Hall(p), Worth(p), s.Units.Count(u => u.Owner == p && !u.IsHero && u.Hp > 0), s.Players[p].Gold / 1000, s.Players[p].Wood / 1000, s.Heroes.Where(h => h.Owner == p).Sum(h => h.Level), s.Players[p].Population })));
            }

            void Opening(int t)
            {
                foreach (var u in s.Units)
                {
                    if (u.Owner > 1 || u.Owner < 0 || u.Hp <= 0) continue;
                    int nearer = (int)(Geo.ISqrt(Geo.DistSq(u.Pos, Defence.HallCentre(s, d, u.Owner))) - Geo.ISqrt(Geo.DistSq(u.Pos, Defence.HallCentre(s, d, 1 - u.Owner))));
                    int kind = u.IsHero ? 0 : 1;
                    if (nearer > past[kind]) { past[kind] = nearer; pastAt[kind] = t; pastWho[kind] = u.IsHero ? s.Heroes[u.HeroIndex].Def : u.Def; }
                    if (!u.IsHero) continue;
                    if (was.TryGetValue(u.Id, out var from)) { int by = (int)Geo.ISqrt(Geo.DistSq(from, u.Pos)); if (by > jump && by < 20 * Geo.Tile) { jump = by; jumpAt = t; jumpWho = s.Heroes[u.HeroIndex].Def; jumpDist = nearer; } }
                    was[u.Id] = u.Pos;
                }
            }

            void Second(int t)
            {
                foreach (var b in s.Buildings)
                {
                    int tier = d.buildings[b.Def].laneTier;
                    if (tier == 0 || b.Hp <= 0 || b.Owner < 0 || b.Owner > 1) continue;
                    var at = Geo.TileCenter(b.Origin);
                    long reach = 12L * Geo.Tile * 12L * Geo.Tile;
                    int them = 0, ours = 0, heroes = 0;
                    foreach (var u in s.Units)
                        if (u.Hp > 0 && u.Owner >= 0 && u.Owner < 2 && Geo.DistSq(u.Pos, at) <= reach) { if (u.IsHero) { if (u.Owner == b.Owner) heroes++; } else if (u.Owner == b.Owner) ours++; else them++; }
                    long key = b.Id;
                    now.TryGetValue(key, out var x);
                    if (them >= 10)
                    {
                        if (x == null) { now[key] = x = new Stand { Player = 1 - b.Owner, Building = b.Id, Tier = tier, Lane = b.Lane, Start = t, HpStart = Pc(b), HpLow = 100 }; }
                        x.Last = t; x.Sum += them; x.Most = Math.Max(x.Most, them); x.Foes += ours; x.Ours += heroes; x.N++;
                        x.HpLow = Math.Min(x.HpLow, Pc(b)); x.HpEnd = Pc(b);
                        if (LaneShield.Shielded(s, d, b)) x.Shielded++;
                    }
                    else if (x != null && t - x.Last > 50) End(key, 0);
                }
                for (int p = 0; p < 2; p++)
                {
                    int foes = 0, home = 0, away = 0;
                    foreach (var u in s.Units)
                    {
                        if (u.Hp <= 0 || u.IsHero || u.Owner < 0 || u.Owner > 1) continue;
                        bool inside = Defence.InZone(s, d, p, u.Pos);
                        if (u.Owner == p) { if (inside) home++; else away++; } else if (inside) foes++;
                    }
                    if (foes == 0) continue;
                    var row = zone.LastOrDefault(z => z[0] == p);
                    if (row == null || t - row[2] > 100) zone.Add(row = new[] { p, t, t, 0, 0, 0, 0 });
                    row[2] = t;
                    if (foes > row[3]) { row[3] = foes; row[4] = home; row[5] = away; row[6] = s.Players[p].Gold / 1000; }
                }
            }

            void End(long key, int down)
            {
                var x = now[key]; now.Remove(key);
                if (down == 1) x.HpEnd = 0;
                if (x.Last - x.Start >= 300) stands.Add(x);
            }

            void Close(int building) { if (now.ContainsKey(building)) End(building, 1); }

            static string Name(List<BoardOption> pair, int i) { return i < 0 ? "-" : pair[i].id; }

            public string Line()
            {
                foreach (long key in now.Keys.ToList()) End(key, 0);
                var picks = Enumerable.Range(0, 2).Select(p =>
                {
                    int i = BuildBoard.BuildOf(s, p);
                    if (i < 0) return "\"-/-/-\"";
                    var b = BuildBoard.Rules(d).builds[i];
                    return "\"" + b.id + "/" + Name(b.town, BuildBoard.BranchOf(s, p, 0)) + "/" + Name(b.boomtown, BuildBoard.BranchOf(s, p, 1)) + "\"";
                });
                string who = pastWho[0] < 0 ? "-" : d.heroes[pastWho[0]].id, jumper = jumpWho < 0 ? "-" : d.heroes[jumpWho].id, soldier = pastWho[1] < 0 ? "-" : d.units[pastWho[1]].id;
                return ",\"picks\":[" + string.Join(",", picks) + "],\"style\":" + Js(style) + ",\"town\":" + Js(town) + ",\"boom\":" + Js(boom) + ",\"left\":" + Js(new[] { Towers(0), Towers(1), Hall(0), Hall(1) })
                    + ",\"fell\":" + Jj(fell) + ",\"hall\":" + Jj(hallHits) + ",\"zone\":" + Jj(zone) + ",\"sends\":" + Jj(sends)
                    + ",\"stands\":" + Jj(stands.Select(x => new[] { x.Player, x.Tier, x.Lane, x.Start, x.Last, x.Sum / x.N, x.Most, x.Foes / x.N, x.HpStart, x.HpLow, x.HpEnd, x.Shielded, x.Ours * 10 / x.N }))
                    + ",\"past\":" + Js(past) + ",\"pastAt\":" + Js(pastAt) + ",\"pastWho\":[\"" + who + "\",\"" + soldier + "\"],\"jump\":" + Js(new[] { jump, jumpAt, jumpDist }) + ",\"jumper\":\"" + jumper + "\""
                    + ",\"minutes\":[" + string.Join(",", minutes) + "]";
            }
        }
    }
}
