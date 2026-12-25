using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Handwork that is no decision, done by the town in the core game: surplus pays, defences mend, people find work.</summary>
    public class ChoresTests
    {
        // Player 0's town with its Marketplace (or none) and exactly these whole units in stock.
        static Match Town(bool market, int wood, int gold, int food)
        {
            var m = StreamPeoplesKit.New("human");
            if (market) StreamPeoplesKit.Put(m, "market");
            Stock(m, wood, gold, food);
            return m;
        }

        static void Stock(Match m, int wood, int gold, int food)
        {
            var p = m.State.Players[0];
            p.Wood = wood * 1000; p.Gold = gold * 1000; p.Food = food * 1000;
        }

        // Whether the price can be paid, and what it takes, as wood, gold, food.
        static (bool, int, int, int) Price(Match m, int wood, int gold)
        {
            var due = Purse.For(m.State, m.Defs, 0, wood, gold);
            return (due.Ok, due.Wood, due.Gold, due.Food);
        }

        [Test]
        public void MissingGoldIsPaidFromTheLargerStock()
        {
            var m = Town(true, 900, 290, 2000);
            Assert.AreEqual((true, 100, 290, 693), Price(m, 100, 380), "90 gold short: 100 food for each 13");
            Stock(m, 2000, 290, 900);
            Assert.AreEqual((true, 100 + 693, 290, 0), Price(m, 100, 380), "now there is more wood");
            Stock(m, 900, 380, 2000);
            Assert.AreEqual((true, 100, 380, 0), Price(m, 100, 380), "nothing short, nothing swapped");
        }

        [Test]
        public void ThreeHundredAlwaysStay()
        {
            var m = Town(true, 0, 0, 1070);
            Assert.AreEqual((true, 0, 0, 770), Price(m, 0, 100));
            Stock(m, 0, 0, 1069);
            Assert.IsFalse(Purse.CanPay(m.State, m.Defs, 0, 0, 100), "one more would leave 299");
        }

        [Test]
        public void MissingWoodIsPaidInGold()
        {
            var m = Town(true, 50, 500, 0);
            Assert.AreEqual((true, 50, 100 + 60, 0), Price(m, 150, 100));
            Stock(m, 50, 100, 0);
            Assert.IsFalse(Purse.CanPay(m.State, m.Defs, 0, 150, 100));
        }

        [Test]
        public void NothingIsSwappedWithoutAMarketplaceOrInTheOldGame()
        {
            Assert.IsFalse(Purse.CanPay(Town(false, 5000, 0, 5000).State, TestWorld.LoadDefs(), 0, 0, 10));
            var old = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, OldGame = true }, TestWorld.LoadDefs());
            old.State.Players[0].Gold = 0;
            old.State.Players[0].Food = old.State.Players[0].Wood = 5000000;
            old.State.Buildings.Add(new Building { Id = old.State.NextEntityId++, Def = DefIndex.Building(old.Defs, "market"), Hp = 500, Complete = true });
            Assert.IsFalse(Purse.CanPay(old.State, old.Defs, 0, 0, 10));
        }

        // Everything a player orders and pays for: what the price says is what the town loses.
        [Test]
        public void EveryOrderTakesWhatItsPriceSays([Values("place", "level", "hall", "wall", "tower", "item", "upgrade")] string what)
        {
            var m = Town(true, 5000, 5000, 5000);
            var s = m.State; var d = m.Defs;
            Command order; int wood, gold;
            if (what == "place")
            {
                int def = DefIndex.Building(d, "smithy");
                order = new PlaceBuilding { Player = 0, Def = def, Origin = StreamPeoplesKit.Site(m, "smithy") };
                Placement.Cost(s, d, 0, def, out wood, out gold);
            }
            else if (what == "item")
            {
                s.Tech.Players[0].HallTier = 3;
                ShopSystem.Of(s, 0).AutoStaffed = true; // the shop is open
                int item = Enumerable.Range(0, d.shop.items.Count).First(i => ShopSystem.CheckCraft(s, d, 0, i) == ShopResult.Ok);
                order = new QueueCraft { Player = 0, Item = item };
                wood = 0; gold = StreamItems.Price(s, d, 0, item, out _);
            }
            else if (what == "upgrade")
            {
                StreamPeoplesKit.Put(m, "smithy");
                s.Tech.Players[0].HallTier = 3;
                int i = Enumerable.Range(0, d.houseRules.stream.upgrades.Count).First(x => StreamUpgrades.Check(s, d, 0, x) == UpgradeResult.Ok);
                order = new BuyUpgrade { Player = 0, Upgrade = i };
                wood = d.houseRules.stream.upgrades[i].costWood; gold = d.houseRules.stream.upgrades[i].costGold;
            }
            else
            {
                TechPrice price;
                if (what == "hall") { order = new BuyHallTier { Player = 0 }; price = TownTech.TierPrice(d, 2); }
                else if (what == "wall") { order = new BuyTownWall { Player = 0 }; price = FortSystem.LevelPrice(d, 1); }
                else if (what == "tower")
                {
                    var tower = StreamPeoplesKit.Put(m, "watchtower");
                    s.Tech.Players[0].HallTier = 3;
                    int into = DefIndex.Building(d, "gatlingtower");
                    order = new UpgradeTower { Player = 0, BuildingId = tower.Id, Into = into };
                    price = TownTech.UpgradePrice(d, into);
                }
                else
                {
                    var b = StreamPeoplesKit.Put(m, "sheriff");
                    s.Tech.Players[0].HallTier = 3;
                    order = new BuyLevel { Player = 0, BuildingId = b.Id };
                    price = TownTech.LevelPrice(d, b.Def, 2);
                }
                wood = price.Wood; gold = price.Gold;
            }
            ShopSystem.Of(s, 0).Auto = false;
            Assert.Greater(gold, 0, "a price in gold");
            Stock(m, 1000 + wood, gold / 2, 9000);
            var due = Purse.For(s, d, 0, wood, gold);
            Assert.IsTrue(due.Ok && due.Food > 0, "pays with food");
            m.Enqueue(order);
            m.Tick();
            var p = s.Players[0];
            Assert.LessOrEqual(System.Math.Abs(9000 - due.Food - p.Food / 1000), 2, "food"); // the people eat a little in the tick
            Assert.LessOrEqual(System.Math.Abs(gold / 2 - due.Gold - p.Gold / 1000), 2, "gold");
            Assert.LessOrEqual(System.Math.Abs(1000 + wood - due.Wood - p.Wood / 1000), 2, "wood");
        }

        [Test]
        public void TheShopItselfNeverTakesFoodOrWood()
        {
            var m = Town(true, 5000, 0, 5000);
            var shop = ShopSystem.Of(m.State, 0);
            Assert.IsTrue(shop.Auto);
            shop.Queue.Clear(); shop.QueueFor.Clear(); // what it bought while the town was built
            for (int i = 0; i < 300; i++) { m.State.Players[0].Gold = 0; m.Tick(); }
            Assert.AreEqual(0, shop.Queue.Count, "no gold: it saves up");
        }

        // ---- Repairs ----

        static Building TrailTower(Match m) { return m.State.Buildings.First(b => b.Owner == 0 && EconSystem.IsLaneTower(m.Defs, b)); }

        [Test]
        public void AHurtTowerIsMendedInQuietWithWoodToSpare()
        {
            var m = Town(false, 450, 0, 5000);
            var tower = TrailTower(m);
            int max = TownTech.MaxHp(m.State, m.Defs, tower);
            tower.Hp = max / 2;
            StreamPeoplesKit.Run(m, 11);
            Assert.AreEqual(max / 2 + max / 4, tower.Hp, 2, "a quarter back, as the order gave");
            Assert.AreEqual(300, m.State.Players[0].Wood / 1000, 30, "for the order's 150 wood");
            Stock(m, 5000, 0, 5000);
            StreamPeoplesKit.Run(m, m.Defs.econ.helps.repairCooldownTicks - 30);
            Assert.AreEqual(max / 2 + max / 4, tower.Hp, 2, "the same pause between two repairs");
            StreamPeoplesKit.Run(m, 60);
            Assert.AreEqual(max, tower.Hp, 4);
        }

        [Test]
        public void NothingIsMendedWithAnEnemyNearOrLittleWood()
        {
            var m = Town(false, 5000, 0, 5000);
            var tower = TrailTower(m);
            tower.Hp /= 2;
            int hurt = tower.Hp;
            var enemy = StreamPeoplesKit.Soldier(m, 1, "deputy", new Vec2i(Geo.TileCenter(tower.Origin).X, Geo.TileCenter(tower.Origin).Y));
            enemy.Hp = enemy.MaxHp = 1000000;
            StreamPeoplesKit.Run(m, 11);
            Assert.LessOrEqual(tower.Hp, hurt, "an enemy stands by");
            enemy.Hp = 0;
            for (int i = 0; i < 100; i++) { m.State.Players[0].Wood = 440000; tower.Hp = hurt; m.Tick(); }
            Assert.AreEqual(hurt, tower.Hp, "that would leave less than 300 wood");
        }

        [Test]
        public void AHurtWallIsMendedForThePriceOfTheOrder()
        {
            var m = Town(false, 9000, 9000, 5000);
            StreamPeoplesKit.Send(m, new BuyTownWall { Player = 0 });
            var f = FortSystem.Side(m.State, 0);
            for (int i = 0; i < 9000 && f.Raise < f.Ring.Count; i++) m.Tick();
            Assert.AreEqual(f.Ring.Count, f.Raise, "it stands");
            Assert.AreEqual(0, FortSystem.Missing(m.State, m.Defs, 0, f));
            var section = m.State.Buildings.First(b => b.Owner == 0 && Walls.IsPieceDef(m.State, b.Def));
            section.Hp /= 2;
            Stock(m, 5000, 5000, 5000);
            StreamPeoplesKit.Run(m, 11);
            Assert.AreEqual(0, FortSystem.Missing(m.State, m.Defs, 0, f));
        }

        // ---- The rest ----

        [Test]
        public void TheCoreGameHasNoStorageLimit()
        {
            var m = Town(false, 100000, 100000, 100000);
            Assert.IsFalse(EconSystem.AnyFull(m.State, m.Defs, 0));
            Assert.AreEqual("", EconSystem.HintLine(m.State, m.Defs, 0));
        }

        [Test]
        public void FreePeopleFillEveryWorkplaceWithinTenSecondsAndNoOrder()
        {
            var m = Town(false, 5000, 5000, 5000);
            foreach (var id in new[] { "homestead", "sheriff", "smithy", "house", "house", "house" }) StreamPeoplesKit.Put(m, id);
            m.State.Players[0].Population = 30;
            StreamPeoplesKit.Run(m, 100);
            foreach (var b in m.State.Buildings.Where(b => b.Owner == 0 && b.Complete)) Assert.AreEqual(m.Defs.buildings[b.Def].workers, b.Workers, m.Defs.buildings[b.Def].id);
            Assert.Greater(EconomySystem.FreeWorkers(m.State, m.Defs, 0), 0);
        }

        [Test]
        public void EverySquadHasExactlyOneRoamer()
        {
            foreach (var squad in TestWorld.LoadDefs().houseRules.stream.squads) Assert.AreEqual(1, squad.heroes.Count(h => h.roams), squad.id);
        }

        [Test]
        public void TheSmallWildCampsComeBackHalfAsOften()
        {
            var m = Town(false, 0, 0, 5000);
            StreamPeoplesKit.Run(m, 601);
            int slot = System.Array.FindIndex(m.State.Lane.Camps, c => c.Up && !m.Defs.lane.campKinds[c.Kind].boss);
            var camp = m.State.Lane.Camps[slot];
            foreach (var u in m.State.Units) if (u.Owner == Camps.Neutral && u.Slot == slot) u.Hp = 0;
            m.Tick();
            Assert.IsFalse(camp.Up);
            Assert.AreEqual(m.Defs.lane.campKinds[camp.Kind].respawnTicks * 2, camp.RespawnTicks, 1);
        }

        // Saved before surplus paid by itself: its orders include trades by hand, a tower's repair and the wall's.
        [Test]
        public void ASaveWithTradesAndRepairsLoadsAndPlaysOn()
        {
            var save = SaveFile.Parse(System.IO.File.ReadAllText("Assets/Game/Sim.Tests/Fixtures/trades-and-repairs.sav"));
            Assert.IsTrue(save.Commands.Exists(c => c.Command is Trade) && save.Commands.Exists(c => c.Command is RepairLaneTower) && save.Commands.Exists(c => c.Command is RepairTownWall));
            var session = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNotNull(session, error + " " + save.LoadReason);
            Assert.AreEqual(save.Tick, session.Match.State.Tick);
            Assert.AreEqual(1, session.Match.State.Econ.Sides[0].Repairs);
            for (int i = 0; i < 600; i++) session.Step();
            StreamPeoplesKit.SavesAndPlaysOn(session);
        }
    }
}
