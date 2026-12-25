using System;
using System.Collections.Generic;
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
            Assert.AreEqual(11, (int)MapLayout.LongwinterHollow);
            Assert.AreEqual(12, (int)MapLayout.HangmossBayou);
            Assert.AreEqual(13, (int)MapLayout.IronhorseCut);
            Assert.AreEqual(14, (int)MapLayout.Wheelhouse);
            // Hazards round: the terrain kinds too (ice and lava after salt).
            Assert.AreEqual(11, (int)Terrain.Salt);
            Assert.AreEqual(12, (int)Terrain.Ice);
            Assert.AreEqual(13, (int)Terrain.Lava);
            foreach (var l in MapCatalog.Menu)
                if (BadlandsFamily.Owns(l)) Assert.IsNotEmpty(MapCatalog.Info(l).Chips, l + " has its tags");
            Assert.AreEqual(15, MapCatalog.Menu.Length, "every layout is in the picker");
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
                Assert.AreEqual(Terrain.Ice, m.At(63, 63), "the tarn is on the saddle, frozen");
                Assert.AreEqual(0, Count(m, Terrain.Water), "all of it is ice");
                Assert.Greater(Count(m, Terrain.Ice), 120);
                Assert.Greater(LaneDistance(m, new TilePos(63, 63)), 8, "the ice lies between the roads, off both");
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

        // ---------------- Hazards round: ice, lava, Longwinter Hollow and Hangmoss Bayou ----------------

        static readonly MapLayout[] HazardLayouts =
        {
            MapLayout.HoarfrostPass, MapLayout.AshfallCaldera, MapLayout.LongwinterHollow, MapLayout.HangmossBayou,
        };

        static readonly MapLayout[] NewLayouts = { MapLayout.LongwinterHollow, MapLayout.HangmossBayou };

        // Every tile within reach tiles of p.
        static IEnumerable<TilePos> Near(MapDef m, TilePos p, int reach)
        {
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                    if (m.InBounds(p.X + dx, p.Y + dy)) yield return new TilePos(p.X + dx, p.Y + dy);
        }

        static TilePos First(MapDef m, Terrain t)
        {
            for (int y = 0; y < m.Height; y++)
                for (int x = 0; x < m.Width; x++)
                    if (m.At(x, y) == t) return new TilePos(x, y);
            throw new InvalidOperationException("no " + t + " on the map");
        }

        // Turns a square of the map into one terrain (test only) and makes the lookups again.
        static void Paint(Match m, int x0, int y0, int size, Terrain t)
        {
            var map = m.State.Map;
            for (int y = y0; y < y0 + size; y++)
                for (int x = x0; x < x0 + size; x++) map.Tiles[y * map.Width + x] = t;
            map.Features.Index(map);
        }

        [TestCaseSource(nameof(HazardLayouts))]
        public void TwoHundredSeedsAreSoundAndEveryRoadIsOpenAndClearOfLava(MapLayout layout)
        {
            int plain = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var m = MapGenerator.Create(layout, seed);
                Assert.IsTrue(MapCheck.Sound(m, out var why), layout + " seed " + seed + ": " + why);
                if (m.Features.Variant < 0) plain++;
                // Each road, walked hall to hall a quarter tile at a time: open ground all the way, and no lava on the
                // road or within a tile of its edge.
                for (int l = 0; l < m.Lanes.Length; l++)
                {
                    var w = m.Lanes[l].Waypoints;
                    Assert.Less(Math.Abs(w[0].X - 13) + Math.Abs(w[0].Y - 13), 12, "lane " + l + " starts at the first hall");
                    Assert.Less(Math.Abs(w[w.Length - 1].X - 114) + Math.Abs(w[w.Length - 1].Y - 114), 12, "lane " + l + " ends at the second hall");
                    for (int i = 0; i + 1 < w.Length; i++)
                    {
                        int steps = 4 * Math.Max(Math.Abs(w[i + 1].X - w[i].X), Math.Abs(w[i + 1].Y - w[i].Y));
                        for (int k = 0; k <= steps; k++)
                        {
                            var p = new TilePos(w[i].X + (w[i + 1].X - w[i].X) * k / steps, w[i].Y + (w[i + 1].Y - w[i].Y) * k / steps);
                            if (TerrainRules.IsBlocking(m.At(p.X, p.Y))) Assert.Fail(layout + " seed " + seed + ": lane " + l + " is shut at " + p.X + "," + p.Y);
                            if (!m.Features.AnyLava) continue;
                            foreach (var q in Near(m, p, 3))
                                if (m.At(q.X, q.Y) == Terrain.Lava) Assert.Fail(layout + " seed " + seed + ": lava by lane " + l + " at " + q.X + "," + q.Y);
                        }
                    }
                }
                var reach = BadlandsFamily.Reach(m.Tiles, new TilePos(15, 13));
                Assert.IsTrue(reach[112 * 128 + 112], layout + " seed " + seed + ": the towns are joined");
                foreach (var c in m.Camps)
                    foreach (var q in Near(m, c.Pos, 2)) Assert.AreNotEqual(Terrain.Lava, m.At(q.X, q.Y), "no camp stands in lava");
                foreach (var t in m.LaneTowers)
                    foreach (var q in Near(m, t.Origin, 2)) Assert.AreNotEqual(Terrain.Lava, m.At(q.X, q.Y), "no tower stands in lava");
            }
            TestContext.Out.WriteLine(layout + ": 200 seeds sound, " + plain + " fell back to the plain map");
            Assert.LessOrEqual(plain, 10, "too many seeds fell back to the plain map");
        }

        [TestCaseSource(nameof(HazardLayouts))]
        public void NoIceOrLavaLiesInATown(MapLayout layout)
        {
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var m = TestWorld.NewMatch(seed, layout, 1);
                var map = m.State.Map;
                for (int y = 0; y < map.Height; y++)
                    for (int x = 0; x < map.Width; x++)
                        if (map.At(x, y) >= Terrain.Ice && (Placement.InZone(m.State, m.Defs, 0, new TilePos(x, y)) || Placement.InZone(m.State, m.Defs, 1, new TilePos(x, y))))
                            Assert.Fail(layout + " seed " + seed + ": " + map.At(x, y) + " in a town at " + x + "," + y);
            }
        }

        [Test]
        public void TheOlderLayoutsHaveNoIceOrLava()
        {
            foreach (var l in new[] { MapLayout.OneLane, MapLayout.ThreeLanes, MapLayout.Badlands, MapLayout.Splitwater, MapLayout.SawtoothGorge,
                MapLayout.BitterFlats, MapLayout.CrownMesa, MapLayout.ThunderheadStrand, MapLayout.WindscourPrairie })
                foreach (int seed in Seeds)
                {
                    var m = MapGenerator.Create(l, seed);
                    Assert.AreEqual(0, Count(m, Terrain.Ice) + Count(m, Terrain.Lava), l + " seed " + seed);
                }
        }

        [Test]
        public void AshfallCalderaRingsItsBestGoldWithLavaOpenTowardTheBoss()
        {
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.AshfallCaldera, seed);
                Assert.Greater(Count(m, Terrain.Lava), 60, "seed " + seed);
                Assert.IsTrue(m.Features.AnyLava);
                int golds = 0;
                foreach (var p in m.ResourcePoints)
                {
                    if (p.Tier != 3) continue;
                    golds++;
                    Assert.Less(CentreDistance(p.Pos), 16, "the best gold is in the middle of the bowl");
                    int outward = 0, inward = 0;
                    foreach (var q in Near(m, p.Pos, 8))
                    {
                        if (m.At(q.X, q.Y) != Terrain.Lava) continue;
                        if (CentreDistance(q) > CentreDistance(p.Pos)) outward++; else inward++;
                    }
                    Assert.Greater(outward, 12, "lava lies beyond the gold at " + p.Pos.X + "," + p.Pos.Y);
                    Assert.Greater(outward, inward * 2, "and the side toward the boss is the open one");
                    foreach (var q in Near(m, p.Pos, 2)) Assert.AreNotEqual(Terrain.Lava, m.At(q.X, q.Y), "the vein itself is clear");
                }
                Assert.AreEqual(4, golds);
                foreach (var i in new[] { 0, 1 })
                    foreach (var w in m.Lanes[i].Waypoints)
                        foreach (var q in Near(m, w, 4)) Assert.AreNotEqual(Terrain.Lava, m.At(q.X, q.Y));
            }
        }

        [Test]
        public void LongwinterHollowIsSnowedInButForItsRoadsYardsAndFrozenCreek()
        {
            Assert.AreEqual("snowfall", MapCatalog.DefaultWeather(MapLayout.LongwinterHollow));
            Assert.IsTrue(MapCatalog.Offered(TestWorld.LoadDefs(), "snowfall"));
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.LongwinterHollow, seed);
                Assert.AreEqual(3, m.Lanes.Length);
                Assert.Greater(Count(m, Terrain.Dune), 128 * 128 * 45 / 100, "deep snow buries most of the open ground");
                Assert.Greater(Count(m, Terrain.Ice), 300, "the creek is frozen");
                Assert.AreEqual(0, Count(m, Terrain.Water) + Count(m, Terrain.Lava));
                // The roads are ploughed: no snow on them or on their shoulders.
                foreach (var lane in m.Lanes)
                    foreach (var w in lane.Waypoints)
                        foreach (var q in Near(m, w, 2)) Assert.AreNotEqual(Terrain.Dune, m.At(q.X, q.Y), "snow on a road at " + q.X + "," + q.Y);
                // Yards: the ground a camp or a gathering spot stands on is clear.
                foreach (var c in m.Camps)
                    foreach (var q in Near(m, c.Pos, 2)) Assert.AreNotEqual(Terrain.Dune, m.At(q.X, q.Y), "snow in a camp's yard");
                foreach (var p in m.ResourcePoints)
                    foreach (var q in Near(m, p.Pos, 2)) Assert.AreNotEqual(Terrain.Dune, m.At(q.X, q.Y), "snow on a gathering spot");
                // The creek joins the outer roads: ice within a few tiles of the north trail, the main street and the south trail.
                foreach (var at in new[] { new TilePos(30, 97), new TilePos(63, 63), new TilePos(97, 30) })
                {
                    bool ice = false;
                    foreach (var q in Near(m, at, 9)) if (m.At(q.X, q.Y) == Terrain.Ice) ice = true;
                    Assert.IsTrue(ice, "the creek passes " + at.X + "," + at.Y);
                }
                // Fuel is scarce: no wood spot near town but the stand inside it, and fewer than Splitwater in all.
                int wood = 0, nearWood = 0, splitWood = 0;
                foreach (var p in m.ResourcePoints) if (p.Kind == Resource.Wood) { wood++; if (p.Tier == 1) nearWood++; }
                foreach (var p in MapGenerator.Create(MapLayout.Splitwater, seed).ResourcePoints) if (p.Kind == Resource.Wood) splitWood++;
                Assert.AreEqual(0, nearWood);
                Assert.Less(wood, splitWood);
            }
        }

        [Test]
        public void HangmossBayouHasCrookedRoadsThicketsFordsAndItsOwnMonsters()
        {
            Assert.AreEqual("fog", MapCatalog.DefaultWeather(MapLayout.HangmossBayou));
            Assert.IsTrue(MapCatalog.Offered(TestWorld.LoadDefs(), "fog"));
            foreach (int seed in Seeds)
            {
                var m = MapGenerator.Create(MapLayout.HangmossBayou, seed);
                Assert.AreEqual(2, m.Lanes.Length);
                foreach (var lane in m.Lanes)
                {
                    Assert.AreEqual(7, lane.Waypoints.Length, "six turns");
                    Assert.Less(Length(lane), 175);
                }
                Assert.Greater(Count(m, Terrain.Mesa), 400, "thickets wall the roads");
                Assert.Greater(Count(m, Terrain.Water), 500, "black water");
                Assert.Greater(Count(m, Terrain.Forest), 128 * 128 * 25 / 100, "dense trees");
                Assert.AreEqual(0, Count(m, Terrain.Bridge) + Count(m, Terrain.Ice) + Count(m, Terrain.Lava));
                // Every road fords the slough before each town; the sloughs have side fords too.
                int laneFords = 0, sideFords = 0;
                foreach (var c in m.Features.Crossings) { Assert.IsFalse(c.Bridge); if (c.Lane >= 0) laneFords++; else sideFords++; }
                Assert.AreEqual(4, laneFords);
                Assert.GreaterOrEqual(sideFords, 6);
                Assert.AreEqual(6, Camps(m, "stalkers"));
                Assert.AreEqual(4, Camps(m, "lurker"));
                Assert.AreEqual(2, Camps(m, "hollowback"));
                Assert.AreEqual(0, Camps(m, "small") + Camps(m, "large"), "no desert camps down here");
                foreach (var c in m.Camps)
                {
                    if (c.Kind == "thunderbird")
                    {
                        Assert.Less(CentreDistance(c.Pos), 2, "the boss is on the islet");
                        bool water = false;
                        foreach (var q in Near(m, c.Pos, 9)) if (m.At(q.X, q.Y) == Terrain.Water) water = true;
                        Assert.IsTrue(water, "in the lagoon");
                    }
                    if (c.Kind != "hollowback") continue;
                    // Old Hollowback stands between its town and the best gold.
                    foreach (var p in m.ResourcePoints)
                    {
                        if (p.Tier != 3) continue;
                        bool mine = (p.Pos.X + p.Pos.Y < 127) == (c.Pos.X + c.Pos.Y < 127);
                        if (mine) Assert.Less(Math.Abs(p.Pos.X - c.Pos.X) + Math.Abs(p.Pos.Y - c.Pos.Y), 30, "the guard is by the gold");
                    }
                }
            }
            // The swamp's monsters are in the defs, and worse than the desert's.
            var d = TestWorld.LoadDefs();
            CampKind Kind(string id) { return d.lane.campKinds.Find(k => k.id == id); }
            UnitDef Unit(string id) { return d.lane.campUnits.Find(u => u.id == id); }
            foreach (var id in BadlandsFamily.CampKinds) Assert.IsNotNull(Kind(id), id);
            Assert.Greater(Unit(Kind("stalkers").unit).speed, Unit("coyote").speed, "night stalkers are fast");
            Assert.Greater(Kind("stalkers").count, Kind("small").count, "and come in packs");
            Assert.Greater(Unit(Kind("lurker").unit).damage, 2 * Unit("grizzly").damage, "the bog lurker hits hard");
            Assert.Greater(Unit(Kind("lurker").unit).cooldownTicks, Unit("grizzly").cooldownTicks, "and slow");
            Assert.Greater(Unit(Kind("hollowback").unit).hp, Unit(Kind("lurker").unit).hp, "the guard is the big one");
            Assert.IsFalse(Kind("hollowback").boss, "but the Thunderbird is still the boss");
            Assert.AreEqual("thunderbird", d.lane.campKinds[2].id, "the old kinds keep their numbers");
        }

        [Test]
        public void LavaBurnsWhoeverStandsInItAndGearTurnsSomeAway()
        {
            var m = TestWorld.NewMatch(1, MapLayout.AshfallCaldera, 1);
            var s = m.State; var d = m.Defs;
            var lava = First(s.Map, Terrain.Lava);
            TestWorld.NoHeroes(m);
            // Held in place (stunned), so the walk does not decide the count.
            var burnt = TestWorld.SpawnUnit(m, 0, "deputy", lava);
            burnt.StunTicks = 100000;
            var safe = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(20, 20));
            safe.StunTicks = 100000;
            int every = d.maps.lavaBurnEveryTicks, perSecond = d.maps.lavaDamagePerSecond;
            Assert.Greater(perSecond, 0); Assert.Greater(every, 0);
            int start = s.Tick;
            TestWorld.Run(m, 20);
            int pulses = 0;
            for (int t = start; t < start + 20; t++) if (t % every == 0) pulses++;
            Assert.AreEqual(burnt.MaxHp - pulses * (perSecond * every / 10), burnt.Hp, "lava burns " + perSecond + " a second");
            Assert.AreEqual(safe.MaxHp, safe.Hp, "and only those standing in it");
            TestWorld.Run(m, 200);
            Assert.IsFalse(s.Units.Contains(burnt), "it kills in the end");

            // Routing: a lava tile costs a field far more than open ground, and a walk that touches it is flagged.
            int i = lava.Y * s.Map.Width + lava.X;
            Assert.AreEqual(d.maps.lavaPathCost, TerrainRules.EnterCost(d, s.Map, i, false));
            Assert.AreEqual(d.maps.lavaPathCost, TerrainRules.EnterCost(d, s.Map, i, true), "haulers go round too");
            Assert.Greater(d.maps.lavaPathCost, 4 * d.maps.dunePathCost);
            Assert.IsTrue(TerrainRules.Scorches(s, Geo.TileCenter(new TilePos(lava.X - 6, lava.Y)), Geo.TileCenter(new TilePos(lava.X + 1, lava.Y))));
            Assert.IsFalse(TerrainRules.Scorches(s, Geo.TileCenter(new TilePos(20, 20)), Geo.TileCenter(new TilePos(24, 26))));

            // Gear: a hero in a coat burns less.
            var m2 = TestWorld.NewMatch(1, MapLayout.AshfallCaldera, 1);
            var hero = m2.State.Heroes[0];
            var hu = HeroSystem.HeroUnit(m2.State, hero);
            Assert.AreEqual(0, TerrainRules.Ward(m2.State, m2.Defs, hu));
            hero.Items.Add(ShopSystem.ItemIndex(m2.Defs, "buffalocoat"));
            int ward = TerrainRules.Ward(m2.State, m2.Defs, hu);
            Assert.Greater(ward, 0); Assert.Less(ward, 100);
            var dmg = new int[m2.State.Units.Count];
            hu.Pos = Geo.TileCenter(First(m2.State.Map, Terrain.Lava));
            while (m2.State.Tick % every != 0) m2.State.Tick++;
            TerrainRules.Burn(m2.State, m2.Defs, dmg);
            int full = perSecond * every / 10;
            Assert.AreEqual(full * (100 - ward) / 100, dmg[m2.State.Units.IndexOf(hu)]);
        }

        [Test]
        public void IceIsFasterGoingAndPoorFootingForAShot()
        {
            var m = TestWorld.NewMatch(1, MapLayout.HoarfrostPass, 1);
            var s = m.State; var d = m.Defs;
            TestWorld.NoHeroes(m);
            Assert.AreEqual(Terrain.Ice, s.Map.At(63, 63));
            Assert.IsTrue(s.Map.Features.AnyIce);
            var onIce = TestWorld.SpawnUnit(m, 0, "gunslinger", new TilePos(63, 63));
            var onSnow = TestWorld.SpawnUnit(m, 0, "gunslinger", new TilePos(40, 30));
            Assert.AreEqual(Terrain.Grass, s.Map.At(40, 30));
            var def = d.units[onIce.Def];
            Assert.AreEqual(def.speed * d.maps.iceSpeedPercent / 100, UnitStats.Of(s, d, onIce).speed);
            Assert.Greater(UnitStats.Of(s, d, onIce).speed, UnitStats.Of(s, d, onSnow).speed, "faster on the ice");
            Assert.AreEqual(100 * d.maps.iceRangedDamagePercent / 100, TerrainRules.Footing(s, d, onIce, def, 100));
            Assert.Less(TerrainRules.Footing(s, d, onIce, def, 100), 100, "a shot from the ice is weaker");
            Assert.AreEqual(100, TerrainRules.Footing(s, d, onSnow, def, 100), "not from firm ground");
            var blade = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(63, 62));
            Assert.AreEqual(100, TerrainRules.Footing(s, d, blade, d.units[blade.Def], 100), "close fighters keep their damage");
            Assert.Greater(UnitStats.Of(s, d, blade).speed, d.units[blade.Def].speed);

            // And it really moves further in a tick.
            var from = onIce.Pos; var from2 = onSnow.Pos;
            m.Tick();
            Assert.Greater(Geo.DistSq(onIce.Pos, from), Geo.DistSq(onSnow.Pos, from2), "the one on the ice went further");
        }

        [Test]
        public void NothingIsBuiltOnIceOrLava()
        {
            Assert.IsTrue(TerrainRules.Unbuildable(Terrain.Lava));
            Assert.IsTrue(TerrainRules.Unbuildable(Terrain.Ice));
            Assert.IsFalse(TerrainRules.IsBlocking(Terrain.Lava), "lava can be walked");
            Assert.IsFalse(TerrainRules.IsBlocking(Terrain.Ice));
            foreach (var hazard in new[] { Terrain.Lava, Terrain.Ice })
            {
                var m = TestWorld.NewMatch(1, MapLayout.AshfallCaldera, 1);
                int house = TestWorld.Def(m, "house");
                var at = TestWorld.Spot(m, 0, Terrain.Grass);
                Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, house, at));
                Paint(m, at.X + 1, at.Y + 1, 1, hazard);
                Assert.AreEqual(PlacementResult.WrongTerrain, Placement.Validate(m.State, m.Defs, 0, house, at), "a house on " + hazard);
            }
        }

        [TestCaseSource(nameof(NewLayouts))]
        public void AMatchOnAHazardLayoutSavesLoadsAndGoesOnTheSame(MapLayout layout)
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(layout, 2, MatchSession.DefaultTeamSize(layout), 0, defs, oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 1500; i++) live.Step();
            var notes = new List<string>();
            var loaded = SaveFile.Load(SaveFile.Parse(SaveFile.From(live).Write()), TestWorld.LoadDefs(), null, out var error, notes);
            Assert.IsNull(error, error);
            Assert.IsEmpty(notes, string.Join("; ", notes));
            Assert.AreEqual(layout, loaded.Layout);
            CollectionAssert.AreEqual(live.Match.State.Map.Tiles, loaded.Match.State.Map.Tiles, "the same ground");
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "right after loading");
            for (int i = 0; i < 400; i++)
            {
                live.Step(); loaded.Step();
                if (i % 50 == 49) Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum(), "diverged by tick " + live.Match.State.Tick);
            }
            // And the same match twice is the same match.
            var again = new MatchSession(layout, 2, MatchSession.DefaultTeamSize(layout), 0, TestWorld.LoadDefs(), oldGame: true) { BotPlaysHuman = true };
            for (int i = 0; i < 1900; i++) again.Step();
            Assert.AreEqual(live.Match.Checksum(), again.Match.Checksum(), "deterministic");
        }
    }
}
