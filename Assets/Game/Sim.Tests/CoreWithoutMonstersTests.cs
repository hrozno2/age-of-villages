using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    // The core game has no great monster (25 December 2026): no camp of one on any map, and a match saved with one alive
    // goes on without it.
    public class CoreWithoutMonstersTests
    {
        [Test]
        public void NoCoreMapHasABossAndBothTownsHaveAsManyCamps([Values(MapLayout.Badlands, MapLayout.Splitwater, MapLayout.BitterFlats, MapLayout.AshfallCaldera, MapLayout.LongwinterHollow, MapLayout.Wheelhouse)] MapLayout map)
        {
            var m = new MatchSession(map, 3, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id).Match;
            var camps = m.State.Lane.Camps;
            Assert.IsNotEmpty(camps);
            int last = m.State.Map.Width - 1;
            for (int i = 0; i < camps.Length; i++)
            {
                Assert.IsFalse(Camps.IsBoss(m.State, m.Defs, i));
                Assert.IsTrue(camps.Any(c => c.Kind == camps[i].Kind && c.Pos.X == last - camps[i].Pos.X && c.Pos.Y == last - camps[i].Pos.Y), "a camp like it across the map from " + camps[i].Pos.X + "," + camps[i].Pos.Y);
            }
            Assert.IsFalse(m.State.Frontier.Wheel.On, "a boss turned the Wheel");
        }

        // Badlands lost the boss's camp, so its list is one shorter; on Splitwater a camp like its twin stands there instead.
        [TestCase("core-red-ghost-awake")]
        [TestCase("core-flyer-awake")]
        public void AMatchSavedWithAGreatMonsterGoesOnWithoutIt(string fixture)
        {
            var notes = new List<string>();
            var save = SaveFile.Parse(File.ReadAllText("Assets/Game/Sim.Tests/Fixtures/" + fixture + ".sav"));
            var session = SaveFile.Load(save, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.AreEqual(SaveFile.LoadPath.Snapshot, save.LoadedBy, error + " " + save.LoadReason);
            var s = session.Match.State;
            Assert.AreEqual(save.Tick, s.Tick);
            session.BotPlaysHuman = true;
            for (int t = 0; t < 1500 && s.Winner == Winner.None; t++)
            {
                foreach (var u in s.Units)
                    if (u.Owner == Camps.Neutral && u.Hp > 0) Assert.IsTrue(s.Lane.Camps[u.Slot].Up && u.Id >= s.Lane.Camps[u.Slot].FirstId, "every beast has its camp");
                session.Step();
            }
            for (int c = 0; c < s.Lane.Camps.Length; c++)
            {
                Assert.IsFalse(Camps.IsBoss(s, session.Match.Defs, c));
                Assert.IsTrue(s.Lane.Camps[c].Up == s.Units.Exists(u => u.Owner == Camps.Neutral && u.Slot == c), "a camp without beasts waits for its next ones");
            }
        }

        // With no monster to go to, a roamer has only the camps: on Ashfall Caldera one stood at this mesa for three minutes,
        // a step straight on and a step back round it in turn, on its way to the camp at 104,54.
        [Test]
        public void ARoamerWalksRoundAMesaToItsCamp()
        {
            var m = new MatchSession(MapLayout.AshfallCaldera, 27, 5, 0, TestWorld.LoadDefs(), houseRules: Stream.Id).Match;
            var s = m.State;
            int camp = System.Array.FindIndex(s.Lane.Camps, c => c.Pos.X == 104 && c.Pos.Y == 54);
            var h = s.Heroes[7];
            var hero = HeroSystem.HeroUnit(s, h);
            var t = TeamSystem.Of(s, h);
            hero.Pos = new Vec2i(90138, 48758);
            h.Mode = HeroMode.Jungle;
            t.HasWalk = true;
            t.WalkTo = Camps.Centre(s, camp);
            for (int i = 0; i < 600; i++) MovementSystem.Step(s, m.Defs);
            Assert.Less(Geo.DistSq(hero.Pos, t.WalkTo), 4L * Geo.Tile * Geo.Tile, "still at " + hero.Pos.X + "," + hero.Pos.Y);
        }
    }
}
