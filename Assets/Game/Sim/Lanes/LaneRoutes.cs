namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Which flow field a creep follows. On a map with lanes a creep that is not going home follows its lane's field
    /// (to the lane's next enemy structure, see <see cref="FlowField.GetLane"/>); everywhere else, and when defending,
    /// it follows its owner's field to the target. Heroes do not route through here.
    /// </summary>
    public static class LaneRoutes
    {
        /// <summary>True when the map has a lane list (Badlands); OneLane and ThreeLanes have none.</summary>
        public static bool Active(MatchState s)
        {
            return s.Map.Lanes.Length > 0;
        }

        /// <summary>The lane's field on a map with lanes unless the target is home (in the core game: back along the lane); otherwise the player's field to the target.</summary>
        public static FlowField Field(MatchState s, GameDefs d, int player, int lane, int targetId)
        {
            if (Active(s) && targetId != Targets.Home(s)) return FlowField.GetLane(s, d, player, lane);
            if (Stream.On(s) && lane >= 0 && lane < s.Map.Lanes.Length) return FlowField.GetLaneHome(s, d, player, lane);
            return FlowField.Get(s, d, player, targetId);
        }
    }
}
