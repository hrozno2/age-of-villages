using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Meeting House round: on Badlands the six support buildings are boons of one Meeting House (prototype mode: the
    // rules a player would notice).
    public class MeetingHouseTests
    {
        static Match Badlands(string comp = TeamComps.Classic)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            return TestWorld.NewMatch(defs, MapLayout.Badlands, 5, 1, comp, comp);
        }

        // A finished, staffed Meeting House of the player's.
        static Building House(Match m, int player)
        {
            var at = TestWorld.Spot(m, player, Terrain.Dirt);
            var b = TestWorld.CompleteBuilding(m, player, m.Defs.support.house.id, at.X, at.Y);
            b.Assigned = 1; b.HandSet = true; b.Opened = true;
            m.Tick();
            Assert.Greater(b.Workers, 0, "the house is staffed");
            return b;
        }

        static void Pick(Match m, Building b, Boon boon) { m.Enqueue(new PickBoon { Player = b.Owner, BuildingId = b.Id, Boon = boon }); m.Tick(); }

        static void LevelUp(Match m, Building b)
        {
            m.Enqueue(new BuyLevel { Player = b.Owner, BuildingId = b.Id });
            int level = TownTech.Level(m.State, b);
            for (int i = 0; i < 2000 && TownTech.Level(m.State, b) == level; i++) m.Tick();
        }

        [Test]
        public void EachLevelGivesOnePickAndPicksArePermanent()
        {
            var m = Badlands();
            var s = m.State;
            var b = House(m, 0);
            Assert.AreEqual(1, SupportSystem.Unspent(s, m.Defs, 0), "level 1 comes with one pick");
            Assert.AreEqual(CallResult.NoTelegraph, TeamCalls.Check(s, m.Defs, 0, TeamCallKind.BackOff, 0));
            Pick(m, b, Boon.Telegraph);
            CollectionAssert.AreEqual(new[] { (int)Boon.Telegraph }, SupportSystem.Picks(s, 0));
            Assert.AreEqual(CallResult.Ok, TeamCalls.Check(s, m.Defs, 0, TeamCallKind.BackOff, 0), "the Telegraph boon makes team calls");
            Pick(m, b, Boon.Chapel);
            Assert.AreEqual(1, SupportSystem.Picks(s, 0).Count, "no second pick at level 1");

            // Level 2: its own price, the Town tier, and one more pick; a taken boon cannot be taken twice.
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            Assert.AreEqual(TechResult.NeedsTier, TownTech.CheckLevel(s, m.Defs, 0, b.Id));
            s.Tech.Players[0].HallTier = 2;
            long wood = s.Players[0].Wood, gold = s.Players[0].Gold;
            LevelUp(m, b);
            Assert.AreEqual(2, TownTech.Level(s, b));
            Assert.AreEqual(m.Defs.support.houseLevelWood[1] * 1000L, wood - s.Players[0].Wood, "the house's own level-2 wood");
            Assert.AreEqual(m.Defs.support.houseLevelGold[1] * 1000L, gold - s.Players[0].Gold, "the house's own level-2 gold");
            Assert.AreEqual(BoonResult.Taken, SupportSystem.CheckPick(s, m.Defs, 0, b.Id, Boon.Telegraph));
            Pick(m, b, Boon.Chapel);
            CollectionAssert.AreEqual(new[] { (int)Boon.Telegraph, (int)Boon.Chapel }, SupportSystem.Picks(s, 0));
            Assert.AreEqual(2, SupportSystem.LevelOf(s, m.Defs, 0, SupportSystem.Chapel), "a boon works at the house's level");
            Assert.AreEqual(2, SupportSystem.LevelOf(s, m.Defs, 0, SupportSystem.Telegraph), "the first boon grows with the house");
            Assert.AreEqual(TechResult.NeedsTier, TownTech.CheckLevel(s, m.Defs, 0, b.Id), "level 3 needs the Boomtown tier");
            Assert.AreEqual(BoonResult.NotOwned, SupportSystem.CheckPick(s, m.Defs, 1, b.Id, Boon.Bank));
        }

        [Test]
        public void TheDoctorsRoomShortensRespawnAndStopsWithTheHouse()
        {
            var m = Badlands();
            var s = m.State;
            var b = House(m, 0);
            Pick(m, b, Boon.DocsOffice);
            var h = Teams.At(s, 0, 0);
            var u = HeroSystem.HeroUnit(s, h);
            s.Units.Remove(u);
            h.UnitId = 0; h.Mode = HeroMode.Dead; h.RespawnTicks = 1000;
            TestWorld.Run(m, 100);
            Assert.AreEqual(1000 - 100 - m.Defs.support.docRespawnSpeedPercent[0], h.RespawnTicks, "the Doc's Office perk, from the boon");

            // The house burns: the boon stops. A new house starts at level 1 with the old first pick and no new pick.
            b.Hp = 0;
            m.Tick();
            Assert.IsNull(SupportSystem.House(s, m.Defs, 0));
            int before = h.RespawnTicks;
            TestWorld.Run(m, 100);
            Assert.AreEqual(before - 100, h.RespawnTicks, "no house, no boon");
            var again = House(m, 0);
            Assert.AreEqual(1, TownTech.Level(s, again));
            Assert.AreEqual(0, SupportSystem.Unspent(s, m.Defs, 0), "the old pick fills the new house's level 1");
            Assert.AreEqual(1, SupportSystem.LevelOf(s, m.Defs, 0, SupportSystem.DocsOffice));
        }

        [Test]
        public void OneHousePerTownAndTheOldSixOnlyOffBadlands()
        {
            var m = Badlands();
            var d = m.Defs;
            int house = SupportSystem.HouseDef(d);
            Assert.GreaterOrEqual(house, 0, "Badlands has the Meeting House");
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            Assert.AreEqual(PlacementResult.Retired, Placement.Validate(m.State, d, 0, DefIndex.Building(d, SupportSystem.Chapel), at));
            House(m, 0);
            Assert.AreEqual(PlacementResult.HouseCap, Placement.Validate(m.State, d, 0, house, TestWorld.Spot(m, 0, Terrain.Dirt)));

            var three = TestWorld.NewMatch(1, MapLayout.ThreeLanes, 1);
            Assert.IsFalse(SupportSystem.HouseOn(three.State, three.Defs));
            Assert.Less(SupportSystem.HouseDef(three.Defs), 0, "no Meeting House def off Badlands");
            var spot = new TilePos(0, 0);
            Assert.AreNotEqual(PlacementResult.Retired, Placement.Validate(three.State, three.Defs, 0, DefIndex.Building(three.Defs, SupportSystem.Chapel), spot));
        }

        [Test]
        public void PicksAreInTheChecksumAndReplay()
        {
            var a = Badlands();
            var b = Badlands();
            var ha = House(a, 0);
            House(b, 0);
            Assert.AreEqual(a.Checksum(), b.Checksum());
            Pick(a, ha, Boon.Bank);
            b.Tick();
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "a pick changes the checksum");
            Assert.AreEqual("PickBoon Boon=Bank BuildingId=" + ha.Id + " Player=0",
                CommandText.Write(new PickBoon { Player = 0, BuildingId = ha.Id, Boon = Boon.Bank }));
            var back = (PickBoon)CommandText.Parse(CommandText.Write(new PickBoon { Player = 0, BuildingId = ha.Id, Boon = Boon.Bank }));
            Assert.AreEqual(Boon.Bank, back.Boon);
        }

        [Test]
        public void TheBotPicksTheBoonsItsCompFits()
        {
            var m = Badlands("hardriders"); // best town focus: jungle
            var bot = new BotController(0, 1);
            int first = bot.BestBoon(m.State, m.Defs);
            Assert.That(first == (int)Boon.Telegraph || first == (int)Boon.Bank, "a jungle comp picks a jungle boon first");
            var r = Badlands("revival"); // best: sustain (the healer boons)
            int heal = new BotController(0, 1).BestBoon(r.State, r.Defs);
            Assert.That(heal == (int)Boon.DocsOffice || heal == (int)Boon.Chapel, "a sustain comp picks a healer boon first");
        }
    }
}
