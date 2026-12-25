namespace AgeOfVillages.Sim
{
    /// <summary>
    /// What a player's waves can march on (<see cref="PlayerState.TargetId"/>): 0..Points.Length-1 a capture point,
    /// then the enemy town, then home (Defend town: hold round the player's own hall).
    /// </summary>
    public static class Targets
    {
        public static int EnemyTown(MatchState s) { return s.Points.Length; }

        public static int Home(MatchState s) { return s.Points.Length + 1; }

        /// <summary>How many targets there are; valid ids are 0..Count-1.</summary>
        public static int Count(MatchState s) { return s.Points.Length + 2; }
    }
}
