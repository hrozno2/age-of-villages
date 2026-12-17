namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Maps round: the comps and the Badlands roster name lanes 0..2 (north trail, main street, south trail). On a
    /// Badlands-family layout with fewer lanes a hero's lane is mapped onto the map's: with two, 0 stays 0, 2 becomes 1
    /// and a main-street hero takes lane slot % 2; with one, every hero walks lane 0. Three or more lanes keep it as is,
    /// so Badlands is unchanged. Both sides map the same way.
    /// </summary>
    public static class LaneRoles
    {
        public static int OnMap(MapDef map, int roleLane, int slot)
        {
            int lanes = map.Lanes == null ? 0 : map.Lanes.Length;
            if (lanes >= 3 || lanes == 0) return roleLane;
            if (lanes == 1) return 0;
            if (roleLane <= 0) return 0;
            if (roleLane >= 2) return 1;
            return slot % 2;
        }
    }
}
