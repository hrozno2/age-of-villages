namespace AgeOfVillages.Sim
{
    /// <summary>Helpers over lane ids: which lane a board slot feeds, and what the next enemy structure in a lane is.</summary>
    public static class Lanes
    {
        /// <summary>Number of lanes on the map; 1 when it has no lane list.</summary>
        public static int Count(MapDef map)
        {
            return map.Lanes.Length == 0 ? 1 : map.Lanes.Length;
        }

        /// <summary>
        /// The lane a board slot's unit belongs to: its column split evenly across the lanes (with 6 columns and 3
        /// lanes, columns 0-1 are lane 0, 2-3 lane 1, 4-5 lane 2). 0 on a map without lanes.
        /// </summary>
        public static int OfSlot(GameDefs d, MapDef map, int slot)
        {
            if (map.Lanes.Length == 0) return 0;
            int column = slot % d.rules.boardCols;
            return column * map.Lanes.Length / d.rules.boardCols;
        }

        /// <summary>
        /// What a unit of <paramref name="owner"/> in <paramref name="lane"/> attacks next: the other player's standing
        /// lane tower in that lane with the lowest laneTier; when none stands, the other player's town hall. Null only
        /// when that hall is gone.
        /// </summary>
        public static Building NextEnemyStructure(MatchState s, GameDefs d, int owner, int lane)
        {
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            Building tower = null, hall = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == owner || b.Hp <= 0) continue;
                if (b.Def == hallDef) { if (hall == null) hall = b; continue; }
                int tier = d.buildings[b.Def].laneTier;
                if (tier <= 0 || b.Lane != lane) continue;
                if (tower == null || tier < d.buildings[tower.Def].laneTier) tower = b;
            }
            return tower != null ? tower : hall;
        }
    }
}
