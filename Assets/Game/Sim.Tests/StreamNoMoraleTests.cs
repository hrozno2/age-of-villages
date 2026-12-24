using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game has no morale (owner): no gain, no loss, no effect on damage or retreat; the old game keeps it.</summary>
    public class StreamNoMoraleTests
    {
        static Match New(bool stream)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, 3), Seed = 3, TeamSize = 5, HouseRules = stream ? "stream" : null }, TestWorld.LoadDefs());
        }

        static int Mood(Match m, int player, int slot) { return MoraleSystem.Of(m.State, Teams.At(m.State, player, slot)).Morale; }

        [Test]
        public void PraiseAndAMatchLeaveMoraleAtZeroInTheCoreGameButNotTheOld()
        {
            var old = New(false);
            old.Enqueue(new Cheer { Player = 0, Hero = 0, Praise = true });
            old.Tick();
            Assert.Greater(Mood(old, 0, 0), 0, "the old game: praise lifts morale");

            var core = New(true);
            core.Enqueue(new Cheer { Player = 0, Hero = 0, Praise = true });
            for (int i = 0; i < 3000; i++) core.Tick();
            for (int p = 0; p < 2; p++)
                for (int slot = 0; slot < 5; slot++) Assert.AreEqual(0, Mood(core, p, slot), "p" + p + " hero " + slot);
        }

        [Test]
        public void MoraleChangesNoDamageNorRetreatInTheCoreGame()
        {
            foreach (bool stream in new[] { false, true })
            {
                var m = New(stream);
                var h = Teams.At(m.State, 0, 0);
                var unit = HeroSystem.HeroUnit(m.State, h);
                var mh = MoraleSystem.Of(m.State, h);
                mh.Morale = m.Defs.morale.max; // direct test write: the best mood
                int high = MoraleSystem.Damage(m.State, m.Defs, unit, 1000), highShift = MoraleSystem.RetreatShift(m.State, m.Defs, h);
                mh.Morale = m.Defs.morale.min;
                int low = MoraleSystem.Damage(m.State, m.Defs, unit, 1000), lowShift = MoraleSystem.RetreatShift(m.State, m.Defs, h);
                if (!stream) { Assert.Greater(high, low, "old game: mood moves damage"); Assert.Greater(lowShift, highShift, "old game: mood moves retreat"); continue; }
                Assert.AreEqual(1000, high);
                Assert.AreEqual(1000, low);
                Assert.AreEqual(highShift, lowShift, "core game: mood moves no retreat");
            }
        }
    }
}
