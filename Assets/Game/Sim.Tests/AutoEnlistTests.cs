using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Automatic enlisting: tokens a town newly gains go onto the board by themselves, once, in the unit's preferred
    // row first, while the town keeps autoEnlistMinWorkers people working.
    public class AutoEnlistTests
    {
        static Match NewMatch(int population = 20)
        {
            var m = TestWorld.NewMatch();
            m.State.Players[0].Population = population; // direct test write: people to recruit from
            m.State.Players[0].PopulationCap = 40;
            return m;
        }

        // Direct test write: a finished building for player 0 on free ground.
        static Building Complete(Match m, string id)
        {
            var o = TestWorld.Spot(m, 0, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, 0, id, o.X, o.Y);
        }

        static int Unit(Match m, string id) { return DefIndex.Unit(m.Defs, id); }

        static int[] Row(Match m, int row)
        {
            int cols = m.Defs.rules.boardCols;
            var r = new int[cols];
            for (int c = 0; c < cols; c++) r[c] = m.State.Players[0].BoardSlots[row * cols + c];
            return r;
        }

        [Test]
        public void ASheriffPutsThreeDeputiesInTheFrontRow()
        {
            var m = NewMatch();
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            Assert.AreEqual(new[] { dep, dep, dep, -1, -1, -1 }, Row(m, 0));
            Assert.AreEqual(new[] { -1, -1, -1, -1, -1, -1 }, Row(m, 1));
            Assert.AreEqual(3, m.State.Players[0].Enlisted);
            Assert.AreEqual(0, m.State.Players[0].HeldBack[dep]);
        }

        [Test]
        public void ARangePutsGunslingersInTheBackRow()
        {
            var m = NewMatch();
            Complete(m, "range");
            m.Tick();
            int gun = Unit(m, "gunslinger");
            Assert.AreEqual(new[] { -1, -1, -1, -1, -1, -1 }, Row(m, 0));
            Assert.AreEqual(new[] { gun, gun, gun, -1, -1, -1 }, Row(m, 2));
        }

        [Test]
        public void EachUnitSaysWhichRowItPrefers()
        {
            var d = TestWorld.LoadDefs();
            Assert.AreEqual("Front", d.units[DefIndex.Unit(d, "deputy")].preferredRow);
            Assert.AreEqual("Front", d.units[DefIndex.Unit(d, "rider")].preferredRow);
            Assert.AreEqual("Back", d.units[DefIndex.Unit(d, "gunslinger")].preferredRow);
            Assert.AreEqual("Back", d.units[DefIndex.Unit(d, "sparker")].preferredRow);
            Assert.AreEqual(6, d.rules.autoEnlistMinWorkers);

            d.units[0].preferredRow = "Sideways";
            d.rules.autoEnlistMinWorkers = -1;
            var errors = DefIndex.Validate(d);
            Assert.AreEqual(2, errors.Count, string.Join("; ", errors));
        }

        [Test]
        public void AClearedSlotIsNotRefilled()
        {
            var m = NewMatch();
            Complete(m, "sheriff");
            m.Tick();
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 1, UnitDef = -1 });
            TestWorld.Run(m, 30);
            int dep = Unit(m, "deputy");
            Assert.AreEqual(new[] { dep, -1, dep, -1, -1, -1 }, Row(m, 0));
            Assert.AreEqual(2, Board.TokensPlaced(m.State, m.Defs, 0, dep));
        }

        [Test]
        public void AGainOnlyPlacesTheNewTokens()
        {
            var m = NewMatch();
            Complete(m, "sheriff");
            m.Tick();
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = -1 });
            m.Tick();
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            // Only the three new deputies are placed (five in all, not six), in the free front slots from the left.
            Assert.AreEqual(new[] { dep, dep, dep, dep, dep, -1 }, Row(m, 0));
        }

        [Test]
        public void TheWorkerFloorHoldsTokensBack()
        {
            // 8 people: placing leaves 8 - 1 = 7 workers, then 6, then 5 (< 6), so only two go on.
            var m = NewMatch(8);
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            var p = m.State.Players[0];
            Assert.AreEqual(2, Board.TokensPlaced(m.State, m.Defs, 0, dep));
            Assert.AreEqual(1, p.HeldBack[dep], "one recruit waiting");

            p.Population = 12; // direct test write: the town grew
            TestWorld.Run(m, 30);
            Assert.AreEqual(2, Board.TokensPlaced(m.State, m.Defs, 0, dep), "a held-back recruit waits for the player to place it");
            Assert.AreEqual(1, p.HeldBack[dep], "still waiting");
        }

        [Test]
        public void ALaterGainPlacesItsOwnTokensAndLeavesTheWaitingOne()
        {
            var m = NewMatch(8);
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            var p = m.State.Players[0];
            Assert.AreEqual(1, p.HeldBack[dep], "precondition: one recruit waiting");

            p.Population = 20; // direct test write
            Complete(m, "sheriff");
            m.Tick();
            Assert.AreEqual(5, Board.TokensPlaced(m.State, m.Defs, 0, dep), "the three new tokens go on; the waiting one does not");
            Assert.AreEqual(1, p.HeldBack[dep]);
        }

        [Test]
        public void APlayerPlacingAWaitingRecruitEndsTheWait()
        {
            var m = NewMatch(8);
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = 17, UnitDef = dep });
            m.Tick();
            var p = m.State.Players[0];
            Assert.AreEqual(3, Board.TokensPlaced(m.State, m.Defs, 0, dep));
            Assert.AreEqual(0, p.HeldBack[dep]);
        }

        [Test]
        public void AFullRowOverflowsToTheMiddleThenTheOther()
        {
            var m = NewMatch(40);
            m.State.Players[0].PopulationCap = 60;
            for (int i = 0; i < 3; i++) Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            Assert.AreEqual(new[] { dep, dep, dep, dep, dep, dep }, Row(m, 0));
            Assert.AreEqual(new[] { dep, dep, dep, -1, -1, -1 }, Row(m, 1));

            for (int i = 0; i < 3; i++) Complete(m, "range");
            m.Tick();
            int gun = Unit(m, "gunslinger");
            Assert.AreEqual(new[] { gun, gun, gun, gun, gun, gun }, Row(m, 2));
            Assert.AreEqual(new[] { dep, dep, dep, gun, gun, gun }, Row(m, 1));
        }

        [Test]
        public void AutoEnlistingIsInTheChecksum()
        {
            var a = NewMatch(8);
            var b = NewMatch(8);
            Complete(a, "sheriff");
            Complete(b, "sheriff");
            a.Tick(); b.Tick();
            Assert.AreEqual(a.Checksum(), b.Checksum());
            a.State.Players[0].HeldBack[Unit(a, "deputy")]++; // direct test write
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
            b.State.Players[0].TokensSeen[Unit(b, "deputy")]++; // direct test write
            Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }

        [Test]
        public void TheBotDoesNotPlaceWhatJoinedByItself()
        {
            var m = NewMatch();
            Complete(m, "sheriff");
            m.Tick();
            var bot = new BotController(0, 1);
            var commands = new System.Collections.Generic.List<Command>();
            bot.Think(m, commands);
            foreach (var c in commands) Assert.IsNotInstanceOf<SetBoardSlot>(c, "the deputies are on the board already");
        }

        [Test]
        public void TheBotPlacesAWaitingRecruitOnlyOnce()
        {
            var m = NewMatch(8);
            Complete(m, "sheriff");
            m.Tick();
            int dep = Unit(m, "deputy");
            var bot = new BotController(0, 1);
            var commands = new System.Collections.Generic.List<Command>();
            for (int t = 0; t < 30; t++)
            {
                commands.Clear();
                bot.Think(m, commands);
                foreach (var c in commands) m.Enqueue(c);
                m.Tick();
            }
            Assert.AreEqual(3, Board.TokensPlaced(m.State, m.Defs, 0, dep));
            Assert.AreEqual(0, m.State.Players[0].HeldBack[dep]);
        }
    }
}
