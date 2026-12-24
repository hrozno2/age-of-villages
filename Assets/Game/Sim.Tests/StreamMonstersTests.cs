using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's great monsters: what a player is told about the next one holds.</summary>
    public class StreamMonstersTests
    {
        [Test]
        public void TheNextGreatMonsterIsTheOneAndComesAtTheTimeThePlayerIsTold()
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            var s = m.State; var d = m.Defs;
            int c = System.Array.FindIndex(s.Lane.Camps, x => d.lane.campKinds[x.Kind].boss);
            var camp = s.Lane.Camps[c];
            Assert.AreEqual("flyer", Next(m, c, out int ticks), "the first one");
            Assert.AreEqual(camp.RespawnTicks, ticks);

            // The Flyer falls a minute before the Red Ghost's time: the Ghost comes then, long before a Flyer would be back.
            s.Tick = d.houseRules.stream.ghostTick - 600;
            camp.RespawnTicks = d.lane.campKinds[camp.Kind].respawnTicks;
            Assert.AreEqual("redghost", Next(m, c, out ticks));
            Assert.AreEqual(600, ticks);
            for (int i = 0; i < 590; i++) m.Tick();
            Assert.IsFalse(camp.Up, "not a second earlier");
            for (int i = 0; i < 20; i++) m.Tick();
            Assert.IsTrue(camp.Up, "nor a second later");
            Assert.AreEqual("redghost", Next(m, c, out _), "and it is the one that stands there");

            // It comes once a match: after it the Flyer again, in the Flyer's own time.
            camp.Up = false;
            s.Units.RemoveAll(u => u.Owner == Camps.Neutral && u.Slot == c);
            StreamSpoils.Cleared(s, d, 0, camp);
            Assert.AreEqual("flyer", Next(m, c, out ticks));
            Assert.AreEqual(camp.RespawnTicks, ticks);
        }

        [TestCase(-1, "flyer")]
        [TestCase(0, "flyer")] // both due on the same tick: the Flyer is there first
        [TestCase(1, "redghost")]
        public void TheOneThePlayerIsToldComesWhenBothAreDueTogether(int flyerLater, string first)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 1), Seed = 1, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
            var s = m.State; var d = m.Defs;
            int c = System.Array.FindIndex(s.Lane.Camps, x => d.lane.campKinds[x.Kind].boss);
            var camp = s.Lane.Camps[c];
            s.Tick = d.houseRules.stream.ghostTick - 50;
            camp.RespawnTicks = 50 + flyerLater;
            Assert.AreEqual(first, Next(m, c, out _), "told");
            for (int i = 0; i < 60 && !camp.Up; i++) m.Tick();
            Assert.IsTrue(camp.Up);
            Assert.AreEqual(first, d.lane.campKinds[camp.Kind].id, "came");
        }

        static string Next(Match m, int camp, out int ticks) { return m.Defs.lane.campKinds[StreamSpoils.NextMonster(m.State, m.Defs, camp, out ticks)].id; }
    }
}
