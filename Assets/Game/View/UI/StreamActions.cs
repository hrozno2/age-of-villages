using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The trails' names in the core game's words.</summary>
    public static class StreamActions
    {
        public static string LaneName(int lane) { return lane >= 0 && lane < PlayHints.LaneNames.Length ? PlayHints.LaneNames[lane] : "Trail " + (lane + 1); }
    }
}
