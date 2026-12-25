using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The core game's shop and the town's gold, after the first new-player round (24 December): a shut shop takes no order
    /// and no gold, a Town Hall in line stops the shop buying by itself until it is paid, and what is thrown out says how
    /// much came back.
    /// </summary>
    public class StreamShopRulesTests
    {
        static MatchSession Session(int seed = 1, string rules = "stream") { return new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), houseRules: rules) { EnemyBotOff = true }; }

        static void Run(MatchSession m, int ticks) { for (int i = 0; i < ticks; i++) m.Step(); }

        static int Item(Match m, string id) { return ShopSystem.ItemIndex(m.Defs, id); }

        static int Orders(Match m, int player) { return m.State.Shop.Events.Count(e => e.Kind == ShopEventKind.Queued && e.Player == player); }

        static void Gold(Match m, int whole) { m.State.Players[0].Gold = whole * 1000; }

        // A town whose shop is open, with this much gold and wood enough for the hall.
        static MatchSession Open(int gold)
        {
            var s = Session();
            Run(s, 2);
            s.Match.State.Players[0].Population = s.Match.Defs.shop.botStaffPopulation;
            s.Match.State.Players[0].Wood = 9000000;
            Gold(s.Match, gold);
            return s;
        }

        // The shop makes a hero's next item only after the last was handed over, so a hero does not leave one lying for long.
        [Test]
        public void AHeroComesHomeForOneItemAfterHalfAMinute()
        {
            var m = Open(0).Match;
            var h = m.State.Heroes.First(x => x.Owner == 0);
            var sp = ShopSystem.Of(m.State, 0);
            sp.Shelf.Add(Item(m, "trailknife")); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(h.Slot); sp.ShelfAt.Add(m.State.Tick - 299);
            Assert.IsFalse(ShopSystem.WantsTrip(m.State, m.Defs, h), "not at once");
            sp.ShelfAt[0]--;
            Assert.IsTrue(ShopSystem.WantsTrip(m.State, m.Defs, h));
        }

        // ---------------- The shut shop ----------------

        [Test]
        public void AShutShopStartsNothingAndTakesNoGold()
        {
            var s = Session();
            var m = s.Match;
            int gold = m.State.Players[0].Gold;
            Run(s, 60);
            Assert.Greater(ShopSystem.OpensAt(m.State, m.Defs, 0), 0, "still shut");
            Assert.AreEqual(0, Orders(m, 0), "nothing ordered by itself");
            Assert.GreaterOrEqual(m.State.Players[0].Gold, gold, "and nothing paid");
            Gold(m, 5000);
            Assert.AreEqual(ShopResult.Shut, ShopSystem.CheckCraft(m.State, m.Defs, 0, Item(m, "trailknife")));
            s.Enqueue(new QueueCraft { Player = 0, Item = Item(m, "trailknife") });
            Run(s, 1);
            Assert.AreEqual(0, ShopSystem.Of(m.State, 0).Queue.Count, "nor by hand");
            Assert.GreaterOrEqual(m.State.Players[0].Gold, 5000000);

            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation;
            Run(s, 11);
            Assert.AreEqual(0, ShopSystem.OpensAt(m.State, m.Defs, 0));
            Assert.Greater(Orders(m, 0), 0, "open, it starts by itself");
            Assert.Less(m.State.Players[0].Gold, 5000000);
        }

        [Test]
        public void AShutShopBrewsNothingAndForgesNoLegend()
        {
            var s = Session();
            var m = s.Match;
            Run(s, 2);
            var side = m.State.HouseRules.Spoils[0];
            side.Stock[0] = 1; side.LegendWon = true;
            Teams.At(m.State, 0, 0).Level = 30;
            Assert.AreEqual(SpoilResult.Shut, StreamSpoils.CheckBrew(m.State, m.Defs, 0, 0, 0));
            Assert.AreEqual(SpoilResult.Shut, StreamSpoils.CheckLegend(m.State, m.Defs, 0, 0));
            s.Enqueue(new BrewBuff { Player = 0, Brew = 0, Hero = 0 });
            s.Enqueue(new ForgeLegend { Player = 0, Hero = 0 });
            Run(s, 1);
            Assert.AreEqual(1, side.Stock[0], "the ingredient is still there");
            Assert.IsTrue(side.LegendWon);
            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation;
            Run(s, 1);
            Assert.AreEqual(SpoilResult.Ok, StreamSpoils.CheckBrew(m.State, m.Defs, 0, 0, 0));
            Assert.AreEqual(SpoilResult.Ok, StreamSpoils.CheckLegend(m.State, m.Defs, 0, 0));
        }

        [Test]
        public void ASaveWithAnItemPaidForInAShutShopLoadsAndTheItemIsMadeOnceItOpens()
        {
            var s = Session();
            Run(s, 20);
            var sp = ShopSystem.Of(s.Match.State, 0);
            sp.Queue.Add(Item(s.Match, "trailknife")); sp.QueueFor.Add(0); // what the rule before this one left at tick 0
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), null, out string error, new List<string>());
            Assert.IsNotNull(back, error);
            var m = back.Match;
            Assert.AreEqual(1, ShopSystem.Of(m.State, 0).Queue.Count);
            m.State.Players[0].Population = m.Defs.shop.botStaffPopulation;
            for (int i = 0; i < 3000 && ShopSystem.Of(m.State, 0).Finished == 0; i++) back.Step();
            Assert.Greater(ShopSystem.Of(m.State, 0).Finished, 0, "it is made");
        }

        // ---------------- The Town Hall in line ----------------

        [Test]
        public void AHallInLineStopsTheShopAndIsBoughtTheMomentItCanBePaid()
        {
            var s = Open(0);
            var m = s.Match;
            var price = TownTech.TierPrice(m.Defs, 2);
            Run(s, 1);
            Assert.AreEqual(0, ShopSystem.OpensAt(m.State, m.Defs, 0), "the shop is open");
            Gold(m, price.Gold - 10);
            int orders = Orders(m, 0);
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(s, 1);
            Assert.IsTrue(TownTech.HallWaits(m.State, 0), "in line");
            Assert.AreEqual(1, TownTech.HallTier(m.State, 0));
            for (int i = 0; i < 100; i++) { Gold(m, price.Gold - 10); s.Step(); }
            Assert.AreEqual(orders, Orders(m, 0), "the shop starts nothing by itself, though it could pay");

            Gold(m, price.Gold + 5);
            Run(s, 1);
            Assert.IsFalse(TownTech.HallWaits(m.State, 0), "bought, no more in line");
            Assert.AreEqual(TechResult.Busy, TownTech.CheckTier(m.State, m.Defs, 0), "the hall is growing");
            Assert.Less(m.State.Players[0].Gold, 100000, "the hall was paid");
            Gold(m, 2000);
            Run(s, 11);
            Assert.Greater(Orders(m, 0), orders, "and the shop goes on");
        }

        [Test]
        public void ASecondPressTakesTheHallOutOfTheLineAndAnOrderByHandStillWorks()
        {
            var s = Open(0);
            var m = s.Match;
            Run(s, 1);
            Gold(m, 200);
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            s.Enqueue(new QueueCraft { Player = 0, Item = Item(m, "trailknife") });
            Run(s, 1);
            Assert.IsTrue(TownTech.HallWaits(m.State, 0));
            Assert.AreEqual(1, ShopSystem.Of(m.State, 0).Queue.Count, "what the player orders is made");
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(s, 1);
            Assert.IsFalse(TownTech.HallWaits(m.State, 0));
            int orders = Orders(m, 0);
            Gold(m, 2000);
            Run(s, 11);
            Assert.AreEqual(1, TownTech.HallTier(m.State, 0));
            Assert.AreNotEqual(TechResult.Busy, TownTech.CheckTier(m.State, m.Defs, 0), "out of the line it is not bought");
            Assert.Greater(Orders(m, 0), orders, "and the shop goes on");
        }

        [Test]
        public void WithEnoughToPayThePressBuysAtOnce()
        {
            var s = Open(2000);
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(s, 1);
            Assert.IsFalse(TownTech.HallWaits(s.Match.State, 0));
            Assert.AreEqual(TechResult.Busy, TownTech.CheckTier(s.Match.State, s.Match.Defs, 0));
        }

        [Test]
        public void TheNextStepSaysTheHallIsInLineAndItsButtonTakesItOut()
        {
            var s = Open(5000);
            var m = s.Match;
            foreach (var id in new[] { "sheriff", "homestead", "lumbercamp", "mine", "house" }) StreamStepPlacesTests.Put(m, 0, id);
            Assert.AreNotEqual(StepKind.Hall, Next(m, 200).Kind, "one soldier building: the hall is not the next thing yet");
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(s, 1);
            string lacks = TownTech.TierPrice(m.Defs, 2).Gold - 200 + " gold to go.";
            var step = Next(m, 200);
            Assert.AreEqual(StepKind.Hall, step.Kind, "in line, it is shown whatever stands: " + step.Text);
            Assert.AreEqual("In line, the shop waits. Town Hall level 2 (Town): " + lacks, step.Text);
            Assert.AreEqual("Take out", step.Button);

            m.State.Tech.Players[0].HallWaits = false;
            foreach (var id in new[] { "range", "stable" }) { Gold(m, 5000); StreamStepPlacesTests.Put(m, 0, id); }
            step = Next(m, 200);
            Assert.AreEqual(StepKind.Hall, step.Kind, "three soldier buildings: " + step.Text);
            Assert.AreEqual("Put in line", step.Button);
            StringAssert.EndsWith(lacks, step.Text);
            Assert.AreEqual("Grow", Next(m, 2000).Button);
        }

        // The next step of a town with room for more people and this much gold.
        static NextStep Next(Match m, int gold)
        {
            Gold(m, gold);
            m.State.Players[0].PopulationCap = 40;
            return StreamStep.For(m.State, m.Defs, 0);
        }

        [Test]
        public void TheComputersOrderAndTheOldGameKnowNoLine()
        {
            var s = Open(0);
            s.Enqueue(new BuyHallTier { Player = 0 }); // as the bots and older replays send it
            Run(s, 1);
            Assert.IsFalse(TownTech.HallWaits(s.Match.State, 0));
            var old = Session(1, null);
            old.Match.State.Players[0].Gold = 0;
            old.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(old, 1);
            Assert.IsFalse(TownTech.HallWaits(old.Match.State, 0));
            Assert.IsFalse(((BuyHallTier)CommandText.Parse("BuyHallTier Player=0")).Wait, "a replay from before it");
        }

        [Test]
        public void AHallInLineIsSavedAndReplayedAndASaveFromBeforeHasNone()
        {
            var s = Session(3);
            Run(s, 50);
            s.Enqueue(new BuyHallTier { Player = 0, Wait = true });
            Run(s, 5);
            Assert.IsTrue(TownTech.HallWaits(s.Match.State, 0));
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, new List<string>());
            Assert.IsNotNull(back, error);
            Assert.IsTrue(TownTech.HallWaits(back.Match.State, 0));
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            var replay = new Replay(file, TestWorld.LoadDefs());
            while (!replay.Advance(500)) { }
            Assert.IsTrue(TownTech.HallWaits(replay.Session.Match.State, 0), "the replay puts it in line too");

            var old = SaveFile.Parse(SaveFile.From(s).Write());
            StringAssert.Contains("HallWaits", old.Snapshot);
            old.Snapshot = string.Join("\n", old.Snapshot.Split('\n').Where(line => !line.Contains("HallWaits")));
            var before = SaveFile.Load(old, TestWorld.LoadDefs(), null, out error, new List<string>());
            Assert.IsNotNull(before, error);
            Assert.IsFalse(TownTech.HallWaits(before.Match.State, 0));
        }

        // ---------------- Who gets it ----------------

        [Test]
        public void AnItemOrderedByHandIsForTheHeroWhoNeedsItNextNotForAPoorerOneWhoNeedsItLater()
        {
            var s = Open(9000);
            var m = s.Match;
            m.State.Tech.Players[0].HallTier = 2; // completed items
            s.Enqueue(new PickBuild { Player = 0, Build = 0 });
            ShopSystem.Of(m.State, 0).Auto = false;
            Run(s, 1);
            var sp = ShopSystem.Of(m.State, 0);
            sp.Queue.Clear(); sp.QueueFor.Clear();
            var team = m.State.Heroes.Where(h => h.Owner == 0).ToList();
            foreach (var b in team)
                foreach (int x in StreamItems.Goals(m.State, m.Defs, b).Where(x => m.Defs.shop.items[x].tier == 3))
                {
                    if (!team.Any(a => a != b && StreamItems.Goals(m.State, m.Defs, a).Contains(x))) continue;
                    b.Items.Clear();
                    b.Items.AddRange(StreamItems.Goals(m.State, m.Defs, b).TakeWhile(g => g != x));
                    b.Items.AddRange(m.Defs.shop.items[x].parts.Select(id => Item(m, id)));
                    if (StreamItems.Next(m.State, m.Defs, b) != x) { b.Items.Clear(); continue; }
                    Assert.AreEqual(m.Defs.shop.items[x].costGold, StreamItems.Price(m.State, m.Defs, 0, x, out int slot), "it brings the parts");
                    Assert.AreEqual(b.Slot, slot);
                    s.Enqueue(new QueueCraft { Player = 0, Item = x });
                    Run(s, 1);
                    CollectionAssert.AreEqual(new[] { x }, sp.Queue);
                    CollectionAssert.AreEqual(new[] { b.Slot }, sp.QueueFor);
                    return;
                }
            Assert.Fail("no completed item that two heroes want");
        }

        // ---------------- Thrown out ----------------

        [Test]
        public void WhatIsThrownOutSaysHowMuchGoldCameBack()
        {
            var s = Open(0);
            var m = s.Match;
            var sp = ShopSystem.Of(m.State, 0);
            Run(s, 1);
            sp.Auto = false;
            int knife = Item(m, "trailknife");
            foreach (var h in m.State.Heroes.Where(h => h.Owner == 0)) h.Items.AddRange(StreamItems.Goals(m.State, m.Defs, h)); // they have everything
            sp.Shelf.Add(knife); sp.ShelfFor.Add(-1); sp.ShelfAt.Add(m.State.Tick); sp.ShelfIdle.Add(m.Defs.shop.scrapTicks);
            int before = m.State.Players[0].Gold;
            Run(s, 1);
            var e = m.State.Shop.Events.Last(x => x.Kind == ShopEventKind.Scrapped);
            int back = StreamItems.Total(m.Defs, knife) * m.Defs.shop.scrapRefundPercent / 100;
            Assert.AreEqual(knife, e.Item);
            Assert.Greater(back, 0);
            Assert.AreEqual(back, e.Gold);
            Assert.GreaterOrEqual(m.State.Players[0].Gold - before, back * 1000);
        }
    }
}
