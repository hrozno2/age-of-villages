namespace AgeOfVillages.Sim
{
    /// <summary>
    /// A player loses when their town hall is gone or at 0 hp, or when they resign. Both at once is a draw. On a map
    /// with lanes, if neither happened, the match ends when the tick count reaches sundownTicks: the player with more
    /// structure health (towers and hall) wins, equal is a draw, and LaneState.Sundown is set. The core game has no such
    /// limit (owner, 25 Dec 2026): it goes on until a hall falls.
    /// </summary>
    public static class VictorySystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            if (s.Winner != Winner.None) return;
            if (SeatSystem.Active(s)) { Teams(s, d); return; }
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            bool lost0 = HasLost(s, 0, hallDef), lost1 = HasLost(s, 1, hallDef);
            if (lost0 && lost1) s.Winner = Winner.Draw;
            else if (lost0) s.Winner = Winner.Player1;
            else if (lost1) s.Winner = Winner.Player0;
            else if (LaneSystem.SundownApplies(s) && s.Tick + 1 >= d.lane.sundownTicks)
            {
                int h0 = LaneSystem.StructureHealth(s, 0, d), h1 = LaneSystem.StructureHealth(s, 1, d);
                s.Winner = h0 > h1 ? Winner.Player0 : h1 > h0 ? Winner.Player1 : Winner.Draw;
                s.Lane.Sundown = true;
            }
        }

        // More than two seats: the last team with a town standing wins; at Sundown the team the rules name does
        // (siege.sundownTeam: the besieged city outlasts the siege), or with -1 the one with more structure health.
        static void Teams(MatchState s, GameDefs d)
        {
            int last = SeatSystem.LastTeam(s);
            if (last != -2) { s.Winner = Sides.WinnerOf(last); return; }
            if (!LaneSystem.SundownApplies(s) || s.Tick + 1 < d.lane.sundownTicks) return;
            s.Lane.Sundown = true;
            int team = d.siege == null ? -1 : d.siege.sundownTeam;
            if (team >= 0) { s.Winner = Sides.WinnerOf(team); return; }
            int best = -1;
            long most = -1;
            for (int t = 0; t < s.Players.Length; t++)
            {
                long hp = 0;
                for (int p = 0; p < s.Players.Length; p++) if (Sides.TeamOf(s, p) == t) hp += LaneSystem.StructureHealth(s, p, d);
                if (hp > most) { most = hp; best = t; } else if (hp == most) best = -1;
            }
            s.Winner = Sides.WinnerOf(best);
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
