using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's hero paths: one card for the whole squad, each hero riding its own path of that theme.</summary>
    public class StreamSquadPathTests
    {
        // The squad's own pick, as it was before the build board took it over (the board sets the card; see StreamBoardTests).
        static Match New(bool stream = true, int seed = 1)
        {
            var d = TestWorld.LoadDefs();
            d.houseRules.stream.board = null;
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = stream ? "stream" : null }, d);
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        // Every hero of the player is on the card's path for it.
        static void AllOn(Match m, int player, int card)
        {
            var sp = m.State.Shop.Players[player];
            for (int slot = 0; slot < 5; slot++)
            {
                var h = Teams.At(m.State, player, slot);
                int k = StreamSquadPath.PathFor(m.Defs, card, h.Def);
                Assert.GreaterOrEqual(k, 0, m.Defs.heroes[h.Def].id + " has a path on card " + card);
                Assert.AreEqual(k, sp.Path[slot], m.Defs.heroes[h.Def].id + " rides the card's path");
            }
        }

        [Test]
        public void EveryCardGivesEveryHeroItsOwnPathOfTheTheme()
        {
            var d = TestWorld.LoadDefs();
            var cards = d.houseRules.stream.squad.cards;
            Assert.AreEqual(3, cards.Count);
            for (int h = 0; h < d.heroes.Count; h++)
            {
                if (BuildPaths.Count(d, h) == 0) continue;
                var got = new HashSet<int>();
                for (int c = 0; c < cards.Count; c++)
                {
                    int k = StreamSquadPath.PathFor(d, c, h);
                    Assert.GreaterOrEqual(k, 0, d.heroes[h].id + " on " + cards[c].id);
                    got.Add(k);
                }
                Assert.AreEqual(3, got.Count, d.heroes[h].id + ": the three cards give three different paths");
            }
            foreach (var c in cards) foreach (var id in c.paths) Assert.IsTrue(d.shopLoop.paths.Exists(p => p.id == id), c.id + " names " + id);
        }

        [Test]
        public void OnePickPutsAllFiveHeroesOnTheirPathOfTheCard()
        {
            for (int card = 0; card < 3; card++)
            {
                var m = New();
                Run(m, 5);
                m.Enqueue(new SetSquadPath { Player = 0, Card = card });
                Run(m, 1);
                Assert.AreEqual(card, StreamSquadPath.CardOf(m.State, 0));
                AllOn(m, 0, card);
                Assert.AreEqual(-1, StreamSquadPath.CardOf(m.State, 1), "the other town picks its own");
            }
        }

        [Test]
        public void AOneHeroPickPicksTheCardThatHoldsIt()
        {
            var m = New();
            Run(m, 5);
            var h = Teams.At(m.State, 0, 2);
            int k = StreamSquadPath.PathFor(m.Defs, 1, h.Def);
            m.Enqueue(new SetBuildPath { Player = 0, Hero = 2, Path = k });
            Run(m, 1);
            Assert.AreEqual(1, StreamSquadPath.CardOf(m.State, 0));
            AllOn(m, 0, 1);
        }

        [Test]
        public void TheSquadAsksOnceAndPicksItselfWhenTheWaitRunsOut()
        {
            var m = New();
            var r = m.Defs.shopLoop.pick;
            Run(m, r.askTicks + 2);
            Assert.GreaterOrEqual(StreamSquadPath.AskedAt(m.State, 0), 0, "the squad asks");
            Assert.AreEqual(-1, StreamSquadPath.CardOf(m.State, 0));
            Assert.IsTrue(m.State.Shop.Players[0].Path.All(p => p < 0), "no hero picks on its own");
            Run(m, r.timeoutTicks + 2);
            int card = StreamSquadPath.CardOf(m.State, 0);
            Assert.GreaterOrEqual(card, 0, "the squad took a card by itself");
            AllOn(m, 0, card);
            Assert.IsTrue(m.State.Shop.Players[0].PickedBy.All(x => x == 2));
        }

        [Test]
        public void ThePickLocksOnceAHeroOwnsThreeItemsOfItsPath()
        {
            var m = New();
            Run(m, 5);
            m.Enqueue(new SetSquadPath { Player = 0, Card = 0 });
            Run(m, 1);
            var h = Teams.At(m.State, 0, 0);
            foreach (int it in BuildPaths.ChosenItems(m.State, m.Defs, h).Take(3)) h.Items.Add(it);
            m.Enqueue(new SetSquadPath { Player = 0, Card = 2 });
            Run(m, 1);
            Assert.AreEqual(0, StreamSquadPath.CardOf(m.State, 0));
            AllOn(m, 0, 0);
        }

        [Test]
        public void TheComputerPicksACardAndNotAlwaysTheSame()
        {
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 8; seed++)
            {
                var s = new MatchSession(MapLayout.Badlands, seed, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
                for (int i = 0; i < s.Match.Defs.shopLoop.pick.botPickTicks + 30; i++) s.Step();
                for (int p = 0; p < 2; p++)
                {
                    int card = StreamSquadPath.CardOf(s.Match.State, p);
                    Assert.GreaterOrEqual(card, 0, "seed " + seed + " player " + p);
                    AllOn(s.Match, p, card);
                    Assert.IsTrue(s.Match.State.Shop.Players[p].PickedBy.All(x => x == 1), "picked by command, not by the wait");
                    seen.Add(card);
                }
            }
            Assert.GreaterOrEqual(seen.Count, 2, "the computer varies its card");
        }

        [Test]
        public void ASaveKeepsTheSquadsCard()
        {
            var s = new MatchSession(MapLayout.Badlands, 3, 5, 0, TestWorld.LoadDefs(), houseRules: "stream") { BotPlaysHuman = true };
            for (int i = 0; i < 1400; i++) s.Step();
            int card = StreamSquadPath.CardOf(s.Match.State, 0);
            Assert.GreaterOrEqual(card, 0);
            var file = SaveFile.Parse(SaveFile.From(s).Write());
            var notes = new List<string>();
            var back = SaveFile.Load(file, TestWorld.LoadDefs(), null, out string error, notes);
            Assert.IsNotNull(back, error + " NOTES " + string.Join("; ", notes));
            Assert.AreEqual(card, StreamSquadPath.CardOf(back.Match.State, 0));
            Assert.AreEqual(StreamSquadPath.CardOf(s.Match.State, 1), StreamSquadPath.CardOf(back.Match.State, 1));
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            for (int i = 0; i < 300; i++) { s.Step(); back.Step(); }
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum(), "plays on the same");
        }

        [Test]
        public void TheNormalGameKeepsItsOnePickPerHero()
        {
            var m = New(false);
            Run(m, 5);
            m.Enqueue(new SetSquadPath { Player = 0, Card = 1 });
            Run(m, 1);
            Assert.IsTrue(m.State.Shop.Players[0].Path.All(p => p < 0), "the squad command does nothing outside the core game");
            Run(m, m.Defs.shopLoop.pick.askTicks + 2);
            Assert.GreaterOrEqual(m.State.Shop.Players[0].AskedAt[0], 0, "a hero still asks for itself");
        }
    }
}
