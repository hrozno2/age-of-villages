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
        /// <summary>campaign-sim: per player, the campaign battle's bonus (see <see cref="MatchBonus"/>); null changes nothing.</summary>
        public MatchBonus[] Bonuses;
        /// <summary>Objectives lane: an objective id from objectives.json, "random" (rolled from the seed), "events" (random
        /// events only), "fights" (a different one each round) or null for none, as before (see <see cref="ObjectiveSystem"/>).</summary>
        public string Objective;
        /// <summary>Team calls work from the first minute, without a Telegraph Office (every skirmish); off: as before.</summary>
        public bool OpenCalls;
        /// <summary>Factions round: per player, the faction id it plays (see <see cref="FactionSystem"/>); null, or a null
        /// entry, plays none (today's game).</summary>
        public string[] Factions;
        /// <summary>Races round: per player, the race id it plays (see <see cref="RaceSystem"/>); null, or a null entry, is human.</summary>
        public string[] Races;
        /// <summary>Weather round: the weather id ("clear", "dust", "snow", "heat", "rain", "ash"); null or "clear" leaves the match untouched.</summary>
        public string Weather;
        /// <summary>House rules: the ids joined by "+" (see <see cref="AgeOfVillages.Sim.HouseRules"/>); null for none.</summary>
        public string HouseRules;
        /// <summary>Campaign: the battle's goal and twist as text (see <see cref="BattleMission"/>); null for an ordinary match.</summary>
        public string Mission;
        /// <summary>QA round: the enemy bot's level id ("easy", "normal", "hard"; see <see cref="BotLevels"/>); null plays as today.</summary>
        public string BotLevel;
        /// <summary>The Sheriff's Hand: both sides have the four powers (see <see cref="SheriffsHand"/>). False plays as before.</summary>
        public bool Hand;
        /// <summary>Per seat, its team, on a map with more than two town halls; null takes the map's (<see cref="MapDef.Teams"/>).</summary>
        public int[] Teams;
        /// <summary>The tutorial mission's id (see <see cref="TrainingSystem"/>); null for an ordinary match.</summary>
        public string Training;
        /// <summary>Fog of war: the bots, and the heroes that act by themselves, know only what their side sees and is told (see
        /// <see cref="Blind"/>; not on the two small old layouts). False: they know everything, as before.</summary>
        public bool Fog;
        /// <summary>With Fog, per seat the bot level whose memory and guesses its side has; null, or a null entry, is "normal".</summary>
        public string[] SightLevels;
    }
}
