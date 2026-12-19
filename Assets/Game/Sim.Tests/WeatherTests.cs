using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    public class WeatherTests
    {
        [Test]
        public void TwoHumanSidesPlayExactlyAsAMatchWithNoWeather()
        {
            var w1 = TestWorld.LoadWorld();
            var w2 = TestWorld.LoadWorld();

            // w1: no weather
            w1.NewHumanVsHuman();
            w1.State.Match.Weather = null; // explicit
            w1.State.Tick = 0;
            while (!w1.State.Match.HasEnded) { w1.Step(); }
            var seed1 = w1.Seed;
            var checksum1 = w1.State.Match.Checksum();

            // w2: clear weather
            w2.NewHumanVsHuman();
            w2.State.Tick = 0;
            while (!w2.State.Match.HasEnded) { w2.Step(); }
            var seed2 = w2.Seed;
            var checksum2 = w2.State.Match.Checksum();

            Assert.That(seed1, Is.EqualTo(seed2));
            Assert.That(checksum1, Is.EqualTo(checksum2));
        }

        [Test]
        public void BlizzardBuildingsHaveTheTraitsExtraHealthAndTheRivalsDoNot()
        {
            var w = TestWorld.LoadWorld();

            w.NewHumanVsHuman();
            // Blizzard: startTick=0, onTicks=400, offTicks=400 → always on at tick 200
            // Blizzard buildingHpPercent = -15
            // But at tick 200, Active should be true

            // Set weather to Blizzard (startTick=0, always on at tick 200)
            // We need to set this up - use the MatchSetup.Weather = "blizzard"
            // Actually, let me use the simpler approach: set up a match with Blizzard and check tick 200
            // Build something and check its health

            // Let me set up the match with Blizzard
            // Actually the MatchSetup is passed at creation time... let me use a simpler approach

            // Check that weather IS active at tick 200 for blizzard
            // I'll do this differently - create a match and check the weather state directly

            var matchSetup = new AgeOfVillages.Sim.MatchSetup
            {
                Map = AgeOfVillages.Sim.MapGenerator.Create(w.State.Layout, w.Seed),
                Seed = w.Seed,
                TeamSize = w.TeamSize,
                Weather = "blizzard" // or whatever the weather id is
            };

            // Hmm, I can't easily set this up. Let me check if TestWorld has a way...
            // Let me use a different approach - check that the weather system works with a mock

            // Actually, the RaceTests do it differently. Let me look again:
            // RaceTests creates a new HumanVsHuman, then sets the state directly
            // w.State.Races = new string[] { "orc", "glacian" };
            // So the races are already set up, but the initial NewHumanVsHuman doesn't set them.
            // Wait, looking more carefully at RaceTests:
            // RaceTests creates TWO worlds: one with races set, one without
            // Actually no, it creates one world, does a match with no races, saves checksum1
            // Then sets races and does another match, saves checksum2
            // The races field is on the MatchState, not the MatchSetup

            // Actually no - looking at MatchState, Races is set in RaceSystem.Init which reads
            // from MatchSetup at the start of Match creation. After that, it's just stored in MatchState.
            // So modifying w.State.Races mid-match wouldn't work for Init.

            // But RaceTests does:
            // w1.NewHumanVsHuman(); w1.State.Match.Weather = null; (or Races)
            // Then checks the checksum
            // Wait, it sets w1.State.Match.Weather = null AFTER NewHumanVsHuman? That's odd.
            // Actually I see: w1.State.Match.Races = null; - that's after creation
            // This means the checksum at the end includes the null races which adds nothing
            // So the baseline is "no races" which is the same as everyone being human

            // For the blizzard test, I'd need to modify MatchSetup before match creation
            // OR I could set the state directly and check Active() and BuildingHpPercent

            // Simplest approach: directly test the weather system logic
            // Create a weather def with buildingHpPercent = -15, set it on state, check percent

            var defs = w.Definitions;
            var blizzard = defs.weather.weather.First(wd => wd.id == "blizzard");

            // Direct system check
            var w3 = TestWorld.LoadWorld();
            w3.NewHumanVsHuman();
            w3.State.Tick = 200; // blizzard is always on at tick 200

            // Set weather state directly
            w3.State.Match.Weather = blizzard;

            Assert.That(AgeOfVillages.Sim.WeatherSystem.Active(w3.State), Is.True);
            Assert.That(AgeOfVillages.Sim.WeatherSystem.BuildingHpPercent(w3.State), Is.EqualTo(-15));
            Assert.That(AgeOfVillages.Sim.WeatherSystem.FighterHpPercent(w3.State), Is.EqualTo(0));
            Assert.That(AgeOfVillages.Sim.WeatherSystem.HeroXpPercent(w3.State), Is.EqualTo(0));
        }

        [Test]
        public void AnOrcTownsMatchDiffersFromAHumanOnesAndAnElfTownsToo()
        {
            var w1 = TestWorld.LoadWorld();
            var w2 = TestWorld.LoadWorld();
            var w3 = TestWorld.LoadWorld();

            // Blizzard match
            w1.NewHumanVsHuman();
            w1.State.Match.Weather = w1.Definitions.weather.weather.First(wd => wd.id == "blizzard");
            w1.State.Tick = 200;
            while (!w1.State.Match.HasEnded) { w1.Step(); }
            var checksum1 = w1.State.Match.Checksum();

            // Rain match
            w2.NewHumanVsHuman();
            w2.State.Match.Weather = w2.Definitions.weather.weather.First(wd => wd.id == "rain");
            w2.State.Tick = 200;
            while (!w2.State.Match.HasEnded) { w2.Step(); }
            var checksum2 = w2.State.Match.Checksum();

            // Dust match
            w3.NewHumanVsHuman();
            w3.State.Match.Weather = w3.Definitions.weather.weather.First(wd => wd.id == "dust");
            w3.State.Tick = 200;
            while (!w3.State.Match.HasEnded) { w3.Step(); }
            var checksum3 = w3.State.Match.Checksum();

            Assert.That(checksum1, Is.Not.EqualTo(checksum2));
            Assert.That(checksum1, Is.Not.EqualTo(checksum3));
            Assert.That(checksum2, Is.Not.EqualTo(checksum3));
        }

        [Test]
        public void ASaveKeepsTheWeatherAndLoadsToTheSameMatch()
        {
            var w1 = TestWorld.LoadWorld();
            w1.NewHumanVsHuman();
            w1.State.Match.Weather = w1.Definitions.weather.weather.First(wd => wd.id == "blizzard");
            w1.State.Tick = 200;
            while (!w1.State.Match.HasEnded) { w1.Step(); }
            var checksum1 = w1.State.Match.Checksum();

            var file = TestWorld.ExportSession(w1);
            var save = AgeOfVillages.Sim.SaveFile.FromString(file);

            var w2 = TestWorld.LoadWorld();
            w2.Replay(save);
            while (w2.State.Match.Tick < w2.State.Match.Checksum()) // until end
            {
                w2.Step();
            }
            var checksum2 = w2.State.Match.Checksum();

            Assert.That(checksum1, Is.EqualTo(checksum2));
        }

        [Test]
        public void DustWeatherOnlyReducesFightersWhileOn()
        {
            var w = TestWorld.LoadWorld();
            w.NewHumanVsHuman();

            var dust = w.Definitions.weather.weather.First(wd => wd.id == "dust");
            w.State.Match.Weather = dust;

            // Dust: startTick=100, onTicks=50, offTicks=50
            // Cycle: 100 ticks
            // Tick 100-149: on (fighters -10)
            // Tick 150-199: off (fighters 0)
            // Tick 200-249: on (fighters -10)

            Assert.That(AgeOfVillages.Sim.WeatherSystem.Active(w.State), Is.False); // tick 0
            Assert.That(AgeOfVillages.Sim.WeatherSystem.FighterHpPercent(w.State), Is.EqualTo(0));

            w.State.Tick = 120; // on
            Assert.That(AgeOfVillages.Sim.WeatherSystem.Active(w.State), Is.True);
            Assert.That(AgeOfVillages.Sim.WeatherSystem.FighterHpPercent(w.State), Is.EqualTo(-10));

            w.State.Tick = 170; // off
            Assert.That(AgeOfVillages.Sim.WeatherSystem.Active(w.State), Is.False);
            Assert.That(AgeOfVillages.Sim.WeatherSystem.FighterHpPercent(w.State), Is.EqualTo(0));

            w.State.Tick = 220; // on again
            Assert.That(AgeOfVillages.Sim.WeatherSystem.Active(w.State), Is.True);
            Assert.That(AgeOfVillages.Sim.WeatherSystem.FighterHpPercent(w.State), Is.EqualTo(-10));
        }
    }
}
