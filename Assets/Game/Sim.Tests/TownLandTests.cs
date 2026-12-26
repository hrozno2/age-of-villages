using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The core game (owner, 24 Dec: "city limits are in some parts still not reaching the edge of the wall"): everything
    /// inside the Town Wall is the town's building land, and nothing outside it. Measured on every offered map, for both
    /// towns, at every hall tier, without a wall and with each of its levels.
    /// </summary>
    public class TownLandTests
    {
        static Match New(MapLayout layout)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, 7), Seed = 7, TeamSize = 1, HouseRules = "stream" }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) p.Wood = p.Stone = p.Gold = p.Food = 90000000;
            return m;
        }

        // The tiles a walk from the hall reaches without crossing the wall's line, worked out here and not by the rule.
        static bool[] Inside(Match m, int player)
        {
            var map = m.State.Map;
            var seen = new bool[map.Width * map.Height];
            var line = new HashSet<TilePos>(BotWalls.TownWallOutline(m.State, m.Defs, player, TownGrowth.Tiers(m.State, m.Defs)).Select(kv => kv.Key));
            var open = new Queue<TilePos>();
            open.Enqueue(map.TownHalls[player]);
            while (open.Count > 0)
            {
                var t = open.Dequeue();
                if (!map.InBounds(t.X, t.Y) || seen[t.Y * map.Width + t.X] || line.Contains(t)) continue;
                seen[t.Y * map.Width + t.X] = true;
                for (int k = 0; k < 4; k++) open.Enqueue(new TilePos(t.X + new[] { 1, -1, 0, 0 }[k], t.Y + new[] { 0, 0, 1, -1 }[k]));
            }
            return seen;
        }

        static bool Buildable(MatchState s, TilePos t)
        {
            var on = s.Map.At(t.X, t.Y);
            return s.Occupancy.BuildingAt(t) == 0 && on != Terrain.Forest && !TerrainRules.Unbuildable(on);
        }

        // The five maps of defs.json maps.offered.
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void EverythingInsideTheWallIsTheTownsLandAndNothingOutsideIt(MapLayout layout)
        {
            int missing = 0, outside = 0, refused = 0;
            for (int player = 0; player < 2; player++)
                for (int tier = 1; tier <= 3; tier++)
                    for (int level = 0; level <= 3; level++)
                    {
                        var m = New(layout);
                        var s = m.State;
                        s.Tech.Players[player].HallTier = tier;
                        if (level > 0) FortSystem.RaiseAll(s, m.Defs, player, level);
                        var inside = Inside(m, player);
                        Assert.Less(inside.Count(x => x), 1500, "the line is closed");
                        int tower = TestWorld.Def(m, "watchtower"), no = 0, over = 0, denied = 0, land = 0;
                        var why = new Dictionary<PlacementResult, int>();
                        for (int i = 0; i < inside.Length; i++)
                        {
                            var t = new TilePos(i % s.Map.Width, i / s.Map.Width);
                            bool zone = Placement.InZone(s, m.Defs, player, t);
                            if (zone) land++;
                            if (zone != Defence.InZone(s, m.Defs, player, Geo.TileCenter(t))) Assert.Fail("tile " + t.X + "," + t.Y + ": what may be built on is also home ground, and defended");
                            if (zone && !inside[i]) over++;
                            if (!inside[i]) continue;
                            if (!zone && level > 0) no++;
                            if (!zone || !Buildable(s, t)) continue;
                            var r = Placement.Validate(s, m.Defs, player, tower, t);
                            if (r == PlacementResult.Ok || r == PlacementResult.RockKept) continue; // the rock is the Quarry's
                            denied++;
                            why.TryGetValue(r, out int n);
                            why[r] = n + 1;
                        }
                        missing += no; outside += over; refused += denied;
                        TestContext.WriteLine(layout + " side " + player + " hall " + tier + " wall " + level + ": inside " + inside.Count(x => x) + ", land " + land
                            + ", inside but not land " + no + ", land outside " + over + ", refused " + denied + " " + string.Join(" ", why.Select(kv => kv.Key + "=" + kv.Value)));
                    }
            TestContext.WriteLine("TOTAL " + layout + ": inside but not land " + missing + ", land outside " + outside + ", refused " + refused);
            Assert.AreEqual(0, missing, "inside the wall but not the town's land");
            Assert.AreEqual(0, outside, "the town's land outside the wall");
            Assert.AreEqual(0, refused, "open tiles of the town's land where a tower is refused");
        }

        static bool[] Land(Match m, int player)
        {
            var map = m.State.Map;
            return Enumerable.Range(0, map.Width * map.Height).Select(i => Placement.InZone(m.State, m.Defs, player, new TilePos(i % map.Width, i / map.Width))).ToArray();
        }

        // (Owner: "outposts near the city wall sometimes interfere in zoning and placing buildings".)
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void AnOutpostByTheWallTakesNoneOfTheTownsLand(MapLayout layout)
        {
            for (int player = 0; player < 2; player++)
                for (int level = 0; level <= 1; level++)
                {
                    var m = New(layout);
                    var s = m.State;
                    var map = s.Map;
                    if (level > 0) FortSystem.RaiseAll(s, m.Defs, player, level);
                    var inside = Inside(m, player);
                    int tower = TestWorld.Def(m, "watchtower"), outpost = FortSystem.OutpostDef(m.Defs), wood = TestWorld.Def(m, "lumbercamp"), mine = TestWorld.Def(m, "mine");
                    // Nobody's outpost or camp goes inside the line: not the town's own outpost, nor anything of the other town's.
                    for (int i = 0; i < inside.Length; i++)
                    {
                        if (!inside[i]) continue;
                        var t = new TilePos(i % map.Width, i / map.Width);
                        Assert.AreNotEqual(PlacementResult.Ok, Placement.Validate(s, m.Defs, player, outpost, t), "own outpost at " + t.X + "," + t.Y);
                        foreach (int def in new[] { outpost, wood, mine })
                            Assert.AreNotEqual(PlacementResult.Ok, Placement.Validate(s, m.Defs, 1 - player, def, t), "the other town's " + m.Defs.buildings[def].id + " at " + t.X + "," + t.Y);
                    }
                    // One of each town's beside the line, outside it: the town's tiles and what may stand on them stay the same.
                    var land = Land(m, player);
                    var before = inside.Select((x, i) => x ? Placement.Validate(s, m.Defs, player, tower, new TilePos(i % map.Width, i / map.Width)) : PlacementResult.Ok).ToArray();
                    var line = new HashSet<TilePos>(BotWalls.TownWallOutline(s, m.Defs, player).Select(kv => kv.Key));
                    var free = line.SelectMany(t => new[] { new TilePos(t.X + 1, t.Y), new TilePos(t.X - 1, t.Y), new TilePos(t.X, t.Y + 1), new TilePos(t.X, t.Y - 1) })
                        .Where(t => map.InBounds(t.X, t.Y) && !line.Contains(t) && !inside[t.Y * map.Width + t.X] && Buildable(s, t)).Distinct().ToList();
                    for (int owner = 0; owner < 2; owner++)
                    {
                        var b = new Building { Id = s.NextEntityId++, Owner = owner, Def = outpost, Origin = free[free.Count / 3 * (owner + 1)], Hp = 700, Complete = true };
                        s.Buildings.Add(b);
                        s.Occupancy.Set(b, m.Defs.buildings[outpost]);
                    }
                    CollectionAssert.AreEqual(land, Land(m, player), "the town's land");
                    var after = inside.Select((x, i) => x ? Placement.Validate(s, m.Defs, player, tower, new TilePos(i % map.Width, i / map.Width)) : PlacementResult.Ok).ToArray();
                    CollectionAssert.AreEqual(before, after, "what may be built on it");
                }
        }

        [Test]
        public void TheDrawnBorderIsToldOfEveryChangeOfTheLand()
        {
            // The view draws the border from Placement.InZone and again when TownGrowth.Shape changes.
            var seen = new Dictionary<int, bool[]>();
            for (int tier = 1; tier <= 3; tier++)
                for (int level = 0; level <= 1; level++)
                {
                    var m = New(MapLayout.Badlands);
                    m.State.Tech.Players[0].HallTier = tier;
                    if (level > 0) FortSystem.RaiseAll(m.State, m.Defs, 0, level);
                    int shape = TownGrowth.Shape(m.State, m.Defs, 0);
                    var land = Land(m, 0);
                    if (seen.TryGetValue(shape, out var other)) CollectionAssert.AreEqual(other, land, "the same shape number, the same land");
                    seen[shape] = land;
                }
            Assert.AreEqual(4, seen.Count, "three sizes without a wall, one with it");
        }

        [Test]
        public void ASavedTownKeepsItsLand()
        {
            var live = new MatchSession(MapLayout.Badlands, 5, 1, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            FortSystem.RaiseAll(live.Match.State, live.Match.Defs, 0, 1);
            for (int i = 0; i < 50; i++) live.Step();
            var save = SaveFile.Parse(SaveFile.From(live).Write());
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out var error);
            Assert.IsNotNull(loaded, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, save.LoadReason);
            for (int p = 0; p < 2; p++) CollectionAssert.AreEqual(Land(live.Match, p), Land(loaded.Match, p), "side " + p);
        }

        [Test]
        public void TheBotsBuildOnTheWholeLandInsideTheirWalls()
        {
            var live = new MatchSession(MapLayout.Badlands, 7, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            var s = live.Match.State;
            for (int p = 0; p < 2; p++) FortSystem.RaiseAll(s, live.Match.Defs, p, 1);
            for (int i = 0; i < 3000; i++) live.Step();
            for (int p = 0; p < 2; p++)
            {
                int built = s.Buildings.Count(b => b.Owner == p && b.Complete && !Walls.IsPieceDef(s, b.Def) && live.Match.Defs.buildings[b.Def].laneTier == 0);
                TestContext.WriteLine("side " + p + ": " + built + " buildings in five minutes");
                Assert.Greater(built, 10);
            }
        }

        /// <summary>Its first wood is chopped by minute four. A town with nobody idle then never opened a second camp, and stood at 28 people for the rest of the match.</summary>
        [Test]
        public void AComputerTownOpensANewWoodCampWhenItsFirstIsUsedUp()
        {
            var d = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 14, 5, 0, d, races: new[] { "glacian", "ancient_elf" }, houseRules: "stream",
                weather: MapCatalog.Weather(d, MapLayout.Badlands)) { BotPlaysHuman = true };
            var s = live.Match.State;
            while (s.Tick < 12 * 600) live.Step();
            int fresh = s.Buildings.Count(b => b.Owner == 0 && b.Complete && Gathering.CampResource(d, b.Def) == Resource.Wood && !AgeOfVillages.Sim.Land.Lean(s, d, b));
            Assert.Greater(fresh, 0, "wood camps at a wood that still stands");
            Assert.Greater(s.Players[0].Population, 40);
        }
    }
}
