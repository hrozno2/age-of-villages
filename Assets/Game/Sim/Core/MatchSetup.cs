namespace AgeOfVillages.Sim
{
    /// <summary>Inputs that, together with the defs and the command stream, fully determine a match.</summary>
    public sealed class MatchSetup
    {
        public MapDef Map;
        public int Seed;
        /// <summary>Heroes per player; below 1 is treated as 1, above <see cref="Teams.MaxSize"/> as that.</summary>
        public int TeamSize = 1;
        /// <summary>Per player, the comp id to field on Badlands with a team of five (<see cref="TeamComps.Classic"/>: today's
        /// roster, no comp); null, or a null entry, draws it from the seed.</summary>
        public string[] Comps;
        /// <summary>Factions round: per player, the faction id it plays (see <see cref="FactionSystem"/>); null, or a null
        /// entry, plays none (today's game).</summary>
        public string[] Factions;
    }
}
