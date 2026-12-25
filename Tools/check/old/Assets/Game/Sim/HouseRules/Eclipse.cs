using System;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// House rule, the Eclipse (its small version). It is night all match. Ranged fighters and heroes reach less far in
    /// the dark; within eclipse.litTiles of any working building, either town's, its lamps give them their full range.
    /// A building works its lamps while it is complete and, if it needs power, powered; wall pieces have none. Towers
    /// are buildings and light their own ground, so they keep their reach: the side that fights near what it has built
    /// outranges the side that does not. Goes through the weather's range rule (<see cref="WeatherSystem.Stats"/>).
    /// </summary>
    public static class Eclipse
    {
        static bool On(MatchState s) { return HouseRules.On(s, HouseRule.Eclipse); }

        /// <summary>Percent on the range of a ranged fighter or hero standing here now (0 without the rule, or in the light).</summary>
        public static int RangePercent(MatchState s, GameDefs d, Vec2i at)
        {
            if (!On(s) || Lit(s, d, new TilePos(at.X / Geo.Tile, at.Y / Geo.Tile))) return 0;
            return d.houseRules.eclipse.rangedRangePercent;
        }

        /// <summary>Whether the tile is lit.</summary>
        public static bool Lit(MatchState s, GameDefs d, TilePos t)
        {
            var st = s.HouseRules;
            if (st.Lit == null) Step(s, d);
            return s.Map.InBounds(t.X, t.Y) && st.Lit[t.Y * s.Map.Width + t.X] != 0;
        }

        /// <summary>Whether the building's lamps burn.</summary>
        public static bool Burns(MatchState s, GameDefs d, Building b)
        {
            return b.Complete && b.Hp > 0 && (b.Powered || !d.buildings[b.Def].requiresPower) && !Walls.IsPieceDef(s, b.Def);
        }

        // Works out the lit tiles again when what burns has changed. Run after the commands and at the end of the
        // tick, always from the state alone, so a loaded match lights the same ground.
        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            long key = 17;
            for (int i = 0; i < s.Buildings.Count; i++) if (Burns(s, d, s.Buildings[i])) key = unchecked(key * 1000003 + s.Buildings[i].Id);
            if (st.Lit != null && key == st.LitKey) return;
            int w = s.Map.Width, h = s.Map.Height, r = d.houseRules.eclipse.litTiles;
            if (st.Lit == null) st.Lit = new byte[w * h]; else Array.Clear(st.Lit, 0, st.Lit.Length);
            st.LitKey = key;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (!Burns(s, d, b)) continue;
                var def = d.buildings[b.Def];
                int x0 = b.Origin.X, y0 = b.Origin.Y, x1 = x0 + def.width - 1, y1 = y0 + def.height - 1;
                for (int y = Math.Max(0, y0 - r); y <= y1 + r && y < h; y++)
                    for (int x = Math.Max(0, x0 - r); x <= x1 + r && x < w; x++)
                    {
                        int dx = x < x0 ? x0 - x : x > x1 ? x - x1 : 0, dy = y < y0 ? y0 - y : y > y1 ? y - y1 : 0;
                        if (dx * dx + dy * dy <= r * r) st.Lit[y * w + x] = 1;
                    }
            }
        }
    }
}
