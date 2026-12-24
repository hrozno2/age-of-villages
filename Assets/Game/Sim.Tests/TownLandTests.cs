using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace AgeOfVillages.Sim.Tests
{
    /// <summary>
    /// The core game (owner, 24 Dec: "city limits are in some parts still not reaching the edge of the wall"): everything
    /// inside the Town Wall is the town's building land, and nothing outside it. Measured on every offered map, for both
    /// towns, at every hall tier, without a wall and with each of its levels.
    /// </summary>
    public class TownLandTests
    {
        static Match New(MapLayout layout)
        {
            var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, 7), Seed = 7, TeamSize = 1, HouseRules = "stream" }, TestWorld.LoadDefs());
            foreach (var p in m.State.Players) p.Wood = p.Gold = p.Food = 90000000;
            return m;
        }

        // The tiles a walk from the hall reaches without crossing the wall's line, worked out here and not by the rule.
        static bool[] Inside(Match m, int player)
        {
            var map = m.State.Map;
            var seen = new bool[map.Width * map.Height];
            var line = new HashSet<TilePos>(BotWalls.TownWallOutline(m.State, m.Defs, player, TownGrowth.Tiers(m.State, m.Defs)).Select(kv => kv.Key));
            var open = new Queue<TilePos>();
            open.Enqueue(map.TownHalls[player]);
            while (open.Count > 0)
            {
                var t = open.Dequeue();
                if (!map.InBounds(t.X, t.Y) || seen[t.Y * map.Width + t.X] || line.Contains(t)) continue;
                seen[t.Y * map.Width + t.X] = true;
                for (int k = 0; k < 4; k++) open.Enqueue(new TilePos(t.X + new[] { 1, -1, 0, 0 }[k], t.Y + new[] { 0, 0, 1, -1 }[k]));
            }
            return seen;
        }

        static bool Buildable(MatchState s, TilePos t)
        {
            var on = s.Map.At(t.X, t.Y);
            return s.Occupancy.BuildingAt(t) == 0 && on != Terrain.Forest && !TerrainRules.Unbuildable(on);
        }

        // The five maps of defs.json maps.offered.
        [TestCase(MapLayout.Badlands)]
        [TestCase(MapLayout.Splitwater)]
        [TestCase(MapLayout.LongwinterHollow)]
        [TestCase(MapLayout.BitterFlats)]
        [TestCase(MapLayout.AshfallCaldera)]
        public void EverythingInsideTheWallIsTheTownsLandAndNothingOutsideIt(MapLayout layout)
        {
            int missing = 0, outside = 0, refused = 0;
            for (int player = 0; player < 2; player++)
                for (int tier = 1; tier <= 3; tier++)
                    for (int level = 0; level <= 3; level++)
                    {
                        var m = New(layout);
                        var s = m.State;
                        s.Tech.Players[player].HallTier = tier;
                        if (level > 0) FortSystem.RaiseAll(s, m.Defs, player, level);
                        var inside = Inside(m, player);
                        Assert.Less(inside.Count(x => x), 1500, "the line is closed");
                        int tower = TestWorld.Def(m, "watchtower"), no = 0, over = 0, denied = 0, land = 0;
                        var why = new Dictionary<PlacementResult, int>();
                        for (int i = 0; i < inside.Length; i++)
                        {
                            var t = new TilePos(i % s.Map.Width, i / s.Map.Width);
                            bool zone = Placement.InZone(s, m.Defs, player, t);
                            if (zone) land++;
                            if (zone && !inside[i]) over++;
                            if (!inside[i]) continue;
                            if (!zone && level > 0) no++;
                            if (!zone || !Buildable(s, t)) continue;
                            var r = Placement.Validate(s, m.Defs, player, tower, t);
                            if (r == PlacementResult.Ok) continue;
                            denied++;
                            why.TryGetValue(r, out int n);
                            why[r] = n + 1;
                        }
                        missing += no; outside += over; refused += denied;
                        TestContext.WriteLine(layout + " side " + player + " hall " + tier + " wall " + level + ": inside " + inside.Count(x => x) + ", land " + land
                            + ", inside but not land " + no + ", land outside " + over + ", refused " + denied + " " + string.Join(" ", why.Select(kv => kv.Key + "=" + kv.Value)));
                    }
            TestContext.WriteLine("TOTAL " + layout + ": inside but not land " + missing + ", land outside " + outside + ", refused " + refused);
            Assert.AreEqual(0, missing, "inside the wall but not the town's land");
            Assert.AreEqual(0, outside, "the town's land outside the wall");
            Assert.AreEqual(0, refused, "open tiles of the town's land where a tower is refused");
        }
    }
}
