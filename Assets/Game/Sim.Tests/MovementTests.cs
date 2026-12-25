using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Player 0's hall covers (12..14, 12..14), player 1's (81..83, 81..83). Points: 0 at (48,48), 1 at (24,72).
    // Neither board holds tokens, so waves field nothing and the only units are the ones a test spawns.
    // Combat runs too: it re-picks every unit's target each tick, and watchtowers shoot. Tests about walls therefore
    // use towers that do not shoot (towerDamage 0), which combat treats as plain buildings.
    public class MovementTests
    {
        static readonly TilePos HallEdge = new TilePos(15, 13); // dirt ring just east of player 0's hall

        static TilePos TileOf(Unit u) { return new TilePos(u.Pos.X / Geo.Tile, u.Pos.Y / Geo.Tile); }

        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        static BuildingDef Watchtower(GameDefs d) { return d.buildings[DefIndex.Building(d, "watchtower")]; }

        static void HarmlessTowers(GameDefs d) { Watchtower(d).towerDamage = 0; }

        static long Dist(Vec2i a, Vec2i b) { return (long)System.Math.Sqrt(Geo.DistSq(a, b)); }

        static long DistToPoint(Match m, Unit u, int point)
        {
            return Dist(u.Pos, Geo.TileCenter(m.State.Points[point].Pos));
        }

        static void AssertNotOnBuilding(Match m, Unit u, string when)
        {
            Assert.AreEqual(0, m.State.Occupancy.BuildingAt(TileOf(u)), "unit on a building tile " + when);
        }

        static void SetTarget(Match m, int player, int targetId)
        {
            m.Enqueue(new SetTarget { Player = player, TargetId = targetId });
        }

        // Distance in milli-tiles from the unit to the nearest point of a 1x1 building's tile.
        static long DistToTile(Unit u, TilePos t)
        {
            int x = Clamp(u.Pos.X, t.X * Geo.Tile, (t.X + 1) * Geo.Tile);
            int y = Clamp(u.Pos.Y, t.Y * Geo.Tile, (t.Y + 1) * Geo.Tile);
            return Dist(u.Pos, new Vec2i(x, y));
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }

        // Watchtowers (1x1) of the player on every tile of the square ring from (min,min) to (max,max), except gaps.
        static List<Building> Ring(Match m, int player, int min, int max, params TilePos[] gaps)
        {
            var towers = new List<Building>();
            for (int y = min; y <= max; y++)
                for (int x = min; x <= max; x++)
                {
                    if (x != min && x != max && y != min && y != max) continue;
                    bool gap = false;
                    foreach (var g in gaps) gap |= g.X == x && g.Y == y;
                    if (!gap) towers.Add(TestWorld.CompleteBuilding(m, player, "watchtower", x, y));
                }
            return towers;
        }

        [Test] public void UnitWalksToTargetPoint()
        {
            var m = TestWorld.NewMatch();
            SetTarget(m, 0, 0);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            long start = DistToPoint(m, u, 0);
            TestWorld.Run(m, 3000);
            Assert.LessOrEqual(DistToPoint(m, u, 0), 3 * Geo.Tile, "within 3 tiles of point 0, started " + start + " away");
        }

        [Test] public void RetargetRedirectsLivingUnits()
        {
            var m = TestWorld.NewMatch();
            SetTarget(m, 0, 0);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            TestWorld.Run(m, 200);
            SetTarget(m, 0, 1);
            long last = DistToPoint(m, u, 1);
            for (int t = 0; t < 200; t++)
            {
                m.Tick();
                long now = DistToPoint(m, u, 1);
                Assert.Less(now, last, "tick " + t + " after retargeting");
                last = now;
            }
        }

        [Test] public void UnitsRouteAroundOwnBuildings()
        {
            var m = TestWorld.NewMatch();
            // A wall of own towers on x = 30 from y = 0 to 70, open only at y = 60, between the unit and point 0.
            const int wallX = 30, gapY = 60;
            for (int y = 0; y <= 70; y++)
                if (y != gapY) TestWorld.CompleteBuilding(m, 0, "watchtower", wallX, y);
            SetTarget(m, 0, 0);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            bool usedGap = false;
            for (int t = 0; t < 3000; t++)
            {
                m.Tick();
                AssertNotOnBuilding(m, u, "at tick " + t);
                var tile = TileOf(u);
                if (tile.X == wallX) { Assert.AreEqual(gapY, tile.Y, "crossed the wall's line off the gap"); usedGap = true; }
            }
            Assert.IsTrue(usedGap, "went through the gap");
            Assert.LessOrEqual(DistToPoint(m, u, 0), 3 * Geo.Tile, "still arrives");
        }

        [Test] public void HoldsAtOwnedPoint()
        {
            var m = TestWorld.NewMatch();
            m.State.Points[0].Owner = 0; // direct test write: player 0 already holds point 0
            SetTarget(m, 0, 0);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(46, 48)); // 2 tiles from the point
            var start = u.Pos;
            for (int t = 0; t < 500; t++)
            {
                m.Tick();
                Assert.LessOrEqual(DistToPoint(m, u, 0), 3 * Geo.Tile, "within capturePointRadius at tick " + t);
            }
            Assert.AreEqual(start, u.Pos, "holds where it is rather than walking to the point's tile");

            // The same unit on a point nobody owns walks on to it.
            var n = TestWorld.NewMatch();
            SetTarget(n, 0, 0);
            var v = TestWorld.SpawnUnit(n, 0, "deputy", new TilePos(46, 48));
            TestWorld.Run(n, 50);
            Assert.AreNotEqual(start, v.Pos, "an unowned point is walked to");
        }

        [Test] public void WalledEnemyTownIsBreached()
        {
            var m = NewMatchWith(HarmlessTowers);
            // One tile clear of player 1's hall: no open path in, and the hall beyond a deputy's reach over the wall.
            var towers = Ring(m, 1, 79, 85);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge); // target defaults to the enemy town
            int t = 0;
            for (; t < 4000 && u.Blocker == 0; t++)
            {
                m.Tick();
                AssertNotOnBuilding(m, u, "at tick " + t);
            }
            Assert.AreNotEqual(0, u.Blocker, "a blocker within 4000 ticks");
            var blocker = towers.Find(b => b.Id == u.Blocker);
            Assert.IsNotNull(blocker, "the blocker is one of the ring's towers");
            var tile = TileOf(u);
            Assert.LessOrEqual(System.Math.Abs(tile.X - blocker.Origin.X), 1, "adjacent to the tower");
            Assert.LessOrEqual(System.Math.Abs(tile.Y - blocker.Origin.Y), 1, "adjacent to the tower");

            // It waits there attacking it (500 hp outlasts 100 ticks of a deputy), still naming it, never stepping in.
            for (int k = 0; k < 100; k++)
            {
                m.Tick();
                AssertNotOnBuilding(m, u, "while blocked");
                Assert.AreEqual(blocker.Id, u.Blocker);
            }
        }

        [Test] public void OpenGateIsPreferredOverBreaking()
        {
            var m = NewMatchWith(HarmlessTowers);
            TestWorld.NoHeroes(m); // a respawned hero would fight the deputy at the gate
            // A ring one tile clear of player 1's hall, open only on its far (east) side.
            var towers = Ring(m, 1, 79, 85, new TilePos(85, 82));
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            bool inside = false;
            for (int t = 0; t < 4000 && !inside; t++)
            {
                m.Tick();
                Assert.AreEqual(0, u.Blocker, "blocked before getting inside, at tick " + t);
                AssertNotOnBuilding(m, u, "at tick " + t);
                var tile = TileOf(u);
                // The gate counts: from it the hall is in reach, and the deputy may stop there to attack it.
                inside = tile.X >= 80 && tile.X <= 85 && tile.Y >= 80 && tile.Y <= 84;
            }
            Assert.IsTrue(inside, "reached the gate or a tile inside the ring");
            foreach (var b in towers) Assert.AreEqual(m.Defs.buildings[b.Def].hp, b.Hp, "no tower was attacked");
        }

        [Test] public void FieldRebuildsWhenBuildingsChange()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            var tile = new TilePos(40, 40); // on the diagonal from player 0's town to point 0
            var f = FlowField.Get(s, m.Defs, 0, 0);
            int open = f.Cost(tile);
            Assert.AreNotEqual(FlowField.Unreachable, open);
            Assert.AreSame(f, FlowField.Get(s, m.Defs, 0, 0), "cached while nothing changes");

            // Enemy buildings on every neighbour: still reachable, but only by breaking through.
            var around = new List<Building>();
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0) around.Add(TestWorld.CompleteBuilding(m, 1, "watchtower", tile.X + dx, tile.Y + dy));
            int walled = FlowField.Get(s, m.Defs, 0, 0).Cost(tile);
            Assert.Greater(walled, open, "enemy buildings cost more than open ground");
            Assert.AreNotEqual(FlowField.Unreachable, walled);

            // The same ring as player 0's own buildings: impassable.
            foreach (var b in around) { s.Buildings.Remove(b); s.Occupancy.Clear(b, m.Defs.buildings[b.Def]); }
            Assert.AreEqual(open, FlowField.Get(s, m.Defs, 0, 0).Cost(tile), "back to open once they are gone");
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (dx != 0 || dy != 0) TestWorld.CompleteBuilding(m, 0, "watchtower", tile.X + dx, tile.Y + dy);
            Assert.AreEqual(FlowField.Unreachable, FlowField.Get(s, m.Defs, 0, 0).Cost(tile), "own buildings are impassable");
        }

        [Test] public void RebuiltFieldIsIdentical()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            var before = Snapshot(m, FlowField.Get(s, m.Defs, 0, 3));
            var b = TestWorld.CompleteBuilding(m, 0, "house", 40, 40);
            Assert.AreNotEqual(before, Snapshot(m, FlowField.Get(s, m.Defs, 0, 3)), "the house changes the field");
            s.Buildings.Remove(b);
            s.Occupancy.Clear(b, m.Defs.buildings[b.Def]);
            Assert.AreEqual(before, Snapshot(m, FlowField.Get(s, m.Defs, 0, 3)), "rebuilt from the same state");

            // A second match keeps its own field: the first one's wall does not leak into it.
            var walled = TestWorld.NewMatch();
            TestWorld.CompleteBuilding(walled, 0, "house", 40, 40);
            FlowField.Get(walled.State, walled.Defs, 0, 3);
            Assert.AreEqual(before, Snapshot(m, FlowField.Get(s, m.Defs, 0, 3)));
        }

        static string Snapshot(Match m, FlowField f)
        {
            var sb = new System.Text.StringBuilder();
            for (int y = 0; y < m.State.Map.Height; y++)
                for (int x = 0; x < m.State.Map.Width; x++)
                {
                    var t = new TilePos(x, y);
                    var n = f.Next(t);
                    sb.Append(f.Cost(t)).Append(',').Append(n.X).Append(',').Append(n.Y).Append(';');
                }
            return sb.ToString();
        }

        [Test] public void UnitsSpreadOut()
        {
            var m = TestWorld.NewMatch();
            var units = new List<Unit>();
            for (int i = 0; i < 6; i++) units.Add(TestWorld.SpawnUnit(m, 0, "deputy", HallEdge));
            TestWorld.Run(m, 100);
            for (int i = 0; i < units.Count; i++)
            {
                AssertNotOnBuilding(m, units[i], "after spreading");
                for (int j = i + 1; j < units.Count; j++)
                    Assert.GreaterOrEqual(Dist(units[i].Pos, units[j].Pos), 300, "units " + i + " and " + j);
            }
        }

        [Test] public void TargetInRangeStandsStill()
        {
            var m = TestWorld.NewMatch();
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
            var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 41, 40); // 500 from its tile edge; range 1200
            u.TargetEntityId = tower.Id;
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(40, 41)); // 1000 away
            enemy.TargetEntityId = u.Id;
            var at = u.Pos; var enemyAt = enemy.Pos;
            TestWorld.Run(m, 20);
            Assert.AreEqual(at, u.Pos, "building target in range");
            Assert.AreEqual(enemyAt, enemy.Pos, "unit target in range");
        }

        [Test] public void TargetOutOfRangeClosesDistance()
        {
            var m = NewMatchWith(d => d.rules.aggroExtraRange = 10000); // so combat keeps choosing the far tower
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
            var at = new TilePos(32, 40); // due west: the field to the enemy town leads north-east, away from it
            var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", at.X, at.Y);
            u.TargetEntityId = tower.Id;
            int range = m.Defs.units[u.Def].range;
            long last = DistToTile(u, at);
            Assert.Greater(last, range);
            int t = 0;
            for (; t < 200 && last > range; t++)
            {
                m.Tick();
                long now = DistToTile(u, at);
                Assert.Less(now, last, "tick " + t);
                last = now;
            }
            Assert.LessOrEqual(last, range, "came within range");
            var stop = u.Pos;
            TestWorld.Run(m, 20);
            Assert.AreEqual(stop, u.Pos, "then stands");
        }

        [Test] public void ChaseReachesRangeShorterThanStep()
        {
            // Range 50 is below the deputy's step of 120. The tower shoots for 1 so it stays a watchtower to combat.
            var m = NewMatchWith(d =>
            {
                d.units[DefIndex.Unit(d, "deputy")].range = 50;
                d.rules.aggroExtraRange = 10000;
                Watchtower(d).towerDamage = 1;
            });
            var at = new TilePos(32, 40);
            var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", at.X, at.Y);
            var u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(27, 40)); // 4500 due west of the tower's edge
            u.TargetEntityId = tower.Id;
            int t = 0;
            for (; t < 100 && DistToTile(u, at) > 50; t++)
            {
                m.Tick();
                AssertNotOnBuilding(m, u, "at tick " + t);
            }
            Assert.LessOrEqual(DistToTile(u, at), 50, "came within range instead of stalling a step short");
            TestWorld.Run(m, 20);
            Assert.Less(tower.Hp, Watchtower(m.Defs).hp, "and attacks");
        }

        [Test] public void DeadOrMissingTargetIsIgnored()
        {
            Match Make(out Unit u, out Building tower)
            {
                var m = TestWorld.NewMatch();
                u = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(40, 40));
                tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 32, 40);
                tower.Hp = 0; // direct test write: destroyed but not yet cleared away
                return m;
            }
            var control = Make(out var c, out _);
            var dead = Make(out var d, out var deadTower);
            d.TargetEntityId = deadTower.Id;
            var missing = Make(out var x, out _);
            x.TargetEntityId = 9999;
            var start = c.Pos;
            TestWorld.Run(control, 50); TestWorld.Run(dead, 50); TestWorld.Run(missing, 50);
            Assert.AreNotEqual(start, c.Pos, "the control follows the field");
            Assert.AreEqual(c.Pos, d.Pos, "a dead target is ignored");
            Assert.AreEqual(c.Pos, x.Pos, "a missing target is ignored");
        }

        [Test] public void BlockerIsInTheChecksum()
        {
            var m = TestWorld.NewMatch();
            var u = TestWorld.SpawnUnit(m, 0, "deputy", HallEdge);
            ulong before = m.Checksum();
            u.Blocker = 7;
            Assert.AreNotEqual(before, m.Checksum());
        }
    }
}
