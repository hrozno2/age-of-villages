using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class BoardTests
    {
        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        // Direct test write: a finished building for player 0 on free ground, found fresh each call.
        static Building Military(Match m, string id, int player = 0)
        {
            var o = TestWorld.Spot(m, player, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, player, id, o.X, o.Y);
        }

        static int UnitDef(Match m, string id)
        {
            return DefIndex.Unit(m.Defs, id);
        }

        static void SetSlot(Match m, int slot, string unit, int player = 0)
        {
            m.Enqueue(new SetBoardSlot { Player = player, Slot = slot, UnitDef = unit == null ? -1 : UnitDef(m, unit) });
        }

        static int[] Slots(Match m) { return m.State.Players[0].BoardSlots; }

        [Test] public void NoMilitaryBuildingNoTokens()
        {
            var m = TestWorld.NewMatch();
            Assert.AreEqual(0, Board.TokensOwned(m.State, m.Defs, 0, UnitDef(m, "deputy")));
            SetSlot(m, 0, "deputy");
            m.Tick();
            Assert.AreEqual(-1, Slots(m)[0]);
        }

        [Test] public void OneSheriffGivesThreeDeputies()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            Assert.AreEqual(3, Board.TokensOwned(m.State, m.Defs, 0, UnitDef(m, "deputy")));
            // Filled back to front, so the refused fourth command (slot 0) differs from the slot Refresh would clear
            // if the command were wrongly accepted (the highest, slot 3).
            for (int i = 3; i >= 0; i--) SetSlot(m, i, "deputy");
            m.Tick();
            int deputy = UnitDef(m, "deputy");
            Assert.AreEqual(new[] { -1, deputy, deputy, deputy }, new[] { Slots(m)[0], Slots(m)[1], Slots(m)[2], Slots(m)[3] });
            Assert.AreEqual(3, Board.TokensPlaced(m.State, m.Defs, 0, deputy));
        }

        [Test] public void MovingATokenNeedsAFreeOneButClearingAlwaysWorks()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            m.Tick();
            SetSlot(m, 5, "deputy");            // all three tokens are out: refused
            SetSlot(m, 0, null);                // frees one
            SetSlot(m, 6, "deputy");            // now accepted
            m.Tick();
            int deputy = UnitDef(m, "deputy");
            Assert.AreEqual(-1, Slots(m)[5]);
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(deputy, Slots(m)[6]);
        }

        [Test] public void FilledSlotsEnlistPeople()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            m.Tick();
            Assert.AreEqual(3, m.State.Players[0].Enlisted);
            Assert.AreEqual(new[] { true, true, true, false }, new[] {
                m.State.Players[0].SlotActive[0], m.State.Players[0].SlotActive[1],
                m.State.Players[0].SlotActive[2], m.State.Players[0].SlotActive[3] });
        }

        [Test] public void StarvingArmyDeactivatesFromTheBack()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            Military(m, "sheriff");
            int[] filled = { 0, 1, 6, 7, 12, 13 }; // two per row
            foreach (int slot in filled) SetSlot(m, slot, "deputy");
            m.State.Players[0].Population = 4;
            m.Tick();
            var p = m.State.Players[0];
            Assert.AreEqual(4, p.Enlisted);
            Assert.IsTrue(p.SlotActive[0] && p.SlotActive[1] && p.SlotActive[6] && p.SlotActive[7]);
            Assert.IsFalse(p.SlotActive[12], "slot 12");
            Assert.IsFalse(p.SlotActive[13], "slot 13");
            Assert.AreEqual(UnitDef(m, "deputy"), p.BoardSlots[13], "inactive slots keep their tokens");
        }

        [Test] public void ZeroPopulationLeavesEverySlotInactive()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            m.State.Players[0].Population = 0;
            Assert.DoesNotThrow(() => m.Tick());
            Assert.AreEqual(0, m.State.Players[0].Enlisted);
            for (int i = 0; i < 3; i++) Assert.IsFalse(m.State.Players[0].SlotActive[i]);
        }

        static int UnitsOf(Match m, int player)
        {
            int n = 0;
            foreach (var u in m.State.Units) if (u.Owner == player) n++;
            return n;
        }

        // Clearing the board between waves must not send the soldiers on the field back to work for free: each stays
        // enlisted until it dies.
        [Test] public void FieldedSoldiersStayEnlistedWhenTheBoardIsCleared()
        {
            var m = TestWorld.NewMatch();
            TestWorld.NoHeroes(m); // a living hero would be counted as a unit
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            TestWorld.Run(m, m.Defs.rules.waveIntervalTicks);
            Assert.AreEqual(3, UnitsOf(m, 0), "a wave of three");

            for (int i = 0; i < 3; i++) SetSlot(m, i, null);
            m.Tick();
            Assert.AreEqual(-1, Slots(m)[0]);
            Assert.AreEqual(3, m.State.Players[0].Enlisted, "the three on the field are still soldiers");

            foreach (var u in m.State.Units) if (u.Owner == 0) u.Hp = 0; // direct test write: all killed
            m.Tick(); // the dead leave the field
            m.Tick(); // and the board sees it
            Assert.AreEqual(0, m.State.Players[0].Enlisted, "their people are home");
        }

        // A soldier whose token moved holds its person, so the token's new slot needs a recruit from whoever is left.
        [Test] public void MovedTokenNeedsANewRecruitWhileItsSoldierLives()
        {
            var m = NewMatchWith(d => d.rules.growthThreshold = 1_000_000_000); // the population stays put
            TestWorld.NoHeroes(m); // a hero respawning during the waves would be counted as a unit
            Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            var p = m.State.Players[0];
            p.Population = 3;
            TestWorld.Run(m, m.Defs.rules.waveIntervalTicks);
            Assert.AreEqual(3, UnitsOf(m, 0));

            SetSlot(m, 0, null);
            SetSlot(m, 5, "deputy");
            m.Tick();
            Assert.AreEqual(UnitDef(m, "deputy"), Slots(m)[5]);
            Assert.IsFalse(p.SlotActive[5], "all three people are on the field: nobody is left to recruit");
            Assert.AreEqual(3, p.Enlisted);

            TestWorld.Run(m, m.Defs.rules.waveIntervalTicks);
            Assert.AreEqual(3, UnitsOf(m, 0), "the next wave fields no fourth soldier");
        }

        [Test] public void LosingTheBuildingClearsItsTokens()
        {
            var m = TestWorld.NewMatch();
            var sheriff = Military(m, "sheriff");
            for (int i = 0; i < 3; i++) SetSlot(m, i, "deputy");
            m.Tick();
            Assert.AreEqual(3, m.State.Players[0].Enlisted);

            m.State.Buildings.Remove(sheriff); // direct test write: the building is gone
            m.State.Occupancy.Clear(sheriff, m.Defs.buildings[sheriff.Def]);
            m.Tick();
            for (int i = 0; i < Slots(m).Length; i++) Assert.AreEqual(-1, Slots(m)[i], "slot " + i);
            Assert.AreEqual(0, m.State.Players[0].Enlisted);
        }

        [Test] public void ExcessTokensAreClearedFromTheHighestSlot()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            var second = Military(m, "sheriff");
            int[] filled = { 0, 4, 9, 14 };
            foreach (int slot in filled) SetSlot(m, slot, "deputy");
            m.Tick();
            m.State.Buildings.Remove(second); // 6 tokens become 3: one placed token is over
            m.State.Occupancy.Clear(second, m.Defs.buildings[second.Def]);
            m.Tick();
            int deputy = UnitDef(m, "deputy");
            Assert.AreEqual(deputy, Slots(m)[0]);
            Assert.AreEqual(deputy, Slots(m)[4]);
            Assert.AreEqual(deputy, Slots(m)[9]);
            Assert.AreEqual(-1, Slots(m)[14]);
        }

        [Test] public void UnpoweredTeslaWorkshopGivesNoTokens()
        {
            var m = TestWorld.NewMatch();
            var tesla = Military(m, "teslaworkshop");
            SetSlot(m, 0, "sparker");
            m.Tick();
            Assert.AreEqual(0, Board.TokensOwned(m.State, m.Defs, 0, UnitDef(m, "sparker")));
            Assert.AreEqual(-1, Slots(m)[0], "unpowered: refused");

            // The same workshop, powered: a generator in range, staffed on the first tick, powers it from the second.
            TestWorld.CompleteBuilding(m, 0, "generator", tesla.Origin.X + 2, tesla.Origin.Y);
            TestWorld.Run(m, 2);
            Assert.IsTrue(tesla.Powered);
            SetSlot(m, 0, "sparker");
            m.Tick();
            Assert.AreEqual(UnitDef(m, "sparker"), Slots(m)[0], "powered: accepted");
        }

        [Test] public void LosingPowerClearsTeslaTokensTheSameTick()
        {
            var m = TestWorld.NewMatch();
            var tesla = Military(m, "teslaworkshop");
            TestWorld.CompleteBuilding(m, 0, "generator", tesla.Origin.X + 2, tesla.Origin.Y);
            TestWorld.Run(m, 2);
            SetSlot(m, 0, "sparker");
            m.Tick();
            Assert.AreEqual(UnitDef(m, "sparker"), Slots(m)[0]);

            TestWorld.Give(m, 0, 200, 0, 150); // the generator runs out of wood
            m.Tick();
            Assert.IsFalse(tesla.Powered);
            Assert.AreEqual(-1, Slots(m)[0]);
        }

        [Test] public void TraitThresholds()
        {
            var m = TestWorld.NewMatch();
            Military(m, "sheriff");
            Military(m, "sheriff");

            SetSlot(m, 0, "deputy");
            m.Tick();
            Assert.AreEqual(0, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "1 lawman");

            SetSlot(m, 1, "deputy");
            m.Tick();
            Assert.AreEqual(15, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "2 lawmen");

            SetSlot(m, 2, "deputy");
            SetSlot(m, 3, "deputy");
            m.Tick();
            Assert.AreEqual(35, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "4 lawmen");
            Assert.AreEqual(0, Board.TraitPercent(m.State, m.Defs, 0, "Damage"), "lawman is an Hp trait");

            m.State.Players[0].Population = 3; // slot 3 goes inactive
            m.Tick();
            Assert.IsFalse(m.State.Players[0].SlotActive[3]);
            Assert.AreEqual(15, Board.TraitPercent(m.State, m.Defs, 0, "Hp"), "inactive slots do not count");
        }

        [Test] public void TraitsOnTheSameStatAdd()
        {
            var m = NewMatchWith(d => d.traits[DefIndex.Trait(d, "maverick")].stat = "Hp");
            Military(m, "stable"); // placed first: it is 3 wide and Spot only checks 2x2
            Military(m, "sheriff");
            SetSlot(m, 0, "rider");
            SetSlot(m, 1, "rider");
            SetSlot(m, 2, "deputy");
            SetSlot(m, 3, "deputy");
            m.Tick();
            Assert.AreEqual(30, Board.TraitPercent(m.State, m.Defs, 0, "Hp"));
        }

        [Test] public void RowAndColumnOfASlot()
        {
            var d = TestWorld.LoadDefs(); // 3 rows x 6 cols
            Assert.AreEqual(0, Board.Row(d, 5)); Assert.AreEqual(5, Board.Col(d, 5));
            Assert.AreEqual(1, Board.Row(d, 6)); Assert.AreEqual(0, Board.Col(d, 6));
            Assert.AreEqual(2, Board.Row(d, 17)); Assert.AreEqual(5, Board.Col(d, 17));
        }

        // Review Focus 3: each garbage command leaves the state exactly as an identical match without it.
        static void AssertIgnored(System.Func<Match, Command> garbage)
        {
            Match Setup()
            {
                var m = TestWorld.NewMatch();
                Military(m, "sheriff");
                return m;
            }
            var a = Setup();
            var b = Setup();
            a.Enqueue(garbage(a));
            Assert.DoesNotThrow(() => a.Tick());
            b.Tick();
            Assert.AreEqual(b.Checksum(), a.Checksum());
            for (int p = 0; p < a.State.Players.Length; p++)
                for (int i = 0; i < a.State.Players[p].BoardSlots.Length; i++)
                    Assert.AreEqual(-1, a.State.Players[p].BoardSlots[i]);
        }

        [Test] public void SlotOutOfRangeIsIgnored()
        {
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = 18, UnitDef = UnitDef(m, "deputy") });
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = -1, UnitDef = UnitDef(m, "deputy") });
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = int.MaxValue, UnitDef = UnitDef(m, "deputy") });
        }

        [Test] public void UnitDefOutOfRangeIsIgnored()
        {
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = 0, UnitDef = m.Defs.units.Count });
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = 0, UnitDef = -2 });
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = 0, UnitDef = int.MinValue });
        }

        [Test] public void TokenThePlayerOwnsNoneOfIsIgnored()
        {
            AssertIgnored(m => new SetBoardSlot { Player = 0, Slot = 0, UnitDef = UnitDef(m, "gunslinger") });
            AssertIgnored(m => new SetBoardSlot { Player = 1, Slot = 0, UnitDef = UnitDef(m, "deputy") }); // player 0's sheriff
        }

        [Test] public void CommandForAPlayerOutOfRangeIsIgnored()
        {
            AssertIgnored(m => new SetBoardSlot { Player = 2, Slot = 0, UnitDef = UnitDef(m, "deputy") });
            AssertIgnored(m => new SetBoardSlot { Player = -1, Slot = 0, UnitDef = UnitDef(m, "deputy") });
        }
    }
}
