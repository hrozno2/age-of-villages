using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The lane id on units and lane towers, and the helpers that steer by it.
    public class LaneIdTests
    {
        static Match Badlands()
        {
            return TestWorld.NewMatch(1, MapLayout.Badlands);
        }

        [Test]
        public void OfSlotMapsColumnPairsToLanes()
        {
            var m = Badlands();
            int cols = m.Defs.rules.boardCols, rows = m.Defs.rules.boardRows;
            Assert.AreEqual(6, cols);
            for (int row = 0; row < rows; row++)
                for (int c = 0; c < cols; c++)
                    Assert.AreEqual(c / 2, Lanes.OfSlot(m.Defs, m.State.Map, row * cols + c), "row " + row + " column " + c);
        }

        [Test]
        public void OfSlotIsZeroWithoutLanes()
        {
            var m = TestWorld.NewMatch(1, MapLayout.OneLane);
            int slots = m.Defs.rules.boardRows * m.Defs.rules.boardCols;
            for (int slot = 0; slot < slots; slot++)
                Assert.AreEqual(0, Lanes.OfSlot(m.Defs, m.State.Map, slot), "slot " + slot);
            Assert.AreEqual(1, Lanes.Count(m.State.Map));
            Assert.AreEqual(3, Lanes.Count(Badlands().State.Map));
        }

        [Test]
        public void ASpawnedCreepCarriesItsSlotsLane()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m); // a hero would fight the creep before the wave is checked
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            TestWorld.CompleteBuilding(m, 0, "sheriff", o.X, o.Y);
            m.State.Players[0].Population = 20;
            m.State.Players[0].PopulationCap = 40;
            m.Tick(); // auto-enlist fills the front row's first slots
            int slot = 4; // column 4, row 0
            m.State.Players[0].BoardSlots[0] = -1; // direct test write: move a token from column 0 to column 4
            m.State.Players[0].BoardSlots[slot] = DefIndex.Unit(m.Defs, "deputy");
            TestWorld.Give(m, 0, 1000, 1000, 1000);
            TestWorld.Run(m, m.Defs.rules.waveIntervalTicks);
            Unit creep = null;
            foreach (var u in m.State.Units) if (u.Owner == 0 && u.Slot == slot) creep = u;
            Assert.NotNull(creep, "the slot's unit spawned");
            Assert.AreEqual(2, creep.Lane);
            foreach (var u in m.State.Units)
                if (u.Owner == 0 && u.Slot >= 0)
                    Assert.AreEqual(Lanes.OfSlot(m.Defs, m.State.Map, u.Slot), u.Lane, "slot " + u.Slot);
        }

        [Test]
        public void LaneIsInTheChecksum()
        {
            var a = Badlands();
            var b = Badlands();
            Assert.AreEqual(a.Checksum(), b.Checksum());
            var unit = TestWorld.SpawnUnit(a, 0, "deputy", new TilePos(30, 30));
            var twin = TestWorld.SpawnUnit(b, 0, "deputy", new TilePos(30, 30));
            Assert.AreEqual(a.Checksum(), b.Checksum());
            unit.Lane = 1;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "unit lane");
            unit.Lane = twin.Lane;
            Assert.AreEqual(a.Checksum(), b.Checksum());
            a.State.Buildings[2].Lane = 1;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "building lane");
        }

        [Test]
        public void LaneTowersCarryTheirSitesLane()
        {
            var m = Badlands();
            var s = m.State;
            int hallDef = DefIndex.Building(m.Defs, Placement.TownHallId);
            int towers = 0;
            foreach (var b in s.Buildings)
            {
                if (b.Def == hallDef) { Assert.AreEqual(0, b.Lane); continue; }
                bool found = false;
                foreach (var site in s.Map.LaneTowers)
                    if (site.Owner == b.Owner && site.Origin.X == b.Origin.X && site.Origin.Y == b.Origin.Y)
                    {
                        Assert.AreEqual(site.Lane, b.Lane);
                        found = true;
                    }
                Assert.IsTrue(found, "a site for building " + b.Id);
                towers++;
            }
            Assert.AreEqual(12, towers);
        }

        static Building Tower(MatchState s, GameDefs d, int owner, int lane, int tier)
        {
            foreach (var b in s.Buildings)
                if (b.Owner == owner && b.Lane == lane && d.buildings[b.Def].laneTier == tier
                    && d.buildings[b.Def].id != Placement.TownHallId) return b;
            return null;
        }

        [Test]
        public void NextEnemyStructureWalksOuterInnerHall()
        {
            var m = Badlands();
            TestWorld.NoHeroes(m); // heroes would shoot the towers or the hall during the ticks below
            var s = m.State;
            var outer = Tower(s, m.Defs, 1, 2, 1);
            var inner = Tower(s, m.Defs, 1, 2, 2);
            Assert.AreSame(outer, Lanes.NextEnemyStructure(s, m.Defs, 0, 2));

            // Lane 0's towers falling does not change lane 2's answer.
            Tower(s, m.Defs, 1, 0, 1).Hp = 0;
            Tower(s, m.Defs, 1, 0, 2).Hp = 0;
            m.Tick();
            Assert.AreSame(outer, Lanes.NextEnemyStructure(s, m.Defs, 0, 2));

            outer.Hp = 0;
            m.Tick();
            Assert.AreSame(inner, Lanes.NextEnemyStructure(s, m.Defs, 0, 2));

            inner.Hp = 0;
            m.Tick();
            var next = Lanes.NextEnemyStructure(s, m.Defs, 0, 2);
            Assert.NotNull(next);
            Assert.AreEqual(1, next.Owner);
            Assert.AreEqual(DefIndex.Building(m.Defs, Placement.TownHallId), next.Def);
        }
    }
}
