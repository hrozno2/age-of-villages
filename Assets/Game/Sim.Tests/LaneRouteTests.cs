using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // On Badlands every creep follows its own lane's field to the next enemy structure of that lane, keeps to the
    // lane's corridor and comes back to it after a chase; the older layouts still march by target.
    public class LaneRouteTests
    {
        const int HalfWidth = 5, N = 128;

        static Match Badlands()
        {
            var m = TestWorld.NewMatch(1, MapLayout.Badlands);
            TestWorld.NoHeroes(m);
            return m;
        }

        static Building Tower(Match m, int owner, int lane, int tier)
        {
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (b.Owner == owner && b.Lane == lane && def.laneTier == tier && def.id != Placement.TownHallId) return b;
            }
            Assert.Fail("no tower for owner " + owner + " lane " + lane + " tier " + tier);
            return null;
        }

        static TilePos Centre(Match m, Building b)
        {
            var def = m.Defs.buildings[b.Def];
            return new TilePos(b.Origin.X + def.width / 2, b.Origin.Y + def.height / 2);
        }

        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        static bool InCorridor(Match m, int lane, TilePos t)
        {
            return LaneCorridor.Contains(m.State.Map, lane, t.X, t.Y, HalfWidth);
        }

        static void AssertSame(TilePos expected, TilePos actual, string what)
        {
            Assert.AreEqual(expected.X, actual.X, what + " x");
            Assert.AreEqual(expected.Y, actual.Y, what + " y");
        }

        static Unit LaneUnit(Match m, string id, int slot)
        {
            var u = TestWorld.SpawnUnit(m, 0, id, WaveSystem.SpawnTile(m.State, m.Defs, 0, slot));
            u.Lane = Lanes.OfSlot(m.Defs, m.State.Map, slot);
            return u;
        }

        [Test]
        public void EveryLaneTowerIsInsideItsLanesCorridor()
        {
            var m = Badlands();
            int towers = 0;
            foreach (var b in m.State.Buildings)
            {
                var def = m.Defs.buildings[b.Def];
                if (def.laneTier <= 0 || def.id == Placement.TownHallId) continue;
                towers++;
                for (int y = b.Origin.Y; y < b.Origin.Y + def.height; y++)
                    for (int x = b.Origin.X; x < b.Origin.X + def.width; x++)
                        Assert.IsTrue(LaneCorridor.Contains(m.State.Map, b.Lane, x, y, HalfWidth),
                            "tower lane " + b.Lane + " tier " + def.laneTier + " tile " + x + "," + y);
            }
            Assert.AreEqual(12, towers);
        }

        [Test]
        public void CorridorsMirror()
        {
            var map = Badlands().State.Map;
            for (int lane = 0; lane < 3; lane++)
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                        Assert.AreEqual(LaneCorridor.Contains(map, lane, x, y, HalfWidth),
                            LaneCorridor.Contains(map, 2 - lane, N - 1 - x, N - 1 - y, HalfWidth), "lane " + lane + " tile " + x + "," + y);
            Assert.IsFalse(LaneCorridor.Contains(map, 3, 12, 50, HalfWidth), "a lane out of range has no corridor");
            Assert.IsFalse(LaneCorridor.Contains(map, -1, 12, 50, HalfWidth), "a lane out of range has no corridor");
        }

        [Test]
        public void LaneFieldLeadsToTheLanesNextStructure()
        {
            var m = Badlands();
            var s = m.State;
            for (int owner = 0; owner < 2; owner++)
                for (int lane = 0; lane < 3; lane++)
                {
                    var next = Lanes.NextEnemyStructure(s, m.Defs, owner, lane);
                    Assert.AreSame(Tower(m, 1 - owner, lane, 1), next, "owner " + owner + " lane " + lane);
                    AssertSame(Centre(m, next), FlowField.GetLane(s, m.Defs, owner, lane).Goal, "owner " + owner + " lane " + lane);
                }
            Assert.IsNull(FlowField.GetLane(s, m.Defs, 2, 0), "unknown player");
            Assert.IsNull(FlowField.GetLane(s, m.Defs, 0, 3), "lane out of range");
            Assert.IsNull(FlowField.GetLane(s, m.Defs, 0, -1), "lane out of range");
        }

        [Test]
        public void FromEverySpawnTheRouteKeepsToItsLane()
        {
            var m = Badlands();
            var s = m.State;
            int slots = m.Defs.rules.boardRows * m.Defs.rules.boardCols;
            Assert.AreEqual(18, slots);
            for (int player = 0; player < 2; player++)
                for (int slot = 0; slot < slots; slot++)
                {
                    int lane = Lanes.OfSlot(m.Defs, s.Map, slot);
                    var field = FlowField.GetLane(s, m.Defs, player, lane);
                    var t = WaveSystem.SpawnTile(s, m.Defs, player, slot);
                    string what = "player " + player + " slot " + slot + " lane " + lane;
                    Assert.AreNotEqual(FlowField.Unreachable, field.Cost(t), what + " reaches its goal");
                    int steps = 0, off = InCorridor(m, lane, t) ? 0 : 1;
                    while (true)
                    {
                        var next = field.Next(t);
                        if (next.X == t.X && next.Y == t.Y) break;
                        t = next;
                        steps++;
                        if (!InCorridor(m, lane, t)) off++;
                        Assert.LessOrEqual(steps, 400, what + " route length");
                    }
                    AssertSame(field.Goal, t, what + " route end");
                    Assert.LessOrEqual(off, 10, what + " tiles outside the corridor");
                }
        }

        // A lane's first waypoint as seen from a player: the end of its polyline nearer that player's hall.
        static TilePos FirstWaypoint(MapDef map, int lane, int player)
        {
            var w = map.Lanes[lane].Waypoints;
            var hall = map.TownHalls[player];
            TilePos a = w[0], b = w[w.Length - 1];
            return Dist2(a, hall) <= Dist2(b, hall) ? a : b;
        }

        static long Dist2(TilePos a, TilePos b)
        {
            long dx = a.X - b.X, dy = a.Y - b.Y;
            return dx * dx + dy * dy;
        }

        [Test]
        public void EveryCreepSpawnsOnItsOwnLanesSideOfTheHall()
        {
            var m = Badlands();
            var s = m.State;
            int rows = m.Defs.rules.boardRows, cols = m.Defs.rules.boardCols;
            for (int player = 0; player < 2; player++)
            {
                var first = FirstWaypoint(s.Map, 0, player);
                var last = FirstWaypoint(s.Map, 2, player);
                long vx = last.X - first.X, vy = last.Y - first.Y; // from lane 0's side toward lane 2's
                for (int row = 0; row < rows; row++)
                {
                    long lane0Max = long.MinValue, lane2Min = long.MaxValue;
                    long lane1Min = long.MaxValue, lane1Max = long.MinValue;
                    for (int col = 0; col < cols; col++)
                    {
                        int slot = row * cols + col;
                        int lane = Lanes.OfSlot(m.Defs, s.Map, slot);
                        var t = WaveSystem.SpawnTile(s, m.Defs, player, slot);
                        string what = "player " + player + " slot " + slot + " lane " + lane + " at " + t.X + "," + t.Y;
                        long to0 = Dist2(t, first), to2 = Dist2(t, last);
                        long along = t.X * vx + t.Y * vy;
                        if (lane == 0) { Assert.Less(to0, to2, what + " nearer lane 0"); if (along > lane0Max) lane0Max = along; }
                        else if (lane == 2) { Assert.Less(to2, to0, what + " nearer lane 2"); if (along < lane2Min) lane2Min = along; }
                        else { if (along < lane1Min) lane1Min = along; if (along > lane1Max) lane1Max = along; }
                    }
                    string where = "player " + player + " row " + row;
                    Assert.Less(lane0Max, lane1Min, where + ": main street spawns beyond the north trail's");
                    Assert.Less(lane1Max, lane2Min, where + ": main street spawns short of the south trail's");
                }
            }
        }

        [Test]
        public void LaneFieldMovesOnWhenItsTowerFalls()
        {
            var m = Badlands();
            var s = m.State;
            var outer = Tower(m, 1, 2, 1);
            var inner = Tower(m, 1, 2, 2);
            var outer0 = Tower(m, 1, 0, 1);
            var outer1 = Tower(m, 1, 1, 1);
            AssertSame(Centre(m, outer), FlowField.GetLane(s, m.Defs, 0, 2).Goal, "before");

            outer.Hp = 0;
            m.Tick();
            AssertSame(Centre(m, inner), FlowField.GetLane(s, m.Defs, 0, 2).Goal, "outer tower down");
            AssertSame(Centre(m, outer0), FlowField.GetLane(s, m.Defs, 0, 0).Goal, "lane 0 unchanged");
            AssertSame(Centre(m, outer1), FlowField.GetLane(s, m.Defs, 0, 1).Goal, "lane 1 unchanged");

            inner.Hp = 0;
            m.Tick();
            var hall = s.Map.TownHalls[1];
            AssertSame(new TilePos(hall.X + 1, hall.Y + 1), FlowField.GetLane(s, m.Defs, 0, 2).Goal, "both towers down");
        }

        [Test]
        public void ACreepWalksItsOwnLane()
        {
            var m = Badlands();
            var units = new[] { LaneUnit(m, "rider", 0), LaneUnit(m, "rider", 2), LaneUnit(m, "rider", 4) };
            var starts = new TilePos[3];
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, units[i].Lane);
                starts[i] = TileOf(units[i]);
            }
            TestWorld.Run(m, 300);
            for (int lane = 0; lane < 3; lane++)
            {
                var u = units[lane];
                Assert.Greater(u.Hp, 0, "lane " + lane + " rider alive");
                var t = TileOf(u);
                for (int other = 0; other < 3; other++)
                    Assert.AreEqual(other == lane, InCorridor(m, other, t), "lane " + lane + " rider at " + t.X + "," + t.Y + " vs corridor " + other);
            }
            Assert.Greater(TileOf(units[0]).Y, starts[0].Y, "lane 0 went north");
            Assert.Greater(TileOf(units[2]).X, starts[2].X, "lane 2 went east");
            Assert.Greater(TileOf(units[1]).X, starts[1].X, "lane 1 went up the diagonal");
            Assert.Greater(TileOf(units[1]).Y, starts[1].Y, "lane 1 went up the diagonal");
        }

        [Test]
        public void ACreepFightsItsLanesOuterTowerFirst()
        {
            var m = Badlands();
            var s = m.State;
            var u = LaneUnit(m, "deputy", 4);
            Assert.AreEqual(2, u.Lane);
            int first = 0;
            for (int tick = 0; tick < 3000 && first == 0 && u.Hp > 0; tick++)
            {
                m.Tick();
                if (u.TargetEntityId == 0) continue;
                foreach (var b in s.Buildings) if (b.Id == u.TargetEntityId) first = b.Id;
            }
            Assert.AreEqual(Tower(m, 1, 2, 1).Id, first, "the first building it fights");
        }

        [Test]
        public void AStrayCreepReturnsToItsOwnLane()
        {
            var m = Badlands();
            var start = new TilePos(30, 48);
            Assert.IsFalse(InCorridor(m, 0, start));
            Assert.IsFalse(InCorridor(m, 1, start));
            var u = TestWorld.SpawnUnit(m, 0, "rider", start);
            u.Lane = 0;
            TestWorld.Run(m, 400);
            Assert.Greater(u.Hp, 0, "alive");
            var t = TileOf(u);
            Assert.IsTrue(InCorridor(m, 0, t), "in lane 0's corridor at " + t.X + "," + t.Y);
        }

        [Test]
        public void OwnBuildingsAcrossALaneStillLeaveARoute()
        {
            var m = Badlands();
            var s = m.State;
            int houses = 0;
            for (int x = 8; x <= 16; x += 2)
            {
                bool free = true;
                for (int dy = 0; dy < 2; dy++)
                    for (int dx = 0; dx < 2; dx++)
                    {
                        var t = new TilePos(x + dx, 22 + dy);
                        free &= s.Map.InBounds(t.X, t.Y) && s.Occupancy.BuildingAt(t) == 0 && Placement.InZone(s, m.Defs, 0, t);
                    }
                if (!free) continue;
                TestWorld.CompleteBuilding(m, 0, "house", x, 22);
                houses++;
            }
            Assert.GreaterOrEqual(houses, 3, "the houses wall off the trail's dirt");

            var field = FlowField.GetLane(s, m.Defs, 0, 0);
            var at = WaveSystem.SpawnTile(s, m.Defs, 0, 0);
            Assert.AreNotEqual(FlowField.Unreachable, field.Cost(at));
            for (int steps = 0; steps < 1000; steps++)
            {
                var next = field.Next(at);
                if (next.X == at.X && next.Y == at.Y) break;
                at = next;
            }
            AssertSame(field.Goal, at, "route end");
        }

        [Test]
        public void DefendStillRecallsEveryCreepHome()
        {
            var m = Badlands();
            var units = new[] { LaneUnit(m, "rider", 0), LaneUnit(m, "rider", 2), LaneUnit(m, "rider", 4) };
            // 300 ticks, not more: by 400 the main street rider (the shortest lane) is already at the enemy outer
            // tower, and a creep fighting outside its zone keeps fighting when Defend comes (an unchanged rule).
            TestWorld.Run(m, 300);
            m.Enqueue(new SetTarget { Player = 0, TargetId = Targets.Home(m.State) });
            TestWorld.Run(m, 900);
            for (int lane = 0; lane < 3; lane++)
            {
                Assert.Greater(units[lane].Hp, 0, "lane " + lane + " rider alive");
                Assert.IsTrue(Defence.InZone(m.State, m.Defs, 0, units[lane].Pos), "lane " + lane + " rider home");
            }
        }

        [Test]
        public void WavesSpawnOnTilesThatReachTheirLane()
        {
            var m = Badlands();
            var s = m.State;
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            TestWorld.CompleteBuilding(m, 0, "sheriff", o.X, o.Y);
            s.Players[0].Population = 20;
            s.Players[0].PopulationCap = 40;
            m.Tick(); // auto-enlist fills the front row's first slots
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            var p = s.Players[0];
            for (int i = 0; i < p.BoardSlots.Length; i++) p.BoardSlots[i] = -1; // direct test write: one token per column pair
            p.BoardSlots[0] = deputy;
            p.BoardSlots[2] = deputy;
            p.BoardSlots[4] = deputy;
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            int spawned = 0;
            for (int tick = 0; tick <= m.Defs.rules.waveIntervalTicks && spawned == 0; tick++)
            {
                m.Tick();
                foreach (var u in s.Units)
                {
                    if (u.Owner != 0 || u.Slot < 0) continue;
                    spawned++;
                    var field = FlowField.GetLane(s, m.Defs, 0, u.Lane);
                    Assert.AreNotEqual(FlowField.Unreachable, field.Cost(TileOf(u)), "slot " + u.Slot + " lane " + u.Lane);
                }
            }
            Assert.AreEqual(3, spawned, "one unit per lane");
        }

        [Test]
        public void OldLayoutsStillMarchByTarget()
        {
            var m = TestWorld.NewMatch(1, MapLayout.OneLane);
            var s = m.State;
            Assert.IsFalse(LaneRoutes.Active(s));
            Assert.AreSame(FlowField.Get(s, m.Defs, 0, Targets.EnemyTown(s)), LaneRoutes.Field(s, m.Defs, 0, 0, Targets.EnemyTown(s)));
            Assert.IsNull(FlowField.GetLane(s, m.Defs, 0, 0));
            Assert.IsTrue(LaneRoutes.Active(Badlands().State));
        }
    }
}
