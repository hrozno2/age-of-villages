using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class HeroTests
    {
        static Unit HeroOf(Match m, int player)
        {
            Unit found = null;
            foreach (var u in m.State.Units)
                if (u.IsHero && u.Owner == player) { Assert.IsNull(found, "exactly one hero per town"); found = u; }
            Assert.IsNotNull(found);
            return found;
        }

        [TestCase(MapLayout.ThreeLanes)]
        [TestCase(MapLayout.OneLane)]
        public void EachTownStartsWithItsHero(MapLayout layout)
        {
            var m = TestWorld.NewMatch(1, layout);
            var s = m.State;
            int heroes = 0;
            foreach (var u in s.Units) if (u.IsHero) heroes++;
            Assert.AreEqual(2, heroes);
            for (int p = 0; p < 2; p++)
            {
                var u = HeroOf(m, p);
                Assert.AreEqual(-1, u.Def);
                Assert.AreEqual(-1, u.Slot);
                Assert.AreEqual(900, u.Hp);
                Assert.AreEqual(900, u.MaxHp);
                Assert.AreEqual(32, u.Damage);
                Assert.AreEqual(8, u.CooldownTicks);
                Assert.AreEqual(s.Builders[p].Pos, u.Pos, "on the builder's start tile centre");
                var h = Teams.At(s, p, 0);
                Assert.AreEqual(u.Id, h.UnitId);
                Assert.AreEqual(p, h.Owner);
                Assert.AreEqual(1, h.Level);
                Assert.AreEqual(0, h.Xp);
                Assert.AreEqual(0, h.Purse);
                Assert.AreEqual(HeroMode.Lane, h.Mode);
                Assert.AreEqual(HeroStance.Steady, h.Stance);
                Assert.AreEqual(HeroFocus.Push, h.Focus);
                Assert.AreEqual(Targets.EnemyTown(s), h.Goal);
            }
        }

        [Test]
        public void UnitStatsReadsHeroAndCreepDefs()
        {
            var m = TestWorld.NewMatch();
            var s = m.State;
            Assert.AreSame(m.Defs.heroes[0].unit, UnitStats.Of(s, m.Defs, HeroOf(m, 0)));

            var deputy = new Unit { Id = s.NextEntityId++, Owner = 0, Def = DefIndex.Unit(m.Defs, "deputy"), Slot = 0, Hp = 1, MaxHp = 1 };
            s.Units.Add(deputy);
            Assert.AreSame(m.Defs.units[deputy.Def], UnitStats.Of(s, m.Defs, deputy));
        }

        static bool Changed(System.Action<Match> change)
        {
            var m = TestWorld.NewMatch();
            ulong before = m.Checksum();
            change(m);
            return before != m.Checksum();
        }

        [Test]
        public void ChecksumCoversHeroState()
        {
            var changes = new System.Collections.Generic.Dictionary<string, System.Action<Match>>
            {
                { "Level", m => Teams.At(m.State, 1, 0).Level++ },
                { "Xp", m => Teams.At(m.State, 1, 0).Xp++ },
                { "Purse", m => Teams.At(m.State, 1, 0).Purse++ },
                { "PurseRemainder", m => Teams.At(m.State, 1, 0).PurseRemainder++ },
                { "RespawnTicks", m => Teams.At(m.State, 1, 0).RespawnTicks++ },
                { "RegenRemainder", m => Teams.At(m.State, 1, 0).RegenRemainder++ },
                { "SaloonCooldown", m => Teams.At(m.State, 1, 0).SaloonCooldown++ },
                { "Mode", m => Teams.At(m.State, 1, 0).Mode = HeroMode.Fight },
                { "Stance", m => Teams.At(m.State, 1, 0).Stance = HeroStance.Bold },
                { "Focus", m => Teams.At(m.State, 1, 0).Focus = HeroFocus.Guard },
                { "AggroTicks", m => Teams.At(m.State, 1, 0).AggroTicks++ },
                { "Goal", m => Teams.At(m.State, 1, 0).Goal++ },
                { "UnitId", m => Teams.At(m.State, 1, 0).UnitId++ },
                { "IsHero", m => HeroOf(m, 1).IsHero = false },
            };
            foreach (var kv in changes)
                Assert.IsTrue(Changed(kv.Value), kv.Key + " must change the checksum");
        }

        // A match where nothing but the test moves: no waves, heroes that stand still.
        static Match Quiet(MapLayout layout = MapLayout.ThreeLanes)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.heroes[0].unit.speed = 0;
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(layout, 1), Seed = 1 }, defs);
        }

        // An enemy-side deputy (owner 1 unless given) that is dead on the next tick, `tiles` east of the point.
        static Unit DyingDeputy(Match m, int owner, Vec2i from, int tiles)
        {
            var u = TestWorld.SpawnUnit(m, owner, "deputy", new TilePos(0, 0));
            u.Pos = new Vec2i(from.X + tiles * 1000, from.Y);
            u.Hp = 0;
            return u;
        }

        [Test]
        public void EnemyCreepDyingNearbyGivesXpAndPurse()
        {
            var m = Quiet();
            var h0 = Teams.At(m.State, 0, 0);
            var at = HeroOf(m, 0).Pos;
            DyingDeputy(m, 1, at, 5);
            m.Tick();
            Assert.AreEqual(20, h0.Xp);
            Assert.AreEqual(6000 + 16, h0.Purse, "6 gold plus one tick of the passive purse");
        }

        [Test]
        public void EnemyCreepDyingFarOrOwnOrByItsOwnHeroGivesNothing()
        {
            var m = Quiet();
            var h = m.State.Heroes;
            var at = HeroOf(m, 0).Pos;
            DyingDeputy(m, 1, at, 7);                    // too far from hero 0
            DyingDeputy(m, 0, at, 2);                    // own creep next to hero 0
            DyingDeputy(m, 1, HeroOf(m, 1).Pos, 2);      // player 1's own creep next to player 1's hero
            m.Tick();
            Assert.AreEqual(0, h[0].Xp);
            Assert.AreEqual(0, h[1].Xp);
            Assert.AreEqual(16, h[0].Purse, "only the passive purse");
            Assert.AreEqual(16, h[1].Purse);
        }

        [Test]
        public void EnemyHeroDyingNearbyGives150XpAnd120Gold()
        {
            var m = Quiet();
            var s = m.State;
            var killer = HeroOf(m, 0);
            var victim = HeroOf(m, 1);
            Teams.At(s, 1, 0).Xp = 40; Teams.At(s, 1, 0).Purse = 7000;
            victim.Pos = new Vec2i(killer.Pos.X + 3000, killer.Pos.Y);
            victim.Hp = 0;
            m.Tick();
            Assert.AreEqual(150, Teams.At(s, 0, 0).Xp);
            Assert.AreEqual(120000 + 16, Teams.At(s, 0, 0).Purse);
            Assert.AreEqual(2, Teams.At(s, 0, 0).Level);
            Assert.AreEqual(HeroMode.Dead, Teams.At(s, 1, 0).Mode);
            Assert.AreEqual(0, Teams.At(s, 1, 0).UnitId);
            Assert.AreEqual(40, Teams.At(s, 1, 0).Xp, "the dead hero keeps its xp");
            Assert.AreEqual(7000 + 16, Teams.At(s, 1, 0).Purse, "and its purse");
        }

        [Test]
        public void HeroesDyingTogetherRewardNeitherOther()
        {
            var m = Quiet();
            var s = m.State;
            HeroOf(m, 1).Pos = HeroOf(m, 0).Pos;
            HeroOf(m, 0).Hp = 0; HeroOf(m, 1).Hp = 0;
            m.Tick();
            Assert.AreEqual(0, Teams.At(s, 0, 0).Xp);
            Assert.AreEqual(0, Teams.At(s, 1, 0).Xp);
        }

        [Test]
        public void EnemyBuildingDestroyedNearbyGives60Xp()
        {
            var m = Quiet();
            var s = m.State;
            var hero = HeroOf(m, 0);
            var tile = new TilePos(hero.Pos.X / 1000 + 3, hero.Pos.Y / 1000);
            var farm = TestWorld.CompleteBuilding(m, 1, "farm", tile.X, tile.Y);
            farm.Hp = 0;
            m.Tick();
            Assert.AreEqual(60, Teams.At(s, 0, 0).Xp);
            Assert.AreEqual(0, Teams.At(s, 1, 0).Xp);

            var far = TestWorld.CompleteBuilding(m, 1, "farm", tile.X + 12, tile.Y);
            far.Hp = 0;
            m.Tick();
            Assert.AreEqual(60, Teams.At(s, 0, 0).Xp, "a building outside 6 tiles gives nothing");
        }

        [Test]
        public void LevelsFollowTheCurve()
        {
            var m = Quiet();
            var h = Teams.At(m.State, 0, 0);
            var u = HeroOf(m, 0);
            u.Hp = 500;
            HeroRewards.AddXp(m.State, m.Defs, h, 99);
            Assert.AreEqual(1, h.Level);
            HeroRewards.AddXp(m.State, m.Defs, h, 1);
            Assert.AreEqual(2, h.Level);
            Assert.AreEqual(900 * 112 / 100, u.MaxHp);
            Assert.AreEqual(500 + 1008 * 30 / 100, u.Hp, "one level, one 30% heal");

            HeroRewards.AddXp(m.State, m.Defs, h, 50);   // 150, still level 2
            Assert.AreEqual(2, h.Level);
            HeroRewards.AddXp(m.State, m.Defs, h, 1000); // 1150: past 1000, short of 1350
            Assert.AreEqual(6, h.Level);
            Assert.AreEqual(900 * 160 / 100, u.MaxHp);
            Assert.AreEqual(32 * 150 / 100, u.Damage);
            Assert.LessOrEqual(u.Hp, u.MaxHp);

            HeroRewards.AddXp(m.State, m.Defs, h, 100000);
            Assert.AreEqual(10, h.Level);
            Assert.AreEqual(900 * 208 / 100, u.MaxHp);
            Assert.AreEqual(32 * 190 / 100, u.Damage);
            Assert.AreEqual(101150, h.Xp);
        }

        [Test]
        public void EachLevelIsHealedOnceAndMaxHpNeverCompounds()
        {
            var m = Quiet();
            var h = Teams.At(m.State, 0, 0);
            var u = HeroOf(m, 0);
            u.Hp = 100;
            HeroRewards.AddXp(m.State, m.Defs, h, 450); // levels 2, 3, 4 in one award
            Assert.AreEqual(4, h.Level);
            int expected = 100;
            for (int level = 2; level <= 4; level++)
            {
                int maxHp = 900 * (100 + 12 * (level - 1)) / 100;
                expected = System.Math.Min(maxHp, expected + maxHp * 30 / 100);
            }
            Assert.AreEqual(expected, u.Hp);
            Assert.AreEqual(900 * 136 / 100, u.MaxHp);
        }

        [Test]
        public void DeadHeroRespawnsAfterItsTimer()
        {
            var m = Quiet();
            var s = m.State;
            var h = Teams.At(s, 0, 0);
            HeroRewards.AddXp(s, m.Defs, h, 250);
            Assert.AreEqual(3, h.Level);
            var oldUnit = HeroOf(m, 0);
            int oldId = oldUnit.Id;
            var spawnPos = s.Builders[0].Pos; // the builder, idle here, stands on the same tile

            oldUnit.Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, h.Mode);
            Assert.AreEqual(0, h.UnitId);
            Assert.AreEqual(100 + 40 * 3, h.RespawnTicks);
            foreach (var u in s.Units) Assert.IsFalse(u.IsHero && u.Owner == 0);

            // Enemy units on the spawn tile must not stop it; they hit for nothing.
            for (int i = 0; i < 3; i++)
            {
                var e = TestWorld.SpawnUnit(m, 1, "deputy", new TilePos(0, 0));
                e.Pos = spawnPos; e.Hp = 100000; e.MaxHp = 100000; e.Damage = 0;
                m.Defs.units[e.Def].speed = 0; // they stay on the spawn tile
            }

            TestWorld.Run(m, 219);
            Assert.IsNull(HeroSystem.HeroUnit(s, Teams.At(s, 0, 0)), "still dead one tick early");
            m.Tick();
            var back = HeroSystem.HeroUnit(s, Teams.At(s, 0, 0));
            Assert.IsNotNull(back);
            Assert.AreNotEqual(oldId, back.Id);
            Assert.AreEqual(back.Id, h.UnitId);
            Assert.AreEqual(spawnPos, back.Pos);
            Assert.AreEqual(900 * 124 / 100, back.MaxHp);
            Assert.AreEqual(back.MaxHp, back.Hp);
            Assert.AreEqual(32 * 120 / 100, back.Damage);
            Assert.AreEqual(3, h.Level);
            Assert.AreNotEqual(HeroMode.Dead, h.Mode);
            Assert.AreEqual(0, h.RespawnTicks);
        }

        [Test]
        public void PurseGrowsTenAMinute()
        {
            var m = Quiet();
            HeroOf(m, 1).Hp = 0; // one hero dies at once and respawns after 140 ticks; the purse grows throughout
            TestWorld.Run(m, 600);
            Assert.AreEqual(10000, Teams.At(m.State, 0, 0).Purse);
            Assert.AreEqual(10000, Teams.At(m.State, 1, 0).Purse);
        }

        [Test]
        public void RegenIsSlowInTheFieldAndFastAtHome()
        {
            var m = Quiet();
            var s = m.State;
            var hero = HeroOf(m, 0);
            var far = new Vec2i(s.Map.Width * 500, s.Map.Height * 500); // the map centre, out of both zones
            hero.Pos = far;
            Assert.IsFalse(Defence.InZone(s, m.Defs, 1, far));
            Assert.IsFalse(Defence.InZone(s, m.Defs, 0, far));
            hero.Hp = 450;
            TestWorld.Run(m, 600);
            Assert.That(hero.Hp, Is.InRange(450 + 54 - 1, 450 + 54 + 1));

            hero.Pos = Defence.HallCentre(s, m.Defs, 0);
            hero.Hp = 100;
            Teams.At(s, 0, 0).RegenRemainder = 0;
            TestWorld.Run(m, 600);
            Assert.That(hero.Hp, Is.InRange(100 + 540 - 1, 100 + 540 + 1));

            hero.Hp = 800;
            TestWorld.Run(m, 600);
            Assert.AreEqual(900, hero.Hp, "capped at max hp");
        }

        // A complete Saloon owned by `player`, 1 tile off the given hero's tile (which may be the other player's hero).
        static Building Saloon(Match m, int player, bool staffed, int besideHero = -1)
        {
            var hero = HeroOf(m, besideHero < 0 ? player : besideHero);
            var b = TestWorld.CompleteBuilding(m, player, "saloon", hero.Pos.X / 1000 + 1, hero.Pos.Y / 1000 + 1);
            b.Workers = staffed ? 1 : 0;
            return b;
        }

        // Keeps the Saloon's staffing as the test wants it; EconomySystem would otherwise assign people itself.
        static void Settle(Match m, Building b, bool staffed)
        {
            b.HandSet = true;
            b.Assigned = staffed ? 1 : 0;
        }

        [Test]
        public void SaloonHealsToFull()
        {
            var m = Quiet();
            var s = m.State;
            var hero = HeroOf(m, 0);
            var saloon = Saloon(m, 0, true);
            Settle(m, saloon, true);
            hero.Hp = 300;
            m.Tick();
            Assert.AreEqual(900, hero.Hp);
            Assert.AreEqual(600, Teams.At(s, 0, 0).SaloonCooldown);

            hero.Hp = 300;
            TestWorld.Run(m, 100);
            Assert.Less(hero.Hp, 900 - 100, "no second heal inside the cooldown");
        }

        [Test]
        public void SaloonHealsAgainAfterTheCooldown()
        {
            var m = Quiet();
            var hero = HeroOf(m, 0);
            var saloon = Saloon(m, 0, true);
            Settle(m, saloon, true);
            hero.Hp = 300;
            m.Tick();
            hero.Hp = 300;
            TestWorld.Run(m, 600);
            Assert.AreEqual(900, hero.Hp);
        }

        [Test]
        public void EnemyOrUnstaffedSaloonDoesNotHeal()
        {
            var m = Quiet();
            var hero = HeroOf(m, 0);
            var theirs = Saloon(m, 1, true, 0);       // player 1's, beside hero 0
            Settle(m, theirs, true);
            hero.Hp = 300;
            m.Tick();
            Assert.Less(hero.Hp, 400);

            var m2 = Quiet();
            var hero2 = HeroOf(m2, 0);
            var empty = Saloon(m2, 0, false);
            Settle(m2, empty, false);
            hero2.Hp = 300;
            m2.Tick();
            Assert.Less(hero2.Hp, 400);

            var far = Quiet();
            var hero3 = HeroOf(far, 0);
            var saloon = Saloon(far, 0, true);
            Settle(far, saloon, true);
            hero3.Pos = new Vec2i(hero3.Pos.X + 6000, hero3.Pos.Y);
            hero3.Hp = 300;
            far.Tick();
            Assert.Less(hero3.Hp, 400, "outside 2 tiles");
        }

        [Test]
        public void ResignWhileTheHeroIsDead()
        {
            var m = Quiet();
            HeroOf(m, 0).Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, Teams.At(m.State, 0, 0).Mode);
            m.Enqueue(new Resign { Player = 0 });
            Assert.DoesNotThrow(() => TestWorld.Run(m, 10));
            Assert.AreEqual(Winner.Player1, m.State.Winner);
        }

        [Test]
        public void NoHeroesKeepsHeroesOut()
        {
            var m = TestWorld.NewMatch();
            TestWorld.NoHeroes(m);
            TestWorld.Run(m, 1000);
            foreach (var u in m.State.Units) Assert.IsFalse(u.IsHero);
        }
    }
}
