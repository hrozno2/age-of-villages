using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class DemolishTests
    {
        static Building Place(Match m, string id, TilePos at)
        {
            int before = m.State.Buildings.Count;
            m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, id), Origin = at });
            m.Tick();
            Assert.AreEqual(before + 1, m.State.Buildings.Count, "the " + id + " was not placed");
            return m.State.Buildings[before];
        }

        static bool Has(Match m, int id)
        {
            foreach (var b in m.State.Buildings) if (b.Id == id) return true;
            return false;
        }

        // The first origin, row by row, where player 0 may place the building.
        static TilePos Valid(Match m, string id)
        {
            int def = TestWorld.Def(m, id);
            for (int y = 0; y < m.State.Map.Height; y++)
                for (int x = 0; x < m.State.Map.Width; x++)
                    if (Placement.Validate(m.State, m.Defs, 0, def, new TilePos(x, y)) == PlacementResult.Ok) return new TilePos(x, y);
            throw new System.InvalidOperationException("nowhere to place " + id);
        }

        // The player 0 building added last (a bot may place in the same tick).
        static Building Mine(MatchState s)
        {
            for (int i = s.Buildings.Count - 1; i >= 0; i--) if (s.Buildings[i].Owner == 0) return s.Buildings[i];
            return null;
        }

        [Test]
        public void CancellingAnUnstartedSiteRefundsAllAndFreesTheTileAtOnce()
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 500, 500, 500);
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            var house = Place(m, "house", at);
            Assert.AreEqual(0, house.BuildProgress, "the builder has not reached it yet");
            int wood = m.State.Players[0].Wood;
            Assert.AreEqual(DemolishResult.Ok, Demolition.CheckCancel(m.State, m.Defs, 0, house.Id));
            Assert.AreEqual(100, Demolition.CancelPercent(m.State, m.Defs, house));
            m.Enqueue(new CancelBuilding { Player = 0, BuildingId = house.Id });
            m.Tick();
            Assert.IsFalse(Has(m, house.Id));
            Assert.AreEqual(wood + 40 * 1000, m.State.Players[0].Wood, "the house's 40 wood back");
            Assert.AreEqual(0, m.State.Occupancy.BuildingAt(at), "the tile is free");
            Assert.AreEqual(0, m.State.Builders[0].Queue.Count, "the order is gone");
            Assert.AreEqual(PlacementResult.Ok, Placement.Validate(m.State, m.Defs, 0, TestWorld.Def(m, "house"), at), "the spot takes a building again");
        }

        [Test]
        public void CancellingAHalfBuiltSiteRefundsThreeQuarters()
        {
            var m = TestWorld.NewMatch();
            TestWorld.Give(m, 0, 500, 500, 500);
            var house = Place(m, "house", TestWorld.Spot(m, 0, Terrain.Grass));
            int buildTicks = m.Defs.buildings[house.Def].buildTicks;
            for (int i = 0; i < 2000 && house.BuildProgress < buildTicks / 2; i++) m.Tick();
            Assert.AreEqual(buildTicks / 2, house.BuildProgress);
            Assert.AreEqual(75, Demolition.CancelPercent(m.State, m.Defs, house), "100% falls linearly to 50% at full progress");
            int wood = m.State.Players[0].Wood;
            m.Enqueue(new CancelBuilding { Player = 0, BuildingId = house.Id });
            m.Tick();
            Assert.IsFalse(Has(m, house.Id));
            Assert.AreEqual(wood + 30 * 1000, m.State.Players[0].Wood, "75% of 40 wood");
        }

        [Test]
        public void DemolishingTakesItsTimeSendsTheWorkersHomeAndRefundsAQuarter()
        {
            var m = TestWorld.NewMatch();
            var at = TestWorld.Spot(m, 0, Terrain.Grass);
            var mill = TestWorld.CompleteBuilding(m, 0, "sawmill", at.X, at.Y);
            TestWorld.Give(m, 0, 500, 500, 500);
            m.Tick();
            Assert.AreEqual(DemolishResult.Ok, Demolition.CheckDemolish(m.State, m.Defs, 0, mill.Id));
            Assert.AreEqual(DemolishResult.Finished, Demolition.CheckCancel(m.State, m.Defs, 0, mill.Id), "a finished one is not cancelled");
            Demolition.DemolishRefund(m.State, m.Defs, mill, out int rw, out int rg);
            Assert.AreEqual(10, rw, "25% of 40 wood");
            Assert.AreEqual(5, rg, "25% of 20 gold");
            m.Enqueue(new DemolishBuilding { Player = 0, BuildingId = mill.Id });
            m.Tick();
            Assert.IsTrue(Demolition.TearingDown(m.State, mill.Id));
            Assert.AreEqual(0, mill.Assigned, "the workers go home");
            Assert.AreEqual(DemolishResult.TearingDown, Demolition.CheckDemolish(m.State, m.Defs, 0, mill.Id));
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = mill.Id, Count = 2 });
            int ticks = Demolition.TeardownTicks(m.Defs);
            Assert.AreEqual(50, ticks, "five seconds");
            int wood = m.State.Players[0].Wood, gold = m.State.Players[0].Gold;
            for (int i = 1; i < ticks - 1; i++) m.Tick();
            Assert.IsTrue(Has(m, mill.Id), "still coming down");
            Assert.AreEqual(0, mill.Assigned, "no worker goes back to a building coming down");
            m.Tick();
            Assert.IsFalse(Has(m, mill.Id), "down after demolishTicks");
            Assert.AreEqual(wood + 10 * 1000, m.State.Players[0].Wood);
            Assert.AreEqual(gold + 5 * 1000, m.State.Players[0].Gold);
            Assert.AreEqual(0, m.State.Occupancy.BuildingAt(at), "its tiles are free");
            Assert.AreEqual(0, m.State.Demolish.Ids.Count);
        }

        [Test]
        public void IllegalOrdersChangeNothing()
        {
            var a = TestWorld.NewMatch(1, MapLayout.Badlands);
            var b = TestWorld.NewMatch(1, MapLayout.Badlands);
            Building hall = null, tower = null, theirs = null;
            foreach (var x in a.State.Buildings)
            {
                var def = a.Defs.buildings[x.Def];
                if (def.id == Placement.TownHallId && x.Owner == 0) hall = x;
                else if (def.laneTier > 0 && x.Owner == 0 && tower == null) tower = x;
                else if (def.id == Placement.TownHallId && x.Owner == 1) theirs = x;
            }
            Assert.IsNotNull(hall, "hall"); Assert.IsNotNull(tower, "tower"); Assert.IsNotNull(theirs, "theirs");
            Assert.AreEqual(DemolishResult.Fixed, Demolition.CheckDemolish(a.State, a.Defs, 0, hall.Id));
            Assert.AreEqual(DemolishResult.Fixed, Demolition.CheckDemolish(a.State, a.Defs, 0, tower.Id));
            Assert.AreEqual(DemolishResult.NotYours, Demolition.CheckDemolish(a.State, a.Defs, 0, theirs.Id));
            Assert.AreEqual(DemolishResult.NotFound, Demolition.CheckDemolish(a.State, a.Defs, 0, 99999));

            var origin = Valid(a, "house");
            foreach (var m in new[] { a, b })
            {
                TestWorld.Give(m, 0, 500, 500, 500);
                m.Enqueue(new PlaceBuilding { Player = 0, Def = TestWorld.Def(m, "house"), Origin = origin });
                m.Tick();
            }
            Building site = null;
            foreach (var x in a.State.Buildings) if (x.Owner == 0 && x.Origin.X == origin.X && x.Origin.Y == origin.Y) site = x;
            Assert.IsNotNull(site, "the house was placed at " + origin.X + "," + origin.Y);
            Assert.IsFalse(site.Complete, a.Defs.buildings[site.Def].id + " progress " + site.BuildProgress);
            Assert.AreEqual(DemolishResult.NotFinished, Demolition.CheckDemolish(a.State, a.Defs, 0, site.Id));
            Assert.AreEqual(DemolishResult.NotYours, Demolition.CheckCancel(a.State, a.Defs, 1, site.Id));
            foreach (var id in new[] { hall.Id, tower.Id, theirs.Id, site.Id, 0, -3, 99999 })
            {
                a.Enqueue(new DemolishBuilding { Player = 0, BuildingId = id });
                a.Enqueue(new CancelBuilding { Player = 0, BuildingId = id == site.Id ? hall.Id : id });
                a.Enqueue(new CancelBuilding { Player = 1, BuildingId = site.Id });
                a.Enqueue(new DemolishBuilding { Player = 7, BuildingId = id });
            }
            for (int i = 0; i < 100; i++) { a.Tick(); b.Tick(); }
            Assert.AreEqual(b.Checksum(), a.Checksum(), "the refused orders left no trace");
        }

        [Test]
        public void TheCommandsRoundTripAsText()
        {
            var c = (DemolishBuilding)CommandText.Parse(CommandText.Write(new DemolishBuilding { Player = 1, BuildingId = 42 }));
            Assert.AreEqual(1, c.Player); Assert.AreEqual(42, c.BuildingId);
            var k = (CancelBuilding)CommandText.Parse(CommandText.Write(new CancelBuilding { Player = 0, BuildingId = 7 }));
            Assert.AreEqual(0, k.Player); Assert.AreEqual(7, k.BuildingId);
        }

        [Test]
        public void ASaveMidTeardownLoadsAndReplaysToTheSameMatch()
        {
            var defs = TestWorld.LoadDefs();
            var live = new MatchSession(MapLayout.ThreeLanes, 5, 1, 0, defs, oldGame: true);
            var s = live.Match.State;
            live.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(defs, "house"), Origin = TestWorld.Spot(live.Match, 0, Terrain.Grass) });
            live.Step();
            var house = Mine(s);
            var second = TestWorld.Spot(live.Match, 0, Terrain.Grass);
            live.Enqueue(new PlaceBuilding { Player = 0, Def = DefIndex.Building(defs, "house"), Origin = second });
            live.Step();
            var planned = Mine(s);
            for (int i = 0; i < 2000 && !house.Complete; i++) live.Step();
            Assert.IsTrue(house.Complete);
            Assert.AreEqual(DemolishResult.Ok, Demolition.CheckDemolish(s, defs, 0, house.Id), "house " + house.Id + " def " + defs.buildings[house.Def].id);
            live.Enqueue(new CancelBuilding { Player = 0, BuildingId = planned.Id });
            live.Enqueue(new DemolishBuilding { Player = 0, BuildingId = house.Id });
            for (int i = 0; i < 20; i++) live.Step();
            Assert.IsTrue(Demolition.TearingDown(s, house.Id));
            Assert.IsFalse(Has(live.Match, planned.Id));

            string text = SaveFile.From(live).Write();
            var file = SaveFile.Parse(text);
            var loaded = SaveFile.Load(file, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, file.LoadedBy, "restored from the snapshot: " + file.LoadReason);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.IsTrue(Demolition.TearingDown(loaded.Match.State, house.Id), "the teardown is in the save");
            var replayed = Replay.Run(SaveFile.Parse(text), TestWorld.LoadDefs(), out error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), replayed.Match.Checksum(), "a replay with the orders gives the same checksum");
            for (int i = 0; i < 100; i++) { live.Step(); loaded.Step(); replayed.Step(); }
            Assert.IsFalse(Has(live.Match, house.Id));
            Assert.IsFalse(Has(loaded.Match, house.Id), "the loaded one comes down too");
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Assert.AreEqual(live.Match.Checksum(), replayed.Match.Checksum());
        }
    }
}
