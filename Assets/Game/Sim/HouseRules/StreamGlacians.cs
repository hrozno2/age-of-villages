using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>Glacians: one trail's soldiers may go under the ice and come up at a Gallery Mouth.</summary>
    public static class StreamGlacians
    {
        internal static void Step(MatchState s, GameDefs d) { }

        internal static void Sent(MatchState s, GameDefs d, Building from, Unit soldier) { }

        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output) { }
    }
}
