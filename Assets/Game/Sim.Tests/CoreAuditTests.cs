using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's faults found by the code audit of 24 December 2026 (docs/superpowers/audits), one test each.</summary>
    public class CoreAuditTests
    {
        static Match New(int seed = 1)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; }
            foreach (var t in m.State.Tech.Players) t.HallTier = 3;
            return m;
        }

        static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        // Places the building at the first tile round the hall that takes it; finished at once when asked.
        static Building Put(Match m, string id, bool finish = true)
        {
            var s = m.State;
            int def = DefIndex.Building(m.Defs, id);
            var hall = s.Map.TownHalls[0];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(s, m.Defs, 0, def, at) != PlacementResult.Ok) continue;
                        Send(m, new PlaceBuilding { Player = 0, Def = def, Origin = at });
                        var b = s.Buildings.Last(k => k.Owner == 0 && k.Def == def);
                        if (finish) { b.BuildProgress = m.Defs.buildings[def].buildTicks; b.Complete = true; b.Hp = m.Defs.buildings[def].hp; }
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        [Test]
        public void CancellingASiteGivesBackWhatWasPaid()
        {
            var m = New();
            var p = m.State.Players[0];
            Put(m, "sheriff", false); // the free one
            for (int copy = 0; copy < 2; copy++)
            {
                int wood = p.Wood, gold = p.Gold;
                var b = Put(m, "smithy", false);
                int paidWood = wood - p.Wood, paidGold = gold - p.Gold;
                Assert.Greater(paidWood, 0);
                Demolition.CancelRefund(m.State, m.Defs, b, out int backWood, out int backGold);
                Assert.AreEqual(paidWood, backWood * 1000, "wood back for copy " + copy);
                Assert.AreEqual(paidGold, backGold * 1000, "gold back for copy " + copy);
                Send(m, new CancelBuilding { Player = 0, BuildingId = b.Id });
                Assert.AreEqual(wood, p.Wood, "place, then cancel: the stock is as it was");
                Assert.AreEqual(gold, p.Gold);
                Put(m, "smithy", false);
            }
        }

        [Test]
        public void CancellingTheFreeBuildingLeavesTheNextOneFree()
        {
            var m = New();
            var b = Put(m, "sheriff", false);
            Assert.IsFalse(Stream.NextIsFree(m.State, m.Defs, 0, b.Def));
            Send(m, new CancelBuilding { Player = 0, BuildingId = b.Id });
            Assert.IsTrue(Stream.NextIsFree(m.State, m.Defs, 0, b.Def), "a misplaced first building costs nothing to place again");
        }

        [Test]
        public void DemolishingAUniversityPaysItsResearchBackAndTakesNoMore()
        {
            var m = New();
            var s = m.State;
            var b = Put(m, "university");
            int first = m.Defs.houseRules.stream.upgrades.FindIndex(u => u.building == "university" && u.needsLevel <= 1 && string.IsNullOrEmpty(u.after));
            var up = m.Defs.houseRules.stream.upgrades[first];
            Send(m, new BuyUpgrade { Player = 0, BuildingId = b.Id, Upgrade = first });
            Assert.AreEqual(1, s.HouseRules.Researching.Count);
            int wood = s.Players[0].Wood, gold = s.Players[0].Gold;
            m.Enqueue(new DemolishBuilding { Player = 0, BuildingId = b.Id });
            m.Enqueue(new BuyUpgrade { Player = 0, BuildingId = b.Id, Upgrade = first });
            m.Tick();
            Assert.AreEqual(0, s.HouseRules.Researching.Count, "nothing is researched in a building coming down");
            Assert.AreEqual(up.costWood * 1000, s.Players[0].Wood - wood);
            Assert.GreaterOrEqual(s.Players[0].Gold - gold, up.costGold * 1000);
        }

        [Test]
        public void AnItemsHealthStaysOnTheHero()
        {
            var m = New();
            var h = Teams.At(m.State, 0, 0);
            var u = HeroSystem.HeroUnit(m.State, h);
            m.Tick();
            int before = u.MaxHp, item = ShopSystem.ItemIndex(m.Defs, "dustercoat");
            h.Items.Add(item);
            int gives = ShopSystem.HpBonus(m.Defs, h);
            Assert.Greater(gives, 0);
            u.MaxHp += gives; // as the shop does when it hands the item over
            m.Tick();
            Assert.GreaterOrEqual(u.MaxHp, before + gives, "a tick later the coat still counts");
        }

        [Test]
        public void DefencesNeverWeakenTheTownsTowers()
        {
            foreach (var comp in TestWorld.LoadDefs().comps.comps)
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream", Comps = new[] { comp.id, comp.id } }, TestWorld.LoadDefs());
                foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; }
                Put(m, "watchtower"); Put(m, "watchtower"); Put(m, "watchtower"); Put(m, "generator");
                FortSystem.Side(m.State, 0).Level = 2;
                m.Tick();
                var tower = m.State.Buildings.First(b => b.Owner == 0 && m.Defs.buildings[b.Def].laneTier > 0);
                Assert.AreEqual(100, TeamComps.TowerShot(m.State, tower, 100), comp.id);
            }
        }

        [Test]
        public void OnlyTheWallsOwnLineIsKeptFree()
        {
            var m = New();
            var s = m.State;
            var f = FortSystem.Side(s, 0);
            int house = DefIndex.Building(m.Defs, "house"), refusedBefore = 0, refusedAfter = 0;
            var held = new List<TilePos>();
            for (int y = 0; y < s.Map.Height; y++)
                for (int x = 0; x < s.Map.Width; x++)
                    if (FortSystem.OnWallLine(s, m.Defs, 0, house, new TilePos(x, y))) { refusedBefore++; held.Add(new TilePos(x, y)); }
            Send(m, new BuyTownWall { Player = 0 });
            Assert.Greater(f.Ring.Count, 0, "the wall was bought");
            foreach (var t in held) if (FortSystem.OnWallLine(s, m.Defs, 0, house, t)) refusedAfter++;
            Assert.AreEqual(refusedAfter, refusedBefore, "the ground held for the wall before it is bought is the ground it takes");
        }

        [Test]
        public void ARisingWallHasNothingToRepair()
        {
            var m = New();
            Send(m, new BuyTownWall { Player = 0 });
            for (int i = 0; i < 5; i++) m.Tick();
            var f = FortSystem.Side(m.State, 0);
            for (int i = 0; i < 3000 && f.Level == 0; i++) m.Tick();
            Assert.Greater(f.Level, 0);
            Assert.Less(f.Raise, f.Ring.Count, "still rising");
            Assert.AreEqual(FortResult.NothingToRepair, FortSystem.CheckRepair(m.State, m.Defs, 0));
        }

        [Test]
        public void AnUnfinishedTowerIsNotRepaired()
        {
            var m = New();
            var b = Put(m, "watchtower", false);
            Assert.AreNotEqual(EconResult.Ok, EconSystem.CheckRepair(m.State, m.Defs, 0, b.Id));
        }

        [Test]
        public void HintsNameOnlyWhatTheCoreGameHas()
        {
            var m = New();
            var s = m.State;
            Put(m, "sheriff");
            s.Tick = 1800;
            foreach (var h in s.Heroes) if (h.Owner == 1) h.Level = 8; // behind enough for the old catch-up discount
            foreach (int stock in new[] { 1000000, 2000000000 })
            {
                s.Players[0].Wood = s.Players[0].Gold = s.Players[0].Food = stock;
                string line = EconSystem.HintLine(s, m.Defs, 0);
                foreach (var gone in new[] { "board", "discount", "hired hands", "bounties", "provisions" }) StringAssert.DoesNotContain(gone, line);
            }
            var hints = new PlayHints();
            for (s.Tick = 0; s.Tick < 12000; s.Tick += 100) Assert.AreEqual("", hints.Update(s, m.Defs, 0) ?? "", "tick " + s.Tick);
        }

        [Test]
        public void NoHeroAsksForTokensOnABoardThatIsNotThere()
        {
            var m = New();
            Put(m, "sheriff");
            for (int i = 0; i < 3000; i++)
            {
                m.Tick();
                foreach (var h in m.State.Morale.Heroes) Assert.AreNotEqual(AskKind.Bond, h.Ask, "tick " + m.State.Tick);
            }
        }

        [Test]
        public void TheBotUsesOnlyTheHelpsAPlayerHas()
        {
            var m = New();
            var s = m.State;
            s.Tick = 9000;
            var output = new List<Command>();
            BotEcon.Think(s, m.Defs, 1, output);
            Assert.IsFalse(output.Exists(c => c is SetProvisions || c is PostBounty || c is HireHands || c is SetDiscount), "the core game's town hall has none of these");
        }

        [Test]
        public void TheNextStepNeverNamesABuildingTheTownMayNotPlace()
        {
            var m = New();
            var s = m.State;
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" }) s.Buildings.Add(new Building { Id = s.NextEntityId++, Owner = 0, Def = DefIndex.Building(m.Defs, id), Hp = 1, Complete = true, Workers = 9, Assigned = 9 });
            // Every soldier building it may have, as many as it may have.
            for (int def = 0; def < m.Defs.buildings.Count; def++)
                for (int n = 0; n < 9 && !string.IsNullOrEmpty(m.Defs.buildings[def].unlocksUnit) && Stream.Offered(s, m.Defs, def, 0) && !Stream.AtCap(s, m.Defs, 0, def); n++)
                {
                    var b = new Building { Id = s.NextEntityId++, Owner = 0, Def = def, Hp = 1000, Complete = true, Workers = 9, Assigned = 9, Powered = true };
                    s.Buildings.Add(b);
                }
            for (int i = 0; i < 2000; i++) s.Units.Add(new Unit { Id = s.NextEntityId++, Owner = 0, Hp = 1 });
            var step = StreamStep.For(s, m.Defs, 0);
            Assert.IsFalse(step.Kind == StepKind.Build && Stream.AtCap(s, m.Defs, 0, step.Subject), step.Text);
        }

        [Test]
        public void ASaveFromAGameWithOtherListsStillPlays()
        {
            var session = new MatchSession(MapLayout.Badlands, 1, 5, 0, TestWorld.LoadDefs(), houseRules: "stream");
            for (int i = 0; i < 50; i++) session.Step();
            var st = session.Match.State.HouseRules;
            st.BoardPick[0] = 90; st.BoardTown[0] = 5; st.BoardPerks.Add(77); st.Upgraded.Add(88); st.BuffOf[0] = 40; st.BuffTicks[0] = 500; st.Spoils[0].Brew = 40; st.Spoils[0].BrewTicks = 500;
            st.Researching.Add(new UpgradeJob { Player = 0, Upgrade = 99, BuildingId = 1, Ticks = 50 });
            var save = SaveFile.From(session);
            var newer = TestWorld.LoadDefs(); // an update: one brew more
            var brews = newer.houseRules.stream.brews;
            brews.Add(brews[0]);
            save.Snapshot = save.Snapshot.Replace("defs=", "defs=older"); // written under other data
            var back = Snapshot.Restore(save, newer, new List<string>());
            foreach (var side in back.Match.State.HouseRules.Spoils) Assert.AreEqual(brews.Count, side.Stock.Count);
            Assert.AreEqual(-1, back.Match.State.HouseRules.BoardPick[0], "a build that is gone is picked anew");
            for (int i = 0; i < 100; i++) back.Step();
        }

        [Test]
        public void ACampMonsterIsSavedAsAMonster()
        {
            var session = new MatchSession(MapLayout.Badlands, 1, 5, 0, TestWorld.LoadDefs(), houseRules: "stream");
            var s = session.Match.State;
            for (int i = 0; i < 3000 && !s.Units.Exists(u => u.Owner == Camps.Neutral); i++) session.Step();
            var monster = s.Units.Find(u => u.Owner == Camps.Neutral);
            Assert.IsNotNull(monster, "a camp is up");
            Assert.IsTrue(Snapshot.Write(session).Contains(" m:" + session.Match.Defs.lane.campUnits[monster.Def].id), "saved as the monster it is, not as the soldier with the same number");
        }

        [Test]
        public void ATrainBringsNoSoldiersFromAnUnfinishedBuilding()
        {
            var m = New();
            var s = m.State;
            Put(m, "sheriff");
            var site = Put(m, "range", false);
            int gunslinger = DefIndex.Unit(m.Defs, m.Defs.buildings[site.Def].unlocksUnit);
            Put(m, "railstation");
            s.HouseRules.TrainWait[0] = 1;
            for (int i = 0; i < 600; i++) { site.BuildProgress = 0; site.Complete = false; m.Tick(); }
            Assert.IsTrue(s.Units.Exists(u => u.Owner == 0 && !u.IsHero), "the train came");
            Assert.IsFalse(s.Units.Exists(u => u.Owner == 0 && !u.IsHero && u.Def == gunslinger));
        }

        [Test]
        public void TheEndScreenKnowsWhenSoldiersFirstMarched()
        {
            var m = New();
            for (int i = 0; i < 20; i++) m.Tick();
            Assert.AreEqual(-1, MatchStats.Of(m.State, 0).FirstSoldiersTick);
            Put(m, "sheriff");
            for (int i = 0; i < 300; i++) m.Tick();
            Assert.Greater(MatchStats.Of(m.State, 0).FirstSoldiersTick, 20);
            Assert.AreEqual(-1, MatchStats.Of(m.State, 1).FirstSoldiersTick, "the other town has none");
            Assert.AreEqual(0, MatchStats.Of(m.State, 0).EmptyWaves, "there are no waves");
        }

        [Test]
        public void AShortPowerCutDoesNotEmptyAWorkshopForGood()
        {
            var m = New();
            var s = m.State;
            var gen = Put(m, "generator");
            var shop = Put(m, "teslaworkshop");
            s.Players[0].Population = 40; s.Players[0].PopulationCap = 60;
            Send(m, new SetWorkers { Player = 0, BuildingId = gen.Id, Count = 1 }); // from now on the player sets workers by hand
            for (int i = 0; i < 20; i++) m.Tick();
            int full = shop.Assigned;
            Assert.AreEqual(m.Defs.buildings[shop.Def].workers, full, "staffed while it has power");
            s.Players[0].Wood = 0;
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.AreEqual(0, shop.Assigned, "no power, nobody works");
            s.Players[0].Wood = 1000000;
            for (int i = 0; i < 20; i++) m.Tick();
            Assert.AreEqual(full, shop.Assigned, "the power is back and so are its people");
        }

        [Test]
        public void ATownWithoutWoodIsHelpedUntilItCanPayALumberCamp()
        {
            var m = New();
            var p = m.State.Players[0];
            int camp = DefIndex.Building(m.Defs, "lumbercamp");
            p.Wood = 0;
            for (int i = 0; i < 6100 && p.Wood < m.Defs.buildings[camp].costWood * 1000; i++) m.Tick();
            Assert.GreaterOrEqual(p.Wood, m.Defs.buildings[camp].costWood * 1000);
        }

        [Test]
        public void ARelicUnderANewBuildingMovesBesideIt()
        {
            var m = New();
            var s = m.State;
            var b = Put(m, "monastery");
            var relic = s.HouseRules.Relics[0];
            relic.Pos = Geo.TileCenter(new TilePos(b.Origin.X + 1, b.Origin.Y + 1));
            m.Tick();
            Assert.IsTrue(Placement.Walkable(s, relic.Pos.X / Geo.Tile, relic.Pos.Y / Geo.Tile), "a hero can reach it");
        }

        [Test]
        public void TheRelicsLieFairlyBetweenTheTowns()
        {
            var m = New();
            var s = m.State;
            var own = new List<long>(); var theirs = new List<long>();
            foreach (var r in s.HouseRules.Relics) { own.Add(Geo.DistSq(r.Pos, Defence.HallCentre(s, m.Defs, 0))); theirs.Add(Geo.DistSq(r.Pos, Defence.HallCentre(s, m.Defs, 1))); }
            own.Sort(); theirs.Sort();
            CollectionAssert.AreEqual(own, theirs, "as far for one town as for the other");
        }

        [Test]
        public void TheIdleGeneratorHintHasAButtonThatHelps()
        {
            var m = New();
            var s = m.State;
            foreach (var id in new[] { "homestead", "lumbercamp", "mine" }) s.Buildings.Add(new Building { Id = s.NextEntityId++, Owner = 0, Def = DefIndex.Building(m.Defs, id), Hp = 1, Complete = true });
            s.Players[0].Population = 0; // nobody to work
            Put(m, "teslaworkshop");
            var gen = Put(m, "generator", false);
            var step = StreamStep.For(s, m.Defs, 0);
            Assert.AreNotEqual(gen.Id, step.Subject, "it is still going up: no worker can be sent. " + step.Text);
            gen.Complete = true; gen.Hp = 100;
            step = StreamStep.For(s, m.Defs, 0);
            Assert.AreEqual(StepKind.Staff, step.Kind, step.Text);
            Assert.AreEqual(gen.Id, step.Subject);
        }

        [Test]
        public void AGeneratorGetsAWorkerEvenWhenEverybodyIsBusy()
        {
            var m = New();
            var s = m.State;
            var office = Put(m, "sheriff");
            s.Players[0].Population = m.Defs.buildings[office.Def].workers;
            for (int i = 0; i < 5; i++) m.Tick();
            if (office.Assigned < 2) Assert.Ignore("one worker fills the office");
            var gen = Put(m, "generator");
            for (int i = 0; i < 5; i++) m.Tick();
            Assert.AreEqual(1, gen.Assigned);
        }

        [Test]
        public void AWallAtTheLastEdgeClosesASmallTown()
        {
            var m = New();
            var s = m.State;
            s.Tech.Players[0].HallTier = 1;
            Send(m, new BuyTownWall { Player = 0 });
            var f = FortSystem.Side(s, 0);
            for (int i = 0; i < 6000 && (f.Level == 0 || f.Raise < f.Ring.Count); i++) { s.Players[0].Wood = s.Players[0].Gold = 5000000; m.Tick(); }
            Assert.AreEqual(f.Ring.Count, f.Raise, "every section stands");
            Assert.IsTrue(Walls.Enclosed(s, m.Defs, 0));
        }

        [Test]
        public void TheBotsBuildingComesBeforeItsLevels()
        {
            var m = New();
            var s = m.State;
            var bot = new BotController(1, 1);
            var output = new List<Command>();
            for (int i = 0; i < 1200; i++)
            {
                if (s.Tick % 10 == 0)
                {
                    output.Clear();
                    bot.Think(m, output);
                    int place = output.FindIndex(c => c is PlaceBuilding), spend = output.FindIndex(c => c is BuyLevel || c is BuyUpgrade);
                    Assert.IsTrue(place < 0 || spend < 0 || place < spend, "tick " + s.Tick + ": a building it could pay is not lost to a level");
                    foreach (var c in output) m.Enqueue(c);
                }
                m.Tick();
            }
        }

        [Test]
        public void AnIdleReserveDoesNotCostTheEasyBotItsFreeBuilding()
        {
            var m = New();
            Assert.AreEqual(0, BotLevels.GoldOf(m.State, m.Defs, 1, new PlaceBuilding { Player = 1, Def = DefIndex.Building(m.Defs, "sheriff") }));
        }

        [Test]
        public void ABuildingWithNoSiteDoesNotStopTheOthers()
        {
            var m = New();
            int first = Stream.BotNextBuilding(m.State, m.Defs, 1, def => true);
            Assert.GreaterOrEqual(first, 0);
            int second = Stream.BotNextBuilding(m.State, m.Defs, 1, def => def != first);
            Assert.GreaterOrEqual(second, 0);
            Assert.AreNotEqual(first, second);
        }
    }
}
