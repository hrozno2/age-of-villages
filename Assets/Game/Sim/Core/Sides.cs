namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Who is on whose side. Today a match has two seats and each seat is its own team, so every answer here is the
    /// two-side one; the rules ask this class instead of writing <c>1 - player</c>, so that the later stages of the
    /// seats-and-teams work (docs/superpowers/specs/2026-12-20-n-player-teams-plan.md) change the answers in one place.
    /// A seat is a player index, 0..Count-1. Every method is plain arithmetic or a short read of the state and
    /// allocates nothing: they are called from per-tick loops.
    /// </summary>
    public static class Sides
    {
        /// <summary>The most seats a match will ever have; the size for a buffer handed to <see cref="Enemies"/>.</summary>
        public const int MaxSeats = 4;

        /// <summary>The number of seats in the match.</summary>
        public static int Count(MatchState s) { return s.Players.Length; }

        /// <summary>The team a seat plays for. Today every seat is its own team, so this is the seat itself.</summary>
        public static int TeamOf(MatchState s, int player) { return player; }

        /// <summary>Whether two seats are on different teams. A seat is not hostile to itself.</summary>
        public static bool Hostile(MatchState s, int a, int b) { return TeamOf(s, a) != TeamOf(s, b); }

        /// <summary>
        /// The one enemy on a two-seat map: exactly <c>1 - player</c>, for any value handed in. This is the bridge from
        /// the two-side rules: a later stage replaces each call with a focus enemy (or a loop over
        /// <see cref="Enemies"/>), and on a map with more than two seats this answer is not meaningful.
        /// </summary>
        public static int Rival(MatchState s, int player) { return 1 - player; }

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
        public static bool Won(MatchState s, int player) { return Won(s.Winner, player); }

        /// <summary>As <see cref="Won(MatchState, int)"/>, for a winner kept outside a live match (a save's header, a result).</summary>
        public static bool Won(Winner winner, int player)
        {
            return player == 0 ? winner == Winner.Player0 : player == 1 && winner == Winner.Player1;
        }
    }
}
