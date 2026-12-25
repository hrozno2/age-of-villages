using System.Collections.Generic;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The levels of the computer opponent in the core game.</summary>
    public class BotLevelTests
    {
        // The core game on Badlands between two computers, the second one at this level, ticked on demand.
        sealed class Game
        {
            readonly BotController[] bots;
            readonly List<Command> orders = new List<Command>();
            public readonly Match Match;

            public Game(BotLevelDef level, int seed = 3)
            {
                var d = TestWorld.LoadDefs();
                if (level != null) { level.id = "probe"; d.qa.levels.Add(level); }
                Match = new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = Stream.Id }, d);
                bots = new[] { new BotController(1, seed) { Level = level?.id }, new BotController(0, seed + 7919) };
            }

            public void Tick()
            {
                if (Match.State.Tick % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { orders.Clear(); bot.Think(Match, orders); foreach (var c in orders) Match.Enqueue(c); }
                Match.Tick();
            }
        }

        [Test]
        public void ASlowerLevelKeepsItsPaceAndItsTownHallWaitsForThreeSoldierBuildings()
        {
            const int every = 900;
            var game = new Game(new BotLevelDef { soldierEvery = every });
            var s = game.Match.State;
            int town = 0, has = 0;
            while (s.Tick < 12000)
            {
                int had = has;
                game.Tick();
                has = StreamOrders.SoldierBuildings(s, 1).Count;
                if (has > had) Assert.GreaterOrEqual(s.Tick, has * every, "soldier building " + has);
                if (town > 0 || TownTech.HallTier(s, 1) < 2) continue;
                town = s.Tick;
                Assert.GreaterOrEqual(has, 3, "the Town came at tick " + town);
            }
            Assert.Greater(town, 0, "the Town came");
            Assert.GreaterOrEqual(has, 5, "it goes on building, later");
        }

        [Test]
        public void EverySettingOfALevelDoesSomething()
        {
            const int minutes = 14; // everybody down one trail comes from minute 12
            var plain = new List<ulong>();
            var usual = new Game(null);
            for (int k = 0; k < minutes * 60; k++) { for (int i = 0; i < 10; i++) usual.Tick(); plain.Add(usual.Match.Checksum()); }
            var dead = new List<string>();
            foreach (var f in typeof(BotLevelDef).GetFields())
            {
                if (f.Name == "id") continue;
                var level = new BotLevelDef();
                f.SetValue(level, f.FieldType == typeof(bool) ? true : (object)3000);
                var game = new Game(level);
                int k = 0;
                for (; k < plain.Count; k++) { for (int i = 0; i < 10; i++) game.Tick(); if (game.Match.Checksum() != plain[k]) break; }
                TestContext.Out.WriteLine(f.Name + ": " + (k == plain.Count ? "does nothing" : "first differs after " + (k + 1) + " s"));
                if (k == plain.Count) dead.Add(f.Name);
            }
            Assert.IsEmpty(dead, "settings that do nothing in the first " + minutes + " minutes");
        }
    }
}
