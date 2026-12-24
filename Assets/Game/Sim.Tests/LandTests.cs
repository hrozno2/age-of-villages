using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Land round: trees are felled one by one and leave building ground; veins and herds run out; a town never runs dry.
    public class LandTests
    {
        static Match Calm(MapLayout layout = MapLayout.Badlands, int seed = 5)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, layout, seed);
            TestWorld.NoHeroes(m);
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            return m;
        }

        static int Home(Match m, Resource kind)
        {
            var points = m.State.Map.ResourcePoints;
            for (int i = 0; i < points.Length; i++) if (points[i].Kind == kind && points[i].Tier == 0) return i;
            return -1;
        }

        // The first valid spot for the camp, searching outwards from the point.
        static Building Camp(Match m, string id, TilePos near, int player = 0)
        {
            int def = TestWorld.Def(m, id);
            for (int r = 0; r < 12; r++)
                for (int y = near.Y - r; y <= near.Y + r; y++)
                    for (int x = near.X - r; x <= near.X + r; x++)
                        if (Placement.Validate(m.State, m.Defs, player, def, new TilePos(x, y)) == PlacementResult.Ok)
                        {
                            var b = TestWorld.CompleteBuilding(m, player, id, x, y);
                            b.Assigned = m.Defs.buildings[def].workers; b.HandSet = true;
                            return b;
                        }
            Assert.Fail("no spot for " + id);
            return null;
        }

        [Test]
        public void OnlyTheBadlandsMapsRunOut()
        {
            Assert.IsTrue(Land.On(Calm().State));
            Assert.IsFalse(Land.On(Calm(MapLayout.ThreeLanes).State));
            Assert.IsFalse(Land.On(Calm(MapLayout.OneLane).State));
        }

        [Test]
        public void TheMapOfTheSetupIsLeftAsMade()
        {
            var m = Calm();
            var fresh = Calm();
            int trees = 0;
            foreach (var t in m.State.Map.Tiles) if (t == Terrain.Forest) trees++;
            Camp(m, "lumbercamp", m.State.Map.ResourcePoints[Home(m, Resource.Wood)].Pos);
            TestWorld.Run(m, 3000);
            int after = 0, other = 0;
            foreach (var t in m.State.Map.Tiles) if (t == Terrain.Forest) after++;
            foreach (var t in fresh.State.Map.Tiles) if (t == Terrain.Forest) other++;
            Assert.Less(after, trees);
            Assert.AreEqual(trees, other);
        }

        [Test]
        public void ALumberCampFellsItsTreesAndTheGroundCanBeBuiltOn()
        {
            var m = Calm();
            var s = m.State;
            var camp = Camp(m, "lumbercamp", s.Map.ResourcePoints[Home(m, Resource.Wood)].Pos);
            TestWorld.Give(m, 0, 0, 0, 0);
            Land.WoodInReach(s, m.Defs, Gathering.Centre(m.Defs, camp), out long before, out long full);
            Assert.GreaterOrEqual(full, before); // the wall's line through these woods is cleared from the start
            int version = s.Occupancy.Version, builtOver = -1;
            TestWorld.Run(m, 4000);
            Land.WoodInReach(s, m.Defs, Gathering.Centre(m.Defs, camp), out long left, out long still);
            Assert.AreEqual(full, still, "what stood there is remembered");
            Assert.Greater(s.Land.Felled, 0);
            Assert.Greater(s.Occupancy.Version, version, "paths see the open ground");
            int carried = 0;
            foreach (var h in s.Gather.Haulers) carried += h.Carry;
            Assert.AreEqual(before - left, s.Players[0].Wood + carried, "every unit of wood came out of a tree");
            var last = PlacementResult.Ok;
            long earned = s.Players[0].Wood;
            TestWorld.Give(m, 0, 0, 1000, 1000);
            foreach (int tile in s.Land.Cut)
            {
                var t = new TilePos(tile % s.Map.Width, tile / s.Map.Width);
                if (!Land.Stump(s, t.X, t.Y) || s.Land.Fallen.Contains(tile) || s.Occupancy.BuildingAt(t) != 0) continue;
                Assert.AreEqual(Terrain.Grass, s.Map.At(t.X, t.Y));
                Assert.AreEqual(0, Land.WoodAt(s, t.X, t.Y));
                if (Placement.Validate(s, m.Defs, 0, TestWorld.Def(m, "watchtower"), t) == PlacementResult.Ok) builtOver = tile;
                else last = Placement.Validate(s, m.Defs, 0, TestWorld.Def(m, "watchtower"), t);
            }
            Assert.GreaterOrEqual(builtOver, 0, "a felled tile takes a building, not " + last);
            TestContext.WriteLine("felled " + s.Land.Felled + " trees, wood " + earned / 1000 + " in 400 s, site left " + left / 1000 + " of " + full / 1000);
        }

        [Test]
        public void CampsStandAnywhereBesideForestButNotOnBareGround()
        {
            var m = Calm();
            var s = m.State;
            int def = TestWorld.Def(m, "lumbercamp"), ok = 0, farFromPoint = 0;
            for (int y = 0; y < s.Map.Height - 1; y++)
                for (int x = 0; x < s.Map.Width - 1; x++)
                {
                    var at = new TilePos(x, y);
                    var r = Placement.Validate(s, m.Defs, 0, def, at);
                    bool trees = Land.AnyTree(s, m.Defs, new Vec2i((x + 1) * Geo.Tile, (y + 1) * Geo.Tile));
                    if (r == PlacementResult.Ok) { Assert.IsTrue(trees); ok++; if (Land.WoodPointOf(s, m.Defs, at, 2, 2) < 0) farFromPoint++; }
                    if (r == PlacementResult.NeedsTrees) Assert.IsFalse(trees);
                }
            TestContext.WriteLine(ok + " spots for a Lumber camp, " + farFromPoint + " in free forest");
            Assert.Greater(farFromPoint, 20);
        }

        [Test]
        public void AVeinShrinksAndASpentHomeSiteStillGivesAQuarter()
        {
            var m = Calm();
            var s = m.State;
            int point = Home(m, Resource.Gold);
            var mine = Camp(m, "mine", s.Map.ResourcePoints[point].Pos);
            Assert.AreEqual(3000 * 1000, s.Land.PointLeft[point]);
            int load = Gathering.Load(s, m.Defs, mine);
            TestWorld.Run(m, 900);
            Assert.Less(s.Land.PointLeft[point], 3000 * 1000);
            Assert.AreEqual(100, Land.YieldPercent(s, m.Defs, mine));
            s.Land.PointLeft[point] = 0;
            Assert.AreEqual(m.Defs.land.homeSpentPercent, Land.YieldPercent(s, m.Defs, mine));
            Assert.AreEqual(load * m.Defs.land.homeSpentPercent / 100, Gathering.Load(s, m.Defs, mine));
            TestWorld.Give(m, 0, 0, 0, 0);
            TestWorld.Run(m, 1200);
            Assert.Greater(s.Players[0].Gold, 0);
            Assert.Greater(mine.Workers, 0, "its people stay");
        }

        [Test]
        public void ASpentSiteOutsideTheTownKeepsItsShareAndAFieldLastsForEver()
        {
            var m = Calm();
            var s = m.State;
            var points = s.Map.ResourcePoints;
            int gold = -1, food = -1;
            for (int i = 0; i < points.Length / 2; i++)
            {
                if (points[i].Tier != 1) continue;
                if (points[i].Kind == Resource.Gold) gold = i;
                if (points[i].Kind == Resource.Food && food < 0) food = i;
            }
            var mine = Camp(m, "mine", points[gold].Pos);
            var farm = Camp(m, "homestead", points[food].Pos);
            Assert.AreEqual(4000 * 1000, s.Land.PointFull[gold]);
            s.Land.PointLeft[gold] = 0; s.Land.PointLeft[food] = 0;
            // The owner's rule: a used-up site outside the town still gives land.spentYieldPercent for good, so its camp is never wasted.
            Assert.IsFalse(Land.Idle(s, m.Defs, mine));
            Assert.AreEqual(m.Defs.land.spentYieldPercent, Land.YieldPercent(s, m.Defs, mine));
            Assert.AreEqual(m.Defs.land.fieldPercent, Land.YieldPercent(s, m.Defs, farm));
            TestWorld.Run(m, 60);
            Assert.Greater(farm.Assigned, 0);
        }

        [Test]
        public void WildFoodNobodyWorksComesBack()
        {
            var m = Calm();
            var s = m.State;
            int food = Home(m, Resource.Food);
            s.Land.PointLeft[food] = 1000 * 1000;
            TestWorld.Run(m, 600);
            Assert.AreEqual((1000 + m.Defs.land.wildFoodPerMinute) * 1000, s.Land.PointLeft[food], 2000);
        }

        [Test]
        public void BothTownsStartWithTheSame()
        {
            foreach (var layout in new[] { MapLayout.Badlands })
                for (int seed = 1; seed <= 4; seed++)
                {
                    var m = Calm(layout, seed);
                    var s = m.State;
                    int n = s.Map.ResourcePoints.Length / 2;
                    for (int i = 0; i < n; i++)
                    {
                        Assert.AreEqual(s.Land.PointFull[i], s.Land.PointFull[i + n]);
                        Assert.AreEqual(s.Land.TreeWood[i], s.Land.TreeWood[i + n], "point " + i + " seed " + seed);
                        if (s.Map.ResourcePoints[i].Kind != Resource.Wood) continue;
                        Land.WoodInReach(s, m.Defs, Geo.TileCenter(s.Map.ResourcePoints[i].Pos), out long a, out _);
                        Land.WoodInReach(s, m.Defs, Geo.TileCenter(s.Map.ResourcePoints[i + n].Pos), out long b, out _);
                        TestContext.WriteLine("seed " + seed + " wood point " + i + " tier " + s.Map.ResourcePoints[i].Tier + ": a tree holds " + s.Land.TreeWood[i] / 1000 + ", " + a / 1000 + " in reach");
                        Assert.AreEqual(a, b);
                    }
                }
        }

        [Test]
        public void FelledTreesSurviveASave()
        {
            var live = new MatchSession(MapLayout.Badlands, 5, 1, 0, TestWorld.LoadDefs(), oldGame: true);
            var m = live.Match;
            var s = m.State;
            Camp(m, "lumbercamp", s.Map.ResourcePoints[Home(m, Resource.Wood)].Pos);
            for (int i = 0; i < 3030; i++) live.Step();
            Assert.Greater(s.Land.Felled, 0);
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), null, out var error);
            Assert.IsNull(error, error);
            var other = loaded.Match;
            Assert.AreEqual(m.Checksum(), other.Checksum());
            for (int i = 0; i < s.Map.Tiles.Length; i++) Assert.AreEqual(s.Map.Tiles[i], other.State.Map.Tiles[i], "tile " + i);
            for (int i = 0; i < 1200; i++) { live.Step(); loaded.Step(); }
            Assert.AreEqual(m.Checksum(), other.Checksum());
        }

        [Test]
        public void TheBuilderCutsAnyTreeAndAWorkedOutTownStillFeedsItself()
        {
            var m = Calm();
            var s = m.State;
            TestWorld.Give(m, 0, 0, 0, 0);
            var wood = s.Map.ResourcePoints[Home(m, Resource.Wood)].Pos;
            int tile = Land.NearestTree(s, m.Defs, 0, Geo.TileCenter(wood), 8, 0, null);
            Assert.AreEqual(HandGather.TreeBase + tile, HandGather.PointAt(s, m.Defs, new TilePos(tile % s.Map.Width, tile / s.Map.Width)));
            m.Enqueue(new GatherByHand { Player = 0, Point = HandGather.TreeBase + tile });
            TestWorld.Run(m, 590);
            Assert.GreaterOrEqual(s.Players[0].Wood, m.Defs.gather.handLoad * 1000);
            Assert.Greater(s.Land.Cut.Count, 0);

            int food = Home(m, Resource.Food);
            s.Land.PointLeft[food] = 0;
            s.Players[0].Food = 0;
            m.Enqueue(new GatherByHand { Player = 0, Point = food });
            TestWorld.Run(m, 900);
            Assert.Greater(s.Players[0].Food, 0);
        }
    }
}
