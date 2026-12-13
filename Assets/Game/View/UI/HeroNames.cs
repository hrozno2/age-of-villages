using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>Player-facing words for a hero's lane.</summary>
    public static class HeroNames
    {
        static readonly string[] LaneNames = { "North trail", "Main street", "South trail" };

        /// <summary>"Roaming" for a roamer; on a map with lanes the lane's name; otherwise "Lane".</summary>
        public static string Lane(MapDef map, int lane, bool roams)
        {
            if (roams) return "Roaming";
            if (map != null && map.Lanes != null && map.Lanes.Length > 0 && lane >= 0 && lane < LaneNames.Length) return LaneNames[lane];
            return "Lane";
        }
    }
}
