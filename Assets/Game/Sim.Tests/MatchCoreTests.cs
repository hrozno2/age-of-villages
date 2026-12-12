using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class MatchCoreTests
    {
        [Test] public void NewMatchStartsFromRules()
        {
            var m = TestWorld.NewMatch(); var p = m.State.Players[0]; var r = m.Defs.rules;
            Assert.AreEqual(r.startFood * 1000, p.Food); Assert.AreEqual(r.startPopulation, p.Population);
            Assert.AreEqual(2, m.State.Buildings.Count); Assert.AreEqual(3, m.State.Points.Length);
            Assert.AreEqual(Winner.None, m.State.Winner);
        }

        [Test] public void SameCommandsSameChecksum()
        {
            ulong Play() { var m = TestWorld.NewMatch(3); m.Enqueue(new SetTarget { Player = 0, TargetId = 1 }); TestWorld.Run(m, 600); return m.Checksum(); }
            Assert.AreEqual(Play(), Play());
        }

        [Test] public void ChecksumChangesWithState()
        {
            var a = TestWorld.NewMatch(); var b = TestWorld.NewMatch(); b.Enqueue(new SetTarget { Player = 0, TargetId = 0 });
            TestWorld.Run(a, 1); TestWorld.Run(b, 1); Assert.AreNotEqual(a.Checksum(), b.Checksum());
        }

        [Test] public void CommandsApplyOnNextTick()
        {
            var m = TestWorld.NewMatch(); m.Enqueue(new SetTarget { Player = 0, TargetId = 0 });
            Assert.AreEqual(3, m.State.Players[0].TargetId); m.Tick(); Assert.AreEqual(0, m.State.Players[0].TargetId);
        }

        [Test] public void ResignEndsMatch()
        {
            var m = TestWorld.NewMatch(); m.Enqueue(new Resign { Player = 0 }); m.Tick();
            Assert.AreEqual(Winner.Player1, m.State.Winner); int t = m.State.Tick; m.Tick(); Assert.AreEqual(t, m.State.Tick);
        }

        [Test] public void BothHallsDeadIsDraw()
        {
            var m = TestWorld.NewMatch(); foreach (var b in m.State.Buildings) b.Hp = 0; m.Tick();
            Assert.AreEqual(Winner.Draw, m.State.Winner);
        }

        [Test] public void GarbageCommandsAreIgnored()
        {
            var m = TestWorld.NewMatch(); ulong before = m.Checksum();
            m.Enqueue(new SetTarget { Player = 0, TargetId = 99 }); m.Enqueue(new SetTarget { Player = 7, TargetId = 0 });
            m.Enqueue(new SetBoardSlot { Player = 0, Slot = -1, UnitDef = 0 }); m.Enqueue(new SetBoardSlot { Player = 0, Slot = 0, UnitDef = 99 });
            m.Enqueue(new PlaceBuilding { Player = 0, Def = 99, Origin = new TilePos { X = -5, Y = 500 } }); m.Enqueue(null);
            var n = TestWorld.NewMatch(); m.Tick(); n.Tick();
            Assert.AreEqual(n.Checksum(), m.Checksum());
        }
    }
}
