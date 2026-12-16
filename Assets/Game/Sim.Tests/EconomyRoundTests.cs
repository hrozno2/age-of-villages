using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Economy catch-up round (Badlands): the catch-up discount, storage and point yields, the five hero helps and the
    // building levels that now do something besides health.
    public class EconomyRoundTests
    {
        static Match Calm(int teamSize = 5)
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1000000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, teamSize);
            TestWorld.NoHeroes(m);
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            return m;
        }

        static void Levels(Match m, int player, params int[] levels)
        {
            for (int slot = 0; slot < m.State.TeamSize; slot++) Teams.At(m.State, player, slot).Level = levels[slot];
        }

        // Runs to just after the next discount check.
        static void ToCheck(Match m)
        {
            int every = m.Defs.econ.discount.checkTicks;
            do m.Tick(); while (m.State.Tick % every != 1);
        }

        [Test]
        public void OtherMapsHaveNoneOfIt()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.ThreeLanes, 1);
            TestWorld.Run(m, 10);
            Assert.IsFalse(EconSystem.Active(m.State, m.Defs));
            Assert.AreEqual(int.MaxValue, EconSystem.StorageCap(m.State, m.Defs, 0));
            Assert.AreEqual(0, EconSystem.DiscountPercent(m.State, m.Defs, 0));
            Assert.AreEqual("", EconSystem.HintLine(m.State, m.Defs, 0));
        }

        [Test]
        public void TheDiscountOpensWhenBehindLowersThePriceAndClosesWithSomeSlack()
        {
            var m = Calm();
            var d = m.Defs;
            var r = d.econ.discount;
            TestWorld.Run(m, r.startTicks);
            Levels(m, 0, 2, 2, 2, 2, 2);
            Levels(m, 1, 6, 5, 5, 5, 4); // 3 levels behind on average: the top step
            ToCheck(m);
            Assert.AreEqual(r.percent[2], EconSystem.AllowedPercent(m.State, d, 0));
            Assert.AreEqual(0, EconSystem.AllowedPercent(m.State, d, 1), "the side ahead gets none");
            Assert.AreEqual(0, EconSystem.DiscountPercent(m.State, d, 0), "off until the player turns it on");
            StringAssert.Contains("3 levels behind: up to " + r.percent[2] + "% off", EconSystem.DiscountLine(m.State, d, 0));
            StringAssert.Contains("catch-up discount", EconSystem.HintLine(m.State, d, 0));

            m.Enqueue(new SetDiscount { Player = 0, On = true });
            m.Tick();
            var sp = ShopSystem.Of(m.State, 0);
            int item = 0, price = d.shop.items[item].price;
            Assert.AreEqual(price - price * r.percent[2] / 100, ShopSystem.PriceGold(d, sp, item));
            Assert.AreEqual(price, ShopSystem.PriceGold(d, ShopSystem.Of(m.State, 1), item), "the other town pays full price");

            // Catching up to 0.6 behind: below the first step's opening gap but inside its slack, so it holds there.
            Levels(m, 0, 5, 5, 5, 5, 5);
            Levels(m, 1, 6, 6, 6, 5, 5);
            ToCheck(m);
            Assert.AreEqual(r.percent[0], EconSystem.DiscountPercent(m.State, d, 0));
            Levels(m, 1, 5, 5, 5, 5, 5);
            ToCheck(m);
            Assert.AreEqual(0, EconSystem.DiscountPercent(m.State, d, 0), "level again: closed");
            Assert.AreEqual(price, ShopSystem.PriceGold(d, sp, item));
        }

        [Test]
        public void HaulersWaitWhileStorageIsFullAndAPointGivesNoMoreThanItsYield()
        {
            var m = Calm();
            var d = m.Defs;
            var mine = TestWorld.CompleteBuilding(m, 0, "mine", 5, 42);
            TestWorld.CompleteBuilding(m, 0, "depot", 3, 40);
            int point = Gathering.PointOf(m.State, d, mine);
            Assert.GreaterOrEqual(point, 0);
            Assert.LessOrEqual(Gathering.PerMinute(m.State, d, mine), EconSystem.PointPerMinute(m.State, d, point), "the point caps the camp");
            int cap = EconSystem.StorageCap(m.State, d, 0);
            Assert.Less(cap, int.MaxValue);
            TestWorld.Run(m, 200);
            Assert.AreEqual(4, mine.Workers);
            TestWorld.Give(m, 0, 500, 500, cap);
            TestWorld.Run(m, 1200);
            Assert.AreEqual(cap * 1000L, m.State.Players[0].Gold, "no load handed in while full");
            Assert.IsTrue(EconSystem.Full(m.State, d, 0, Resource.Gold));
            StringAssert.Contains("Storage full", EconSystem.CampLine(m.State, d, mine, Resource.Gold));
            TestWorld.Give(m, 0, 500, 500, 0);
            TestWorld.Run(m, 1200);
            Assert.Greater(m.State.Players[0].Gold, 0, "room again: the haulers go back to work");
        }

        [Test]
        public void BountiesRaiseKillGoldForAWhileAndHiredHandsAddTokensForAWhile()
        {
            var m = Calm();
            var d = m.Defs;
            var h = d.econ.helps;
            TestWorld.Give(m, 0, h.hireFood, 0, h.bountyGold);
            m.Enqueue(new PostBounty { Player = 0 });
            m.Enqueue(new HireHands { Player = 0 });
            m.Tick();
            Assert.AreEqual(0, m.State.Players[0].Gold);
            Assert.AreEqual(0, m.State.Players[0].Food);
            Assert.AreEqual(h.bountyPercent, EconSystem.BountyPercent(m.State, d, 0));
            Assert.AreEqual(0, EconSystem.BountyPercent(m.State, d, 1));
            int unit = DefIndex.Unit(d, h.hireUnit);
            Assert.AreEqual(h.hireTokens, EconSystem.HiredTokens(m.State, d, 0, unit));
            Assert.AreEqual(EconResult.Active, EconSystem.CheckBounty(m.State, d, 0));
            TestWorld.Run(m, System.Math.Max(h.bountyTicks, h.hireTicks));
            Assert.AreEqual(0, EconSystem.BountyPercent(m.State, d, 0), "the posters come down");
            Assert.AreEqual(0, EconSystem.HiredTokens(m.State, d, 0, unit), "the hands go home");
            TestWorld.Give(m, 0, h.hireFood, 0, h.bountyGold);
            Assert.AreEqual(EconResult.Cooldown, EconSystem.CheckBounty(m.State, d, 0), "a wait before the next");
        }

        [Test]
        public void ARepairHealsALaneTowerForWoodOnceInAWhile()
        {
            var m = Calm();
            var d = m.Defs;
            var h = d.econ.helps;
            Building tower = null;
            foreach (var b in m.State.Buildings) if (b.Owner == 0 && EconSystem.IsLaneTower(d, b)) { tower = b; break; }
            Assert.IsNotNull(tower);
            int max = TownTech.MaxHp(m.State, d, tower);
            Assert.AreEqual(EconResult.Healthy, EconSystem.CheckRepair(m.State, d, 0, tower.Id));
            tower.Hp = max / 2; // direct test write
            TestWorld.Give(m, 0, 0, h.repairWood, 0);
            m.Enqueue(new RepairLaneTower { Player = 0, BuildingId = tower.Id });
            m.Tick();
            Assert.AreEqual(max / 2 + max * h.repairPercent / 100, tower.Hp, 1);
            Assert.AreEqual(0, m.State.Players[0].Wood);
            TestWorld.Give(m, 0, 0, h.repairWood, 0);
            Assert.AreEqual(EconResult.Cooldown, EconSystem.CheckRepair(m.State, d, 0, tower.Id));
            TestWorld.Run(m, h.repairCooldownTicks);
            Assert.AreEqual(EconResult.Ok, EconSystem.CheckRepair(m.State, d, 0, tower.Id));
        }

        [Test]
        public void ProvisionsCostFoodWhenAHeroLeavesTownAndHealIt()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 1);
            var h = defs.econ.helps;
            m.Enqueue(new SetProvisions { Player = 0, On = true });
            TestWorld.Run(m, 1);
            var hero = Teams.At(m.State, 0, 0);
            long food = m.State.Players[0].Food;
            bool healed = false;
            for (int t = 0; t < 1200 && !healed; t++)
            {
                TestWorld.Give(m, 0, 1000, 0, 0);
                m.Tick();
                healed = EconSystem.RegenPercent(m.State, defs, hero) > 0;
            }
            Assert.IsTrue(healed, "the hero walked out of town provisioned");
            Assert.AreEqual(h.provisionRegenPercent, EconSystem.RegenPercent(m.State, defs, hero));
            Assert.AreEqual(1, EconSystem.Side(m.State, 0).Provisioned);
            Assert.Less(m.State.Players[0].Food, 1000 * 1000L, "it took food");
            Assert.AreEqual(0, EconSystem.Side(m.State, 1).Provisioned, "the other side has them off");
        }

        [Test]
        public void HealthOnlyLevelsNowSayWhatElseTheyDo()
        {
            var m = Calm();
            var d = m.Defs;
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            var saloon = TestWorld.CompleteBuilding(m, 0, "saloon", o.X, o.Y);
            var lines = EconSystem.LevelLines(m.State, d, saloon, 2);
            Assert.IsTrue(lines.Exists(l => l.Contains("heals heroes every")), string.Join("; ", lines));
            Assert.AreEqual(100, EconSystem.SaloonCooldownPercent(m.State, d, saloon), "level 1: as before");
            var depot = TestWorld.CompleteBuilding(m, 0, "depot", 3, 40);
            Assert.IsTrue(EconSystem.LevelLines(m.State, d, depot, 2).Exists(l => l.Contains("storage")));
            var mine = TestWorld.CompleteBuilding(m, 0, "mine", 5, 42);
            Assert.IsTrue(EconSystem.LevelLines(m.State, d, mine, 2).Exists(l => l.Contains("hauler load")));
        }

        [Test]
        public void TheNewStateIsInTheChecksum()
        {
            var a = Calm(); var b = Calm();
            a.Tick(); b.Tick();
            Assert.AreEqual(a.Checksum(), b.Checksum());
            EconSystem.Side(a.State, 0).DiscountOn = true; // direct test write
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }
    }
}
