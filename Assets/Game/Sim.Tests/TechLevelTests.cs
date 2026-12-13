using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Hall tiers and building levels (stream C, task 1): bought with wood and gold, done after a number of ticks
    // while the building is complete and staffed. With nothing bought every number is what it was before.
    public class TechLevelTests
    {
        static Match NewMatch(GameDefs defs = null)
        {
            var m = defs == null ? TestWorld.NewMatch(1, MapLayout.OneLane) : TestWorld.NewMatch(defs, MapLayout.OneLane, 1);
            TestWorld.NoHeroes(m);
            return m;
        }

        // Direct test write: a finished building for the player on free grass in its zone.
        static Building Complete(Match m, string id, int player = 0)
        {
            var o = TestWorld.Spot(m, player, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, player, id, o.X, o.Y);
        }

        static Building Hall(Match m, int player)
        {
            int id = m.State.Occupancy.BuildingAt(m.State.Map.TownHalls[player]);
            return m.State.Buildings.Find(b => b.Id == id);
        }

        static TechPlayer Tech(Match m, int player) { return m.State.Tech.Players[player]; }

        // Direct test write: the building's tech entry at this level, made if it has none.
        static BuildingTech SetLevel(Match m, Building b, int level)
        {
            var e = TownTech.Entry(m.State, b.Id);
            if (e == null) { e = new BuildingTech { BuildingId = b.Id }; m.State.Tech.Buildings.Add(e); }
            e.Level = level;
            return e;
        }

        static void Staff(Match m, int player = 0)
        {
            m.State.Players[player].Population = 30; // direct test write: people to work
            m.State.Players[player].PopulationCap = 40;
        }

        static void AssertUnchanged(Match m, int player, int wood, int gold, string why)
        {
            Assert.AreEqual(wood * 1000, m.State.Players[player].Wood, why + ": wood unchanged");
            Assert.AreEqual(gold * 1000, m.State.Players[player].Gold, why + ": gold unchanged");
        }

        [Test]
        public void ANewTownIsTier1WithNoJobs()
        {
            var m = NewMatch();
            Assert.AreEqual(1, TownTech.HallTier(m.State, 0));
            Assert.AreEqual(1, TownTech.HallTier(m.State, 1));
            Assert.AreEqual(0, m.State.Tech.Buildings.Count);
            Assert.AreEqual(1, TownTech.Level(m.State, Hall(m, 0)));
            for (int p = 0; p < 2; p++)
            {
                Assert.AreEqual(18, Tech(m, p).Stars.Length);
                foreach (var star in Tech(m, p).Stars) Assert.AreEqual(1, star);
                Assert.AreEqual(m.Defs.tech.research.Count, Tech(m, p).Done.Length);
                Assert.AreEqual(-1, Tech(m, p).ForgeSlot);
            }
        }

        [Test]
        public void BuyingTownTakesWoodGoldAndTime()
        {
            var m = NewMatch();
            TestWorld.Give(m, 0, 500, 500, 500);
            m.Enqueue(new BuyHallTier { Player = 0 });
            m.Tick();
            Assert.AreEqual(300000, m.State.Players[0].Wood);
            Assert.AreEqual(250000, m.State.Players[0].Gold);
            TestWorld.Run(m, 898);
            Assert.AreEqual(1, TownTech.HallTier(m.State, 0), "899 ticks: not yet");
            m.Tick();
            Assert.AreEqual(2, TownTech.HallTier(m.State, 0), "900 ticks: Town");
            Assert.AreEqual(TechJob.None, TownTech.Entry(m.State, Hall(m, 0).Id).Job);
            Assert.AreEqual(1, TownTech.HallTier(m.State, 1), "the other town is untouched");
        }

        [Test]
        public void TierRefusals()
        {
            var max = NewMatch();
            TestWorld.Give(max, 0, 0, 1000, 1000);
            Tech(max, 0).HallTier = 3; // direct test write: Boomtown already
            Assert.AreEqual(TechResult.MaxTier, TownTech.CheckTier(max.State, max.Defs, 0));
            max.Enqueue(new BuyHallTier { Player = 0 });
            max.Tick();
            AssertUnchanged(max, 0, 1000, 1000, "MaxTier");
            Assert.AreEqual(3, TownTech.HallTier(max.State, 0));

            var busy = NewMatch();
            TestWorld.Give(busy, 0, 0, 1000, 1000);
            busy.Enqueue(new BuyHallTier { Player = 0 });
            busy.Tick();
            AssertUnchanged(busy, 0, 800, 750, "the first purchase is paid");
            Assert.AreEqual(TechResult.Busy, TownTech.CheckTier(busy.State, busy.Defs, 0));
            busy.Enqueue(new BuyHallTier { Player = 0 });
            busy.Tick();
            AssertUnchanged(busy, 0, 800, 750, "Busy charges nothing");

            var poor = NewMatch();
            TestWorld.Give(poor, 0, 0, 1000, 249);
            Assert.AreEqual(TechResult.CannotAfford, TownTech.CheckTier(poor.State, poor.Defs, 0));
            poor.Enqueue(new BuyHallTier { Player = 0 });
            poor.Tick();
            AssertUnchanged(poor, 0, 1000, 249, "CannotAfford");
            Assert.AreEqual(0, poor.State.Tech.Buildings.Count);
        }

        [Test]
        public void LevelTwoNeedsTown()
        {
            var m = NewMatch();
            var house = Complete(m, "house");
            TestWorld.Give(m, 0, 0, 1000, 1000);
            Assert.AreEqual(TechResult.NeedsTier, TownTech.CheckLevel(m.State, m.Defs, 0, house.Id));

            Tech(m, 0).HallTier = 2; // direct test write: Town
            Assert.AreEqual(TechResult.Ok, TownTech.CheckLevel(m.State, m.Defs, 0, house.Id));
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = house.Id });
            m.Tick();
            AssertUnchanged(m, 0, 970, 1000, "level 2 costs 30 wood");
            TestWorld.Run(m, 98);
            Assert.AreEqual(1, TownTech.Level(m.State, house), "99 ticks: not yet");
            m.Tick();
            Assert.AreEqual(2, TownTech.Level(m.State, house), "100 ticks: level 2");

            Assert.AreEqual(TechResult.NeedsTier, TownTech.CheckLevel(m.State, m.Defs, 0, house.Id), "level 3 needs Boomtown");
            Tech(m, 0).HallTier = 3;
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = house.Id });
            m.Tick();
            AssertUnchanged(m, 0, 920, 1000, "level 3 costs 50 wood");
            TestWorld.Run(m, 148);
            Assert.AreEqual(2, TownTech.Level(m.State, house), "149 ticks: not yet");
            m.Tick();
            Assert.AreEqual(3, TownTech.Level(m.State, house), "150 ticks: level 3");
        }

        [Test]
        public void LevelRefusals()
        {
            Match Town(out Building house)
            {
                var m = NewMatch();
                Staff(m);
                Tech(m, 0).HallTier = 3; // direct test write: every level open
                TestWorld.Give(m, 0, 0, 1000, 1000);
                house = Complete(m, "house");
                return m;
            }

            void Refused(Match m, int buildingId, TechResult expected, int wood = 1000, int gold = 1000)
            {
                Assert.AreEqual(expected, TownTech.CheckLevel(m.State, m.Defs, 0, buildingId), expected.ToString());
                m.Enqueue(new BuyLevel { Player = 0, BuildingId = buildingId });
                m.Tick();
                AssertUnchanged(m, 0, wood, gold, expected.ToString());
            }

            var a = Town(out _);
            Refused(a, 9999, TechResult.Unknown);

            var b = Town(out _);
            var theirs = Complete(b, "house", 1);
            Refused(b, theirs.Id, TechResult.NotOwned);

            var c = Town(out var site);
            site.Complete = false; // direct test write: still a site
            site.BuildProgress = 0;
            Refused(c, site.Id, TechResult.Unfinished);

            var d = Town(out _);
            Refused(d, Hall(d, 0).Id, TechResult.NoLevels);
            var laneTower = d.State.Buildings.Find(x => x.Owner == 0 && d.Defs.buildings[x.Def].laneTier > 0);
            Assert.IsNotNull(laneTower, "OneLane has lane towers");
            Refused(d, laneTower.Id, TechResult.NoLevels);

            var e = Town(out var top);
            SetLevel(e, top, 3);
            Refused(e, top.Id, TechResult.MaxLevel);

            var f = Town(out _);
            var sheriff = Complete(f, "sheriff");
            f.Tick();
            Assert.Greater(sheriff.Workers, 0, "the sheriff staffs itself");
            f.Enqueue(new SetWorkers { Player = 0, BuildingId = sheriff.Id, Count = 0 });
            f.Tick();
            Refused(f, sheriff.Id, TechResult.NeedsStaff);

            var g = Town(out var busy);
            g.Enqueue(new BuyLevel { Player = 0, BuildingId = busy.Id });
            g.Tick();
            Refused(g, busy.Id, TechResult.Busy, 970);

            var h = Town(out var dear);
            TestWorld.Give(h, 0, 0, 29, 1000);
            Refused(h, dear.Id, TechResult.CannotAfford, 29);
        }

        [Test]
        public void ALevelJobPausesWhileUnstaffed()
        {
            var m = NewMatch();
            Staff(m);
            Tech(m, 0).HallTier = 2;
            TestWorld.Give(m, 0, 0, 1000, 1000);
            var sheriff = Complete(m, "sheriff");
            m.Tick();
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = sheriff.Id });
            TestWorld.Run(m, 50);
            var e = TownTech.Entry(m.State, sheriff.Id);
            Assert.AreEqual(TechJob.Level, e.Job);
            Assert.AreEqual(150, e.JobTotal, "a sheriff's level 2 takes its buildTicks");
            Assert.AreEqual(50, e.JobTicks);

            m.Enqueue(new SetWorkers { Player = 0, BuildingId = sheriff.Id, Count = 0 });
            TestWorld.Run(m, 100);
            Assert.AreEqual(50, e.JobTicks, "no work without workers");

            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = sheriff.Id });
            TestWorld.Run(m, 99);
            Assert.AreEqual(1, TownTech.Level(m.State, sheriff), "99 more ticks: not yet");
            m.Tick();
            Assert.AreEqual(2, TownTech.Level(m.State, sheriff), "done 100 ticks after it is staffed again");
        }

        [Test]
        public void LevelsRaiseHousing()
        {
            var m = NewMatch();
            var house = Complete(m, "house");
            m.Tick();
            Assert.AreEqual(13, m.State.Players[0].PopulationCap, "8 from the hall, 5 from the house");
            SetLevel(m, house, 2);
            m.Tick();
            Assert.AreEqual(15, m.State.Players[0].PopulationCap, "level 2: 5 x 140%");
            Assert.AreEqual(7, TownTech.Housing(m.State, m.Defs, house));
            SetLevel(m, house, 3);
            m.Tick();
            Assert.AreEqual(17, m.State.Players[0].PopulationCap, "level 3: 5 x 180%");
        }

        [Test]
        public void LevelsRaiseOutput()
        {
            var m = NewMatch();
            Staff(m);
            var farm = Complete(m, "farm");
            m.Tick();
            Assert.AreEqual(2, farm.Workers);
            Assert.IsFalse(farm.Powered);
            Assert.AreEqual(60000, EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, farm));
            SetLevel(m, farm, 2);
            Assert.AreEqual(75000, EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, farm));
            SetLevel(m, farm, 3);
            Assert.AreEqual(90000, EconomySystem.BuildingOutputPerMinute(m.State, m.Defs, farm));
        }

        [Test]
        public void LevelsAddTokens()
        {
            var m = NewMatch();
            Staff(m);
            Tech(m, 0).HallTier = 2;
            TestWorld.Give(m, 0, 0, 1000, 1000);
            var sheriff = Complete(m, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            m.Tick();
            Assert.AreEqual(3, Board.TokensOwned(m.State, m.Defs, 0, deputy));
            Assert.AreEqual(3, Board.TokensPlaced(m.State, m.Defs, 0, deputy));

            m.Enqueue(new BuyLevel { Player = 0, BuildingId = sheriff.Id });
            TestWorld.Run(m, 150);
            Assert.AreEqual(2, TownTech.Level(m.State, sheriff));
            Assert.AreEqual(4, Board.TokensOwned(m.State, m.Defs, 0, deputy));
            Assert.AreEqual(4, Board.TokensPlaced(m.State, m.Defs, 0, deputy), "the fourth deputy enlists by itself");

            SetLevel(m, sheriff, 3);
            Assert.AreEqual(5, Board.TokensOwned(m.State, m.Defs, 0, deputy));
        }

        [Test]
        public void LevelsRaiseTowerDamage()
        {
            // ThreeLanes has no lane towers, so the open ground at (40, 40) is far from anything else that shoots.
            int Shot(int level)
            {
                var defs = TestWorld.LoadDefs();
                foreach (var u in defs.units) u.speed = 0;
                var m = TestWorld.NewMatch(defs, MapLayout.ThreeLanes, 1);
                TestWorld.NoHeroes(m);
                var tower = TestWorld.CompleteBuilding(m, 1, "watchtower", 40, 40);
                if (level > 1) SetLevel(m, tower, level);
                var target = TestWorld.SpawnUnit(m, 0, "deputy", new TilePos(44, 40));
                m.Tick();
                Assert.IsFalse(tower.Powered);
                return target.MaxHp - target.Hp;
            }
            Assert.AreEqual(12, Shot(1));
            Assert.AreEqual(15, Shot(2));
            Assert.AreEqual(18, Shot(3));
        }

        [Test]
        public void LevelsAddThirtyPercentHealth()
        {
            Building Raise(int hp)
            {
                var m = NewMatch();
                Staff(m);
                Tech(m, 0).HallTier = 2;
                TestWorld.Give(m, 0, 0, 1000, 1000);
                var sheriff = Complete(m, "sheriff");
                sheriff.Hp = hp; // direct test write
                Assert.AreEqual(600, TownTech.MaxHp(m.State, m.Defs, sheriff));
                m.Tick();
                m.Enqueue(new BuyLevel { Player = 0, BuildingId = sheriff.Id });
                TestWorld.Run(m, 150);
                Assert.AreEqual(2, TownTech.Level(m.State, sheriff));
                Assert.AreEqual(780, TownTech.MaxHp(m.State, m.Defs, sheriff));
                return sheriff;
            }
            Assert.AreEqual(780, Raise(600).Hp, "full health stays full");
            Assert.AreEqual(680, Raise(500).Hp, "a damaged one gains the same 180");
        }

        [Test]
        public void ALostBuildingTakesItsJobAndLevel()
        {
            var m = NewMatch();
            Staff(m);
            Tech(m, 0).HallTier = 3;
            TestWorld.Give(m, 0, 0, 1000, 1000);
            var sheriff = Complete(m, "sheriff");
            SetLevel(m, sheriff, 2);
            m.Tick();
            m.Enqueue(new BuyLevel { Player = 0, BuildingId = sheriff.Id });
            m.Tick();
            Assert.AreEqual(TechJob.Level, TownTech.Entry(m.State, sheriff.Id).Job);
            int wood = m.State.Players[0].Wood, gold = m.State.Players[0].Gold;

            sheriff.Hp = 0; // direct test write: destroyed
            TestWorld.Run(m, 2);
            Assert.IsFalse(m.State.Buildings.Contains(sheriff), "removed");
            Assert.IsNull(TownTech.Entry(m.State, sheriff.Id), "its entry went with it");
            Assert.AreEqual(wood, m.State.Players[0].Wood, "no refund");
            Assert.AreEqual(gold, m.State.Players[0].Gold, "no refund");
        }

        [Test]
        public void ATierGateRefusesPlacement()
        {
            var defs = TestWorld.LoadDefs();
            int stable = DefIndex.Building(defs, "stable");
            defs.buildings[stable].hallTier = 2;
            var m = NewMatch(defs);
            TestWorld.Give(m, 0, 0, 1000, 1000);
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            Assert.AreEqual(PlacementResult.NeedsTier, Placement.Validate(m.State, m.Defs, 0, stable, at));
            Tech(m, 0).HallTier = 2;
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, stable, at));
        }

        [Test]
        public void TierAndLevelsAreInTheChecksum()
        {
            Match Pair(out Building house)
            {
                var m = NewMatch();
                house = TestWorld.CompleteBuilding(m, 0, "house", 20, 20);
                SetLevel(m, house, 2);
                return m;
            }
            var a = Pair(out _);
            var b = Pair(out var houseB);
            Assert.AreEqual(a.Checksum(), b.Checksum(), "identical matches agree");

            Tech(b, 0).HallTier = 2;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "HallTier");
            Tech(b, 0).HallTier = 1;
            Assert.AreEqual(a.Checksum(), b.Checksum());

            TownTech.Entry(b.State, houseB.Id).Level = 3;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "Level");
            TownTech.Entry(b.State, houseB.Id).Level = 2;

            TownTech.Entry(b.State, houseB.Id).JobTicks = 7;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "JobTicks");
        }

        [Test]
        public void TechDefsValidate()
        {
            CollectionAssert.IsEmpty(DefIndex.Validate(TestWorld.LoadDefs()), "the shipped defs");

            void OneError(System.Action<GameDefs> tweak, string what)
            {
                var d = TestWorld.LoadDefs();
                tweak(d);
                var errors = DefIndex.Validate(d);
                Assert.AreEqual(1, errors.Count, what + ": " + string.Join("; ", errors));
                StringAssert.StartsWith("tech.", errors[0]);
            }

            OneError(d => d.tech.levelCostPercent.RemoveAt(2), "levelCostPercent of the wrong length");
            OneError(d => d.tech.levelCostPercent[0] = 10, "levelCostPercent's first entry above 0");
            OneError(d => d.tech.hallTiers[0].costGold = 5, "a cost on the first hall tier");
            OneError(d => d.buildings[DefIndex.Building(d, "stable")].hallTier = 4, "hallTier above the last tier");
        }
    }
}
