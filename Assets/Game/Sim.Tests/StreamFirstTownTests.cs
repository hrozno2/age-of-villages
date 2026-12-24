using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What new players tripped over in their first town: a Farm that did not count as food, and a new soldier building that left the trail all the others were on.</summary>
    public class StreamFirstTownTests
    {
        static Match New()
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; }
            return m;
        }

        // Places the building at the first tile round the hall that takes it.
        static Building Put(Match m, string id, int player = 0)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        m.Enqueue(new PlaceBuilding { Player = player, Def = def, Origin = at });
                        m.Tick();
                        return m.State.Buildings.Last(b => b.Owner == player && b.Def == def);
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static void SetAll(Match m, int lane)
        {
            foreach (var c in StreamOrders.SetLane(m.State, 0, StreamOrders.SoldierBuildings(m.State, 0), lane)) m.Enqueue(c);
            m.Tick();
        }

        static int Lane(Match m, Building b) { return Stream.LaneOf(m.State, b.Id); }

        [Test]
        public void ANewSoldierBuildingTakesTheTrailAllTheOthersAreOn()
        {
            var m = New();
            Put(m, "sheriff"); Put(m, "range");
            SetAll(m, 0);
            Assert.AreEqual(0, Lane(m, Put(m, "sheriff")), "all north: the new one goes north");
            SetAll(m, 2);
            Assert.AreEqual(2, Lane(m, Put(m, "sheriff")), "all south: the new one goes south");
            SetAll(m, 1);
            Assert.AreEqual(1, Lane(m, Put(m, "range")), "all in the middle: the new one too");
            int split = Lanes.Count(m.State.Map);
            SetAll(m, split);
            Assert.AreEqual(split, Lane(m, Put(m, "stable")), "all split: the new one too");
            Assert.AreEqual(1, Lane(m, Put(m, "sheriff", 1)), "the other town's choice is its own");
        }

        [Test]
        public void TheOnlySoldierBuildingIsFollowedOnceThePlayerHasMovedIt()
        {
            var m = New();
            Put(m, "sheriff");
            SetAll(m, 2);
            Assert.AreEqual(2, Lane(m, Put(m, "range")));
        }

        [Test]
        public void WithNothingChosenTheTrailsAreStillGivenInTurn()
        {
            var m = New();
            var given = new List<int>();
            foreach (var id in new[] { "sheriff", "sheriff", "sheriff", "range" }) given.Add(Lane(m, Put(m, id)));
            CollectionAssert.AreEqual(new[] { 1, 0, 2, 1 }, given);
        }

        [Test]
        public void AFarmIsFoodToo()
        {
            var m = New();
            Put(m, "sheriff");
            Assert.AreEqual("homestead", Next(m), "no food at all");
            Put(m, "farm");
            Assert.AreEqual("lumbercamp", Next(m), "the Farm feeds the town: wood is next");
        }

        static string Next(Match m)
        {
            var step = StreamStep.For(m.State, m.Defs, 0);
            return step.Kind == StepKind.Build ? m.Defs.buildings[step.Subject].id : step.Kind.ToString();
        }
    }
}
