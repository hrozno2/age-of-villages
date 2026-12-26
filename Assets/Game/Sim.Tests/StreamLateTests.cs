using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's late game: the quicker march from High noon, the Red Ghost's charge, and airships over walls.</summary>
    public class StreamLateTests
    {
        static Match New(bool stream = true)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static TilePos Mid(Match m) { return new TilePos(m.State.Map.Width / 2, m.State.Map.Height / 2); }

        [Test]
        public void FromHighNoonSoldiersMarchFasterEveryStepUpToTheMost()
        {
            var m = New();
            var r = m.Defs.houseRules.stream;
            var u = TestWorld.SpawnUnit(m, 0, "deputy", Mid(m));
            var hero = HeroSystem.HeroUnit(m.State, m.State.Heroes[0]);
            int walk = UnitStats.Of(m.State, m.Defs, u).speed, heroWalk = UnitStats.Of(m.State, m.Defs, hero).speed;
            Assert.AreEqual(m.Defs.units[u.Def].speed, walk, "before High noon as ever");
            m.State.Tick = LaneSystem.HighNoonStart(m.State, m.Defs) + 2 * m.Defs.lane.highNoonStepTicks;
            Assert.AreEqual(3, LaneSystem.HighNoonSteps(m.State, m.Defs));
            Assert.AreEqual(walk * (100 + 3 * r.noonSpeedPercent) / 100, UnitStats.Of(m.State, m.Defs, u).speed, "three steps");
            Assert.AreEqual(heroWalk, UnitStats.Of(m.State, m.Defs, hero).speed, "heroes keep their pace");
            m.State.Tick += 100 * m.Defs.lane.highNoonStepTicks;
            Assert.AreEqual(walk * (100 + r.noonSpeedMost) / 100, UnitStats.Of(m.State, m.Defs, u).speed, "no faster than the most");

            var normal = New(false);
            var v = TestWorld.SpawnUnit(normal, 0, "deputy", Mid(normal));
            normal.State.Tick = LaneSystem.HighNoonStart(normal.State, normal.Defs) + 2 * normal.Defs.lane.highNoonStepTicks;
            Assert.AreEqual(normal.Defs.units[v.Def].speed, UnitStats.Of(normal.State, normal.Defs, v).speed, "the normal game is untouched");
        }

        [Test]
        public void HighNoonComesAtMinute25AndGrowsForTenMinutesOnly()
        {
            var m = New();
            var u = TestWorld.SpawnUnit(m, 0, "deputy", Mid(m));
            foreach (var x in new[] { new[] { 24, 100, 25 }, new[] { 25, 105, 28 }, new[] { 29, 125, 40 }, new[] { 34, 150, 55 }, new[] { 44, 150, 55 } })
            {
                m.State.Tick = x[0] * 600;
                Assert.AreEqual(x[1], LaneSystem.CreepDamage(m.State, m.Defs, u, 100), "damage at minute " + x[0]);
                Assert.AreEqual(x[2], LaneSystem.ShieldedDamagePercent(m.State, m.Defs), "let through at minute " + x[0]);
            }
        }

        [Test]
        public void DeathMarchDoublesEveryHitAndNothingProtects()
        {
            var m = New();
            var s = m.State; var d = m.Defs;
            var by = TestWorld.SpawnUnit(m, 0, "deputy", Mid(m));
            var hero = HeroSystem.HeroUnit(s, s.Heroes[s.TeamSize]);
            var hall = s.Buildings.Find(b => b.Owner == 1 && d.buildings[b.Def].laneTier == 3);
            s.Tick = d.houseRules.stream.deathMarchTicks - 1;
            Assert.IsFalse(LaneSystem.DeathMarch(s, d));
            Assert.Less(StreamStats.Hit(s, d, by, hero, 100, HitFrom.Attack), 100, "armor counts before it");
            Assert.IsTrue(LaneShield.Shielded(s, d, hall));
            s.Tick++;
            Assert.AreEqual(200, StreamStats.Hit(s, d, by, hero, 100, HitFrom.Attack));
            Assert.AreEqual(200, StreamStats.HitBuilding(s, d, by, hall, 100, HitFrom.Attack));
            Assert.IsFalse(LaneShield.Shielded(s, d, hall));
            Assert.AreEqual(0, StreamStats.Of(s, d, hero).Armor);
            var tower = s.Buildings.Find(b => b.Owner == 1 && d.buildings[b.Def].laneTier == 1);
            by.Pos = Geo.TileCenter(tower.Origin);
            Assert.AreEqual(-1, CombatSystem.TowerTarget(s, d, tower), "chained up");
            s.Tick--;
            Assert.GreaterOrEqual(CombatSystem.TowerTarget(s, d, tower), 0, "it shot until then");
        }

        [Test]
        public void HeroesGroupUpLateAndNotBefore()
        {
            var m = New();
            var r = m.Defs.houseRules.stream;
            m.State.Tick = r.lateTicks - 1;
            Assert.AreEqual(-1, HeroAi.SiegeLane(m.State, m.Defs, 0), "no trail lies open");
            m.State.Tick = r.lateTicks;
            Assert.GreaterOrEqual(HeroAi.SiegeLane(m.State, m.Defs, 0), 0, "all of them push one trail");
        }

        [Test]
        public void AnAirshipFliesOverAWallThatStopsASoldier()
        {
            var m = New();
            TestWorld.NoHeroes(m);
            var s = m.State;
            var w = s.Map.Lanes[1].Waypoints;
            bool back = Lanes.Backwards(s, 1, 0);
            int n = w.Length, longest = 0;
            TilePos At(int k) { return w[back ? n - 1 - k : k]; }
            for (int k = 0; k + 1 < n; k++)
                if (Geo.DistSq(Geo.TileCenter(At(k)), Geo.TileCenter(At(k + 1))) > Geo.DistSq(Geo.TileCenter(At(longest)), Geo.TileCenter(At(longest + 1)))) longest = k;
            // On the trail's longest straight, a third of the way along.
            var a = At(longest);
            var to = At(longest + 1);
            var from = new TilePos(a.X + (to.X - a.X) / 3, a.Y + (to.Y - a.Y) / 3);
            int dx = System.Math.Sign(to.X - from.X), dy = System.Math.Sign(to.Y - from.Y);
            // A thick line of wall across the trail, three tiles ahead and long enough that no detour is quick.
            var mid = new TilePos(from.X + 3 * dx, from.Y + 3 * dy);
            string piece = DefIndex.Building(m.Defs, "wall") >= 0 ? "wall" : "house";
            for (int k = -16; k <= 16; k++)
                for (int t = 0; t < 2; t++)
                {
                    var at = dx != 0 && dy == 0 ? new TilePos(mid.X + t * dx, mid.Y + k) : new TilePos(mid.X + k, mid.Y + t * dy);
                    if (s.Occupancy.BuildingAt(at) == 0) TestWorld.CompleteBuilding(m, 1, piece, at.X, at.Y).Hp = 100000;
                }
            var ship = TestWorld.SpawnUnit(m, 0, "airship", from);
            var foot = TestWorld.SpawnUnit(m, 0, "deputy", from);
            ship.Lane = foot.Lane = 1;
            ship.Hp = ship.MaxHp = foot.Hp = foot.MaxHp = 100000;
            Assert.IsTrue(StreamLate.Flies(s, m.Defs, ship));
            Assert.IsFalse(StreamLate.Flies(s, m.Defs, foot));
            // Past the wall: beyond its far row (across a level trail its far column).
            bool Past(Unit u) { return dy != 0 ? (u.Pos.Y / Geo.Tile - (mid.Y + dy)) * dy > 0 : (u.Pos.X / Geo.Tile - (mid.X + dx)) * dx > 0; }
            Run(m, 150);
            Assert.IsTrue(Past(ship), "the airship is past the wall");
            Assert.IsFalse(Past(foot), "the soldier on foot is not");
        }
    }
}
