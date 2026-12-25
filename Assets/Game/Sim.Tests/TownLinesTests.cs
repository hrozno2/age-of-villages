using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>The core game's town board: a town raises whole lines of buildings, at one price, those built later too.</summary>
    public class TownLinesTests
    {
        static Match New(int seed = 1)
        {
            return new Match(new MatchSetup { Map = MapGenerator.Create(MapLayout.Badlands, seed), Seed = seed, TeamSize = 5, HouseRules = "stream" }, TestWorld.LoadDefs());
        }

        static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        static void Rich(Match m) { foreach (var p in m.State.Players) p.Wood = p.Gold = p.Food = 5000000; }

        static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        // Places the building at the first tile round the hall that takes it, and finishes it.
        static Building Put(Match m, int player, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[player];
            for (int r = 4; r < 16; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        var at = new TilePos(hall.X + x, hall.Y + y);
                        if (Placement.Validate(m.State, m.Defs, player, def, at) != PlacementResult.Ok) continue;
                        Send(m, new PlaceBuilding { Player = player, Def = def, Origin = at });
                        var b = m.State.Buildings.Last(k => k.Owner == player && k.Def == def);
                        b.BuildProgress = m.Defs.buildings[def].buildTicks;
                        for (int i = 0; i < 600 && !b.Complete; i++) m.Tick();
                        Assert.IsTrue(b.Complete, id + " stands");
                        return b;
                    }
            Assert.Fail("no room for " + id);
            return null;
        }

        [Test]
        public void OnePressRaisesEveryBuildingOfItsKindAndThoseBuiltLater()
        {
            var m = New();
            Rich(m);
            Building a = Put(m, 0, "sheriff"), b = Put(m, 0, "sheriff"), other = Put(m, 0, "range"), theirs = Put(m, 1, "sheriff");
            m.State.Tech.Players[0].HallTier = 2;
            int hp = b.Hp;
            Send(m, new BuyLevel { Player = 0, BuildingId = a.Id });
            Run(m, 400);
            Assert.AreEqual(2, TownTech.Level(m.State, a));
            Assert.AreEqual(2, TownTech.Level(m.State, b), "one press for both");
            Assert.Greater(b.Hp, hp, "and its walls are stronger at once");
            Assert.AreEqual(1, TownTech.Level(m.State, other), "another kind waits for its own press");
            Assert.AreEqual(1, TownTech.Level(m.State, theirs));
            var late = Put(m, 0, "sheriff");
            Assert.AreEqual(2, TownTech.Level(m.State, late), "built later: raised already");
            Assert.AreEqual(TownTech.MaxHp(m.State, m.Defs, late), late.Hp);
        }
    }
}
