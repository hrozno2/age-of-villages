using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>Player-facing words for a hero's lane.</summary>
    public static class HeroNames
    {
        /// <summary>The trails as the screen names them: the board, the heroes and the messages use the same three words.</summary>
        public static readonly string[] LaneNames = { "North trail", "Middle trail", "South trail" };

        /// <summary>"Roaming" for a roamer; on a map with lanes the lane's name; otherwise "Trail".</summary>
        public static string Lane(MapDef map, int lane, bool roams)
        {
            if (roams) return "Roaming";
            if (map != null && map.TownHalls.Length > 2) return "The Spire road"; // one road from each town to the city
            if (map != null && map.Lanes != null && map.Lanes.Length > 0 && lane >= 0 && lane < LaneNames.Length) return LaneNames[lane];
            return "Trail";
        }
    }
}
