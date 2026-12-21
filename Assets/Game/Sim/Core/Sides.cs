namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Who is on whose side. With two seats each is its own team and every answer here is the two-side one; with more
    /// (the final battle) the teams are the match's (<see cref="SeatState"/>). The rules ask this class instead of
    /// writing <c>1 - player</c> (docs/superpowers/specs/2026-12-20-n-player-teams-plan.md).
    /// A seat is a player index, 0..Count-1. Every method is plain arithmetic or a short read of the state and
    /// allocates nothing: they are called from per-tick loops.
    /// </summary>
    public static class Sides
    {
        /// <summary>The most seats a match will ever have; the size for a buffer handed to <see cref="Enemies"/>.</summary>
        public const int MaxSeats = 5;

        /// <summary>The number of seats in the match.</summary>
        public static int Count(MatchState s) { return s.Players.Length; }

        /// <summary>The team a seat plays for: the seat itself with two seats, and for anyone who is no seat (the neutral owner).</summary>
        public static int TeamOf(MatchState s, int player)
        {
            var t = s.Seats.Teams;
            return (uint)player < (uint)t.Length ? t[player] : player;
        }

        /// <summary>Whether two seats are on different teams. A seat is not hostile to itself.</summary>
        public static bool Hostile(MatchState s, int a, int b) { return TeamOf(s, a) != TeamOf(s, b); }

        /// <summary>
        /// The enemy a seat measures itself against and marches on. With two seats exactly <c>1 - player</c>, for any
        /// value handed in; with more, the seat's focus (<see cref="SeatState.Focus"/>: the weakest living enemy town),
        /// or the first enemy seat when none is left, so that it is always a seat.
        /// </summary>
        public static int Rival(MatchState s, int player)
        {
            var f = s.Seats.Focus;
            if (f.Length == 0) return 1 - player;
            if ((uint)player >= (uint)f.Length) return 0;
            if (f[player] >= 0) return f[player];
            for (int p = 0; p < f.Length; p++) if (Hostile(s, player, p)) return p;
            return 0;
        }

        /// <summary>
        /// Whether this seat's town lies in the far half of a two-seat map with lanes, which is its mirror through the
        /// centre: a tie that the near town settles by the lowest row and column, this one settles by the highest, so
        /// that both towns' people choose alike. False on every other map (their matches play as they always have), and
        /// for the neutral owner.
        /// </summary>
        public static bool Far(MatchState s, int player)
        {
            var halls = s.Map.TownHalls;
            if (halls.Length != 2 || s.Map.Lanes == null || s.Map.Lanes.Length == 0 || (uint)player >= 2u) return false;
            var a = halls[player]; var b = halls[1 - player];
            return a.Y > b.Y || (a.Y == b.Y && a.X > b.X);
        }

        /// <summary>
        /// Writes the seats hostile to the player into the buffer, lowest seat first, and returns how many there are.
        /// The buffer is the caller's (keep one of <see cref="MaxSeats"/>); seats that do not fit are counted but not written.
        /// </summary>
        public static int Enemies(MatchState s, int player, int[] buffer)
        {
            int n = 0, seats = s.Players.Length;
            for (int p = 0; p < seats; p++)
            {
                if (!Hostile(s, player, p)) continue;
                if (n < buffer.Length) buffer[n] = p;
                n++;
            }
            return n;
        }

        /// <summary>
        /// Whether the seat is still in the match: it has not resigned and its town hall stands above 0 hp. Derived from
        /// the state (the hall is the building on the map's town-hall tile for the seat; it stays in the list at 0 hp
        /// when it falls, see CombatSystem), nothing is stored. Walks the building list once.
        /// </summary>
        public static bool Alive(MatchState s, int player)
        {
            if (player < 0 || player >= s.Players.Length || player >= s.Map.TownHalls.Length) return false;
            if (s.Players[player].Resigned) return false;
            int hall = s.Occupancy.BuildingAt(s.Map.TownHalls[player]);
            if (hall == 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Id == hall) return b.Owner == player && b.Hp > 0;
            }
            return false;
        }

        /// <summary>Whether the match has ended with this seat as its winner (a draw is nobody's win). Reads <see cref="MatchState.Winner"/>.</summary>
        public static bool Won(MatchState s, int player) { return Won(s.Winner, player, s.Seats.Teams); }

        /// <summary>As the last, with the match's teams beside it (<see cref="SeatState.Teams"/>, or a map's).</summary>
        public static bool Won(Winner winner, int player, int[] teams)
        {
            if (teams == null || teams.Length == 0) return Won(winner, player);
            return player >= 0 && player < teams.Length && winner != Winner.None && winner == WinnerOf(teams[player]);
        }

        /// <summary>The <see cref="Winner"/> that says this team won; a draw when there is no such team.</summary>
        public static Winner WinnerOf(int team)
        {
            return team < 0 ? Winner.Draw : team == 0 ? Winner.Player0 : team == 1 ? Winner.Player1 : (Winner)((int)Winner.Player2 + team - 2);
        }

        /// <summary>As <see cref="Won(MatchState, int)"/>, for a winner kept outside a live match (a save's header, a result).</summary>
        public static bool Won(Winner winner, int player)
        {
            return player == 0 ? winner == Winner.Player0 : player == 1 && winner == Winner.Player1;
        }
    }
}
