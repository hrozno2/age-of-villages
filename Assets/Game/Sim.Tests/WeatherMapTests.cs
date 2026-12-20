using System;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Weather maps round: what makes each new or reworked layout its own map, checked on the map itself. (That every
    // family layout is fair, connected and playable is FamilyMapTests and FamilyMatchTests, which run on all eight.)
    public class WeatherMapTests
    {
        static readonly int[] Seeds = { 1, 7, 42, 311 };

        static double Length(LaneDef lane)
        {
            double sum = 0;
            var w = lane.Waypoints;
            for (int i = 0; i + 1 < w.Length; i++) sum += Math.Sqrt(Math.Pow(w[i + 1].X - w[i].X, 2) + Math.Pow(w[i + 1].Y - w[i].Y, 2));
            return sum;
        }

        // Tiles from p to the nearest point of any lane's centre line.
        static double LaneDistance(MapDef m, TilePos p)
        {
            double best = double.MaxValue;
            foreach (var lane in m.Lanes)
                for (int i = 0; i + 1 < lane.Waypoints.Length; i++)
                {
                    double ax = lane.Waypoints[i].X, ay = lane.Waypoints[i].Y, bx = lane.Waypoints[i + 1].X - ax, by = lane.Waypoints[i + 1].Y - ay;
                    double t = Math.Max(0, Math.Min(1, ((p.X - ax) * bx + (p.Y - ay) * by) / (bx * bx + by * by)));
                    double dx = ax + bx * t - p.X, dy = ay + by * t - p.Y;
                    best = Math.Min(best, Math.Sqrt(dx * dx + dy * dy));
                }
            return best;
        }

        static double CentreDistance(TilePos p) { return Math.Sqrt(Math.Pow(p.X - 63.5, 2) + Math.Pow(p.Y - 63.5, 2)); }

        static int Count(MapDef m, Terrain t) { int n = 0; foreach (var k in m.Tiles) if (k == t) n++; return n; }

        static int Camps(MapDef m, string kind) { int n = 0; foreach (var c in m.Camps) if (c.Kind == kind) n++; return n; }

        [Test]
        public void TheNewLayoutsGoAfterTheOldOnesSoSavedNumbersKeepTheirMeaning()
        {
            Assert.AreEqual(0, (int)MapLayout.OneLane);
            Assert.AreEqual(2, (int)MapLayout.Badlands);
            Assert.AreEqual(6, (int)MapLayout.CrownMesa);
            Assert.AreEqual(7, (int)MapLayout.HoarfrostPass);
            Assert.AreEqual(8, (int)MapLayout.ThunderheadStrand);
            Assert.AreEqual(9, (int)MapLayout.WindscourPrairie);
            Assert.AreEqual(10, (int)MapLayout.AshfallCaldera);
            foreach (var l in MapCatalog.Menu)
                if (BadlandsFamily.Owns(l)) Assert.IsNotEmpty(MapCatalog.Info(l).Chips, l + " has its tags");
            Assert.AreEqual(11, MapCatalog.Menu.Length, "every layout is in the picker");
        }

        [Test]
        public void HoarfrostPassHasShortRoadsCloseCampsAndWalledCorners()
        {
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.HoarfrostPass, seed);
                Assert.AreEqual(2, m.Lanes.Length);
                foreach (var lane in m.Lanes) Assert.Less(Length(lane), 145, "a short road (a Badlands trail is 198 tiles)");
                foreach (var c in m.Camps) Assert.LessOrEqual(LaneDistance(m, c.Pos), 20, c.Kind + " camp at " + c.Pos.X + "," + c.Pos.Y + " is near a road");
                Assert.AreEqual(Terrain.Mesa, m.At(4, 123), "the north-west corner is mountain");
                Assert.AreEqual(Terrain.Mesa, m.At(123, 4), "the south-east corner is mountain");
                Assert.AreEqual(Terrain.Water, m.At(63, 63), "the tarn is on the saddle");
                Assert.Greater(Count(m, Terrain.Mesa), 128 * 128 / 6, "the walls take a good part of the map");
            }
        }

        [Test]
        public void ThunderheadStrandIsOpenWithThreeRoadsFarApartAndTheBossOnAnIsland()
        {
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.ThunderheadStrand, seed);
                Assert.AreEqual(3, m.Lanes.Length);
                Assert.AreEqual(0, Count(m, Terrain.Mesa), "no rock to hide behind");
                Assert.Less(Count(m, Terrain.Forest), 128 * 128 * 6 / 100, "hardly a tree");
                Assert.AreEqual(Terrain.Water, m.At(2, 125));
                Assert.AreEqual(Terrain.Water, m.At(125, 2));
                // The outer roads' middles are at least 60 tiles from the main street's.
                Assert.Greater(Math.Abs(m.Lanes[0].Waypoints[1].X - m.Lanes[0].Waypoints[1].Y), 60);
                TilePos boss = default(TilePos);
                foreach (var c in m.Camps) if (c.Kind == "thunderbird") boss = c.Pos;
                bool water = false, ford = false;
                for (int dy = -9; dy <= 9; dy++)
                    for (int dx = -9; dx <= 9; dx++)
                    {
                        if (!m.InBounds(boss.X + dx, boss.Y + dy)) continue;
                        var t = m.At(boss.X + dx, boss.Y + dy);
                        if (t == Terrain.Water) water = true;
                        if (t == Terrain.Ford) ford = true;
                    }
                Assert.IsTrue(water && ford, "the boss stands on an island with shallows to wade");
            }
        }

        [Test]
        public void WindscourPrairieRunsItsRoadsAcrossTheWindAndIsItsOwnMirrorAcrossTheDiagonal()
        {
            var m = BadlandsFamily.Build(MapLayout.WindscourPrairie, 1, -1); // the plain map: none of the seed's small shifts
            Assert.AreEqual(3, m.Lanes.Length);
            // Each road's long middle stretch runs along the main diagonal, so a wind along the other diagonal is a pure
            // crosswind on it for both towns.
            foreach (var lane in m.Lanes)
            {
                var w = lane.Waypoints;
                int a = w.Length == 2 ? 0 : 1;
                Assert.AreEqual(w[a + 1].X - w[a].X, w[a + 1].Y - w[a].Y, "the stretch runs along x = y");
                Assert.Greater(w[a + 1].X - w[a].X, 55);
            }
            // Lanes, rock and camps are the same seen from across the main diagonal: an upwind town does not exist.
            for (int l = 0; l < 3; l++)
                for (int i = 0; i < m.Lanes[l].Waypoints.Length; i++)
                {
                    var p = m.Lanes[l].Waypoints[i]; var q = m.Lanes[2 - l].Waypoints[i];
                    Assert.AreEqual(p.X, q.Y); Assert.AreEqual(p.Y, q.X);
                }
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < y; x++)
                    Assert.AreEqual(m.At(x, y) == Terrain.Mesa, m.At(y, x) == Terrain.Mesa, "bluff at " + x + "," + y);
            foreach (var c in m.Camps)
            {
                bool twin = false;
                foreach (var o in m.Camps) if (o.Pos.X == c.Pos.Y && o.Pos.Y == c.Pos.X && (o.Kind == c.Kind || o.Kind == "thunderbird" || c.Kind == "thunderbird")) twin = true;
                Assert.IsTrue(twin, c.Kind + " camp at " + c.Pos.X + "," + c.Pos.Y + " has a twin across the diagonal");
            }
            Assert.Greater(Count(m, Terrain.Mesa), 100, "the bluff lines stand");
            Assert.AreNotEqual(Terrain.Mesa, m.At(55, 72), "the gap at the middle of each bluff line is open");
        }

        [Test]
        public void AshfallCalderaPutsTheBossInTheBowlAndTheRoadsThroughGates()
        {
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.AshfallCaldera, seed);
                Assert.AreEqual(2, m.Lanes.Length);
                foreach (var lane in m.Lanes) Assert.Less(Length(lane), 140);
                foreach (var c in m.Camps) if (c.Kind == "thunderbird") Assert.Less(CentreDistance(c.Pos), 2, "the boss is in the middle of the bowl");
                // The rim at 33 tiles from the middle is shut but for the four gates and two side doors.
                int open = 0, all = 0;
                for (int k = 0; k < 720; k++)
                {
                    double a = k * Math.PI / 360;
                    int x = (int)Math.Floor(63.5 + 33 * Math.Cos(a) + 0.5), y = (int)Math.Floor(63.5 + 33 * Math.Sin(a) + 0.5);
                    all++;
                    if (!TerrainRules.IsBlocking(m.At(x, y))) open++;
                }
                Assert.Greater(open, 0);
                Assert.Less(open * 100 / all, 22, "the rim is a wall with a few ways through");
                // Both roads cross the bowl.
                foreach (var lane in m.Lanes) Assert.Less(CentreDistance(lane.Waypoints[1]), 30);
            }
        }

        [Test]
        public void BitterFlatsHasItsRichCampsAndCoverInTheMiddleOfARoundPan()
        {
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.BitterFlats, seed);
                int large = 0;
                foreach (var c in m.Camps)
                    if (c.Kind == "large") { large++; Assert.Less(CentreDistance(c.Pos), 30, "a large camp is out on the pan by the ghost town"); }
                Assert.AreEqual(4, large);
                // The pan is round, not the old square: its corners are grass again.
                Assert.AreNotEqual(Terrain.Salt, m.At(22, 100));
                Assert.AreNotEqual(Terrain.Salt, m.At(100, 22));
                Assert.Greater(Count(m, Terrain.Salt), 2500);
                Assert.Greater(Count(m, Terrain.Ruins), 120, "the ghost town gives cover");
                Assert.Greater(Count(m, Terrain.Dune), 200, "the dune belt lies round it");
                // No tree boxes out on the salt: every wood point stands off the pan.
                foreach (var p in m.ResourcePoints) if (p.Kind == Resource.Wood && p.Tier > 0) Assert.Greater(CentreDistance(p.Pos), 43);
                Assert.Greater(m.Arroyo.Length, 0, "the railway still crosses it");
            }
        }

        [Test]
        public void CrownMesaIsTheMapWithTheRichCamps()
        {
            foreach (int seed in Seeds)
            {
                var crown = MapGenerator.Create(MapLayout.CrownMesa, seed);
                Assert.AreEqual(9, Camps(crown, "large"), "eight large camps and the boss's twin");
                Assert.AreEqual(4, Camps(crown, "small"));
                foreach (var l in BadlandsFamily.Layouts)
                    if (l != MapLayout.CrownMesa) Assert.Less(Camps(MapGenerator.Create(l, seed), "large"), 9, l + " has fewer large camps");
            }
        }
    }
}
