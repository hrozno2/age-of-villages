using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Fair sides: both halves of a two-seat map are the same, and a rule never prefers one corner of it.
    public class SideFairnessTests
    {
        static Vec2i Turn(MapDef m, Vec2i p) { return new Vec2i(m.Width * Geo.Tile - p.X, m.Height * Geo.Tile - p.Y); }

        // The first thing in which match b is not match a turned half a circle, or null.
        static string Difference(Match a, Match b)
        {
            var s = a.State; var t = b.State; var d = a.Defs;
            var sb = new StringBuilder();
            for (int p = 0; p < 2; p++)
            {
                var x = s.Players[p]; var y = t.Players[p];
                if (x.Food != y.Food || x.Wood != y.Wood || x.Gold != y.Gold) sb.Append($"stock of {p}: {x.Food}/{x.Wood}/{x.Gold} against {y.Food}/{y.Wood}/{y.Gold}\n");
            }
            if (s.Buildings.Count != t.Buildings.Count) sb.Append($"buildings {s.Buildings.Count} against {t.Buildings.Count}\n");
            for (int i = 0; i < Math.Min(s.Buildings.Count, t.Buildings.Count); i++)
            {
                var x = s.Buildings[i]; var y = t.Buildings[i]; var def = d.buildings[x.Def];
                var at = new TilePos(s.Map.Width - y.Origin.X - def.width, s.Map.Height - y.Origin.Y - def.height);
                if (x.Def != y.Def || x.Hp != y.Hp || x.Origin.X != at.X || x.Origin.Y != at.Y)
                    sb.Append($"building {i}: {def.id} of {x.Owner} hp {x.Hp} at {x.Origin.X},{x.Origin.Y} against {d.buildings[y.Def].id} hp {y.Hp} at {at.X},{at.Y}\n");
            }
            if (s.Units.Count != t.Units.Count) sb.Append($"units {s.Units.Count} against {t.Units.Count}\n");
            for (int i = 0; i < Math.Min(s.Units.Count, t.Units.Count); i++)
            {
                var x = s.Units[i]; var y = t.Units[i]; var at = Turn(s.Map, y.Pos);
                // Positions are whole milli-tiles in tiles counted from their low corner: one off the turned point is the same spot.
                if (x.Id != y.Id || x.Hp != y.Hp || Math.Abs(x.Pos.X - at.X) > 1 || Math.Abs(x.Pos.Y - at.Y) > 1)
                    sb.Append($"unit {x.Id} of {x.Owner} {(x.IsHero ? "hero " + d.heroes[s.Heroes[x.HeroIndex].Def].id + " " + s.Heroes[x.HeroIndex].Mode : "creep")} lane {x.Lane} hp {x.Hp} at {x.Pos.X},{x.Pos.Y} against {y.Id} hp {y.Hp} at {at.X},{at.Y}\n");
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        static readonly MapLayout[] TwoSeatLaneMaps = new[] { MapLayout.Badlands }.Concat(BadlandsFamily.Layouts).ToArray();

        static Match Fresh(MapLayout layout, int seed)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 5, Comps = new[] { "revival", "revival" } }, SoakHarness.Defs());
        }

        static TilePos Turn(MapDef m, TilePos p) { return new TilePos(m.Width - 1 - p.X, m.Height - 1 - p.Y); }

        // The walk (in tenths of a tile) from a town's hall ring to every tile, over the terrain's own costs, no buildings.
        static int[] Walk(Match m, TilePos hall)
        {
            var map = m.State.Map; int w = map.Width, n = w * map.Height;
            var cost = Enumerable.Repeat(int.MaxValue, n).ToArray();
            var open = new SortedSet<(int cost, int tile)>();
            for (int y = hall.Y; y < hall.Y + 3; y++) for (int x = hall.X; x < hall.X + 3; x++) { cost[y * w + x] = 0; open.Add((0, y * w + x)); }
            while (open.Count > 0)
            {
                var (c, v) = open.Min; open.Remove((c, v));
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = v % w + dx, y = v / w + dy;
                        if ((dx == 0 && dy == 0) || !map.InBounds(x, y)) continue;
                        if (TerrainRules.IsBlocking(map.At(x, y)) || (dx != 0 && dy != 0 && (TerrainRules.IsBlocking(map.At(x, v / w)) || TerrainRules.IsBlocking(map.At(v % w, y))))) continue;
                        int u = y * w + x, to = c + TerrainRules.EnterCost(m.Defs, map, u, false) * (dx != 0 && dy != 0 ? 14 : 10);
                        if (to >= cost[u]) continue;
                        open.Remove((cost[u], u)); cost[u] = to; open.Add((to, u));
                    }
            }
            return cost;
        }

        [Test]
        public void BothTownsHaveTheSameGroundAndTheSameWays([ValueSource(nameof(TwoSeatLaneMaps))] MapLayout layout, [Values(1, 7, 23)] int seed)
        {
            var m = Fresh(layout, seed); var s = m.State; var map = s.Map; int w = map.Width, n = w * map.Height;
            for (int i = 0; i < n; i++) Assert.AreEqual(map.Tiles[i], map.Tiles[n - 1 - i], "terrain at " + i % w + "," + i / w);
            var walk = new[] { Walk(m, map.TownHalls[0]), Walk(m, map.TownHalls[1]) };
            for (int i = 0; i < n; i++) Assert.AreEqual(walk[0][i], walk[1][n - 1 - i], "the walk to " + i % w + "," + i / w);

            // What each town finds, and how far off: the same list for both.
            string Finds(int p)
            {
                var list = new List<string>();
                int At(TilePos t) { return walk[p][t.Y * w + t.X]; }
                foreach (var c in map.Camps) list.Add((c.Kind == BadlandsFamily.Boss || map.Camps.Any(b => b.Kind == BadlandsFamily.Boss && b.Pos.X == w - 1 - c.Pos.X && b.Pos.Y == w - 1 - c.Pos.Y) ? "the boss or its twin" : "camp " + c.Kind + " " + At(c.Pos)));
                foreach (var r in map.ResourcePoints) list.Add("site " + r.Kind + " " + r.Tier + " " + At(r.Pos));
                foreach (var t in map.LaneTowers)
                {
                    var o = p == 0 ? t.Origin : new TilePos(w - 2 - t.Origin.X, w - 2 - t.Origin.Y);
                    list.Add("tower " + (t.Owner == p ? "own " : "enemy ") + t.Tier + " " + walk[0][o.Y * w + o.X]);
                }
                if (map.Features != null) foreach (var c in map.Features.Crossings) list.Add((c.Bridge ? "bridge " : "ford ") + c.Tiles.Length + " tiles " + c.Tiles.Min(t => walk[p][t]));
                foreach (var l in map.Lanes) list.Add("lane " + At(l.Waypoints[p == 0 ? 0 : l.Waypoints.Length - 1]) + " " + At(l.Waypoints[l.Waypoints.Length / 2]) + "/" + At(l.Waypoints[(l.Waypoints.Length - 1) / 2]));
                return string.Join("\n", list.Select(x => x.StartsWith("lane") ? string.Join(" ", x.Split(' ', '/').OrderBy(y => y, StringComparer.Ordinal)) : x).OrderBy(x => x, StringComparer.Ordinal));
            }
            Assert.AreEqual(Finds(0), Finds(1));
            foreach (var c in map.Camps) if (c.Kind == BadlandsFamily.Boss) Assert.AreEqual(w - 1, c.Pos.X + c.Pos.Y, "the boss stands as far from both halls");
        }

        // A hurt hero runs home with an enemy hero of the same kind behind it. The side that moved second used to get all the
        // shots at a runner and the side that moved first hardly any: twice the kills for seat 1 by minute 8, on every map.
        [Test]
        public void AFleeingHeroIsShotAsOftenByEitherSide()
        {
            var lost = new long[2];
            for (int hunter = 0; hunter < 2; hunter++)
                for (int start = 0; start < 128; start += 8)
                {
                    var m = Fresh(MapLayout.Badlands, 3); var s = m.State; var map = s.Map;
                    s.Tick = start;
                    Unit Hero(int owner) { return s.Units.First(u => u.Id == Teams.At(s, owner, 0).UnitId); }
                    var prey = Hero(1 - hunter); var chaser = Hero(hunter);
                    // The prey on the main street, the chaser three tiles behind it, further from the prey's home.
                    var at = new[] { new Vec2i(70500, 70500), new Vec2i(68500, 68500) };
                    prey.Pos = hunter == 0 ? at[0] : Turn(map, at[0]);
                    chaser.Pos = hunter == 0 ? at[1] : Turn(map, at[1]);
                    int hurt = prey.MaxHp / 5; // low enough to run, topped up so that it keeps running
                    for (int t = 0; t < 60; t++)
                    {
                        prey.Hp = hurt; chaser.Hp = chaser.MaxHp;
                        m.Tick();
                        lost[1 - hunter] += Math.Max(0, hurt - prey.Hp);
                    }
                }
            TestContext.Out.WriteLine("health lost to seat 0 / seat 1: " + lost[0] + " / " + lost[1]);
            Assert.Greater(Math.Min(lost[0], lost[1]), 0);
            Assert.Less(Math.Max(lost[0], lost[1]) * 100, Math.Min(lost[0], lost[1]) * 115, "seat 0 took " + lost[0] + ", seat 1 " + lost[1]);
        }

        [Test]
        public void BothTownsPeopleStartAndWalkAlike([ValueSource(nameof(TwoSeatLaneMaps))] MapLayout layout)
        {
            var m = Fresh(layout, 5); var s = m.State; var d = m.Defs; var map = s.Map;
            int lanes = map.Lanes.Length, w = map.Width;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var a = s.Units.First(u => u.Id == Teams.At(s, 0, slot).UnitId); var b = s.Units.First(u => u.Id == Teams.At(s, 1, slot).UnitId);
                Assert.AreEqual(a.Pos, Turn(map, b.Pos), "hero " + slot + " starts");
                Assert.AreEqual(HeroRoute.ArrivalPoint(s, d, Teams.At(s, 0, slot)), Turn(map, HeroRoute.ArrivalPoint(s, d, Teams.At(s, 1, slot))), "hero " + slot + " arrives");
            }
            void Same(FlowField a, FlowField b, string what)
            {
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var t = new TilePos(x, y); var u = Turn(map, t);
                        Assert.AreEqual(a.Cost(t), b.Cost(u), what + ": cost at " + x + "," + y);
                        Assert.AreEqual(a.Next(t), Turn(map, b.Next(u)), what + ": the step from " + x + "," + y);
                    }
            }
            Same(FlowField.Get(s, d, 0, Targets.EnemyTown(s)), FlowField.Get(s, d, 1, Targets.EnemyTown(s)), "to the enemy");
            for (int l = 0; l < lanes; l++) Same(FlowField.GetLane(s, d, 0, l), FlowField.GetLane(s, d, 1, lanes - 1 - l), "lane " + l);
            foreach (var to in new[] { new TilePos(40, 61), new TilePos(63, 64), new TilePos(90, 30) })
                Same(FlowField.GetPoint(s, d, 0, to), FlowField.GetPoint(s, d, 1, Turn(map, to)), "to " + to.X + "," + to.Y);
        }

        [Test]
        public void AMatchOnTheTurnedMapIsTheSameMatchTurnedRound([ValueSource(nameof(TwoSeatLaneMaps))] MapLayout layout)
        {
            int parted = FirstDifference(layout, 11, 200, out var how);
            Assert.AreEqual(-1, parted, how);
        }

        // The first tick (up to `ticks`) after which the match and its twin on the turned map differ, or -1.
        static int FirstDifference(MapLayout layout, int seed, int ticks, out string how)
        {
            var ms = Twins(layout, seed, out var bots);
            for (int tick = 0; tick < ticks; tick++)
            {
                Step(ms, bots);
                how = Difference(ms[0], ms[1]);
                if (how != null) { how = layout + " parts at tick " + ms[0].State.Tick + "\n" + how; return tick; }
            }
            how = null;
            return -1;
        }

        static Match[] Twins(MapLayout layout, int seed, out BotController[][] bots)
        {
            var ms = new Match[2]; bots = new BotController[2][];
            for (int k = 0; k < 2; k++)
            {
                var defs = SoakHarness.Defs();
                var map = MapGenerator.Create(layout, seed);
                if (k == 1) map = BalanceHarness.Turned(map, defs);
                ms[k] = new Match(new MatchSetup { Map = map, Seed = seed, TeamSize = 5 }, defs);
                bots[k] = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            }
            return ms;
        }

        static void Step(Match[] ms, BotController[][] bots)
        {
            var buf = new List<Command>();
            for (int k = 0; k < 2; k++)
            {
                if (ms[k].State.Tick % MatchSession.BotThinkInterval == 0) foreach (var bot in bots[k]) { buf.Clear(); bot.Think(ms[k], buf); foreach (var c in buf) ms[k].Enqueue(c); }
                ms[k].Tick();
            }
        }

        /// <summary>Prints when and how a match first parts from the same match on the turned map (FAIR_LAYOUT, FAIR_SEED).</summary>
        [Test, Explicit("a probe")]
        public void WhereAMatchPartsFromItsTurnedTwin()
        {
            var layout = (MapLayout)Enum.Parse(typeof(MapLayout), Environment.GetEnvironmentVariable("FAIR_LAYOUT") ?? "Splitwater");
            int seed = int.Parse(Environment.GetEnvironmentVariable("FAIR_SEED") ?? "1"), shown = 0;
            var ms = Twins(layout, seed, out var bots);
            string last = null;
            for (int tick = 0; tick < 6000 && shown < 6; tick++)
            {
                Step(ms, bots);
                var diff = Difference(ms[0], ms[1]);
                if (diff == null || diff == last) continue;
                if (last == null || shown > 0) { TestContext.Progress.WriteLine("tick " + ms[0].State.Tick + "\n" + string.Join("\n", diff.Split('\n').Take(12))); shown++; }
                last = diff;
            }
            TestContext.Progress.WriteLine(shown == 0 ? "the same to the end" : "");
        }
    }
}
