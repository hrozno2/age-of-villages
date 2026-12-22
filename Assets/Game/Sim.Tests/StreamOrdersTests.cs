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

        [Test]
        public void AGroupLevelsAsFarAsTheStockGoesCheapestFirst()
        {
            var m = New();
            Rich(m);
            var ids = new[] { Put(m, 0, "stable"), Put(m, 0, "sheriff"), Put(m, 0, "range") }.Select(x => x.Id).ToList();
            m.State.Tech.Players[0].HallTier = 3;
            Run(m, 30);
            foreach (int id in ids) Assert.AreEqual(TechResult.Ok, TownTech.CheckLevel(m.State, m.Defs, 0, id), "staffed and ready");
            var prices = ids.ToDictionary(id => id, id => StreamOrders.LevelPrice(m.State, m.Defs, 0, id));
            var order = ids.OrderBy(id => prices[id].Wood + prices[id].Gold).ToList();
            var p = m.State.Players[0];
            // Enough for the two cheapest, not for all three.
            p.Wood = (prices[order[0]].Wood + prices[order[1]].Wood) * 1000;
            p.Gold = (prices[order[0]].Gold + prices[order[1]].Gold) * 1000;
            Assume.That(p.Wood < (prices[order[0]].Wood + prices[order[1]].Wood + prices[order[2]].Wood) * 1000L || p.Gold < (prices[order[0]].Gold + prices[order[1]].Gold + prices[order[2]].Gold) * 1000L);
            var list = StreamOrders.LevelUp(m.State, m.Defs, 0, ids);
            CollectionAssert.AreEqual(new[] { order[0], order[1] }, list.Cast<BuyLevel>().Select(x => x.BuildingId));
            Send(m, list);
            Assert.AreEqual(TechJob.Level, TownTech.Entry(m.State, order[0]).Job);
            Assert.AreEqual(TechJob.Level, TownTech.Entry(m.State, order[1]).Job);
            Assert.IsTrue(TownTech.Entry(m.State, order[2]) == null || TownTech.Entry(m.State, order[2]).Job == TechJob.None, "the dearest waits");
            Assert.AreEqual(0, p.Wood / 1000); Assert.AreEqual(0, p.Gold / 1000);
            Assert.IsEmpty(StreamOrders.LevelUp(m.State, m.Defs, 0, ids), "busy and broke: nothing more");
        }

        [Test]
        public void AnUpgradeIsBoughtAtWhicheverBuildingIsFree()
        {
            var m = New();
            Rich(m);
            var one = Put(m, 0, "smithy"); var two = Put(m, 0, "smithy");
            Run(m, 30);
            var ups = m.Defs.houseRules.stream.upgrades;
            int lead = ups.FindIndex(u => u.id == "sharperlead1"), leather = ups.FindIndex(u => u.id == "thickerleather1"), tin = ups.FindIndex(u => u.id == "tinstars");
            var first = (BuyUpgrade)StreamOrders.BuyUpgrade(m.State, m.Defs, 0, lead);
            Assert.AreEqual(one.Id, first.BuildingId);
            Send(m, new Command[] { first });
            var second = (BuyUpgrade)StreamOrders.BuyUpgrade(m.State, m.Defs, 0, leather);
            Assert.AreEqual(two.Id, second.BuildingId, "the first smithy is busy");
            Send(m, new Command[] { second });
            Assert.IsNull(StreamOrders.BuyUpgrade(m.State, m.Defs, 0, lead), "under way");
            StreamOrders.UpgradeAt(m.State, m.Defs, 0, tin, out var r);
            Assert.AreEqual(UpgradeResult.Unknown, r, "no Sheriff's Office");
            Run(m, ups[lead].ticks + 2);
            Assert.IsTrue(StreamUpgrades.Done(m.State, 0, lead) && StreamUpgrades.Done(m.State, 0, leather));
        }
    }
}
