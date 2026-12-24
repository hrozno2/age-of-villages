using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Orcs: rage. Fighting fills the Ruckus; full, the stream runs faster for a while.</summary>
    public static class StreamOrcs
    {
        internal static void Step(MatchState s, GameDefs d) { }

        internal static int Wait(MatchState s, GameDefs d, int player, int unit, int ticks) { return ticks; }

        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output) { }
    }
}
