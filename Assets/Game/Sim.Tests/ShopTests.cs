using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The Hero Shop on Badlands: crafting, the shelf, buying, the serving order, item stats, gating, determinism, saves.
    public class ShopTests
    {
        // A Badlands match of five a side with no waves, one tick in (the shops are down).
        static Match Quiet()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            // Loop-shop round: the shop now crafts along the build paths from the start; these tests run it by hand.
            m.Enqueue(new SetShopAuto { Player = 0, On = false });
            m.Enqueue(new SetShopAuto { Player = 1, On = false });
            m.Tick();
            // Hero paths round: heroes start with no build; these tests run with each hero on its comp's default
            // (direct test write of the pick).
            for (int p = 0; p < 2; p++)
                for (int slot = 0; slot < 5; slot++) ShopSystem.Of(m.State, p).Path[slot] = BuildPaths.DefaultFor(m.State, m.Defs, Teams.At(m.State, p, slot));
            return m;
        }

        static int Item(Match m, string id) { return ShopSystem.ItemIndex(m.Defs, id); }

        static void Staff(Match m, int count)
        {
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = ShopSystem.Of(m.State, 0).BuildingId, Count = count });
            m.Tick();
        }

        [Test]
        public void EachTownGetsAShopBesideItsHallOnBadlandsOnly()
        {
            var m = Quiet();
            for (int p = 0; p < 2; p++)
            {
                var b = ShopSystem.BuildingOf(m.State, p);
                Assert.IsNotNull(b, "player " + p + " has a shop");
                Assert.IsTrue(Placement.InZone(m.State, m.Defs, p, b.Origin), "inside the build zone");
                Assert.AreEqual(0, b.Workers, "unstaffed until the player staffs it");
            }
            var three = TestWorld.NewMatch(1, MapLayout.ThreeLanes);
            three.Tick();
            Assert.IsNull(ShopSystem.Of(three.State, 0));
            Assert.AreEqual(PlacementResult.UnknownBuilding,
                Placement.Validate(m.State, m.Defs, 0, DefIndex.Building(m.Defs, ShopSystem.ShopId), new TilePos(20, 20)), "never placed by hand");
        }

        [Test]
        public void ACraftTakesItsCostOnceAndLandsOnTheShelf()
        {
            var m = Quiet();
            Staff(m, 1);
            TestWorld.Give(m, 0, 500, 500, 500);
            int horseshoe = Item(m, "horseshoe");
            var it = m.Defs.shop.items[horseshoe];
            m.Enqueue(new QueueCraft { Player = 0, Item = horseshoe });
            m.Tick();
            var p = m.State.Players[0];
            var sp = ShopSystem.Of(m.State, 0);
            Assert.AreEqual((500 - it.costWood) * 1000, p.Wood);
            Assert.AreEqual(1, sp.Queue.Count);
            TestWorld.Run(m, it.ticks + 5);
            CollectionAssert.AreEqual(new[] { horseshoe }, sp.Shelf);
            Assert.AreEqual(0, sp.Queue.Count);
            Assert.AreEqual((500 - it.costWood) * 1000, p.Wood, "paid once");
        }

        [Test]
        public void AnUnstaffedShopDoesNotWorkAndAFullShelfHoldsTheFinishedCraft()
        {
            var m = Quiet();
            TestWorld.Give(m, 0, 500, 500, 500);
            int caps = Item(m, "blastingcaps");
            var sp = ShopSystem.Of(m.State, 0);
            m.Enqueue(new QueueCraft { Player = 0, Item = caps });
            TestWorld.Run(m, 300);
            Assert.AreEqual(0, sp.Progress, "no crafters, no work");

            for (int i = 0; i < m.Defs.shop.shelfSlots; i++) sp.Shelf.Add(Item(m, "horseshoe")); // direct test write: a full shelf
            Staff(m, 3);
            TestWorld.Run(m, 300);
            Assert.AreEqual(1, sp.Queue.Count, "finished, but held at the head of the queue");
            Assert.AreEqual(m.Defs.shop.items[caps].ticks * 100, sp.Progress);
            sp.Shelf.RemoveAt(0);
            m.Tick();
            Assert.AreEqual(0, sp.Queue.Count);
            Assert.Contains(caps, sp.Shelf);
        }

        [Test]
        public void TheSecondBenchWorksOnTwoItemsAtOnceFromItsHallTier()
        {
            for (int tier = 0; tier <= 2; tier++)
            {
                var m = Quiet();
                m.Defs.shop.secondBenchTier = tier == 2 ? 1 : tier == 1 ? 2 : 0; // off, not yet (the town is on tier 1), on
                Staff(m, 1);
                TestWorld.Give(m, 0, 500, 500, 500);
                int caps = Item(m, "blastingcaps"), shoe = Item(m, "horseshoe"); // neither needs a workshop
                m.Defs.shop.items[caps].ticks = m.Defs.shop.items[shoe].ticks + 50;
                m.Enqueue(new QueueCraft { Player = 0, Item = caps });
                m.Enqueue(new QueueCraft { Player = 0, Item = shoe });
                m.Tick();
                var sp = ShopSystem.Of(m.State, 0);
                TestWorld.Run(m, 100);
                Assert.Greater(sp.Progress, 0);
                if (tier < 2) { Assert.AreEqual(0, sp.Progress2, "one bench"); continue; }
                Assert.Greater(sp.Progress2, 0, "the second item is in work too");
                // The quicker second item leaves first and the head keeps its work.
                TestWorld.Run(m, m.Defs.shop.items[shoe].ticks - 100);
                CollectionAssert.AreEqual(new[] { shoe }, sp.Shelf);
                CollectionAssert.AreEqual(new[] { caps }, sp.Queue);
                Assert.AreEqual(0, sp.Progress2);
                Assert.Greater(sp.Progress, m.Defs.shop.items[shoe].ticks * 90);
            }
        }

        [Test]
        public void AHeroAtHomeBuysOnlyWhenItsPurseCoversThePriceAndTheTownGetsTheGold()
        {
            var m = Quiet();
            var sp = ShopSystem.Of(m.State, 0);
            int knife = Item(m, "trailknife");
            int price = m.Defs.shop.items[knife].price;
            var marshal = Teams.At(m.State, 0, 0);
            Assert.AreEqual(knife, ShopSystem.NextWanted(m.State, m.Defs, marshal, false), "the carry wants a knife first");
            sp.Shelf.Add(knife); // direct test write: crafted
            marshal.Purse = (price - 1) * 1000;
            m.Tick();
            Assert.AreEqual(0, marshal.Items.Count, "one gold short");
            Assert.AreEqual(1, sp.Shelf.Count);

            marshal.Purse = price * 1000 + 500;
            int gold = m.State.Players[0].Gold;
            m.Tick();
            CollectionAssert.AreEqual(new[] { knife }, marshal.Items);
            Assert.AreEqual(0, sp.Shelf.Count);
            Assert.Less(marshal.Purse, 1000, "paid the price");
            Assert.AreEqual(gold + price * 1000, m.State.Players[0].Gold, "the town got it");
        }

        [Test]
        public void TheServingOrderDecidesWhoGetsAContestedItem()
        {
            var m = Quiet();
            var sp = ShopSystem.Of(m.State, 0);
            int knife = Item(m, "trailknife");
            var marshal = Teams.At(m.State, 0, 0);
            var tinkerer = Teams.At(m.State, 0, 2);
            // Direct test writes: the tinkerer on Livewire already has its first two items, so it wants the knife next too.
            // (Hero paths round: Livewire is spyglass, blasting caps, knife.)
            sp.Path[2] = 0;
            tinkerer.Items.Add(Item(m, "spyglass"));
            tinkerer.Items.Add(Item(m, "blastingcaps"));
            Assert.AreEqual(knife, ShopSystem.NextWanted(m.State, m.Defs, tinkerer, false));
            marshal.Purse = tinkerer.Purse = 1000 * 1000;

            m.Enqueue(new MoveServing { Player = 0, Hero = 2, Up = true });
            m.Enqueue(new MoveServing { Player = 0, Hero = 2, Up = true });
            m.Tick();
            CollectionAssert.AreEqual(new[] { 2, 0, 1, 3, 4 }, sp.Serving);

            sp.Shelf.Add(knife);
            m.Tick();
            Assert.Contains(knife, tinkerer.Items, "first in the serving order");
            Assert.IsFalse(marshal.Items.Contains(knife));
        }

        [Test]
        public void ItemStatsApplyAndSurviveDeathAndRespawn()
        {
            var m = Quiet();
            var s = m.State;
            var marshal = Teams.At(s, 0, 0);
            var u = HeroSystem.HeroUnit(s, marshal);
            int hp = u.MaxHp, damage = u.Damage, cooldown = u.CooldownTicks, speed = UnitStats.Of(s, m.Defs, u).speed;
            var sp = ShopSystem.Of(s, 0);
            marshal.Purse = 1000 * 1000;
            // Hero paths round: on Deadeye (knife, spyglass, horseshoe) it buys the three from the shelf; the coat is
            // not on that path, so it is a direct test write like the spurs below.
            sp.Path[0] = 0;
            foreach (var id in new[] { "trailknife", "spyglass", "horseshoe" })
            {
                sp.Shelf.Add(Item(m, id)); // direct test write: crafted
                m.Tick();
            }
            Assert.AreEqual(3, marshal.Items.Count);
            marshal.Items.Add(Item(m, "dustercoat")); // direct test write: the health item (it shows from the respawn on)
            Assert.AreEqual(hp, u.MaxHp);
            Assert.AreEqual(damage + 5, u.Damage);
            Assert.AreEqual(cooldown * 100 / 112, u.CooldownTicks);
            marshal.Items.Add(Item(m, "spurs")); // direct test write: the speed item
            Assert.AreEqual(speed + 20, UnitStats.Of(s, m.Defs, u).speed);

            u.Hp = 0;
            m.Tick();
            Assert.AreEqual(HeroMode.Dead, marshal.Mode);
            marshal.RespawnTicks = 1;
            m.Tick();
            var again = HeroSystem.HeroUnit(s, marshal);
            Assert.IsNotNull(again);
            Assert.AreEqual(hp + 110, again.MaxHp);
            Assert.AreEqual(again.MaxHp, again.Hp);
            Assert.AreEqual(damage + 5, again.Damage);
            Assert.AreEqual(cooldown * 100 / 112, again.CooldownTicks);
            Assert.AreEqual(speed + 20, UnitStats.Of(s, m.Defs, again).speed);
        }

        [Test]
        public void HallTierAndTheFamilysBuildingGateRecipes()
        {
            var m = Quiet();
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            var s = m.State;
            Assert.AreEqual(ShopResult.NeedsBuilding, ShopSystem.CheckCraft(s, m.Defs, 0, Item(m, "trailknife")), "weapons need a Smithy");
            Assert.AreEqual(ShopResult.Ok, ShopSystem.CheckCraft(s, m.Defs, 0, Item(m, "blastingcaps")));
            int dynamite = Item(m, "dynamite");
            Assert.AreEqual(ShopResult.NeedsTier, ShopSystem.CheckCraft(s, m.Defs, 0, dynamite));
            s.Tech.Players[0].HallTier = 2; // direct test write: the town is a Town
            Assert.AreEqual(ShopResult.NeedsParts, ShopSystem.CheckCraft(s, m.Defs, 0, dynamite));
            m.Enqueue(new QueueCraft { Player = 0, Item = dynamite });
            m.Tick();
            Assert.AreEqual(0, ShopSystem.Of(s, 0).Queue.Count, "refused without its parts");
            Assert.AreEqual(ShopResult.NeedsTier, ShopSystem.CheckCraft(s, m.Defs, 0, Item(m, "nitrocrate")), "big items need a Boomtown");
        }

        [Test]
        public void WithNothingCraftedHeroStatsAreTheirDefs()
        {
            var m = Quiet();
            TestWorld.Run(m, 200);
            foreach (var h in m.State.Heroes)
            {
                var u = HeroSystem.HeroUnit(m.State, h);
                if (u == null) continue;
                var def = m.Defs.heroes[h.Def].unit;
                Assert.AreSame(def, UnitStats.Of(m.State, m.Defs, u));
                Assert.AreEqual(def.cooldownTicks, u.CooldownTicks);
                Assert.AreEqual((int)((long)def.damage * (100 + m.Defs.rules.heroDamagePerLevelPercent * (h.Level - 1)) / 100), u.Damage);
            }
        }

        // QA 2 C1: the wanted item is locked (no Smithy for the coat), so the hero buys the best unlocked item on its
        // list meanwhile, and the toggle crafts exactly that.
        [Test]
        public void WhileItsWishIsLockedAHeroBuysTheBestUnlockedItemAndTheToggleCraftsIt()
        {
            var m = Quiet();
            var s = m.State;
            var prospector = Teams.At(s, 0, 3);
            int want = ShopSystem.NextWanted(s, m.Defs, prospector, false);
            Assert.AreEqual("dustercoat", m.Defs.shop.items[want].id);
            Assert.AreEqual(want, ShopSystem.Blocker(s, m.Defs, 0, want), "locked: no Smithy");
            int buy = ShopSystem.NextBuy(s, m.Defs, prospector);
            Assert.AreEqual("blastingcaps", m.Defs.shop.items[buy].id, "the first unlocked item on its list");
            Staff(m, 3);
            m.Enqueue(new SetShopAuto { Player = 0, On = true });
            for (int i = 0; i < 5; i++) Teams.At(s, 0, i).Purse = 0; // direct test write: only the prospector can pay
            prospector.Purse = 1000 * 1000;
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            TestWorld.Run(m, 2400);
            Assert.Contains(buy, prospector.Items, "bought the fallback");
            foreach (int left in ShopSystem.Of(s, 0).Shelf)
            {
                bool wanted = false;
                for (int i = 0; i < 5; i++) if (ShopSystem.NextBuy(s, m.Defs, Teams.At(s, 0, i)) == left) wanted = true;
                Assert.IsTrue(wanted, m.Defs.shop.items[left].id + " on the shelf is some hero's next buy");
            }
        }

        // QA 2 M6: the shop's and the train's event lists stay bounded over a long match; readers keep their place.
        [Test]
        public void TheShopAndTrainEventListsStayBounded()
        {
            var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5);
            var shop = m.State.Shop;
            var train = m.State.Lane.Train;
            for (int i = 0; i < 1000; i++) shop.Add(new ShopEvent { Tick = i, Kind = ShopEventKind.Queued, Player = 0, Hero = -1, Item = 0 });
            for (int i = 0; i < 1000; i++) train.Add(new TrainEvent { Tick = i, Kind = TrainEventKind.End, HeroIndex = -1 });
            Assert.Less(shop.Events.Count, 2 * ShopState.Keep);
            Assert.Less(train.Events.Count, 2 * TrainState.Keep);
            Assert.AreEqual(1000, shop.Total);
            Assert.AreEqual(1000, train.Total);
            Assert.AreEqual(999, shop.Events[shop.Events.Count - 1].Tick, "the newest kept");
            Assert.AreEqual(shop.Dropped, shop.Events[0].Tick, "event n is Events[n - Dropped]");
            ulong before = m.Checksum();
            TestWorld.Run(m, 50);
            Assert.AreNotEqual(before, m.Checksum());
            Assert.GreaterOrEqual(m.State.Morale.ShopCursor, shop.Dropped, "morale reads on from where the list starts");
            Assert.LessOrEqual(m.State.Morale.ShopCursor, shop.Total);
        }

        [Test]
        public void AShelfItemNobodyWantsIsScrappedForPartOfItsCost()
        {
            var m = Quiet();
            var s = m.State;
            var sp = ShopSystem.Of(s, 0);
            int coil = Item(m, "lightningcoil"); // only the Tinkerer's list has it, and it owns one: nobody wants it
            var it = m.Defs.shop.items[coil];
            Teams.At(s, 0, 2).Items.Add(coil); // direct test writes
            sp.Shelf.Add(coil);
            for (int i = 0; i < 5; i++) Assert.AreNotEqual(coil, ShopSystem.NextBuy(s, m.Defs, Teams.At(s, 0, i)));
            int wood = s.Players[0].Wood, gold = s.Players[0].Gold;
            TestWorld.Run(m, m.Defs.shop.scrapTicks - 5);
            Assert.Contains(coil, sp.Shelf, "not yet");
            TestWorld.Run(m, 10);
            Assert.IsFalse(sp.Shelf.Contains(coil), "scrapped");
            Assert.AreEqual(1, sp.Scrapped);
            Assert.GreaterOrEqual(s.Players[0].Wood - wood, it.costWood * 10 * m.Defs.shop.scrapRefundPercent);
            Assert.GreaterOrEqual(s.Players[0].Gold - gold, it.costGold * 10 * m.Defs.shop.scrapRefundPercent);
        }

        static ulong BotMatch(int ticks, out Match m)
        {
            var setup = new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 4), Seed = 4, TeamSize = 5 };
            m = new Match(setup, TestWorld.LoadDefs());
            var bots = new[] { new BotController(0, 4), new BotController(1, 5) };
            var buffer = new List<Command>();
            for (int t = 0; t < ticks; t++)
            {
                if (m.State.Tick % 10 == 0)
                    foreach (var bot in bots) { buffer.Clear(); bot.Think(m, buffer); foreach (var c in buffer) m.Enqueue(c); }
                m.Tick();
            }
            return m.Checksum();
        }

        [Test]
        public void BotsUseTheShopAndTheSameSeedGivesTheSameChecksum()
        {
            ulong a = BotMatch(6000, out var m1);
            ulong b = BotMatch(6000, out _);
            Assert.AreEqual(a, b);
            for (int p = 0; p < 2; p++)
            {
                var sp = ShopSystem.Of(m1.State, p);
                Assert.IsTrue(sp.Auto, "craft what the team wants is on");
                Assert.Greater(ShopSystem.BuildingOf(m1.State, p).Workers, 0, "staffed");
                Assert.Greater(sp.Sold, 0, "heroes bought items");
            }
            ShopSystem.Of(m1.State, 0).Shelf.Add(0);
            Assert.AreNotEqual(a, m1.Checksum(), "the shelf is in the checksum");
            Teams.At(m1.State, 1, 0).Items.Add(0);
            ShopSystem.Of(m1.State, 0).Shelf.RemoveAt(ShopSystem.Of(m1.State, 0).Shelf.Count - 1);
            Assert.AreNotEqual(a, m1.Checksum(), "a hero's items are in the checksum");
        }

        [Test]
        public void TheMatchLogRecordsCraftsAndBuys()
        {
            var session = new MatchSession(MapLayout.Badlands, 4, 5, 0, TestWorld.LoadDefs()) { BotPlaysHuman = true };
            var lines = new List<string>();
            new MatchLog(session, lines.Add);
            for (int i = 0; i < 6000; i++) session.Step();
            string all = string.Join("\n", lines);
            StringAssert.Contains("\"e\":\"craft_queued\"", all);
            StringAssert.Contains("\"e\":\"craft_finished\"", all);
            StringAssert.Contains("\"e\":\"item_bought\"", all);
            StringAssert.Contains("\"price\":", all);
        }

        [Test]
        public void ASaveWithShopCommandsReplaysToTheSameState()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.Badlands, 2, 5, 0, defs);
            for (int i = 0; i < 2500; i++)
            {
                int t = live.Match.State.Tick;
                var sp = ShopSystem.Of(live.Match.State, 0);
                if (t == 3) live.Enqueue(new SetWorkers { Player = 0, BuildingId = sp.BuildingId, Count = 2 });
                if (t == 4) live.Enqueue(new QueueCraft { Player = 0, Item = ShopSystem.ItemIndex(defs, "horseshoe") });
                if (t == 5) live.Enqueue(new MoveServing { Player = 0, Hero = 3, Up = true });
                if (t == 900) live.Enqueue(new SetShopAuto { Player = 0, On = true });
                live.Step();
            }
            Assert.Greater(live.Match.State.Shop.Events.Count, 0);
            var loaded = Replay.Run(SaveFile.Parse(SaveFile.From(live).Write()), defs, out var error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            CollectionAssert.AreEqual(ShopSystem.Of(live.Match.State, 0).Serving, ShopSystem.Of(loaded.Match.State, 0).Serving);
        }
    }
}
