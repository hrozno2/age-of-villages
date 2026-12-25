using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The next-step line suggests the University, Monastery, Jail and Railroad Station when they are the useful next thing.</summary>
    public class StreamStepPlacesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        // Places the building at the first tile round the hall that takes it, finishes and staffs it.
        internal static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        var b = m.State.Buildings.Last(x2 => x2.Owner == player && x2.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        b.Complete = true;
                        b.Hp = TownTech.MaxHp(m.State, m.Defs, b);
                        b.Workers = m.Defs.buildings[def].workers;
                        m.State.Builders[player].Queue.Clear();
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        // A town with its basics done, money to spend and the hall at this tier.
        static Match Town(int tier, bool basics = true)
        {
            var m = New();
            foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; }
            m.State.Tech.Players[0].HallTier = tier;
            foreach (var id in basics ? new[] { "sheriff", "homestead", "lumbercamp", "mine", "house" } : new[] { "sheriff", "homestead", "lumbercamp" }) Put(m, 0, id);
            var pl = m.State.Players[0];
            if (pl.Population > pl.PopulationCap - 3) pl.Population = pl.PopulationCap - 3; // room enough: no House first
            return m;
        }

        static void TakeRelics(Match m) { foreach (var r in m.State.HouseRules.Relics) r.Carrier = 0; }

        static string Next(Match m)
        {
            var step = StreamStep.For(m.State, m.Defs, 0);
            Assert.LessOrEqual((step.Text ?? "").Length, step.Saving && step.Kind != StepKind.Hall ? 140 : 83, "four lines at most, beside its button: " + step.Text);
            return step.Kind == StepKind.Build ? m.Defs.buildings[step.Subject].id : step.Kind.ToString();
        }

        [Test]
        public void TheUniversityComesOnceThreeTurretsStandAtTierTwo()
        {
            var m = Town(2);
            TakeRelics(m);
            Put(m, 0, "watchtower"); Put(m, 0, "watchtower");
            Assert.AreNotEqual("university", Next(m), "two turrets");
            Put(m, 0, "watchtower");
            Assert.AreEqual("university", Next(m));
            m.State.Tech.Players[0].HallTier = 1;
            Assert.AreNotEqual("university", Next(m), "tier one");
            m.State.Tech.Players[0].HallTier = 2;
            Put(m, 0, "university");
            Assert.AreNotEqual("university", Next(m), "already has one");
        }

        [Test]
        public void TheMonasteryComesWhileARelicLiesFree()
        {
            var m = Town(2);
            Assert.IsTrue(m.State.HouseRules.Relics.Count > 0);
            Assert.AreEqual("monastery", Next(m));
            TakeRelics(m);
            Assert.AreNotEqual("monastery", Next(m), "no relic free");
        }

        [Test]
        public void TheJailComesAtTierTwo()
        {
            var m = Town(2);
            TakeRelics(m);
            Assert.AreEqual("jail", Next(m));
            m.State.Tech.Players[0].HallTier = 1;
            Assert.AreNotEqual("jail", Next(m), "tier one");
        }

        [Test]
        public void TheRailroadStationComesAtTierThreeWithSpareGold()
        {
            var m = Town(3);
            TakeRelics(m);
            Put(m, 0, "jail");
            Assert.AreEqual("railstation", Next(m));
            int def = DefIndex.Building(m.Defs, "railstation");
            FactionSystem.BuildingCost(m.State, m.Defs, 0, def, out int wood, out int gold);
            m.State.Players[0].Gold = (gold + 50) * 1000;
            Assert.AreNotEqual("railstation", Next(m), "no gold to spare");
            m.State.Players[0].Gold = 5000000;
            m.State.Tech.Players[0].HallTier = 2;
            Assert.AreNotEqual("railstation", Next(m), "tier two");
        }

        [Test]
        public void TheBasicsComeBeforeTheNewBuildings()
        {
            var m = Town(3, basics: false);
            Assert.AreEqual("mine", Next(m));
        }

        // The new-player round of 24 December: a town with 8 of 8 people and free workers got no House offered, and its Hero
        // Shop, which waits for 12 people, stayed shut for the whole match.
        [Test]
        public void AFullTownIsToldToBuildAHouseWhileTheHeroShopWaits()
        {
            var m = Town(1, basics: false);
            Put(m, 0, "mine");
            var p = m.State.Players[0];
            Assert.AreEqual(m.Defs.shop.botStaffPopulation, ShopSystem.OpensAt(m.State, m.Defs, 0), "the shop waits for people");
            Assert.Greater(ShopSystem.OpensAt(m.State, m.Defs, 0), p.PopulationCap);
            p.Population = p.PopulationCap;
            Assert.Greater(EconomySystem.FreeWorkers(m.State, m.Defs, 0), 0);
            Assert.AreEqual("house", Next(m));
            StringAssert.Contains("Hero Shop opens at 12", StreamStep.For(m.State, m.Defs, 0).Text);
        }

        [Test]
        public void TheShopOpensWithEnoughPeopleOrByPriority()
        {
            var m = Town(1);
            m.Enqueue(new SetPriority { Player = 0, BuildingId = m.State.Shop.Players[0].BuildingId, On = true });
            m.Tick();
            Assert.AreEqual(0, ShopSystem.OpensAt(m.State, m.Defs, 0), "Priority opens it");
            m = Town(1);
            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation;
            m.Tick();
            Assert.AreEqual(0, ShopSystem.OpensAt(m.State, m.Defs, 0), "enough people open it");
        }

        // A town whose next step is the Hall's next level: 200 wood and 250 gold.
        static Match HallNext(bool market)
        {
            var m = Town(1);
            foreach (var id in new[] { "range", "stable" }) Put(m, 0, id);
            if (market) Put(m, 0, MarketSystem.MarketId);
            Assert.AreEqual("Hall", Next(m));
            return m;
        }

        [Test]
        public void WithOnlyWoodShortTheLineBuysItOnceTheGoldLeftOverPaysForIt()
        {
            var m = HallNext(true);
            var p = m.State.Players[0];
            var hall = TownTech.TierPrice(m.Defs, 2);
            int price = MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood, 2);
            p.Wood = 0;
            p.Gold = (hall.Gold + price) * 1000 - 1;
            var step = StreamStep.For(m.State, m.Defs, 0);
            Assert.IsTrue(step.Kind == StepKind.Hall && step.Saving, "the gold for the Hall itself is not spent on wood: " + step.Text);
            p.Gold += 1;
            step = StreamStep.For(m.State, m.Defs, 0);
            Assert.AreEqual("Buy", Next(m), step.Text);
            Assert.AreEqual("Town Hall level 2 (Town): 200 wood to go. Your gold buys it.", step.Text);
            Assert.AreEqual(2, step.Subject, "two lots");
            Assert.IsFalse(step.Saving, "the button works");
            for (int i = 0; i < step.Subject; i++) m.Enqueue(new Trade { Player = 0, MarketId = MarketSystem.FirstMarket(m.State, m.Defs, 0).Id, Give = Resource.Gold, Get = Resource.Wood });
            m.Tick();
            step = StreamStep.For(m.State, m.Defs, 0);
            Assert.IsTrue(step.Kind == StepKind.Hall && !step.Saving, "what it buys pays for the Hall: " + step.Text);
        }

        [Test]
        public void WithoutAMarketplaceTheLineBuildsOneWhenTheGoldWouldPay()
        {
            var m = HallNext(false);
            var p = m.State.Players[0];
            p.Wood = 150000; p.Gold = 1000000;
            Assert.AreEqual(MarketSystem.MarketId, Next(m));
            p.Gold = TownTech.TierPrice(m.Defs, 2).Gold * 1000;
            Assert.AreEqual("Hall", Next(m), "no gold to spare for wood");
            p.Gold = 1000000; p.Wood = 100000;
            Assert.AreEqual("Hall", Next(m), "too little wood for a Marketplace");
            // 20 wood short, and the Marketplace takes 120 of the 180: its wood has to be bought back too.
            FactionSystem.BuildingCost(m.State, m.Defs, 0, DefIndex.Building(m.Defs, MarketSystem.MarketId), out int wood, out int gold);
            int lot = MarketSystem.Lot(m.State, m.Defs), lots = (20 + wood + lot - 1) / lot;
            p.Wood = 180000;
            p.Gold = (TownTech.TierPrice(m.Defs, 2).Gold + gold + MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood, lots)) * 1000 - 1;
            Assert.AreEqual("Hall", Next(m), "a Marketplace would set the town back");
            p.Gold += 1;
            Assert.AreEqual(MarketSystem.MarketId, Next(m));
        }

        [Test]
        public void TheShopCraftsByItselfFromTheStart()
        {
            var m = New();
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.IsTrue(ShopSystem.Of(m.State, 0).Auto);
        }

        [Test]
        public void AnItemPickedByHandComesNext()
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            for (int i = 0; i < 3; i++) m.Tick();
            foreach (var p in m.State.Players) { p.Wood = p.Gold = 5000000; p.Population = m.Defs.shop.botStaffPopulation; } // the shop is open
            int knife = m.Defs.shop.items.FindIndex(x => x.id == "trailknife"), coat = m.Defs.shop.items.FindIndex(x => x.id == "dustercoat"), spurs = m.Defs.shop.items.FindIndex(x => x.id == "spurs");
            var hall = m.State.Map.TownHalls[0];
            foreach (var id in new[] { "smithy", "stable" })
            {
                int def = DefIndex.Building(m.Defs, id);
                bool done = false;
                for (int r = 4; r < 14 && !done; r++)
                    for (int y = -r; y <= r && !done; y++)
                        for (int x = -r; x <= r && !done; x++)
                            if (Placement.Validate(m.State, m.Defs, 0, def, new TilePos(hall.X + x, hall.Y + y)) == PlacementResult.Ok) { TestWorld.CompleteBuilding(m, 0, id, hall.X + x, hall.Y + y); done = true; }
            }
            m.Tick();
            var sp = ShopSystem.Of(m.State, 0);
            sp.Auto = false;
            sp.Queue.Clear(); sp.QueueFor.Clear();
            m.Enqueue(new QueueCraft { Player = 0, Item = knife }); m.Tick();
            m.Enqueue(new QueueCraft { Player = 0, Item = coat }); m.Tick();
            m.Enqueue(new QueueCraft { Player = 0, Item = spurs }); m.Tick();
            CollectionAssert.AreEqual(new[] { knife, spurs, coat }, sp.Queue.Take(3).ToArray(), "the last pick comes right after the one being made");
        }
    }
}
