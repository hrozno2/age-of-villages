using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class MarketTests
    {
        // Consumption and growth are off, so stocks move only by what a test does; nothing produces without a farm,
        // sawmill or mine.
        static Match NewMatch()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1_000_000_000;
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        // A finished, staffed marketplace for the player (direct test write), after one tick to staff it.
        static Building Market(Match m, int player = 0)
        {
            var o = TestWorld.Spot(m, player, Terrain.Grass);
            var b = TestWorld.CompleteBuilding(m, player, MarketSystem.MarketId, o.X, o.Y);
            m.Tick();
            Assert.AreEqual(1, b.Workers, "staffed");
            return b;
        }

        static void Trade(Match m, Building market, Resource give, Resource get, int player = 0)
        {
            m.Enqueue(new Trade { Player = player, MarketId = market.Id, Give = give, Get = get });
        }

        static PlayerState P(Match m, int player = 0) { return m.State.Players[player]; }

        [Test] public void MarketDefMatchesTheDesign()
        {
            var d = TestWorld.LoadDefs();
            var b = d.buildings[DefIndex.Building(d, MarketSystem.MarketId)];
            Assert.AreEqual("Marketplace", b.name);
            Assert.AreEqual(2, b.width); Assert.AreEqual(2, b.height);
            Assert.AreEqual(120, b.costWood); Assert.AreEqual(0, b.costGold);
            Assert.AreEqual(450, b.hp); Assert.AreEqual(1, b.workers);
            Assert.AreEqual(100, d.rules.marketLot);
            Assert.AreEqual(25, d.rules.marketSellGold);
            Assert.AreEqual(60, d.rules.marketBuyGold);
            Assert.AreEqual(100, d.rules.marketCooldownTicks);
        }

        [TestCase(Resource.Wood)]
        [TestCase(Resource.Food)]
        public void SellingMovesExactlyTheRulesAmounts(Resource sold)
        {
            var m = NewMatch();
            var market = Market(m);
            TestWorld.Give(m, 0, 500, 500, 10);
            Trade(m, market, sold, Resource.Gold);
            m.Tick();
            var r = m.Defs.rules;
            Assert.AreEqual(10_000 + r.marketSellGold * 1000, P(m).Gold);
            Assert.AreEqual(sold == Resource.Wood ? 500_000 - r.marketLot * 1000 : 500_000, P(m).Wood);
            Assert.AreEqual(sold == Resource.Food ? 500_000 - r.marketLot * 1000 : 500_000, P(m).Food);
            Assert.AreEqual(r.marketCooldownTicks - 1, market.Cooldown, "the cooldown started, and ran one tick");
        }

        [TestCase(Resource.Wood)]
        [TestCase(Resource.Food)]
        public void BuyingMovesExactlyTheRulesAmounts(Resource bought)
        {
            var m = NewMatch();
            var market = Market(m);
            TestWorld.Give(m, 0, 10, 10, 200);
            Trade(m, market, Resource.Gold, bought);
            m.Tick();
            var r = m.Defs.rules;
            Assert.AreEqual(200_000 - r.marketBuyGold * 1000, P(m).Gold);
            Assert.AreEqual(bought == Resource.Wood ? 10_000 + r.marketLot * 1000 : 10_000, P(m).Wood);
            Assert.AreEqual(bought == Resource.Food ? 10_000 + r.marketLot * 1000 : 10_000, P(m).Food);
        }

        [Test] public void TheCooldownBlocksATradeForExactlyItsTicks()
        {
            var m = NewMatch();
            var market = Market(m);
            TestWorld.Give(m, 0, 0, 1000, 0);
            Trade(m, market, Resource.Wood, Resource.Gold);
            m.Tick();
            Assert.AreEqual(25_000, P(m).Gold);

            Trade(m, market, Resource.Wood, Resource.Gold); // the very next tick
            m.Tick();
            Assert.AreEqual(25_000, P(m).Gold, "cooling down");

            TestWorld.Run(m, m.Defs.rules.marketCooldownTicks - 3);
            Trade(m, market, Resource.Wood, Resource.Gold); // tick 99 after the trade
            m.Tick();
            Assert.AreEqual(25_000, P(m).Gold, "still cooling down one tick before it ends");

            Trade(m, market, Resource.Wood, Resource.Gold); // tick 100 after the trade
            m.Tick();
            Assert.AreEqual(50_000, P(m).Gold, "the cooldown expired");
            Assert.AreEqual(800_000, P(m).Wood);
        }

        [Test] public void MoreMarketsTradeFaster()
        {
            var m = NewMatch();
            var a = Market(m);
            var b = Market(m);
            TestWorld.Give(m, 0, 0, 1000, 0);
            Trade(m, a, Resource.Wood, Resource.Gold);
            Trade(m, b, Resource.Wood, Resource.Gold);
            m.Tick();
            Assert.AreEqual(50_000, P(m).Gold);
        }

        [Test] public void InvalidTradesChangeNothing()
        {
            var m = NewMatch();
            var n = NewMatch();
            var market = Market(m); Market(n);
            var theirs = Market(m, 1); Market(n, 1);
            var farm = TestWorld.CompleteBuilding(m, 0, "farm", TestWorld.Spot(m, 0, Terrain.Grass).X, TestWorld.Spot(m, 0, Terrain.Grass).Y);
            TestWorld.CompleteBuilding(n, 0, "farm", TestWorld.Spot(n, 0, Terrain.Grass).X, TestWorld.Spot(n, 0, Terrain.Grass).Y);
            foreach (var x in new[] { m, n }) TestWorld.Give(x, 0, 99, 99, 59);

            Trade(m, market, Resource.Wood, Resource.Gold);      // 99 wood: cannot pay 100
            Trade(m, market, Resource.Food, Resource.Gold);      // 99 food
            Trade(m, market, Resource.Gold, Resource.Wood);      // 59 gold: cannot pay 60
            Trade(m, market, Resource.Gold, Resource.Gold);      // not a trade
            Trade(m, market, Resource.Wood, Resource.Food);      // gold must be one side
            Trade(m, market, Resource.None, Resource.Gold);
            Trade(m, market, (Resource)9, Resource.Gold);
            Trade(m, theirs, Resource.Gold, Resource.Wood);      // not the player's
            Trade(m, farm, Resource.Gold, Resource.Wood);        // not a market
            m.Enqueue(new Trade { Player = 0, MarketId = 9999, Give = Resource.Gold, Get = Resource.Wood });
            m.Enqueue(new Trade { Player = 3, MarketId = market.Id, Give = Resource.Gold, Get = Resource.Wood });
            Assert.DoesNotThrow(() => m.Tick());
            n.Tick();
            Assert.AreEqual(0, market.Cooldown);
            Assert.AreEqual(n.Checksum(), m.Checksum());
        }

        [Test] public void AnUnfinishedMarketCannotTrade()
        {
            var m = NewMatch();
            var market = Market(m);
            market.Complete = false; // direct test write
            TestWorld.Give(m, 0, 0, 500, 0);
            Assert.AreEqual(TradeResult.Unfinished, MarketSystem.Check(m.State, m.Defs, 0, market.Id, Resource.Wood, Resource.Gold));
            Trade(m, market, Resource.Wood, Resource.Gold);
            m.Tick();
            Assert.AreEqual(0, P(m).Gold);
            Assert.AreEqual(500_000, P(m).Wood);
        }

        [Test] public void AnUnstaffedMarketCannotTrade()
        {
            var m = NewMatch();
            var market = Market(m);
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = market.Id, Count = 0 });
            m.Tick();
            Assert.AreEqual(0, market.Workers);
            TestWorld.Give(m, 0, 0, 500, 0);
            Assert.AreEqual(TradeResult.Unstaffed, MarketSystem.Check(m.State, m.Defs, 0, market.Id, Resource.Wood, Resource.Gold));
            Trade(m, market, Resource.Wood, Resource.Gold);
            m.Tick();
            Assert.AreEqual(0, P(m).Gold);
        }

        [Test] public void CheckNamesWhyATradeIsRefused()
        {
            var m = NewMatch();
            var market = Market(m);
            var theirs = Market(m, 1);
            var s = m.State; var d = m.Defs;
            TestWorld.Give(m, 0, 0, 0, 0);
            Assert.AreEqual(TradeResult.CannotAfford, MarketSystem.Check(s, d, 0, market.Id, Resource.Wood, Resource.Gold));
            Assert.AreEqual(TradeResult.CannotAfford, MarketSystem.Check(s, d, 0, market.Id, Resource.Gold, Resource.Food));
            Assert.AreEqual(TradeResult.BadTrade, MarketSystem.Check(s, d, 0, market.Id, Resource.Food, Resource.Wood));
            Assert.AreEqual(TradeResult.NotOwned, MarketSystem.Check(s, d, 0, theirs.Id, Resource.Wood, Resource.Gold));
            Assert.AreEqual(TradeResult.NotMarket, MarketSystem.Check(s, d, 0, 9999, Resource.Wood, Resource.Gold));
            TestWorld.Give(m, 0, 0, 100, 0);
            Assert.AreEqual(TradeResult.Ok, MarketSystem.Check(s, d, 0, market.Id, Resource.Wood, Resource.Gold));
            market.Cooldown = 5; // direct test write
            Assert.AreEqual(TradeResult.CoolingDown, MarketSystem.Check(s, d, 0, market.Id, Resource.Wood, Resource.Gold));
        }

        [Test] public void ChecksumCoversTheCooldown()
        {
            var a = NewMatch();
            var b = NewMatch();
            var ma = Market(a);
            Market(b);
            Assert.AreEqual(a.Checksum(), b.Checksum());
            ma.Cooldown = 40; // direct test write
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }

        // Round 1 review: the staffing check sees a worker taken off earlier in the same tick.
        [Test] public void AMarketEmptiedThisTickCannotTrade()
        {
            var m = NewMatch();
            var market = Market(m);
            TestWorld.Give(m, 0, 0, 500, 0);
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = market.Id, Count = 0 });
            Trade(m, market, Resource.Wood, Resource.Gold);
            m.Tick();
            Assert.AreEqual(0, P(m).Gold);
            Assert.AreEqual(500_000, P(m).Wood);
            Assert.AreEqual(0, market.Cooldown);
        }
    
        // ---------------- Market round: the live market on Badlands ----------------

        static Match Badlands()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1_000_000_000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 1);
            TestWorld.NoHeroes(m);
            return m;
        }

        [Test] public void OnBadlandsEachPurchaseCostsMoreAndThePriceDriftsBack()
        {
            var m = Badlands();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var market = TestWorld.CompleteBuilding(m, 0, MarketSystem.MarketId, o.X, o.Y);
            var mr = m.Defs.market;
            Assert.IsTrue(MarketSystem.Live(m.State, m.Defs));
            TestWorld.Give(m, 0, 0, 0, 1000);
            int first = MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood);
            int bulk = MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood, mr.bulkLots);
            Assert.AreEqual(mr.buyWoodGold, first, "the base price before any trade");
            for (int i = 0; i < mr.bulkLots; i++) Trade(m, market, Resource.Gold, Resource.Wood); // one bulk click, one tick, no cooldown
            m.Tick();
            Assert.AreEqual(mr.bulkLots * mr.lot * 1000, P(m).Wood, "five lots bought in one tick");
            long paid = 0, pressure = 0;
            for (int i = 0; i < mr.bulkLots; i++) { paid += (mr.buyWoodGold * (10000 + pressure) + 5000) / 10000; pressure += mr.stepPercent * 100; }
            Assert.AreEqual(1_000_000 - paid * 1000, P(m).Gold, "each lot a step dearer than the last");
            Assert.AreEqual(paid, bulk, "the price said for five lots is what they cost");
            Assert.Greater(MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood), first);
            Assert.AreEqual(mr.buyFoodGold, MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Food), "food keeps its own price");
            Assert.AreEqual(mr.buyWoodGold, MarketSystem.BuyPrice(m.State, m.Defs, 1, Resource.Wood), "the other town's price is its own");
            TestWorld.Run(m, 600 * mr.bulkLots * mr.stepPercent / mr.driftPercentPerMinute + 1);
            Assert.AreEqual(first, MarketSystem.BuyPrice(m.State, m.Defs, 0, Resource.Wood), "drifted back to base");
        }

        [Test] public void OnBadlandsTheMarketNeedsNoWorkerButStillNeedsTheGold()
        {
            var m = Badlands();
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var market = TestWorld.CompleteBuilding(m, 0, MarketSystem.MarketId, o.X, o.Y);
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = market.Id, Count = 0 });
            m.Tick();
            TestWorld.Give(m, 0, 0, 0, 59);
            Assert.AreEqual(TradeResult.CannotAfford, MarketSystem.Check(m.State, m.Defs, 0, market.Id, Resource.Gold, Resource.Wood));
            TestWorld.Give(m, 0, 0, 0, 60);
            Assert.AreEqual(TradeResult.Ok, MarketSystem.Check(m.State, m.Defs, 0, market.Id, Resource.Gold, Resource.Wood));
            var a = Badlands(); var b = Badlands();
            a.State.Players[0].MarketWood = 800; // direct test write
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "the price is in the checksum");
        }

        [Test] public void TheBotBuysWoodWithBankedGold()
        {
            var m = Badlands();
            var o = TestWorld.Spot(m, 1, Terrain.Grass);
            var market = TestWorld.CompleteBuilding(m, 1, MarketSystem.MarketId, o.X, o.Y);
            TestWorld.Give(m, 1, 500, 0, 2000);
            var output = new System.Collections.Generic.List<Command>();
            MarketSystem.BotThink(m.State, m.Defs, 1, output);
            Assert.AreEqual(1, output.Count);
            var t = (Trade)output[0];
            Assert.AreEqual(Resource.Wood, t.Get); Assert.AreEqual(market.Id, t.MarketId);
            TestWorld.Give(m, 1, 500, 0, 100);
            output.Clear();
            MarketSystem.BotThink(m.State, m.Defs, 1, output);
            Assert.AreEqual(0, output.Count, "not without banked gold");
        }
    }
}
