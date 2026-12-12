using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a placement would give or change: part of the layout-synergy preview.</summary>
    public struct SynergyPreview
    {
        /// <summary>0 for the new building itself, otherwise the id of an existing building.</summary>
        public int BuildingId;
        public int Def;
        public Stat Stat;
        /// <summary>For the new building its total; for an existing building the change the placement causes.</summary>
        public int Percent;
    }

    /// <summary>Layout synergies: percent bonuses and penalties from nearby buildings, terrain and power.</summary>
    public static class Modifiers
    {
        static readonly Stat[] AllStats = { Stat.Output, Stat.Growth, Stat.UnitDamage, Stat.TowerDamage };

        /// <summary>
        /// Sum over the building's modifiers for this stat. Each modifier contributes percentEach times its count,
        /// capped by its own maxPercent (a floor when negative). Only complete buildings of the same owner count as
        /// sources, and a building is never its own source.
        /// </summary>
        public static int Percent(MatchState s, GameDefs d, Building b, Stat stat)
        {
            return Sum(s, d, b.Def, b.Origin, b.Owner, b.Id, b.Powered, stat, null);
        }

        /// <summary>
        /// Part (a): the new building's own non-zero totals, with BuildingId 0. Part (b): the change it would cause to
        /// each existing building of the player, one entry per building and stat. The new building counts as complete;
        /// as it has no power yet, its own Powered modifiers contribute nothing.
        /// </summary>
        public static List<SynergyPreview> Preview(MatchState s, GameDefs d, int player, int def, TilePos origin)
        {
            var result = new List<SynergyPreview>();
            if (def < 0 || def >= d.buildings.Count) return result;

            for (int k = 0; k < AllStats.Length; k++)
            {
                int total = Sum(s, d, def, origin, player, 0, false, AllStats[k], null);
                if (total != 0) result.Add(new SynergyPreview { BuildingId = 0, Def = def, Stat = AllStats[k], Percent = total });
            }

            var extra = new Source { Def = def, Origin = origin };
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player) continue;
                for (int k = 0; k < AllStats.Length; k++)
                {
                    int before = Sum(s, d, b.Def, b.Origin, b.Owner, b.Id, b.Powered, AllStats[k], null);
                    int after = Sum(s, d, b.Def, b.Origin, b.Owner, b.Id, b.Powered, AllStats[k], extra);
                    if (after != before)
                        result.Add(new SynergyPreview { BuildingId = b.Id, Def = b.Def, Stat = AllStats[k], Percent = after - before });
                }
            }
            return result;
        }

        sealed class Source
        {
            public int Def;
            public TilePos Origin;
        }

        static int Sum(MatchState s, GameDefs d, int def, TilePos origin, int owner, int selfId, bool powered, Stat stat, Source extra)
        {
            var mods = d.buildings[def].modifiers;
            if (mods == null) return 0;
            int total = 0;
            for (int i = 0; i < mods.Count; i++)
            {
                var m = mods[i];
                if (!StatIs(m.stat, stat)) continue;
                int count = Count(s, d, def, origin, owner, selfId, powered, m, extra);
                int value = m.percentEach * count;
                if (m.percentEach >= 0) { if (value > m.maxPercent) value = m.maxPercent; }
                else if (value < m.maxPercent) value = m.maxPercent;
                total += value;
            }
            return total;
        }

        static bool StatIs(string name, Stat stat)
        {
            switch (name)
            {
                case "Output": return stat == Stat.Output;
                case "Growth": return stat == Stat.Growth;
                case "UnitDamage": return stat == Stat.UnitDamage;
                case "TowerDamage": return stat == Stat.TowerDamage;
                default: return false;
            }
        }

        static int Count(MatchState s, GameDefs d, int def, TilePos origin, int owner, int selfId, bool powered, ModifierDef m, Source extra)
        {
            var me = d.buildings[def];
            switch (m.source)
            {
                case "Powered":
                    return powered ? 1 : 0;
                case "TerrainInRadius":
                    return CountTerrain(s, me, origin, m.sourceId, m.radius);
                case "AdjacentBuilding":
                case "BuildingInRadius":
                    bool adjacent = m.source == "AdjacentBuilding";
                    int count = 0;
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var o = s.Buildings[i];
                        if (!o.Complete || o.Owner != owner || o.Id == selfId) continue;
                        if (Near(d, me, origin, o.Def, o.Origin, m, adjacent)) count++;
                    }
                    if (extra != null && Near(d, me, origin, extra.Def, extra.Origin, m, adjacent)) count++;
                    return count;
                default:
                    return 0;
            }
        }

        static bool Near(GameDefs d, BuildingDef me, TilePos origin, int otherDef, TilePos otherOrigin, ModifierDef m, bool adjacent)
        {
            var other = d.buildings[otherDef];
            if (m.sourceId == DefIndex.IndustryTag ? !other.isIndustry : other.id != m.sourceId) return false;

            // Empty tiles between the two footprints along each axis; 0 means the spans overlap.
            int gapX = Gap(origin.X, me.width, otherOrigin.X, other.width);
            int gapY = Gap(origin.Y, me.height, otherOrigin.Y, other.height);
            if (adjacent) return (gapX == 1 && gapY == 0) || (gapX == 0 && gapY == 1);
            return gapX <= m.radius && gapY <= m.radius;
        }

        // Distance in tiles between the nearest tiles of two spans: 0 overlapping, 1 touching, 2 one tile apart, ...
        internal static int Gap(int a, int aSize, int b, int bSize)
        {
            if (b >= a + aSize) return b - (a + aSize) + 1;
            if (a >= b + bSize) return a - (b + bSize) + 1;
            return 0;
        }

        static int CountTerrain(MatchState s, BuildingDef me, TilePos origin, string terrainName, int radius)
        {
            Terrain terrain;
            if (!System.Enum.TryParse(terrainName, out terrain)) return 0;
            int count = 0;
            for (int y = origin.Y - radius; y < origin.Y + me.height + radius; y++)
                for (int x = origin.X - radius; x < origin.X + me.width + radius; x++)
                {
                    bool inside = x >= origin.X && x < origin.X + me.width && y >= origin.Y && y < origin.Y + me.height;
                    if (inside || !s.Map.InBounds(x, y)) continue;
                    if (s.Map.At(x, y) == terrain) count++;
                }
            return count;
        }
    }
}
