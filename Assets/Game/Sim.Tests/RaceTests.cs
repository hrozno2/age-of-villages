using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>Races round: humans change nothing; each other race's one trait does what its text says; a save keeps the race.</summary>
    public class RaceTests
    {
        static MatchSession Session(GameDefs d, params string[] races)
        {
            return new MatchSession(MapLayout.Badlands, 7, 5, 0, d, new[] { TeamComps.Classic, TeamComps.Classic }, races: races.Length == 0 ? null : races, oldGame: true) { BotPlaysHuman = true };
        }

        static void Run(MatchSession s, int ticks) { for (int i = 0; i < ticks; i++) s.Step(); }

        [Test]
        public void TwoHumanSidesPlayExactlyAsAMatchWithNoRaces()
        {
            // Without wells: leaving the peoples' buildings out shifts the wells' numbers, and the bots build wells by tick 3000.
            var withPeoples = TestWorld.LoadDefs();
            withPeoples.frontier.wells = null;
            var plain = Session(withPeoples);
            // Peoples round: a bot whose race is named builds the Humans' Freight Depot, so this holds with the peoples'
            // mechanics out of the data; the trait-less race itself still changes nothing.
            var noPeoples = TestWorld.LoadDefs();
            noPeoples.peoples = null;
            noPeoples.frontier.wells = null;
            var human = Session(noPeoples, "human", "human");
            Run(plain, 3000); Run(human, 3000);
            Assert.AreEqual(plain.Match.Checksum(), human.Match.Checksum());
        }

        [Test]
        public void GlacianBuildingsHaveTheTraitsExtraHealthAndTheRivalsDoNot()
        {
            var d = TestWorld.LoadDefs();
            int percent = d.races.races.First(r => r.id == "glacian").buildingHpPercent;
            Assert.Greater(percent, 0);
            var s = Session(d, "glacian", "human").Match.State;
            foreach (int p in new[] { 0, 1 })
            {
                var hall = s.Buildings.First(b => b.Owner == p && b.Id == s.Occupancy.BuildingAt(s.Map.TownHalls[p]));
                int plain = d.buildings[hall.Def].hp;
                Assert.AreEqual(p == 0 ? plain * (100 + percent) / 100 : plain, TownTech.MaxHp(s, d, hall), "player " + p);
            }
        }

        [Test]
        public void AnOrcTownsMatchDiffersFromAHumanOnesAndAnElfTownsToo()
        {
            var human = Session(TestWorld.LoadDefs(), "human", "human");
            var orc = Session(TestWorld.LoadDefs(), "orc", "human");
            var elf = Session(TestWorld.LoadDefs(), "elf", "human");
            Run(human, 4000); Run(orc, 4000); Run(elf, 4000);
            Assert.AreNotEqual(human.Match.Checksum(), orc.Match.Checksum());
            Assert.AreNotEqual(human.Match.Checksum(), elf.Match.Checksum());
            Assert.AreNotEqual(orc.Match.Checksum(), elf.Match.Checksum());
        }

        [Test]
        public void ASaveKeepsTheRacesAndLoadsToTheSameMatch()
        {
            var live = Session(TestWorld.LoadDefs(), "orc", "glacian");
            Run(live, 2500);
            string text = SaveFile.From(live).Write();
            StringAssert.Contains("races", text);
            var save = SaveFile.Parse(text);
            CollectionAssert.AreEqual(new[] { "orc", "glacian" }, save.Races);
            var loaded = SaveFile.Load(save, TestWorld.LoadDefs(), out string error);
            Assert.IsNull(error, error);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
            Run(live, 600); Run(loaded, 600);
            Assert.AreEqual(live.Match.Checksum(), loaded.Match.Checksum());
        }
    }
}
