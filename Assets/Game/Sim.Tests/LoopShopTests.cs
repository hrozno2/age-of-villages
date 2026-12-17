using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Loop-shop round on Badlands: build paths ("I pick, it crafts"), the shelf's batch hand-out at home, the supply
    // wagon (delivery, loss), determinism and the new commands' save text.
    public class LoopShopTests
    {
        static Match Quiet()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5);
            m.Tick();
            return m;
        }

        static void Shelve(Match m, ShopPlayer sp, int item, int slot)
        {
            // Direct test write: a finished craft made for the hero in team slot `slot`.
            sp.Shelf.Add(item); sp.ShelfIdle.Add(0); sp.ShelfFor.Add(slot); sp.ShelfAt.Add(m.State.Tick);
        }

        static Unit Unit(Match m, int slot) { return HeroSystem.HeroUnit(m.State, Teams.At(m.State, 0, slot)); }

        static Vec2i Field(Match m) { return new Vec2i(m.State.Map.Width * Geo.Tile / 2, m.State.Map.Height * Geo.Tile / 2); }

        [Test]
        public void EveryHeroStartsOnAPathThatFitsItsCompAndSetBuildPathChangesIt()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            Assert.IsTrue(sp.Auto, "the shop crafts along the paths from the start");
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, 0, slot);
                Assert.GreaterOrEqual(BuildPaths.Count(d, h.Def), 2, d.heroes[h.Def].id + " has two or three paths");
                // Hero paths round: a hero starts on no path and wants only its starter (every path's first item).
                Assert.AreEqual(-1, sp.Path[slot], "no path before the pick");
                Assert.AreEqual(BuildPaths.Items(s, d, h.Def, 0)[0], ShopSystem.NextWanted(s, d, h, false), "it wants its starter");
            }
            m.Enqueue(new SetBuildPath { Player = 0, Hero = 2, Path = 1 });
            m.Enqueue(new SetBuildPath { Player = 0, Hero = 3, Path = 9 }); // no such path: ignored
            int before = sp.Path[3];
            m.Tick();
            Assert.AreEqual(1, sp.Path[2]);
            Assert.AreEqual(before, sp.Path[3]);
            var tink = Teams.At(s, 0, 2);
            Assert.AreEqual(BuildPaths.Items(s, d, tink.Def, 1)[0], ShopSystem.NextWanted(s, d, tink, false));

            // The save text round trip of both new commands.
            var a = (SetBuildPath)CommandText.Parse(CommandText.Write(new SetBuildPath { Player = 1, Hero = 4, Path = 2 }));
            Assert.AreEqual(1, a.Player); Assert.AreEqual(4, a.Hero); Assert.AreEqual(2, a.Path);
            var w = CommandText.Parse(CommandText.Write(new SendSupplyWagon { Player = 1 }));
            Assert.IsInstanceOf<SendSupplyWagon>(w);
            Assert.AreEqual(1, w.Player);
        }

        [Test]
        public void TheShopCraftsTheNextPathItemForTheHeroFurthestBehindFirst()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            TestWorld.Give(m, 0, 2000, 2000, 2000);
            int x = 1;
            foreach (var id in new[] { "smithy", "range", "stable" }) { TestWorld.CompleteBuilding(m, 0, id, x, 1); x += 5; }
            for (int slot = 0; slot < s.TeamSize; slot++) Teams.At(s, 0, slot).Purse = 2000 * 1000;
            // Direct test write: the first hero in the serving order already has two items.
            var ahead = Teams.At(s, 0, sp.Serving[0]);
            ahead.Items.Add(ShopSystem.ItemIndex(d, "horseshoe"));
            ahead.Items.Add(ShopSystem.ItemIndex(d, "blastingcaps"));
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = sp.BuildingId, Count = 3 });
            m.Tick();
            Assert.GreaterOrEqual(sp.Queue.Count, 1, "the shop queued by itself");
            int forSlot = sp.QueueFor[0];
            Assert.AreNotEqual(ahead.Slot, forSlot, "not the hero that is ahead");
            var h = Teams.At(s, 0, forSlot);
            Assert.AreEqual(0, h.Items.Count);
            Assert.AreEqual(sp.Serving[1], forSlot, "of the heroes with nothing, the first in the serving order");
            Assert.AreEqual(Signatures.Starter(s, d, h), sp.Queue[0], "its starter (no path picked yet)");

            // Let it run: every crafted item that the shelf holds for a hero is on that hero's path.
            TestWorld.Run(m, 900);
            for (int i = 0; i < sp.Shelf.Count; i++)
                if (sp.ShelfFor[i] >= 0)
                {
                    var owner = Teams.At(s, 0, sp.ShelfFor[i]);
                    var path = BuildPaths.ChosenItems(s, d, owner);
                    if (path == null) Assert.AreEqual(Signatures.Starter(s, d, owner), sp.Shelf[i]);
                    else Assert.Contains(sp.Shelf[i], path);
                }
        }

        [Test]
        public void EveryHeroInTownGetsItsShelvedItemsAtOnce()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            int knife = ShopSystem.ItemIndex(d, "trailknife"), coat = ShopSystem.ItemIndex(d, "dustercoat"), shoe = ShopSystem.ItemIndex(d, "horseshoe");
            for (int slot = 0; slot < 2; slot++)
            {
                Teams.At(s, 0, slot).Purse = 500 * 1000;
                Unit(m, slot).Pos = Defence.HallCentre(s, d, 0);
            }
            // Slot 2 is out in the field: its item waits.
            Unit(m, 2).Pos = Field(m);
            Teams.At(s, 0, 2).Purse = 500 * 1000;
            Shelve(m, sp, knife, 0); Shelve(m, sp, coat, 0); Shelve(m, sp, shoe, 1); Shelve(m, sp, shoe, 2);
            int events = s.Shop.Total;
            m.Tick();
            Assert.AreEqual(2, Teams.At(s, 0, 0).Items.Count);
            Assert.AreEqual(1, Teams.At(s, 0, 1).Items.Count);
            Assert.AreEqual(0, Teams.At(s, 0, 2).Items.Count, "not home");
            CollectionAssert.AreEqual(new[] { shoe }, sp.Shelf);
            int batches = 0;
            for (int i = events; i < s.Shop.Total; i++)
            {
                var e = s.Shop.Events[i - s.Shop.Dropped];
                if (e.Kind != ShopEventKind.Delivered) continue;
                batches++;
                Assert.AreEqual(3, e.Count); Assert.AreEqual(3, e.HeroMask); Assert.IsFalse(e.ByWagon);
            }
            Assert.AreEqual(1, batches, "one batch for the whole town");
            Assert.IsTrue(ShopSystem.WantsTrip(s, d, Teams.At(s, 0, 2)) == (d.shopLoop.tripMinItems <= 1), "one item alone is no trip yet");
        }

        [Test]
        public void TheSupplyWagonTakesItemsToAHeroInTheField()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            int shoe = ShopSystem.ItemIndex(d, "horseshoe");
            var h = Teams.At(s, 0, 1);
            h.Purse = 500 * 1000;
            Unit(m, 1).Pos = Field(m);
            Assert.AreEqual(WagonResult.Nothing, SupplyWagons.Check(s, d, 0));
            Shelve(m, sp, shoe, 1);
            TestWorld.Give(m, 0, 0, 0, 500);
            int gold = s.Players[0].Gold;
            m.Enqueue(new SendSupplyWagon { Player = 0 });
            m.Tick();
            Assert.IsNotNull(sp.Wagon.Cart, "on the road");
            Assert.AreEqual(0, sp.Shelf.Count, "loaded");
            Assert.AreEqual(gold - d.shopLoop.wagon.costGold * 1000, s.Players[0].Gold);
            Assert.AreEqual(WagonResult.Out, SupplyWagons.Check(s, d, 0));
            for (int t = 0; t < 2000 && !h.Items.Contains(shoe); t++) m.Tick();
            Assert.Contains(shoe, h.Items, "handed over in the field");
            Assert.AreEqual(1, sp.Wagon.Delivered);
            for (int t = 0; t < 2000 && sp.Wagon.Cart != null; t++) m.Tick();
            Assert.IsNull(sp.Wagon.Cart, "back home");
            Assert.AreEqual(1, sp.Wagon.Sent);
            Assert.AreEqual(0, sp.Wagon.Lost);
        }

        [Test]
        public void TheSupplyWagonKeepsToTheRoadsNotThroughBuildings()
        {
            // Balance3: out along the lane nearest its hero and back the same way; never on another building's tile.
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            int shoe = ShopSystem.ItemIndex(d, "horseshoe");
            var h = Teams.At(s, 0, 1);
            h.Purse = 500 * 1000;
            Unit(m, 1).Pos = Field(m);
            Shelve(m, sp, shoe, 1);
            TestWorld.Give(m, 0, 0, 0, 500);
            m.Enqueue(new SendSupplyWagon { Player = 0 });
            m.Tick();
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[0]);
            bool onLane = false;
            for (int t = 0; t < 4000 && sp.Wagon.Cart != null; t++)
            {
                var c = sp.Wagon.Cart;
                int at = s.Occupancy.BuildingAt(new TilePos(c.Pos.X / Geo.Tile, c.Pos.Y / Geo.Tile));
                Assert.IsTrue(at == 0 || at == hall, "tick " + s.Tick + ": the wagon drives over building " + at);
                if (c.Lane >= 0 && c.Way > 0) onLane = true;
                Unit(m, 1).Pos = Field(m);
                m.Tick();
            }
            Assert.IsTrue(onLane, "it drove along a lane");
            Assert.Contains(shoe, h.Items, "and still handed the item over");
            Assert.IsNull(sp.Wagon.Cart, "back home");
        }

        [Test]
        public void AWagonShotDownDropsNothingAndItsItemsGoBackOnTheShelf()
        {
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            int shoe = ShopSystem.ItemIndex(d, "horseshoe");
            Teams.At(s, 0, 1).Purse = 500 * 1000;
            Unit(m, 1).Pos = Field(m);
            Shelve(m, sp, shoe, 1);
            TestWorld.Give(m, 0, 0, 0, 500);
            m.Enqueue(new SendSupplyWagon { Player = 0 });
            m.Tick();
            var cart = sp.Wagon.Cart;
            cart.Hp = 1; // direct test write: one shot from gone
            var at = new TilePos(cart.Pos.X / Geo.Tile, cart.Pos.Y / Geo.Tile);
            TestWorld.SpawnUnit(m, 1, "gunslinger", at);
            for (int t = 0; t < 30 && sp.Wagon.Cart != null; t++) m.Tick();
            Assert.IsNull(sp.Wagon.Cart, "lost");
            Assert.AreEqual(1, sp.Wagon.Lost);
            CollectionAssert.AreEqual(new[] { shoe }, sp.Shelf, "back on the shelf");
            Assert.AreEqual(1, sp.ShelfFor[0], "still for the same hero");
            Assert.AreEqual(0, Teams.At(s, 0, 1).Items.Count);
            Assert.AreEqual(WagonResult.Cooldown, SupplyWagons.Check(s, d, 0), "the cooldown runs on");
        }

        [Test]
        public void BotsPlayThePathsAndWagonAndTheSameSeedGivesTheSameChecksum()
        {
            ulong Run(bool changePath)
            {
                var m = TestWorld.NewMatch(TestWorld.LoadDefs(), MapLayout.Badlands, 5, 4);
                var bots = new[] { new BotController(0, 4), new BotController(1, 5) };
                var buf = new System.Collections.Generic.List<Command>();
                for (int t = 0; t < 9000; t++)
                {
                    if (t % 10 == 0) foreach (var b in bots) { buf.Clear(); b.Think(m, buf); foreach (var c in buf) m.Enqueue(c); }
                    if (changePath && t == 50) m.Enqueue(new SetBuildPath { Player = 0, Hero = 0, Path = 2 });
                    m.Tick();
                }
                int sent = SupplyWagons.Of(m.State, 0).Sent + SupplyWagons.Of(m.State, 1).Sent;
                Assert.Greater(sent, 0, "the bots send wagons");
                int items = 0;
                foreach (var h in m.State.Heroes) items += h.Items.Count;
                Assert.Greater(items, 10, "the heroes gear up");
                return m.Checksum();
            }
            ulong a = Run(false), b = Run(false), c = Run(true);
            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, c, "a path pick is in the state");
        }

        [Test]
        public void TheToggleWaitsOnHeroGoldNotTownGoldAndAutoNextNamesWhatItQueues()
        {
            // Shop-stuck (owner's match, seed 77003): a rich town, a staffed shop and poor heroes left the queue empty
            // for minutes while the panel promised a craft. AutoNext is the step's own rule, so the panel can say why.
            var m = Quiet();
            var s = m.State; var d = m.Defs;
            var sp = ShopSystem.Of(s, 0);
            TestWorld.Give(m, 0, 20000, 20000, 20000);
            int x = 1;
            foreach (var id in new[] { "smithy", "range", "stable", "teslaworkshop" }) { TestWorld.CompleteBuilding(m, 0, id, x, 1); x += 5; }
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = sp.BuildingId, Count = 3 });
            for (int slot = 0; slot < s.TeamSize; slot++) Teams.At(s, 0, slot).Purse = 0; // direct test write: empty purses
            m.Tick();
            Assert.AreEqual(-1, ShopSystem.AutoNext(s, d, 0, out int none, out _), "no hero holds half a price");
            Assert.AreEqual(-1, none);
            for (int t = 0; t < 50; t++)
            {
                for (int slot = 0; slot < s.TeamSize; slot++) Teams.At(s, 0, slot).Purse = 0;
                m.Tick();
            }
            Assert.AreEqual(0, sp.Queue.Count, "town gold alone crafts nothing");

            // One hero gets half the price of its next path item: AutoNext names it, and the next step queues it for it.
            var h = Teams.At(s, 0, 3);
            int next = ShopSystem.CraftTarget(s, d, sp, h);
            Assert.AreEqual(-1, next);
            int want = ShopSystem.NextWanted(s, d, h, false);
            h.Purse = (int)ShopSystem.CraftAheadGold(d, want);
            Assert.AreEqual(h.Purse, ShopSystem.SpareGold(d, sp, h), "nothing of its purse is promised yet");
            int planned = ShopSystem.AutoNext(s, d, 0, out int forHero, out bool saving);
            Assert.AreEqual(want, planned);
            Assert.AreEqual(h.Slot, forHero);
            Assert.IsFalse(saving);
            Assert.AreEqual(0, sp.Queue.Count, "AutoNext changes nothing");
            m.Tick();
            Assert.AreEqual(1, sp.Queue.Count);
            Assert.AreEqual(planned, sp.Queue[0]);
            Assert.AreEqual(h.Slot, sp.QueueFor[0]);
            Assert.AreEqual(h.Purse - d.shop.items[want].price * 1000L, ShopSystem.SpareGold(d, sp, h), "its queued item is promised");
        }
    }
}
