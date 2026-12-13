using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The team stream's mutable state (stream B). Empty in round 0; add fields and put them in <see cref="TeamSystem.Checksum"/>.</summary>
    public sealed class TeamState
    {
    }

    /// <summary>The team stream's numbers, read from the "team" block of defs.json (stream B). A missing block loads as an empty object.</summary>
    [Serializable]
    public class TeamRules
    {
    }

    /// <summary>
    /// The team stream's system (stream B), already wired into the tick, the command switch, the checksum and the defs
    /// validation. Empty in round 0: edit this file instead of the shared ones.
    /// </summary>
    public static class TeamSystem
    {
        /// <summary>Called at the end of <c>CreateState</c>, once the rest of the match exists.</summary>
        internal static void Init(MatchState s, GameDefs d)
        {
        }

        /// <summary>Runs once per tick at this system's place in the tick order (see Match.Tick).</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
        }

        /// <summary>Applies the command if it is this stream's and returns true; returns false for any other. An invalid command of its own is ignored, never thrown on.</summary>
        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return false;
        }

        /// <summary>Adds all of this stream's mutable state to the match checksum.</summary>
        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
        }

        /// <summary>Adds one message per fault in <c>d.team</c>. Errors must start with <c>team.</c> so a missing block can be told from a real fault.</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
        }
    }
}
