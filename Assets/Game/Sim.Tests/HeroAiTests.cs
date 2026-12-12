using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class HeroAiTests
    {
        // The map centre on both 96x96 layouts, in milli-tiles; outside both build zones.
        static readonly Vec2i Centre = new Vec2i(48000, 48000);

        static Unit HeroOf(Match m, int player)
        {
            Unit found = null;
            foreach (var u in m.State.Units)
                if (u.IsHero && u.Owner == player) { Assert.IsNull(found, "exactly one hero per town"); found = u; }
            Assert.IsNotNull(found);
            return found;
        }

        // A match without waves; the heroes walk unless frozen.
        static Match Calm(MapLayout layout = MapLayout.ThreeLanes, bool frozenHeroes = false)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            if (frozenHeroes) defs.heroes[0].unit.speed = 0;
            return new Match(new MatchSetup { Map = MapGenerator.Create(layout, 1), Seed = 1 }, defs);
        }

        // Takes player 1's hero off the field for good, as TestWorld.NoHeroes does for both.
        static void NoEnemyHero(Match m)
        {
            m.State.Units.RemoveAll(u => u.IsHero && u.Owner == 1);
            var h = m.State.Heroes[1];
            h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000000000;
        }

        // A deputy of `owner` at the point that neither moves nor hurts (every deputy of this match stands still).
        static Unit Dummy(Match m, int owner, Vec2i at)
        {
            var u = TestWorld.SpawnUnit(m, owner, "deputy", new TilePos(0, 0));
            u.Pos = at;
            u.Damage = 0;
            m.Defs.units[u.Def].speed = 0;
            return u;
        }

        static void SetHp(Unit u, int percent) { u.Hp = u.MaxHp * percent / 100; }

        [Test]
        public void StanceSetsTheRetreatThreshold()
        {
            var m = Calm();
            NoEnemyHero(m);
            var s = m.State;
            var h = s.Heroes[0];
            var hero = HeroOf(m, 0);

            h.Stance = HeroStance.Bold; SetHp(hero, 30);
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreNotEqual(HeroMode.Retreat, h.Mode, "Bold retreats only below 20%");

            h.Stance = HeroStance.Steady;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(HeroMode.Retreat, h.Mode, "Steady retreats below 35%");
            Assert.AreEqual(Targets.Home(s), h.Goal);

            h.Mode = HeroMode.Lane; SetHp(hero, 45);
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreNotEqual(HeroMode.Retreat, h.Mode, "Steady at 45% fights on");
            h.Stance = HeroStance.Careful;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(HeroMode.Retreat, h.Mode, "Careful retreats below 50%");

            // Once retreating it stays so until heroReadyPercent (90), whatever the stance's threshold.
            h.Stance = HeroStance.Steady;
            SetHp(hero, 60);
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(HeroMode.Retreat, h.Mode);
            hero.Hp = hero.MaxHp * 90 / 100 - 1;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(HeroMode.Retreat, h.Mode, "not ready one hp short of 90%");
            hero.Hp = hero.MaxHp * 90 / 100;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(HeroMode.Lane, h.Mode, "ready at 90%");
            Assert.AreEqual(Targets.EnemyTown(s), h.Goal);
        }

        [Test]
        public void RetreatingHeroWalksHomeWithoutFighting()
        {
            var m = Calm();
            NoEnemyHero(m);
            var s = m.State;
            var hero = HeroOf(m, 0);
            hero.Pos = Centre;
            var creep = Dummy(m, 1, new Vec2i(Centre.X + 1000, Centre.Y));
            m.Tick();
            Assert.AreEqual(creep.Id, hero.TargetEntityId, "at full hp it fights the creep beside it");
            Assert.Less(creep.Hp, creep.MaxHp);

            // Hurt, it turns for home on the next tick, though it still holds the creep as its target.
            SetHp(hero, 20);
            int creepHp = creep.Hp;
            var hall = Defence.HallCentre(s, m.Defs, 0);
            long before = Geo.DistSq(hero.Pos, hall);
            m.Tick();
            Assert.AreEqual(HeroMode.Retreat, s.Heroes[0].Mode);
            Assert.Less(Geo.DistSq(hero.Pos, hall), before, "it walks home at once instead of standing at its target");
            for (int t = 0; t < 49; t++)
            {
                Assert.AreEqual(0, hero.TargetEntityId, "a retreating hero has no target");
                before = Geo.DistSq(hero.Pos, hall);
                m.Tick();
                Assert.AreEqual(HeroMode.Retreat, s.Heroes[0].Mode);
                Assert.Less(Geo.DistSq(hero.Pos, hall), before, "and keeps walking toward its hall");
            }
            Assert.AreEqual(creepHp, creep.Hp, "it dealt no damage while retreating");
        }

        [Test]
        public void CarefulDoesNotChase()
        {
            // The creep stands 1.5 tiles beyond the hero's range (4000), behind it: walking its lane leads away from it.
            foreach (var stance in new[] { HeroStance.Careful, HeroStance.Steady })
            {
                var m = Calm();
                NoEnemyHero(m);
                var hero = HeroOf(m, 0);
                m.State.Heroes[0].Stance = stance;
                hero.Pos = Centre;
                var creep = Dummy(m, 1, new Vec2i(Centre.X - 5500, Centre.Y));
                long start = Geo.DistSq(hero.Pos, creep.Pos);

                m.Tick();
                if (stance == HeroStance.Steady)
                {
                    Assert.AreEqual(creep.Id, hero.TargetEntityId, "Steady reaches range + aggroExtraRange");
                    TestWorld.Run(m, 10);
                    Assert.Less(Geo.DistSq(hero.Pos, creep.Pos), start, "and closes on it");
                    continue;
                }
                for (int t = 0; t < 10; t++)
                {
                    Assert.AreNotEqual(creep.Id, hero.TargetEntityId, "Careful does not target it");
                    Assert.GreaterOrEqual(Geo.DistSq(hero.Pos, creep.Pos), start, "Careful does not move toward it");
                    m.Tick();
                }
            }
        }

        [Test]
        public void SteadyAvoidsTowersWithoutCreeps()
        {
            // An enemy watchtower 5 tiles east of the centre (range 5000 of its footprint), an enemy creep 2 tiles
            // off it and the hero 3 tiles from the creep: within every stance's reach. The own creep stands 3 tiles
            // off the tower.
            foreach (var stance in new[] { HeroStance.Bold, HeroStance.Steady, HeroStance.Careful })
            {
                foreach (bool ownCreep in new[] { false, true })
                {
                    var m = Calm(MapLayout.ThreeLanes, frozenHeroes: true);
                    NoEnemyHero(m);
                    var hero = HeroOf(m, 0);
                    m.State.Heroes[0].Stance = stance;
                    hero.Pos = Centre;
                    var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 53, 48);
                    var creep = Dummy(m, 1, new Vec2i(Centre.X + 3000, Centre.Y));
                    if (ownCreep) Dummy(m, 0, new Vec2i(Centre.X + 2000, Centre.Y + 1000));

                    m.Tick();
                    string what = stance + (ownCreep ? " with an own creep under the tower" : " alone");
                    bool fights = stance == HeroStance.Bold || ownCreep;
                    if (fights) Assert.AreEqual(creep.Id, hero.TargetEntityId, what + " targets the creep");
                    else
                    {
                        Assert.AreNotEqual(creep.Id, hero.TargetEntityId, what + " skips the creep under the tower");
                        Assert.AreNotEqual(tower.Id, hero.TargetEntityId, what + " skips the tower itself");
                    }
                }
            }
        }

        // An enemy watchtower on the hero's lane, 8 tiles ahead of the centre; true when the point is within its range.
        static bool InRangeOf(Match m, Building tower, Vec2i p)
        {
            long r = m.Defs.buildings[tower.Def].towerRange;
            return Geo.DistSq(MovementSystem.NearestPoint(m.Defs, tower, p), p) <= r * r;
        }

        [Test]
        public void SteadyHeroHoldsOutsideAnUnguardedTower()
        {
            foreach (var stance in new[] { HeroStance.Steady, HeroStance.Bold })
            {
                foreach (bool guarded in new[] { false, true })
                {
                    if (stance == HeroStance.Bold && guarded) continue;
                    var m = Calm();
                    NoEnemyHero(m);
                    var hero = HeroOf(m, 0);
                    m.State.Heroes[0].Stance = stance;
                    hero.Pos = Centre;
                    var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 56, 56);
                    if (guarded)
                    {
                        // An own creep parked inside the tower's range that the tower cannot kill.
                        var creep = Dummy(m, 0, new Vec2i(54500, 54500));
                        creep.Hp = creep.MaxHp = 1000000;
                        Assert.IsTrue(InRangeOf(m, tower, creep.Pos));
                    }
                    long start = Geo.DistSq(hero.Pos, MovementSystem.NearestPoint(m.Defs, tower, hero.Pos));
                    bool entered = false;
                    string what = stance + (guarded ? " with an own creep under the tower" : " alone");
                    for (int t = 0; t < 200; t++)
                    {
                        m.Tick();
                        entered |= InRangeOf(m, tower, hero.Pos);
                        if (stance == HeroStance.Steady && !guarded)
                        {
                            Assert.IsFalse(entered, what + " stays outside the tower's range, tick " + t);
                            Assert.AreEqual(hero.MaxHp, hero.Hp, what + " takes no tower damage, tick " + t);
                        }
                    }
                    if (stance == HeroStance.Steady && !guarded)
                        Assert.Less(Geo.DistSq(hero.Pos, MovementSystem.NearestPoint(m.Defs, tower, hero.Pos)), start,
                            what + " walked up to the edge of its range");
                    else Assert.IsTrue(entered, what + " walks into the tower's range");
                }
            }
        }

        [Test]
        public void HuntPrefersTheEnemyHero()
        {
            foreach (var focus in new[] { HeroFocus.Hunt, HeroFocus.Push })
            {
                var m = Calm(MapLayout.ThreeLanes, frozenHeroes: true);
                var hero = HeroOf(m, 0);
                var enemy = HeroOf(m, 1);
                m.State.Heroes[0].Focus = focus;
                hero.Pos = Centre;
                enemy.Pos = new Vec2i(Centre.X + 7000, Centre.Y);
                var creep = Dummy(m, 1, new Vec2i(Centre.X - 3000, Centre.Y));

                m.Tick();
                if (focus == HeroFocus.Hunt) Assert.AreEqual(enemy.Id, hero.TargetEntityId, "Hunt takes the hero 7 tiles off");
                else Assert.AreEqual(creep.Id, hero.TargetEntityId, "Push takes the nearest enemy");
            }
        }

        [Test]
        public void FocusSetsTheGoal()
        {
            var m = Calm();
            var s = m.State;
            var h = s.Heroes[0];

            h.Focus = HeroFocus.Push;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(Targets.EnemyTown(s), h.Goal);
            Assert.AreEqual(HeroMode.Lane, h.Mode);

            h.Focus = HeroFocus.Hunt;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(Targets.EnemyTown(s), h.Goal);

            h.Focus = HeroFocus.Guard;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(Targets.Home(s), h.Goal);
            Assert.AreEqual(HeroMode.Defend, h.Mode);

            // Take points, three lanes: the centre point is nearest the hall; the side points tie and go by id.
            h.Focus = HeroFocus.Points;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(0, h.Goal, "the centre point");
            Assert.AreEqual(h.Goal, HeroAi.GoalFor(s, m.Defs, h));
            s.Points[0].Owner = 0;
            s.Points[1].Owner = 1;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(1, h.Goal, "an enemy-held point is not owned");
            s.Points[1].Owner = 0;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(2, h.Goal);
            s.Points[2].Owner = 0;
            HeroAi.Decide(s, m.Defs, h);
            Assert.AreEqual(Targets.EnemyTown(s), h.Goal, "every point owned: the enemy town");

            // A map with no points (the one-lane map once lane towers replace its points) behaves as Push.
            var map = MapGenerator.Create(MapLayout.OneLane, 1);
            map.Points = new TilePos[0];
            var bare = new Match(new MatchSetup { Map = map, Seed = 1 }, TestWorld.LoadDefs());
            var hb = bare.State.Heroes[0];
            hb.Focus = HeroFocus.Points;
            HeroAi.Decide(bare.State, bare.Defs, hb);
            Assert.AreEqual(Targets.EnemyTown(bare.State), hb.Goal);
            Assert.DoesNotThrow(() => TestWorld.Run(bare, 20));
        }

        [Test]
        public void HeroDefendsWhenRaidedAtHome()
        {
            var m = Calm(MapLayout.ThreeLanes, frozenHeroes: true);
            NoEnemyHero(m);
            var s = m.State;
            var h = s.Heroes[0];
            var hero = HeroOf(m, 0);
            Assert.AreEqual(HeroFocus.Push, h.Focus);
            Assert.IsTrue(Defence.InZone(s, m.Defs, 0, hero.Pos));

            // An enemy creep walks in along the diagonal from 16 tiles out.
            var hall = Defence.HallCentre(s, m.Defs, 0);
            var creep = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(hall.X / 1000 + 11, hall.Y / 1000 + 11));
            creep.Damage = 0;
            Assert.IsFalse(Defence.InZone(s, m.Defs, 0, creep.Pos));

            int ticks = 0;
            while (!Defence.InZone(s, m.Defs, 0, creep.Pos))
            {
                Assert.Less(ticks++, 300, "the creep reaches the zone");
                m.Tick();
                Assert.AreNotEqual(HeroMode.Defend, h.Mode, "no raid yet");
            }
            m.Tick();
            Assert.AreEqual(HeroMode.Defend, h.Mode);
            Assert.AreEqual(Targets.Home(s), h.Goal);
            Assert.AreEqual(creep.Id, hero.TargetEntityId, "it takes on the raider");

            creep.Hp = 0;
            TestWorld.Run(m, 2);
            Assert.AreEqual(HeroMode.Lane, h.Mode, "the zone is clear");
            Assert.AreEqual(Targets.EnemyTown(s), h.Goal);
        }

        [Test]
        public void HeroCommandsAreValidated()
        {
            var m = TestWorld.NewMatch();
            var heroes = m.State.Heroes;
            m.Enqueue(new SetHeroStance { Player = 0, Stance = (HeroStance)7 });
            m.Enqueue(new SetHeroFocus { Player = 0, Focus = (HeroFocus)9 });
            m.Enqueue(new SetHeroStance { Player = 0, Stance = (HeroStance)3 }); // the first value past Careful
            m.Enqueue(new SetHeroFocus { Player = 0, Focus = (HeroFocus)4 });    // the first value past Guard
            m.Enqueue(new SetHeroStance { Player = 5, Stance = HeroStance.Bold });
            m.Enqueue(new SetHeroFocus { Player = 5, Focus = HeroFocus.Guard });
            m.Enqueue(new SetHeroStance { Player = -1, Stance = HeroStance.Careful });
            m.Enqueue(new SetHeroFocus { Player = -1, Focus = HeroFocus.Hunt });
            Assert.DoesNotThrow(() => m.Tick());
            foreach (var h in heroes)
            {
                Assert.AreEqual(HeroStance.Steady, h.Stance);
                Assert.AreEqual(HeroFocus.Push, h.Focus);
            }

            m.Enqueue(new SetHeroStance { Player = 1, Stance = HeroStance.Careful });
            m.Enqueue(new SetHeroFocus { Player = 1, Focus = HeroFocus.Hunt });
            Assert.AreEqual(HeroStance.Steady, heroes[1].Stance, "not before the next tick");
            m.Tick();
            Assert.AreEqual(HeroStance.Careful, heroes[1].Stance);
            Assert.AreEqual(HeroFocus.Hunt, heroes[1].Focus);
            Assert.AreEqual(HeroStance.Steady, heroes[0].Stance, "the other town's hero is untouched");
            Assert.AreEqual(HeroFocus.Push, heroes[0].Focus);
        }

        static bool BeyondCentre(Vec2i p) { return p.X / 1000 + p.Y / 1000 > 95; }

        [Test]
        public void HeroPushesTheLane()
        {
            // Both heroes, no buildings placed, empty boards (so no creeps): player 0's hero walks the lane to the
            // centre or fights the enemy hero there.
            var m = TestWorld.NewMatch(1, MapLayout.OneLane);
            var s = m.State;
            var hp = new Dictionary<int, int>();
            bool past = false, hitBeyond = false;
            for (int t = 0; t < 900 && !past && !hitBeyond; t++)
            {
                hp.Clear();
                var beyond = new List<int>();
                foreach (var u in s.Units)
                    if (u.Owner == 1) { hp[u.Id] = u.Hp; if (BeyondCentre(u.Pos)) beyond.Add(u.Id); }
                m.Tick();
                var hero = HeroSystem.HeroUnit(s, 0);
                if (hero != null && BeyondCentre(hero.Pos)) past = true;
                foreach (int id in beyond)
                {
                    Unit now = null;
                    foreach (var u in s.Units) if (u.Id == id) now = u;
                    if (now == null || now.Hp < hp[id]) hitBeyond = true;
                }
            }
            Assert.IsTrue(past || hitBeyond, "player 0's hero reached the centre or fought beyond it");
        }
    }
}
