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

        /// <summary>The Elves' old resting sawmills stay out of the core game; the counts of what the peoples did start at 0.</summary>
        internal static void Init(MatchState s)
        {
            s.Groves = new GrovesState();
            int n = s.Players.Length;
            var st = s.HouseRules;
            st.Blown = new int[n]; st.GrovesPlanted = new int[n]; st.GrovesFelled = new int[n]; st.GroveHealed = new int[n];
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            for (int p = 0; p < st.Blown.Length; p++) { h.Add(st.Blown[p]); h.Add(st.GrovesPlanted[p]); h.Add(st.GrovesFelled[p]); h.Add(st.GroveHealed[p]); }
        }

        /// <summary>Every tick of a core game.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            StreamElves.Step(s, d);
            StreamGlacians.Step(s, d);
            StreamAncients.Step(s, d);
            StreamHags.Step(s, d);
            StreamDeep.Step(s);
        }

        /// <summary>Ticks a soldier building of the player waits between two soldiers, after its build's change.</summary>
        public static int Wait(MatchState s, GameDefs d, int player, int unit, int ticks) { return StreamHags.Wait(s, d, player, StreamOrcs.Wait(s, d, player, ticks)); }

        /// <summary>A soldier just left its building.</summary>
        internal static void Sent(MatchState s, GameDefs d, Building from, Unit soldier)
        {
            StreamAncients.Sent(s, d, from, soldier);
            StreamGlacians.Sent(s, d, from, soldier);
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c) { return StreamGlacians.Apply(s, d, c) || StreamHags.Apply(s, d, c); }

        /// <summary>The people's computer player: its own mechanic's commands.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, System.Collections.Generic.List<Command> output)
        {
            StreamElves.Bot(s, d, player, output);
            StreamGlacians.Bot(s, d, player, output);
            StreamHags.Bot(s, d, player, output);
        }
    }
}
