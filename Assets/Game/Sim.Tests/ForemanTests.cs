using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The town foreman: which merge and which tower helper come next for a player (he sends nothing himself).
    public class ForemanTests
    {
        static Match New()
        {
            var defs = TestWorld.LoadDefs();
            defs.rules.waveIntervalTicks = 1000000;
            var m = TestWorld.NewMatch(defs, MapLayout.Badlands, 5, 1);
            TestWorld.Give(m, 0, 5000, 5000, 5000);
            return m;
        }

        static int Def(Match m, string id) { return DefIndex.Building(m.Defs, id); }

        static bool Next(Match m, int def, out TilePos at) { return TownForeman.NextHelper(m.State, m.Defs, 0, def, new List<int>(), out at); }

        static Building TowerOf(Match m, TilePos at) { return WellSystem.TowerAt(m.State, m.Defs, 0, at); }

        static int Tier(Match m, Building tower) { return m.Defs.buildings[tower.Def].laneTier; }

        // Places what comes next until nothing does, each one finished at once. Returns the towers in order.
        static List<Building> Fill(Match m, string id)
        {
            var towers = new List<Building>();
            while (towers.Count < 50 && Next(m, Def(m, id), out var at))
            {
                towers.Add(TowerOf(m, at));
                TestWorld.CompleteBuilding(m, 0, id, at.X, at.Y);
            }
            return towers;
        }

        static void ThreeAlike(Match m)
        {
            var slots = m.State.Players[0].BoardSlots;
            for (int i = 0; i < slots.Length; i++) { slots[i] = -1; m.State.Tech.Players[0].Stars[i] = 1; }
            for (int i = 1; i < 4; i++) slots[i] = DefIndex.Unit(m.Defs, "deputy");
        }

        [Test]
        public void ThreeAlikeMergeOnlyWithAStaffedSmithy()
        {
            var m = New();
            ThreeAlike(m);
            Assert.AreEqual(-1, TownForeman.MergeSlot(m.State, m.Defs, 0), "no Smithy");
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            var smithy = TestWorld.CompleteBuilding(m, 0, "smithy", at.X, at.Y);
            smithy.Assigned = smithy.Workers = 1; smithy.HandSet = smithy.Opened = true;
            Assert.AreEqual(1, TownForeman.MergeSlot(m.State, m.Defs, 0));
            // The order itself is FusionTests' (a test board of written tokens is not a real one, so it is not sent here).
            m.State.Tech.Players[0].ForgeSlot = 1; // direct test write: a forge runs
            Assert.AreEqual(-1, TownForeman.MergeSlot(m.State, m.Defs, 0), "nothing more while it forges");
        }

        [Test]
        public void TwoAlikeAreLeftAlone()
        {
            var m = New();
            ThreeAlike(m);
            m.State.Players[0].BoardSlots[3] = -1;
            var at = TestWorld.Spot(m, 0, Terrain.Dirt);
            TestWorld.CompleteBuilding(m, 0, "smithy", at.X, at.Y).Workers = 1;
            Assert.AreEqual(-1, TownForeman.MergeSlot(m.State, m.Defs, 0));
        }

        [Test]
        public void TheKindIsTheOneThePlayerPlacedFirst()
        {
            var m = New();
            Assert.AreEqual(-1, TownForeman.FirstHelper(m.State, m.Defs, 0), "none until the player places one");
            Assert.IsTrue(Next(m, Def(m, "hitchingpost"), out var a));
            TestWorld.CompleteBuilding(m, 0, "hitchingpost", a.X, a.Y);
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out var b));
            TestWorld.CompleteBuilding(m, 0, "waterwagon", b.X, b.Y);
            Assert.AreEqual(Def(m, "hitchingpost"), TownForeman.FirstHelper(m.State, m.Defs, 0));
            Assert.AreEqual(-1, TownForeman.FirstHelper(m.State, m.Defs, 1), "the other town has none");
        }

        [Test]
        public void FrontTowersFillFirstThenTheInnerOnesThenNoMore()
        {
            var m = New();
            int outer = 0, inner = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == 0) { int t = Tier(m, b); if (t == 1) outer++; else if (t == 2) inner++; }
            var r = m.Defs.frontier.wells;
            var towers = Fill(m, "waterwagon");
            Assert.AreEqual(outer * r.outerPlaces + inner * r.innerPlaces, towers.Count);
            for (int i = 0; i < towers.Count; i++) Assert.AreEqual(i < outer * r.outerPlaces ? 1 : 2, Tier(m, towers[i]), "helper " + i);
            Assert.AreEqual(outer, new HashSet<Building>(towers.GetRange(0, outer)).Count, "one by each front tower before a second");
        }

        [Test]
        public void ALostHelperIsReplacedAtTheSameTower()
        {
            var m = New();
            Fill(m, "ammocrate");
            var lost = m.State.Buildings.Find(b => b.Owner == 0 && b.Def == Def(m, "ammocrate"));
            var tower = TowerOf(m, lost.Origin);
            lost.Hp = 0;
            TestWorld.Run(m, 2);
            Assert.IsTrue(Next(m, Def(m, "ammocrate"), out var at));
            Assert.AreSame(tower, TowerOf(m, at));
        }

        [Test]
        public void HeLeavesTheReserveInStock()
        {
            var m = New();
            var d = m.Defs.buildings[Def(m, "waterwagon")];
            var r = m.Defs.frontier.wells;
            Assert.Greater(r.foremanWood, 0); Assert.Greater(r.foremanGold, 0);
            TestWorld.Give(m, 0, 100, d.costWood + r.foremanWood - 1, 5000);
            Assert.IsFalse(Next(m, Def(m, "waterwagon"), out _), "wood");
            TestWorld.Give(m, 0, 100, 5000, d.costGold + r.foremanGold - 1);
            Assert.IsFalse(Next(m, Def(m, "waterwagon"), out _), "gold");
            TestWorld.Give(m, 0, 100, d.costWood + r.foremanWood, d.costGold + r.foremanGold);
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out _));
        }

        [Test]
        public void HeWaitsForTheBuildersOtherWork()
        {
            var m = New();
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out var at));
            m.Enqueue(new PlaceBuilding { Player = 0, Def = Def(m, "waterwagon"), Origin = at });
            m.Tick();
            Assert.AreEqual(1, m.State.Builders[0].Queue.Count, "the order he gives is taken");
            Assert.IsFalse(Next(m, Def(m, "waterwagon"), out _));
        }

        [Test]
        public void HeSendsNobodyToATowerWithEnemiesAtIt()
        {
            var m = New();
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out var at));
            var tower = TowerOf(m, at);
            var foe = m.State.Units.Find(u => u.Owner == 1);
            foe.Pos = Geo.TileCenter(new TilePos(tower.Origin.X + 3, tower.Origin.Y));
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out var other));
            Assert.AreNotSame(tower, TowerOf(m, other));
        }

        [Test]
        public void ATowerWithNoGroundIsNotedAndSkipped()
        {
            var m = New();
            Assert.IsTrue(Next(m, Def(m, "waterwagon"), out var at));
            var tower = TowerOf(m, at);
            var noSite = new List<int> { tower.Id };
            Assert.IsTrue(TownForeman.NextHelper(m.State, m.Defs, 0, Def(m, "waterwagon"), noSite, out var other));
            Assert.AreNotSame(tower, TowerOf(m, other));
        }

        [Test]
        public void AskingChangesNothingInTheMatch()
        {
            var m = New();
            ThreeAlike(m);
            ulong before = m.Checksum();
            TownForeman.MergeSlot(m.State, m.Defs, 0);
            TownForeman.FirstHelper(m.State, m.Defs, 0);
            Next(m, Def(m, "waterwagon"), out _);
            Assert.AreEqual(before, m.Checksum());
        }
    }
}
