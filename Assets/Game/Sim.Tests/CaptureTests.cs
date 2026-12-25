using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // Point 0 sits at (48, 48), far from both towns. Units are parked (speed 0) so they stay where a test puts them.
    public class CaptureTests
    {
        static Match NewMatchWith(System.Action<GameDefs> tweak)
        {
            var defs = TestWorld.LoadDefs();
            foreach (var u in defs.units) u.speed = 0;
            if (tweak != null) tweak(defs);
            return new Match(new MatchSetup { OldGame = true, Map = MapGenerator.Create(MapLayout.ThreeLanes, 1), Seed = 1 }, defs);
        }

        static TilePos PointTile(Match m) { return m.State.Points[0].Pos; }

        static TilePos Offset(TilePos t, int dx, int dy) { return new TilePos(t.X + dx, t.Y + dy); }

        [Test] public void UncontestedPresenceCaptures()
        {
            var m = NewMatchWith(null);
            var c = m.State.Points[0];
            int ticks = m.Defs.rules.captureTicks;
            TestWorld.SpawnUnit(m, 0, "deputy", PointTile(m));
            TestWorld.Run(m, ticks - 1);
            Assert.AreEqual(-1, c.Owner, "not yet, one tick short");
            Assert.AreEqual(0, c.Capturer);
            Assert.AreEqual(ticks - 1, c.Progress);
            m.Tick();
            Assert.AreEqual(0, c.Owner, "captured after captureTicks ticks");
            Assert.AreEqual(0, c.Progress, "progress resets on capture");
        }

        [Test] public void ContestedPointDoesNotFlip()
        {
            var m = NewMatchWith(d => d.units[DefIndex.Unit(d, "deputy")].hp = 100000); // they fight; nobody dies
            var c = m.State.Points[0];
            var a = TestWorld.SpawnUnit(m, 0, "deputy", PointTile(m));
            var b = TestWorld.SpawnUnit(m, 1, "deputy", Offset(PointTile(m), 1, 0));
            TestWorld.Run(m, 200);
            Assert.IsTrue(m.State.Units.Contains(a) && m.State.Units.Contains(b), "both still present");
            Assert.AreEqual(-1, c.Owner, "unchanged");
            Assert.AreEqual(0, c.Progress, "no progress while contested");
        }

        [Test] public void LeavingDecaysProgress()
        {
            var m = NewMatchWith(null);
            var c = m.State.Points[0];
            var u = TestWorld.SpawnUnit(m, 0, "deputy", PointTile(m));
            TestWorld.Run(m, 20);
            Assert.AreEqual(20, c.Progress);
            u.Pos = Geo.TileCenter(Offset(PointTile(m), 10, 0)); // direct test write: it walked off
            TestWorld.Run(m, 5);
            Assert.AreEqual(15, c.Progress, "falls by one a tick with nobody there");
            Assert.AreEqual(-1, c.Owner);
            TestWorld.Run(m, 30);
            Assert.AreEqual(0, c.Progress, "and stops at 0");
        }

        [Test] public void OwnedPointPaysGold()
        {
            var m = NewMatchWith(null);
            m.State.Points[0].Owner = 0; // direct test write: player 0 holds point 0
            int before0 = m.State.Players[0].Gold, before1 = m.State.Players[1].Gold;
            TestWorld.Run(m, 600);
            Assert.AreEqual(m.Defs.rules.pointGoldPerMinute * 1000, m.State.Players[0].Gold - before0, "pointGoldPerMinute a minute");
            Assert.AreEqual(before1, m.State.Players[1].Gold, "nothing for the other side");

            // 7 gold a minute is 11.67 milli-gold a tick: the remainder carries, so a minute still pays exactly 7.
            var odd = NewMatchWith(d => d.rules.pointGoldPerMinute = 7);
            odd.State.Points[0].Owner = 0;
            int start = odd.State.Players[0].Gold;
            odd.Tick();
            Assert.AreEqual(11, odd.State.Players[0].Gold - start, "whole milli-gold only");
            TestWorld.Run(odd, 599);
            Assert.AreEqual(7_000, odd.State.Players[0].Gold - start, "no gold lost to rounding");

            ulong sum = odd.Checksum();
            odd.State.Points[0].GoldRemainder++;
            Assert.AreNotEqual(sum, odd.Checksum(), "the remainder is in the checksum");
        }
    }
}
