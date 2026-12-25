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

        // "Middle went dark by itself after I built the range": the first one stands in the middle already, but the player said so too.
        [Test]
        public void MiddleChosenForTheOnlySoldierBuildingIsFollowedToo()
        {
            var m = New();
            Put(m, "sheriff");
            SetAll(m, 1);
            Assert.AreEqual(1, Lane(m, Put(m, "range")), "chosen by the big control");
            Assert.AreEqual(1, Lane(m, Put(m, "stable")), "and the third");
            Put(m, "sheriff", 1);
            Assert.AreEqual(0, Lane(m, Put(m, "range", 1)), "the other town never chose: its turn order stays");

            m = New();
            var first = Put(m, "sheriff");
            foreach (int lane in new[] { 0, 1 }) { m.Enqueue(new SetBuildingLane { Player = 0, BuildingId = first.Id, Lane = lane }); m.Tick(); }
            Assert.AreEqual(1, Lane(m, Put(m, "range")), "chosen on the building");
        }

        [Test]
        public void TheChoiceIsSavedAndASaveFromBeforeItStillOpens()
        {
            var s = new MatchSession(MapLayout.Badlands, 1, 5, 0, TestWorld.LoadDefs(), houseRules: "stream");
            s.Match.State.Players[0].Wood = s.Match.State.Players[0].Gold = 5000000;
            Put(s.Match, "sheriff");
            SetAll(s.Match, 1);
            var file = SaveFile.From(s);
            var back = SaveFile.Load(SaveFile.Parse(file.Write()), TestWorld.LoadDefs(), null, out string error);
            Assert.IsNotNull(back, error);
            Assert.AreEqual(1, Lane(back.Match, Put(back.Match, "range")), "still chosen");

            string line = file.Snapshot.Split('\n').Single(l => l.TrimStart().StartsWith("TrailChosen"));
            file.Snapshot = file.Snapshot.Replace(line + "\n", "");
            var old = SaveFile.Parse(file.Write());
            back = SaveFile.Load(old, TestWorld.LoadDefs(), null, out error);
            Assert.IsNotNull(back, error);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, old.LoadedBy);
            Assert.AreEqual(0, Lane(back.Match, Put(back.Match, "range")), "in turn until the player chooses again");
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
