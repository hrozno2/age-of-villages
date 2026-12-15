using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The Badlands railway along the arroyo: schedule, hits, no credit, heroes dodging, the Thunderbird's trestle.
    public class TrainTests
    {
        static Match Badlands(GameDefs d = null)
        {
            return TestWorld.NewMatch(d ?? TestWorld.LoadDefs(), MapLayout.Badlands, 5);
        }

        // Brings the next run forward so it starts `ticks` ticks from now (its warning has already begun).
        static void RunIn(Match m, int ticks)
        {
            var t = m.State.Lane.Train;
            t.NextRun = m.State.Tick + ticks;
        }

        static int Hits(Match m, int unitId)
        {
            int n = 0;
            foreach (var e in m.State.Lane.Train.Events) if (e.Kind == TrainEventKind.Hit && e.UnitId == unitId) n++;
            return n;
        }

        static Unit Creep(Match m, int owner, Vec2i at)
        {
            var u = new Unit { Id = m.State.NextEntityId++, Owner = owner, Def = 0, Slot = -1, Hp = 160, MaxHp = 160, Damage = 1, CooldownTicks = 10, Pos = at, Lane = 1, StunTicks = 100000 };
            m.State.Units.Add(u);
            return u;
        }

        // The main street crossing, where the diagonal lane meets the track at the map's centre.
        static Vec2i Crossing(Match m)
        {
            return TrainSystem.PointAt(m.State, TrainSystem.Length(m.State) / 2, 0);
        }

        [Test]
        public void TheTrainWarnsThenRunsOnScheduleAndOnlyOnBadlands()
        {
            var m = Badlands();
            var r = m.Defs.train;
            Assert.IsTrue(TrainSystem.Active(m.State, m.Defs));
            TestWorld.Run(m, r.firstRunTicks - r.warningTicks + 1);
            Assert.AreEqual(TrainPhase.Warning, m.State.Lane.Train.Phase);
            TestWorld.Run(m, r.warningTicks);
            Assert.AreEqual(TrainPhase.Running, m.State.Lane.Train.Phase);
            TestWorld.Run(m, 400);
            Assert.AreEqual(TrainPhase.Idle, m.State.Lane.Train.Phase);
            Assert.AreEqual(1, m.State.Lane.Train.Runs);
            Assert.AreEqual(-1, m.State.Lane.Train.Dir, "the next run comes back the other way");
            Assert.AreEqual(r.firstRunTicks + r.intervalTicks, m.State.Lane.Train.NextRun);

            var one = TestWorld.NewMatch(1, MapLayout.ThreeLanes, 1);
            Assert.IsFalse(TrainSystem.Active(one.State, one.Defs));
            TestWorld.Run(one, r.firstRunTicks + 200);
            Assert.AreEqual(0, one.State.Lane.Train.Events.Count);
        }

        [Test]
        public void ACreepOnTheCrossingIsHitPushedOffAndNobodyIsPaid()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            var creep = Creep(m, 0, Crossing(m));
            int before = m.State.Heroes[5].Xp;
            RunIn(m, 2);
            TestWorld.Run(m, 200);
            Assert.AreEqual(1, Hits(m, creep.Id));
            Assert.IsFalse(m.State.Units.Contains(creep), "160 hp is less than the train's hit: the creep died");
            Assert.AreEqual(before, m.State.Heroes[5].Xp);

            // A big unit survives and lands beside the track, off it.
            var m2 = Badlands();
            TestWorld.NoHeroes(m2);
            var big = Creep(m2, 1, Crossing(m2));
            big.Hp = big.MaxHp = 5000;
            RunIn(m2, 2);
            TestWorld.Run(m2, 200);
            Assert.AreEqual(1, Hits(m2, big.Id));
            Assert.AreEqual(5000 - m2.Defs.train.damageFlat - 5000 * m2.Defs.train.damagePercent / 100, big.Hp);
            TrainSystem.Project(m2.State, big.Pos, out _, out long across);
            Assert.Greater(System.Math.Abs(across), m2.Defs.train.halfWidth);
        }

        [Test]
        public void AHeroStepsOffTheTrackButAStunnedOneIsHitAndDiesWithoutCredit()
        {
            var m = Badlands();
            var s = m.State;
            var free = HeroSystem.HeroUnit(s, Teams.At(s, 0, 1));
            var stuck = HeroSystem.HeroUnit(s, Teams.At(s, 0, 2));
            free.Pos = Crossing(m);
            stuck.Pos = TrainSystem.PointAt(s, TrainSystem.Length(s) / 2 + 3000, 0);
            stuck.StunTicks = 100000;
            stuck.Hp = 100;
            var enemy = Teams.At(s, 1, 0);
            var enemyUnit = HeroSystem.HeroUnit(s, enemy);
            enemyUnit.Pos = TrainSystem.PointAt(s, TrainSystem.Length(s) / 2 + 3000, 4000);
            enemyUnit.StunTicks = 100000;
            int xp = enemy.Xp, purse = enemy.Purse;
            RunIn(m, 30);
            TestWorld.Run(m, 200);
            Assert.AreEqual(0, Hits(m, free.Id), "the free hero dodged");
            Assert.AreEqual(1, Hits(m, stuck.Id));
            Assert.AreEqual(HeroMode.Dead, Teams.At(s, 0, 2).Mode);
            Assert.AreEqual(xp, enemy.Xp, "no xp for a train kill");
            Assert.Less(enemy.Purse - purse, m.Defs.rules.heroPurseHero * 1000, "no bounty, only the passive purse");
        }

        // QA 2 M1: a camp's last monster killed by the train clears the camp but pays the nearby hero nothing.
        [Test]
        public void ATrainKilledMonsterPaysNobody()
        {
            var m = Badlands();
            var s = m.State;
            int camp = -1;
            for (int c = 0; c < s.Lane.Camps.Length && camp < 0; c++) if (!Camps.IsBoss(s, m.Defs, c)) camp = c;
            Assert.GreaterOrEqual(camp, 0);
            s.Units.RemoveAll(u => u.Owner == Camps.Neutral); // direct test writes: one monster of the camp, on the track
            s.Lane.Camps[camp].Up = true;
            var monster = Creep(m, Camps.Neutral, Crossing(m));
            monster.Slot = camp;
            monster.Lane = -1;
            var hero = Teams.At(s, 0, 0);
            var hu = HeroSystem.HeroUnit(s, hero);
            hu.Pos = TrainSystem.PointAt(s, TrainSystem.Length(s) / 2, 4000);
            hu.StunTicks = 100000;
            int xp = hero.Xp, purse = hero.Purse;
            RunIn(m, 2);
            TestWorld.Run(m, 200);
            Assert.AreEqual(1, Hits(m, monster.Id));
            Assert.IsFalse(s.Units.Contains(monster), "the train killed it");
            Assert.IsFalse(s.Lane.Camps[camp].Up, "the camp is cleared and will respawn");
            Assert.AreEqual(0, s.Lane.CampsCleared[0] + s.Lane.CampsCleared[1], "nobody is credited");
            Assert.AreEqual(xp, hero.Xp, "no xp");
            Assert.Less(hero.Purse - purse, m.Defs.rules.heroPurseHero * 1000, "no camp bounty, only the passive purse");
        }

        [Test]
        public void TheThunderbirdsHollowIsUnderTheTrestle()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m);
            var s = m.State;
            int boss = -1;
            for (int c = 0; c < s.Lane.Camps.Length; c++) if (Camps.IsBoss(s, m.Defs, c)) boss = c;
            Assert.GreaterOrEqual(boss, 0);
            var creep = Creep(m, 0, Camps.Centre(s, boss));
            RunIn(m, 2);
            TestWorld.Run(m, 200);
            Assert.AreEqual(0, Hits(m, creep.Id));
            Assert.AreEqual(160, creep.Hp);
        }
    }
}
