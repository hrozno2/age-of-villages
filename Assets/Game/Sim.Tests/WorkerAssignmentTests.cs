using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class WorkerAssignmentTests
    {
        // Consumption and growth are switched off so the population stays where a test puts it.
        static Match NewMatch()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            defs.rules.growthThreshold = 1_000_000_000;
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        // Direct test write: a finished building on any free ground, found fresh each call so they never overlap.
        static Building Build(Match m, string id, int player = 0)
        {
            var o = TestWorld.Spot(m, player, Terrain.Grass);
            return TestWorld.CompleteBuilding(m, player, id, o.X, o.Y);
        }

        static void SetWorkers(Match m, Building b, int count, int player = 0)
        {
            m.Enqueue(new SetWorkers { Player = player, BuildingId = b.Id, Count = count });
        }

        static int Free(Match m, int player = 0)
        {
            return EconomySystem.FreeWorkers(m.State, m.Defs, player);
        }

        [Test] public void ANewBuildingTakesTheFreeWorkersUpToFull()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 3;
            var farm = Build(m, "farm");
            m.Tick();
            Assert.AreEqual(2, farm.Assigned, "full: a farm takes two");
            Assert.AreEqual(2, farm.Workers);
            Assert.AreEqual(1, Free(m));

            var mine = Build(m, "sawmill");
            m.Tick();
            Assert.AreEqual(1, mine.Assigned, "only one was free");
            Assert.AreEqual(1, mine.Workers);
            Assert.AreEqual(0, Free(m));
            Assert.IsFalse(farm.HandSet);
            Assert.IsFalse(mine.HandSet);
        }

        [Test] public void AnEarlierBuildingCompletedLaterDoesNotTakeWorkersFromOthers()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 2;
            var first = Build(m, "farm");
            first.Complete = false;
            var second = Build(m, "farm");
            m.Tick();
            Assert.AreEqual(2, second.Assigned);
            first.Complete = true; // direct test write: the earlier-listed site finishes after the later one
            m.Tick();
            Assert.AreEqual(0, first.Assigned, "no one was free when it finished");
            Assert.AreEqual(2, second.Assigned);
        }

        [Test] public void SetWorkersLowersAndRaisesWithinRange()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 6;
            var mine = Build(m, "sawmill");
            m.Tick();
            Assert.AreEqual(2, mine.Assigned);

            SetWorkers(m, mine, 0);
            m.Tick();
            Assert.AreEqual(0, mine.Assigned);
            Assert.AreEqual(0, mine.Workers);
            Assert.IsTrue(mine.HandSet);
            Assert.AreEqual(6, Free(m));

            SetWorkers(m, mine, 1);
            m.Tick();
            Assert.AreEqual(1, mine.Assigned);
            Assert.AreEqual(1, mine.Workers);
            Assert.AreEqual(5, Free(m));

            int wood = m.State.Players[0].Wood;
            TestWorld.Run(m, 600);
            Assert.Greater(m.State.Players[0].Wood, wood, "a half-staffed sawmill still works, at its share");
        }

        [Test] public void InvalidSetWorkersChangesNothing()
        {
            var m = NewMatch();
            var n = NewMatch();
            foreach (var x in new[] { m, n }) x.State.Players[0].Population = 2;
            var farm = Build(m, "farm"); Build(n, "farm");
            var house = Build(m, "house"); Build(n, "house");
            var theirs = Build(m, "farm", 1); Build(n, "farm", 1);
            var site = Build(m, "sawmill"); var nSite = Build(n, "sawmill");
            site.Complete = false; nSite.Complete = false;
            m.Tick(); n.Tick();
            Assert.AreEqual(2, farm.Assigned);
            Assert.AreEqual(0, Free(m));

            SetWorkers(m, farm, 3);                                                     // above the def's workers
            SetWorkers(m, farm, -1);                                                    // below 0
            SetWorkers(m, house, 1);                                                    // takes no workers
            SetWorkers(m, theirs, 0);                                                   // not the player's
            SetWorkers(m, site, 1);                                                     // not finished (and no one free)
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = 9999, Count = 1 });     // unknown id
            m.Enqueue(new SetWorkers { Player = 0, BuildingId = 0, Count = 0 });        // "none"
            m.Enqueue(new SetWorkers { Player = 4, BuildingId = farm.Id, Count = 1 });  // no such player
            Assert.DoesNotThrow(() => m.Tick());
            n.Tick();
            Assert.AreEqual(2, farm.Assigned);
            Assert.IsFalse(farm.HandSet);
            Assert.IsFalse(theirs.HandSet);
            Assert.AreEqual(n.Checksum(), m.Checksum());
        }

        [Test] public void RaisingNeedsAFreeWorker()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 2;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            Assert.AreEqual(2, farm.Assigned);
            Assert.AreEqual(0, mill.Assigned);

            SetWorkers(m, mill, 1);
            m.Tick();
            Assert.AreEqual(0, mill.Assigned, "refused: no one is free");
            Assert.IsFalse(mill.HandSet, "a refused command changes nothing");
        }

        [Test] public void LoweringOneBuildingFreesAWorkerAnotherCanTake()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 2;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            SetWorkers(m, mill, 0); // hand-set empty, so it stops filling itself
            m.Tick();

            SetWorkers(m, farm, 1);
            SetWorkers(m, mill, 1); // applied after the farm's, in the same tick
            m.Tick();
            Assert.AreEqual(1, farm.Assigned);
            Assert.AreEqual(1, mill.Assigned);
            Assert.AreEqual(0, Free(m));
        }

        [Test] public void LosingPeopleRemovesWorkersFromTheLastBuiltFirst()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 6;
            var a = Build(m, "farm");
            var b = Build(m, "farm");
            var c = Build(m, "farm");
            m.Tick();
            SetWorkers(m, a, 2); SetWorkers(m, b, 2); SetWorkers(m, c, 2); // all hand-set, so nothing refills
            m.Tick();

            m.State.Players[0].Population = 3; // direct test write: three people lost
            m.Tick();
            Assert.AreEqual(2, a.Assigned);
            Assert.AreEqual(1, b.Assigned);
            Assert.AreEqual(0, c.Assigned, "the last built empties first");
            Assert.AreEqual(1, b.Workers);
            Assert.AreEqual(0, Free(m));
        }

        [Test] public void EnlistingRemovesWorkersToo()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 2;
            var farm = Build(m, "farm");
            m.Tick();
            m.State.Players[0].Enlisted = 1; // direct test write; Enlisted is not recomputed before the economy step
            EconomySystemStep(m);
            Assert.AreEqual(1, farm.Assigned);
        }

        static void EconomySystemStep(Match m)
        {
            EconomySystem.Step(m.State, m.Defs);
        }

        [Test] public void HandSetBuildingsDoNotRefillButUntouchedOnesDo()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 4;
            var untouched = Build(m, "farm");
            var hand = Build(m, "farm");
            m.Tick();
            SetWorkers(m, hand, 2); // the same count, but now set by hand
            m.Tick();
            Assert.IsTrue(hand.HandSet);

            m.State.Players[0].Population = 1;
            m.Tick();
            Assert.AreEqual(1, untouched.Assigned);
            Assert.AreEqual(0, hand.Assigned, "the last built lost its two first");

            m.State.Players[0].Population = 4; // people come back
            m.Tick();
            Assert.AreEqual(2, untouched.Assigned, "an untouched building fills itself again");
            Assert.AreEqual(0, hand.Assigned, "a hand-set one waits for the player");
            Assert.AreEqual(2, Free(m));
        }

        // An untouched building that needs power and has none gives its people back, as it always has.
        [Test] public void AnUntouchedUnpoweredBuildingLeavesItsWorkersForOthers()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.foodPerPersonPerMinute = 0;
            defs.buildings[DefIndex.Building(defs, "sawmill")].requiresPower = true;
            var m = new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
            m.State.Players[0].Population = 2;
            var mill = Build(m, "sawmill");
            var farm = Build(m, "farm");
            m.Tick();
            Assert.AreEqual(0, mill.Assigned);
            Assert.AreEqual(0, mill.Workers);
            Assert.AreEqual(2, farm.Workers);
        }

        // Round 1 review: a worker the player frees with − stays free; an untouched short building does not take it.
        [Test] public void AWorkerFreedByHandStaysFree()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 3;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            Assert.AreEqual(2, farm.Assigned);
            Assert.AreEqual(1, mill.Assigned, "short: only one was left");

            SetWorkers(m, farm, 1);
            TestWorld.Run(m, 20);
            Assert.AreEqual(1, farm.Assigned);
            Assert.AreEqual(1, mill.Assigned, "the untouched mill leaves the freed worker alone");
            Assert.AreEqual(1, Free(m));

            SetWorkers(m, mill, 2); // the player puts the freed worker where they want it
            m.Tick();
            Assert.AreEqual(2, mill.Assigned);
            Assert.AreEqual(0, Free(m));
        }

        [Test] public void NewPeopleStillFillUntouchedBuildingsAfterAHandSet()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 3;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            SetWorkers(m, farm, 1);
            m.Tick();
            Assert.AreEqual(1, mill.Assigned);

            m.State.Players[0].Population = 4; // direct test write: someone is born
            m.Tick();
            Assert.AreEqual(2, mill.Assigned, "the newcomer goes to the short untouched mill");
            Assert.AreEqual(1, Free(m), "the worker freed by hand is still free");
        }

        [Test] public void PeopleBackFromTheArmyFillUntouchedBuildingsAfterAHandSet()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 4;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            SetWorkers(m, farm, 2); // hand-set at the same count
            m.Tick();

            m.State.Players[0].Enlisted = 2; // direct test writes; the economy step alone, as Enlisted is recomputed later
            EconomySystemStep(m);
            Assert.AreEqual(0, mill.Assigned, "the last built gave its two to the army");
            m.State.Players[0].Enlisted = 0;
            EconomySystemStep(m);
            Assert.AreEqual(2, mill.Assigned, "they come back to it");
            Assert.AreEqual(2, farm.Assigned);
        }

        [Test] public void ANewBuildingTakesTheFreeWorkersEvenAfterAHandSet()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 3;
            var farm = Build(m, "farm");
            m.Tick();
            SetWorkers(m, farm, 1);
            m.Tick();
            Assert.AreEqual(2, Free(m));

            var mill = Build(m, "sawmill");
            m.Tick();
            Assert.AreEqual(2, mill.Assigned, "a building takes what is free when it is finished");
            Assert.AreEqual(0, Free(m));
        }

        [Test] public void AutoReturnsAHandSetBuildingToFillingItself()
        {
            var m = NewMatch();
            m.State.Players[0].Population = 4;
            var farm = Build(m, "farm");
            var mill = Build(m, "sawmill");
            m.Tick();
            SetWorkers(m, mill, 0);
            TestWorld.Run(m, 5);
            Assert.IsTrue(mill.HandSet);
            Assert.AreEqual(2, Free(m));

            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = mill.Id });
            m.Tick();
            Assert.IsFalse(mill.HandSet);
            Assert.AreEqual(2, mill.Assigned, "it fills itself from the free workers again");
            Assert.AreEqual(2, farm.Assigned);
            Assert.AreEqual(0, Free(m));
        }

        [Test] public void InvalidAutoWorkersChangesNothing()
        {
            var m = NewMatch();
            var n = NewMatch();
            foreach (var x in new[] { m, n }) x.State.Players[0].Population = 2;
            var farm = Build(m, "farm"); var nFarm = Build(n, "farm");
            var house = Build(m, "house"); Build(n, "house");
            var theirs = Build(m, "farm", 1); var nTheirs = Build(n, "farm", 1);
            var site = Build(m, "sawmill"); var nSite = Build(n, "sawmill");
            site.Complete = false; nSite.Complete = false;
            m.Tick(); n.Tick();
            SetWorkers(m, farm, 1); SetWorkers(n, nFarm, 1);
            SetWorkers(m, theirs, 0, 1); SetWorkers(n, nTheirs, 0, 1);
            m.Tick(); n.Tick();

            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = theirs.Id });   // not the player's
            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = house.Id });    // takes no workers
            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = site.Id });     // not finished
            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = 9999 });        // unknown id
            m.Enqueue(new AutoWorkers { Player = 0, BuildingId = 0 });           // "none"
            m.Enqueue(new AutoWorkers { Player = 5, BuildingId = farm.Id });     // no such player
            Assert.DoesNotThrow(() => m.Tick());
            n.Tick();
            Assert.IsTrue(farm.HandSet);
            Assert.IsTrue(theirs.HandSet);
            Assert.AreEqual(n.Checksum(), m.Checksum());
        }

        [Test] public void ChecksumCoversTheAutomaticFillState()
        {
            var a = NewMatch();
            var b = NewMatch();
            var fa = Build(a, "farm");
            Build(b, "farm");
            Assert.AreEqual(a.Checksum(), b.Checksum());
            a.State.Players[0].WorkersSetByHand = true; // direct test writes
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "WorkersSetByHand");
            a.State.Players[0].WorkersSetByHand = false;
            a.State.Players[0].WorkersSeen = 7;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "WorkersSeen");
            a.State.Players[0].WorkersSeen = b.State.Players[0].WorkersSeen;
            fa.Opened = !fa.Opened;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "Opened");
        }

        [Test] public void ChecksumCoversAssignedAndHandSet()
        {
            var a = NewMatch();
            var b = NewMatch();
            var fa = Build(a, "farm");
            Build(b, "farm");
            Assert.AreEqual(a.Checksum(), b.Checksum());
            fa.Assigned = 1; // direct test writes
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "Assigned");
            fa.Assigned = 0;
            fa.HandSet = true;
            Assert.AreNotEqual(a.Checksum(), b.Checksum(), "HandSet");
        }
    }
}
