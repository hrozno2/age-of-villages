using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's orders for many buildings at once: one trail for all, levels for a group, an upgrade wherever it can be bought.</summary>
    public class StreamOrdersTests
    {
        static Match New()
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Send(Match m, System.Collections.Generic.IEnumerable<Command> list) { foreach (var c in list) m.Enqueue(c); m.Tick(); }

        static Building Put(Match m, int player, string id)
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
                        var b = m.State.Buildings.Last(x => x.Owner == player && x.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        for (int i = 0; i < 600 && !b.Complete; i++) m.Tick();
                        Assert.IsTrue(b.Complete, id + " stands");
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        static void Rich(Match m) { foreach (var p in m.State.Players) { p.Wood = p.Gold = p.Food = 5000000; } }

        [Test]
        public void OneTrailForEverySoldierBuildingAtOnce()
        {
            var m = New();
            Rich(m);
            var a = Put(m, 0, "sheriff"); var b = Put(m, 0, "sheriff"); var c = Put(m, 0, "range");
            var enemy = Put(m, 1, "sheriff");
            Run(m, 5);
            var mine = StreamOrders.SoldierBuildings(m.State, 0);
            CollectionAssert.AreEqual(new[] { a.Id, b.Id, c.Id }, mine);
            Assert.AreEqual(-1, StreamOrders.SharedLane(m.State, mine), "they start on different trails");
            Send(m, StreamOrders.SetLane(m.State, 0, mine, 2));
            Assert.AreEqual(2, StreamOrders.SharedLane(m.State, mine), "all down the south trail");
            Assert.AreEqual(1, Stream.LaneOf(m.State, enemy.Id), "the other town's is left alone");
            Assert.IsEmpty(StreamOrders.SetLane(m.State, 0, mine, 2), "nothing to send for what is set already");
            Send(m, StreamOrders.SetLane(m.State, 0, mine, Lanes.Count(m.State.Map)));
            Assert.AreEqual(Lanes.Count(m.State.Map), StreamOrders.SharedLane(m.State, mine), "or all split");
        }
    }
}
