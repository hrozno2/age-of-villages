using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>The lane stream's mutable state (stream A). Empty in round 0; add fields and put them in <see cref="LaneSystem.Checksum"/>.</summary>
    public sealed class LaneState
    {
    }

    /// <summary>The lane stream's numbers, read from the "lane" block of defs.json (stream A). A missing block loads as an empty object.</summary>
    [Serializable]
    public class LaneRules
    {
        /// <summary>A tile is in a lane's corridor when it lies within this many tiles of the lane's waypoint line.</summary>
        public int corridorHalfWidth;
        /// <summary>A lane's flow field multiplies the terrain cost of every tile outside that lane's corridor by this.</summary>
        public int offLanePathFactor;
    }

    /// <summary>
    /// The lane stream's system (stream A), already wired into the tick, the command switch, the checksum and the defs
    /// validation. Empty in round 0: edit this file instead of the shared ones.
    /// </summary>
    public static class LaneSystem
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

        /// <summary>Adds one message per fault in <c>d.lane</c>. Errors must start with <c>lane.</c> so a missing block can be told from a real fault.</summary>
        internal static void Validate(GameDefs d, List<string> errors)
        {
            var r = d.lane;
            if (r.corridorHalfWidth < 3)
                errors.Add("lane.corridorHalfWidth must be at least 3 (the lane's dirt is 2 tiles either side)");
            if (r.offLanePathFactor < 1)
                errors.Add("lane.offLanePathFactor must be at least 1");
        }
    }
}
