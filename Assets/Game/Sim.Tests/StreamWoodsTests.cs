using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game: the woods at the wood spots have ragged edges of their own, and cost nobody anything (see Woods).</summary>
    public class StreamWoodsTests
    {
        const int Seeds = 24, N = MapGenerator.BadlandsSize;

        static readonly MapLayout[] Maps = { MapLayout.Badlands, MapLayout.Splitwater, MapLayout.LongwinterHollow, MapLayout.BitterFlats, MapLayout.AshfallCaldera };

        static Match New(MapDef map, int seed, string rules = "stream")
        {
            return new Match(new MatchSetup { Map = map, Seed = seed, TeamSize = 1, HouseRules = rules }, TestWorld.LoadDefs());
        }

        // The generator's map with the core game's woods.
        static MapDef Grown(MapLayout layout, int seed)
        {
            var map = MapGenerator.Create(layout, seed);
            Woods.Grow(map, seed);
            return map;
        }

        // A match clears the trees on the line of the Town Wall, 28 tiles along each side and with cut corners.
        static bool OffTheWall(TilePos t) { return !ByTheWall(t.X, t.Y) && !ByTheWall(N - 1 - t.X, N - 1 - t.Y); }
        static bool ByTheWall(int x, int y) { return Math.Max(x, y) <= 28 && Math.Max(x, y) >= 25; }

        static int Trees(MapDef map) { return map.Tiles.Count(t => t == Terrain.Forest); }

        static List<TilePos> TreesBy(MapDef map, TilePos at, int within)
        {
            var list = new List<TilePos>();
            for (int i = 0; i < map.Tiles.Length; i++)
            {
                int dx = i % N - at.X, dy = i / N - at.Y;
                if (map.Tiles[i] == Terrain.Forest && dx * dx + dy * dy <= within * within) list.Add(new TilePos(i % N, i / N));
            }
            return list;
        }

        [TestCaseSource(nameof(Maps))]
        public void AWoodIsNoRectangleAndDiffersFromMatchToMatch(MapLayout layout)
        {
            var shapes = new HashSet<string>();
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var map = Grown(layout, seed);
                var home = TreesBy(map, new TilePos(20, 7), 10).Where(t => MapGenerator.InZone(t.X, t.Y)).ToList();
                shapes.Add(string.Join(" ", home.Select(t => t.X + "," + t.Y)));
                int box = (home.Max(t => t.X) - home.Min(t => t.X) + 1) * (home.Max(t => t.Y) - home.Min(t => t.Y) + 1);
                Assert.Greater(box, home.Count, "seed " + seed + ": the home wood fills its rectangle");
                foreach (var p in map.ResourcePoints.Where(p => p.Kind == Resource.Wood && p.Tier > 0))
                {
                    int ring = 0;
                    for (int y = p.Pos.Y - 4; y <= p.Pos.Y + 4; y++)
                        for (int x = p.Pos.X - 4; x <= p.Pos.X + 4; x++)
                            if (Math.Max(Math.Abs(x - p.Pos.X), Math.Abs(y - p.Pos.Y)) > 2 && map.At(x, y) == Terrain.Forest) ring++;
                    Assert.Less(ring, 56, "seed " + seed + ": a full square ring round " + p.Pos.X + "," + p.Pos.Y);
                }
            }
            Assert.Greater(shapes.Count, Seeds * 3 / 4, "the seed shapes the home wood");
        }

        [TestCaseSource(nameof(Maps))]
        public void TheWoodsCostNobodyATreeABuildingPlaceOrAPath(MapLayout layout)
        {
            for (int seed = 1; seed <= Seeds; seed++)
            {
                string at = layout + " seed " + seed + ": ";
                var made = MapGenerator.Create(layout, seed);
                var map = Grown(layout, seed);
                var m = New(made, seed);
                Assert.AreEqual(Trees(made), Trees(map), at + "as many trees");
                Assert.IsTrue(MapCheck.Sound(map, out var why), at + why); // mirrored, connected, spots and towers on open ground
                for (int i = 0; i < map.Tiles.Length; i++)
                {
                    int x = i % N, y = i / N;
                    if (map.Tiles[i] != Terrain.Forest || made.Tiles[i] == Terrain.Forest) continue;
                    for (int l = 0; l < map.Lanes.Length; l++) Assert.IsFalse(LaneCorridor.Contains(map, l, x, y, MapGenerator.InZone(x, y) || MapGenerator.InZone(N - 1 - x, N - 1 - y) ? 2 : 4), at + "a tree on trail " + l + " at " + x + "," + y);
                }
                foreach (var p in map.ResourcePoints)
                    for (int y = p.Pos.Y - 2; y <= p.Pos.Y + 2; y++)
                        for (int x = p.Pos.X - 2; x <= p.Pos.X + 2; x++)
                            if (made.At(x, y) != Terrain.Forest) Assert.AreNotEqual(Terrain.Forest, map.At(x, y), at + "a camp's place at " + x + "," + y);
                foreach (var p in map.ResourcePoints.Where(p => p.Kind == Resource.Wood))
                    Assert.AreEqual(TreesBy(made, p.Pos, 7).Count, TreesBy(map, p.Pos, 7).Count, at + "as many trees in a camp's reach at " + p.Pos.X + "," + p.Pos.Y);
                double before = Way(made), after = Way(map);
                Assert.AreEqual(before, after, 1.5, at + "the home wood is as far from the hall");
                Assert.GreaterOrEqual(Places(m, map) * 100, Places(m, made) * 97, at + "places for a building in the town");
            }
        }

        // The mean way from the hall to a tree of the home wood, in tiles.
        static double Way(MapDef map)
        {
            return TreesBy(map, new TilePos(20, 7), 10).Where(t => MapGenerator.InZone(t.X, t.Y)).Average(t => Math.Sqrt((t.X - 13) * (t.X - 13) + (t.Y - 13) * (t.Y - 13)));
        }

        // Where a 2 x 2 building fits on the first town's land, by the trees alone.
        static int Places(Match m, MapDef map)
        {
            int n = 0;
            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 40; x++)
                {
                    bool free = true;
                    for (int k = 0; k < 4 && free; k++) free = Placement.InZone(m.State, m.Defs, 0, new TilePos(x + k % 2, y + k / 2)) && map.At(x + k % 2, y + k / 2) != Terrain.Forest;
                    if (free) n++;
                }
            return n;
        }

        [TestCaseSource(nameof(Maps))]
        public void TheCoreGamePlaysOnThemAndTheOldGameKeepsItsOwn(MapLayout layout)
        {
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var made = MapGenerator.Create(layout, seed);
                var spots = made.ResourcePoints.Where(p => p.Kind == Resource.Wood).Select(p => p.Pos).ToList();
                foreach (var (map, rules) in new[] { (made, ""), (Grown(layout, seed), "stream") })
                {
                    var played = New(made, seed, rules).State.Map;
                    foreach (var p in spots) CollectionAssert.AreEqual(TreesBy(map, p, 6).Where(OffTheWall), TreesBy(played, p, 6).Where(OffTheWall), rules + " seed " + seed + ": the wood at " + p.X + "," + p.Y);
                }
            }
        }

        [Test, Explicit("prints the first town's corner")]
        public void PrintWoods()
        {
            foreach (var layout in Maps)
                for (int seed = 1; seed <= 2; seed++)
                {
                    var made = MapGenerator.Create(layout, seed);
                    var before = FamilyMapTests.Picture(made).Split('\n');
                    var after = FamilyMapTests.Picture(New(made, seed).State.Map).Split('\n');
                    TestContext.Out.WriteLine(layout + " seed " + seed);
                    for (int y = N - 72; y < N; y++) TestContext.Out.WriteLine(before[y].Substring(0, 72) + "   " + after[y].Substring(0, 72));
                }
        }
    }
}
