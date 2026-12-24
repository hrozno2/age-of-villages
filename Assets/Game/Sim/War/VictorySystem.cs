namespace AgeOfVillages.Sim
{
    /// <summary>
    /// A player loses when their town hall is gone or at 0 hp, or when they resign. Both at once is a draw. On a map
    /// with lanes, if neither happened, the match ends when the tick count reaches sundownTicks: the player with more
    /// structure health (towers and hall) wins, equal is a draw, and LaneState.Sundown is set. The core game: see Ahead.
    /// </summary>
    public static class VictorySystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            if (s.Winner != Winner.None) return;
            if (SeatSystem.Active(s)) { Teams(s, d); return; }
            int hallDef = DefIndex.Building(d, Placement.TownHallId);
            bool lost0 = HasLost(s, 0, hallDef), lost1 = HasLost(s, 1, hallDef);
            if (lost0 && lost1) s.Winner = Stream.On(s) ? Ahead(s, d) : Winner.Draw;
            else if (lost0) s.Winner = Winner.Player1;
            else if (lost1) s.Winner = Winner.Player0;
            else if (LaneSystem.EndingRulesApply(s) && s.Tick + 1 >= d.lane.sundownTicks)
            {
                int h0 = LaneSystem.StructureHealth(s, 0, d), h1 = LaneSystem.StructureHealth(s, 1, d);
                s.Winner = Stream.On(s) ? Ahead(s, d) : h0 > h1 ? Winner.Player0 : h1 > h0 ? Winner.Player1 : Winner.Draw;
                s.Lane.Sundown = true;
            }
        }

        // The core game never ends in a draw: the town with more trail towers standing wins; with as many, the one whose
        // towers and hall have more health left, then the richer one, then whoever the last thing's number falls to.
        static Winner Ahead(MatchState s, GameDefs d)
        {
            long gap = Towers(s, d, 0) - Towers(s, d, 1);
            if (gap == 0) gap = LaneSystem.StructureHealth(s, 0, d) - LaneSystem.StructureHealth(s, 1, d);
            if (gap == 0) gap = (long)s.Players[0].Gold + s.Players[0].Wood - s.Players[1].Gold - s.Players[1].Wood;
            if (gap == 0) gap = s.NextEntityId % 2 == 0 ? 1 : -1;
            return gap > 0 ? Winner.Player0 : Winner.Player1;
        }

        static int Towers(MatchState s, GameDefs d, int player)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b.Owner == player && b.Hp > 0 && d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].laneTier < 3) n++;
            return n;
        }

        // More than two seats: the last team with a town standing wins; at Sundown the team the rules name does
        // (siege.sundownTeam: the besieged city outlasts the siege), or with -1 the one with more structure health.
        static void Teams(MatchState s, GameDefs d)
        {
            int last = SeatSystem.LastTeam(s);
            if (last != -2) { s.Winner = Sides.WinnerOf(last); return; }
            if (!LaneSystem.EndingRulesApply(s) || s.Tick + 1 < d.lane.sundownTicks) return;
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
