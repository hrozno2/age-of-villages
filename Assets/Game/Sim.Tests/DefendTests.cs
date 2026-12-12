using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // "Defend town": SetTarget with Targets.Home sends a player's units home to hold a loose ring round their own town
    // hall, engaging enemies anywhere in the build zone but never chasing them out of it.
    public class DefendTests
    {
        static Match NewMatch()
        {
            var m = TestWorld.NewMatch(1, MapLayout.OneLane);
            TestWorld.NoHeroes(m); // a hero marching in from the other town would fight the defenders
            return m;
        }

        static void Defend(Match m, int player)
        {
            m.Enqueue(new SetTarget { Player = player, TargetId = Targets.Home(m.State) });
        }

        // Hall centre in milli-tiles.
        static Vec2i HallCentre(Match m, int player)
        {
            var o = m.State.Map.TownHalls[player];
            return new Vec2i(o.X * 1000 + 1500, o.Y * 1000 + 1500);
        }

        static long TilesFromHall(Match m, int player, Vec2i p)
        {
            long d2 = Geo.DistSq(p, HallCentre(m, player));
            long r = 0;
            while ((r + 1) * (r + 1) * 1000000L <= d2) r++;
            return r;
        }

        static Unit Soldier(Match m, int player, string unit, TilePos at, int slot)
        {
            var u = TestWorld.SpawnUnit(m, player, unit, at);
            u.Slot = slot; // direct test write: the slot it was fielded from
            return u;
        }

        [Test]
        public void DefendIsAValidTargetAndOthersBeyondItAreNot()
        {
            var m = NewMatch();
            int home = Targets.Home(m.State);
            Assert.AreEqual(m.State.Points.Length + 1, home);
            Defend(m, 0);
            m.Tick();
            Assert.AreEqual(home, m.State.Players[0].TargetId);

            m.Enqueue(new SetTarget { Player = 0, TargetId = home + 1 });
            m.Enqueue(new SetTarget { Player = 0, TargetId = -1 });
            m.Tick();
            Assert.AreEqual(home, m.State.Players[0].TargetId, "invalid targets change nothing");
        }

        [Test]
        public void DefendersWalkHomeAndHoldInALooseRing()
        {
            var m = NewMatch();
            var units = new List<Unit>();
            for (int i = 0; i < 6; i++) units.Add(Soldier(m, 0, i % 2 == 0 ? "deputy" : "gunslinger", new TilePos(46 + i, 48), i));
            Defend(m, 0);
            TestWorld.Run(m, 900);

            var hall = m.State.Map.TownHalls[0];
            var seen = new HashSet<long>();
            foreach (var u in units)
            {
                Assert.LessOrEqual(TilesFromHall(m, 0, u.Pos), 6, "unit " + u.Id + " is home");
                int tx = u.Pos.X / 1000, ty = u.Pos.Y / 1000;
                bool doorRing = tx >= hall.X - 1 && tx <= hall.X + 3 && ty >= hall.Y - 1 && ty <= hall.Y + 3;
                Assert.IsFalse(doorRing, "unit " + u.Id + " keeps off the tiles round the hall");
                seen.Add(tx * 1000L + ty);
            }
            Assert.AreEqual(units.Count, seen.Count, "each on its own tile");

            var before = new Vec2i[units.Count];
            for (int i = 0; i < units.Count; i++) before[i] = units[i].Pos;
            TestWorld.Run(m, 50);
            for (int i = 0; i < units.Count; i++)
            {
                Assert.AreEqual(before[i].X, units[i].Pos.X, "unit " + i + " holds");
                Assert.AreEqual(before[i].Y, units[i].Pos.Y, "unit " + i + " holds");
            }
        }

        [Test]
        public void NewWavesSpawnAndStayHome()
        {
            var m = NewMatch();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            m.State.Players[0].Population = 20; // direct test write: people to recruit
            TestWorld.CompleteBuilding(m, 0, "sheriff", o.X, o.Y); // its three deputies join the board by themselves
            TestWorld.Give(m, 0, 500, 0, 500);
            Defend(m, 0);
            m.State.Players[0].WaveCountdown = 2; // direct test write: the wave is due now
            TestWorld.Run(m, 400);
            Assert.AreEqual(3, m.State.Units.Count);
            foreach (var u in m.State.Units) Assert.LessOrEqual(TilesFromHall(m, 0, u.Pos), 6, "unit " + u.Id + " is home");
        }

        [Test]
        public void ADefenderAttacksAnEnemyInsideTheZone()
        {
            var m = NewMatch();
            var defender = Soldier(m, 0, "gunslinger", new TilePos(18, 18), 0);
            Defend(m, 0);
            TestWorld.Run(m, 200);
            Assert.LessOrEqual(TilesFromHall(m, 0, defender.Pos), 6, "home first");

            // An enemy deputy well inside the zone, about 12 tiles out from the hall.
            // It marches on the town (player 1's default target), past the defender's normal reach.
            var enemy = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(23, 21));
            bool targeted = false;
            for (int t = 0; t < 120 && enemy.Hp > 0; t++)
            {
                m.Tick();
                if (defender.TargetEntityId == enemy.Id) targeted = true;
            }
            Assert.IsTrue(targeted, "the defender went for the enemy in the zone");
            Assert.Less(enemy.Hp, enemy.MaxHp, "and hit it");
        }

        [Test]
        public void ADefenderDoesNotChaseOutOfTheZone()
        {
            var m = NewMatch();
            var defender = Soldier(m, 0, "deputy", new TilePos(18, 18), 0);
            Defend(m, 0);
            TestWorld.Run(m, 200);

            // An enemy rider inside the zone that runs home, faster than the deputy.
            var enemy = TestWorld.SpawnUnit(m, 1, "rider", new TilePos(22, 22));
            enemy.Hp = enemy.MaxHp = 100000; // direct test write: it outlives the chase
            m.Enqueue(new SetTarget { Player = 1, TargetId = Targets.Home(m.State) });
            int zone = m.Defs.rules.buildZoneRadius;
            long zoneSq = (long)zone * 1000 * zone * 1000;
            bool chased = false;
            for (int t = 0; t < 400; t++)
            {
                m.Tick();
                if (defender.TargetEntityId == enemy.Id) chased = true;
                Assert.LessOrEqual(Geo.DistSq(defender.Pos, HallCentre(m, 0)), zoneSq + 2 * 1000L * zone * 1000 / 10,
                    "tick " + t + ": the defender stays in the zone");
            }
            Assert.IsTrue(chased, "the defender did engage while the enemy was in the zone");
            Assert.Greater(Geo.DistSq(enemy.Pos, HallCentre(m, 0)), zoneSq, "the enemy got away");
            Assert.AreEqual(0, defender.TargetEntityId, "and the defender let it go");
            TestWorld.Run(m, 300);
            Assert.LessOrEqual(TilesFromHall(m, 0, defender.Pos), 6, "back on the ring");
        }

        [Test]
        public void SwitchingTargetSendsThemOut()
        {
            var m = NewMatch();
            var units = new List<Unit>();
            for (int i = 0; i < 3; i++) units.Add(Soldier(m, 0, "deputy", new TilePos(20 + i, 20), i));
            Defend(m, 0);
            TestWorld.Run(m, 300);
            foreach (var u in units) Assert.LessOrEqual(TilesFromHall(m, 0, u.Pos), 6);

            m.Enqueue(new SetTarget { Player = 0, TargetId = 1 }); // the centre point
            TestWorld.Run(m, 500);
            var centre = Geo.TileCenter(m.State.Points[1].Pos);
            foreach (var u in units)
            {
                Assert.Greater(TilesFromHall(m, 0, u.Pos), 14, "unit " + u.Id + " left town");
                Assert.Less(Geo.DistSq(u.Pos, centre), 5000L * 5000, "unit " + u.Id + " is at the centre point");
            }
        }

        [Test]
        public void DefenceIsDeterministicAndItsQueriesChangeNothing()
        {
            Match Run()
            {
                var m = NewMatch();
                for (int i = 0; i < 4; i++) Soldier(m, 0, "deputy", new TilePos(40 + i, 44), i);
                TestWorld.SpawnUnit(m, 1, "gunslinger", new TilePos(24, 24));
                Defend(m, 0);
                for (int t = 0; t < 600; t++)
                {
                    ulong before = m.Checksum();
                    Defence.EnemyInZone(m.State, m.Defs, 0, out _);
                    Defence.EnemyInZone(m.State, m.Defs, 1, out _);
                    Assert.AreEqual(before, m.Checksum(), "the view's queries change nothing");
                    m.Tick();
                }
                return m;
            }
            Assert.AreEqual(Run().Checksum(), Run().Checksum());
        }

        [Test]
        public void EnemyInZoneFindsTheNearestAttacker()
        {
            var m = NewMatch();
            Assert.IsFalse(Defence.EnemyInZone(m.State, m.Defs, 0, out _));
            TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(40, 40)); // far outside
            TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(16, 16)); // a friend
            Assert.IsFalse(Defence.EnemyInZone(m.State, m.Defs, 0, out _));
            var near = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(20, 20));
            TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(24, 23));
            Assert.IsTrue(Defence.EnemyInZone(m.State, m.Defs, 0, out var at));
            Assert.AreEqual(near.Pos.X, at.X);
            Assert.AreEqual(near.Pos.Y, at.Y);
        }

        [Test]
        public void ChecksumCoversTheDefendTarget()
        {
            var a = NewMatch();
            var b = NewMatch();
            Defend(a, 0);
            a.Tick(); b.Tick();
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }
    }
}
