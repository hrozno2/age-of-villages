namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Where a player's heroes sit in <see cref="MatchState.Heroes"/>: TeamSize per player, player 0's first, so
    /// player p's hero in slot i is at p * TeamSize + i.
    /// </summary>
    public static class Teams
    {
        /// <summary>The largest team a match fields.</summary>
        public const int MaxSize = 5;

        /// <summary>The team size a setup asks for, kept within 1..MaxSize.</summary>
        public static int Clamp(int teamSize)
        {
            return teamSize < 1 ? 1 : teamSize > MaxSize ? MaxSize : teamSize;
        }

        /// <summary>Index in s.Heroes of the owner's hero in slot 0.</summary>
        public static int First(MatchState s, int owner)
        {
            return owner * s.TeamSize;
        }

        /// <summary>
        /// The state of a hero unit; null for null, for a unit that is no hero (IsHero false), whatever its HeroIndex,
        /// and for a HeroIndex outside s.Heroes. Every hero unit the simulation makes has a valid index: hero units are
        /// created only by <see cref="HeroSystem.Spawn"/>, so a null answer means "not a hero", never "a hero unit
        /// without a state".
        /// </summary>
        public static HeroState Of(MatchState s, Unit heroUnit)
        {
            if (heroUnit == null || !heroUnit.IsHero) return null;
            int i = heroUnit.HeroIndex;
            return i >= 0 && i < s.Heroes.Length ? s.Heroes[i] : null;
        }

        /// <summary>The owner's hero in this slot, or null when the owner or the slot is out of range.</summary>
        public static HeroState At(MatchState s, int owner, int slot)
        {
            if (owner < 0 || owner >= s.Players.Length || slot < 0 || slot >= s.TeamSize) return null;
            return s.Heroes[First(s, owner) + slot];
        }
    }
}
