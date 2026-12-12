namespace AgeOfVillages.Sim
{
    /// <summary>A player loses when their town hall is gone or at 0 hp, or when they resign. Both at once is a draw.</summary>
    public static class VictorySystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            if (s.Winner != Winner.None) return;
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            bool lost0 = HasLost(s, 0, hallDef), lost1 = HasLost(s, 1, hallDef);
            if (lost0 && lost1) s.Winner = Winner.Draw;
            else if (lost0) s.Winner = Winner.Player1;
            else if (lost1) s.Winner = Winner.Player0;
        }

        static bool HasLost(MatchState s, int player, int hallDef)
        {
            if (s.Players[player].Resigned) return true;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner == player && b.Def == hallDef && b.Hp > 0) return false;
            }
            return true;
        }
    }
}
