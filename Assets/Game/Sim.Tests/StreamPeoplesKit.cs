using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>What the tests of the core game's peoples share: a match between two peoples and quick ways to set it up.</summary>
    public static class StreamPeoplesKit
    {
        public static Match New(string mine, string theirs = "human", MapLayout layout = MapLayout.Badlands, int seed = 1)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = 5, HouseRules = "stream", Races = new[] { mine, theirs } }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) p.Wood = p.Stone = p.Gold = p.Food = 5000000;
            return m;
        }

        public static void Run(Match m, int ticks) { for (int i = 0; i < ticks; i++) m.Tick(); }

        public static void Send(Match m, Command c) { m.Enqueue(c); m.Tick(); }

        /// <summary>Player 0's build by id, with its Town and Boomtown sides (-1 leaves one open).</summary>
        public static void Pick(Match m, string build, int town = -1, int boom = -1)
        {
            int i = BuildBoard.Rules(m.Defs).builds.FindIndex(b => b.id == build);
            Assert.GreaterOrEqual(i, 0, build);
            Send(m, new PickBuild { Player = 0, Build = i });
            Assert.AreEqual(i, BuildBoard.BuildOf(m.State, 0), build + " is on this people's board");
            if (town < 0 && boom < 0) return;
            m.State.Tech.Players[0].HallTier = 3;
            if (town >= 0) Send(m, new PickBranch { Player = 0, Step = 0, Option = town });
            if (boom >= 0) Send(m, new PickBranch { Player = 0, Step = 1, Option = boom });
        }

        public static int Unit(Match m, string id) { return DefIndex.Unit(m.Defs, id); }

        public static int Alive(Match m, string id) { int def = Unit(m, id); return m.State.Units.Count(u => u.Owner == 0 && !u.IsHero && u.Hp > 0 && u.Def == def); }

        /// <summary>A soldier of this kind on the field here.</summary>
        public static Unit Soldier(Match m, int player, string id, Vec2i at)
        {
            var u = WaveSystem.Field(m.State, m.Defs, player, 0, Unit(m, id), 0, 1, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile), 0, 0, 0);
            u.Pos = at;
            return u;
        }

        /// <summary>The first tile round the hall (then further out) where the rules let player 0 place this building.</summary>
        public static TilePos Site(Match m, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            var hall = m.State.Map.TownHalls[0];
            for (int r = 4; r < 50; r++)
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                        if ((System.Math.Abs(x) == r || System.Math.Abs(y) == r) && Placement.Validate(m.State, m.Defs, 0, def, new TilePos(hall.X + x, hall.Y + y)) == PlacementResult.Ok)
                            return new TilePos(hall.X + x, hall.Y + y);
            Assert.Fail("no room for " + id);
            return default(TilePos);
        }

        /// <summary>Places the building where it may go and finishes it.</summary>
        public static Building Put(Match m, string id)
        {
            int def = DefIndex.Building(m.Defs, id);
            Send(m, new PlaceBuilding { Player = 0, Def = def, Origin = Site(m, id) });
            var b = m.State.Buildings.Last(x => x.Owner == 0 && x.Def == def);
            for (int i = 0; i < 900 && !b.Complete; i++) { b.BuildProgress = m.Defs.buildings[def].buildTicks; m.Tick(); }
            Assert.IsTrue(b.Complete, id + " stands");
            return b;
        }

        /// <summary>A saved match loads the same and plays on the same.</summary>
        public static void SavesAndPlaysOn(MatchSession s)
        {
            var back = SaveFile.Load(SaveFile.Parse(SaveFile.From(s).Write()), TestWorld.LoadDefs(), null, out string error, null);
            Assert.IsNotNull(back, error);
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum());
            for (int i = 0; i < 300; i++) { s.Step(); back.Step(); }
            Assert.AreEqual(s.Match.Checksum(), back.Match.Checksum(), "plays on the same");
        }
    }
}
