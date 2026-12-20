using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.Sim.Tests
{
    // Fog of war: the one question "can this side see this spot" (Sight), its numbers (sight.json), and the grid the
    // picture is made of (SightMap), which must say the same as the question, tile for tile.
    public class SightTests
    {
        static SightDefs Numbers() { return JsonUtility.FromJson<SightDefs>(File.ReadAllText("Assets/Game/Data/Resources/sight.json")); }

        static Match Played(GameDefs d, int ticks, int seed = 3)
        {
            var m = TestWorld.NewMatch(d, MapLayout.Badlands, 5, seed);
            var bots = new[] { new BotController(1, seed), new BotController(0, seed + 7919) };
            var orders = new System.Collections.Generic.List<Command>();
            for (int t = 0; t < ticks; t++)
            {
                if (t % MatchSession.BotThinkInterval == 0)
                    foreach (var bot in bots) { orders.Clear(); bot.Think(m, orders); foreach (var c in orders) m.Enqueue(c); }
                m.Tick();
            }
            return m;
        }

        [Test]
        public void TheShippedNumbersFitTheDefsAndHeroesAndTowersSeeFurtherThanSoldiers()
        {
            var d = TestWorld.LoadDefs();
            var n = Numbers();
            CollectionAssert.IsEmpty(SightDefs.Validate(n, d));
            Assert.Greater(n.hero, n.unit);
            Assert.Greater(n.tower, n.unit);
            // Whatever shoots sees what it shoots at, on a clear day.
            for (int i = 0; i < d.units.Count; i++) Assert.Greater(n.unit, d.units[i].range, d.units[i].id);
            foreach (var b in d.buildings) if (b.towerDamage > 0) Assert.Greater(n.tower, b.towerRange, b.id);
        }

        [Test]
        public void ATownSeesItselfAndNotTheOtherTown()
        {
            var d = TestWorld.LoadDefs();
            var m = Played(d, 0);
            var s = m.State;
            var sight = new Sight(Numbers(), d);
            for (int p = 0; p < 2; p++)
            {
                Assert.IsTrue(sight.CanSee(s, p, s.Map.TownHalls[p]), "its own hall");
                Assert.IsFalse(sight.CanSee(s, p, s.Map.TownHalls[1 - p]), "not the other's");
            }
        }

        [Test]
        public void ASpotIsInSightToTheMilliTileAndAWeatherShortensIt()
        {
            var d = TestWorld.LoadDefs();
            var s = Played(d, 0).State;
            var n = Numbers();
            var sight = new Sight(n, d);
            s.Units.Clear(); s.Buildings.Clear();
            s.Builders[0].Pos = new Vec2i(5000, 5000);
            s.Units.Add(new Unit { Id = 1, Owner = 0, Def = DefIndex.Unit(d, "deputy"), Hp = 10, Pos = new Vec2i(60000, 60000) });
            Assert.IsTrue(sight.CanSee(s, 0, new Vec2i(60000 + n.unit, 60000)));
            Assert.IsFalse(sight.CanSee(s, 0, new Vec2i(60001 + n.unit, 60000)));
            Assert.IsFalse(sight.CanSee(s, 1, new Vec2i(60000, 60000)), "the other side has nothing there");
            foreach (var w in d.weather.weather) if (w.id == "fog") s.Weather = w;
            s.Tick = s.Weather.startTick + 1;
            Assert.IsTrue(WeatherSystem.Active(s));
            Assert.IsFalse(sight.CanSee(s, 0, new Vec2i(60000 + n.unit, 60000)), "fog shortens it");
            s.Units[0].Hp = 0;
            s.Weather = null;
            Assert.IsFalse(sight.CanSee(s, 0, new Vec2i(60000, 60000)), "the dead see nothing");
        }

        [Test]
        public void TheGridSaysTheSameAsTheQuestionInSmallStepsToo()
        {
            var d = TestWorld.LoadDefs();
            var m = Played(d, 2500);
            var s = m.State;
            var sight = new Sight(Numbers(), d);
            var whole = new SightMap(s.Map.Width, s.Map.Height);
            var parts = new SightMap(s.Map.Width, s.Map.Height);
            for (int p = 0; p < 2; p++)
            {
                whole.All(sight, s, p);
                parts.Begin(sight, s, p);
                int steps = 1;
                while (!parts.Step(7)) steps++;
                Assert.Greater(steps, 3);
                int seen = 0;
                for (int y = 0; y < s.Map.Height; y++)
                    for (int x = 0; x < s.Map.Width; x++)
                    {
                        bool exact = sight.CanSee(s, p, new TilePos(x, y));
                        if (exact) seen++;
                        if (whole.Sees(x, y) != exact || parts.Sees(x, y) != exact) Assert.Fail("side " + p + " tile " + x + "," + y + ": " + exact);
                    }
                Assert.Greater(seen, 400);
                Assert.Less(seen, s.Map.Width * s.Map.Height * 3 / 4, "not the whole map");
            }
        }

        [Test]
        public void WhatWasSeenIsRememberedAndAPassAllocatesNothing()
        {
            var d = TestWorld.LoadDefs();
            var s = Played(d, 0).State;
            var sight = new Sight(Numbers(), d);
            var map = new SightMap(s.Map.Width, s.Map.Height);
            map.All(sight, s, 0);
            var hall = s.Map.TownHalls[0];
            s.Buildings.Clear(); s.Units.Clear();
            map.All(sight, s, 0);
            map.All(sight, s, 0);
            Assert.IsTrue(map.Seen(hall.X, hall.Y));
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 20; i++) map.All(sight, s, 0);
            long after = System.GC.GetAllocatedBytesForCurrentThread(); // read before the assert, which boxes
            Assert.AreEqual(0, after - before);
        }

        [Test]
        public void AskingChangesNothingInTheMatch()
        {
            var d = TestWorld.LoadDefs();
            var m = Played(d, 600);
            ulong sum = m.Checksum();
            var map = new SightMap(m.State.Map.Width, m.State.Map.Height);
            map.All(new Sight(Numbers(), d), m.State, 0);
            Assert.AreEqual(sum, m.Checksum());
        }
    }
}
