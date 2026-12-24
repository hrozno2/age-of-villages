namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game's peoples (docs/superpowers/specs/2026-12-24-races-design.md): each has one central mechanic, in a file
    /// of its own, and three builds of its own on the board (BoardBuild.race). This only hands the stream's moments on to
    /// them. A people's class answers for its own players and leaves everyone else alone.
    /// </summary>
    public static class StreamRaces
    {
        public const string Human = "human", Orc = "orc", Elf = "elf", Glacian = "glacian", AncientElf = "ancient_elf", Hag = "hag";

        /// <summary>The player's people; Human when none is recorded.</summary>
        public static string Of(MatchState s, GameDefs d, int player)
        {
            var r = RaceSystem.Def(s, d, player);
            return r == null ? Human : r.id;
        }

        public static bool Is(MatchState s, GameDefs d, int player, string race) { return Of(s, d, player) == race; }

        /// <summary>Every tick of a core game.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            StreamOrcs.Step(s, d);
            StreamElves.Step(s, d);
            StreamGlacians.Step(s, d);
            StreamAncients.Step(s, d);
            StreamHags.Step(s, d);
        }

        /// <summary>Ticks a soldier building of the player waits between two soldiers, after its build's change.</summary>
        internal static int Wait(MatchState s, GameDefs d, int player, int unit, int ticks) { return StreamOrcs.Wait(s, d, player, unit, ticks); }

        /// <summary>A soldier just left its building.</summary>
        internal static void Sent(MatchState s, GameDefs d, Building from, Unit soldier) { StreamGlacians.Sent(s, d, from, soldier); }

        /// <summary>The people's computer player: its own mechanic's commands.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, System.Collections.Generic.List<Command> output)
        {
            StreamOrcs.Bot(s, d, player, output);
            StreamElves.Bot(s, d, player, output);
            StreamGlacians.Bot(s, d, player, output);
            StreamAncients.Bot(s, d, player, output);
            StreamHags.Bot(s, d, player, output);
        }
    }
}
