using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>What a campaign battle does differently, beyond its goal (owner, 27 Dec 2026). Several can be on at once.</summary>
    [Flags]
    public enum BattleTwist
    {
        None = 0,
        /// <summary>The town's buildings work slowly until they thaw; a Campfire thaws them (see <see cref="BattleFrost"/>).</summary>
        Frozen = 1,
    }

    /// <summary>The twists' numbers: houseRules.stream.twists.</summary>
    [Serializable]
    public class TwistRules
    {
        /// <summary>Ticks until a frozen town has thawed by itself, and the percent of their speed its buildings start at.</summary>
        public int frozenTicks, frozenPercent;
        /// <summary>The Campfire: its building, how many tiles round it it warms, the percent of their usual speed buildings there work at, and the wood it burns a minute.</summary>
        public string fire;
        public int fireRadius, firePercent, fireWoodPerMinute;
    }

    /// <summary>What the twists remember; saved with the match.</summary>
    public sealed class TwistState
    {
        /// <summary>Building ids: thawed by a fire, fires switched off, and fires that burn now.</summary>
        public List<int> Thawed = new List<int>(), FiresOff = new List<int>(), Burning = new List<int>();
    }

    /// <summary>Runs a battle's twists. Nothing here happens in a match without a mission that names one.</summary>
    public static class BattleTwists
    {
        public static TwistRules Rules(GameDefs d) { return d.houseRules.stream.twists; }

        public static bool Has(MatchState s, BattleTwist t) { return s.Mission != null && s.Mission.Spec != null && (s.Mission.Spec.Twists & t) != 0; }

        /// <summary>The twist with this name in the data; throws FormatException for none.</summary>
        public static BattleTwist Of(string name)
        {
            foreach (BattleTwist t in Enum.GetValues(typeof(BattleTwist))) if (t != BattleTwist.None && t.ToString().ToLowerInvariant() == name) return t;
            throw new FormatException("battle twist: unknown " + name);
        }

        /// <summary>The names of these twists, in order.</summary>
        public static List<string> Names(BattleTwist twists)
        {
            var list = new List<string>();
            foreach (BattleTwist t in Enum.GetValues(typeof(BattleTwist))) if (t != BattleTwist.None && (twists & t) != 0) list.Add(t.ToString().ToLowerInvariant());
            return list;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            if (s.Mission.Spec.Twists == BattleTwist.None) return;
            BattleFrost.Step(s, d);
        }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            return BattleFrost.Apply(s, d, c);
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var t = s.Mission.Twist;
            foreach (var list in new[] { t.Thawed, t.FiresOff, t.Burning }) { h.Add(list.Count); foreach (int id in list) h.Add(id); }
        }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            const string at = "houseRules.stream.twists";
            var r = Rules(d);
            if (r == null) { errors.Add(at + " is missing"); return; }
            if (r.frozenTicks < 1 || r.frozenPercent < 1 || r.frozenPercent > 100 || r.fireRadius < 1 || r.firePercent < 100 || r.fireWoodPerMinute < 0) errors.Add(at + ": the frozen town's numbers are out of range");
            if (StreamPlaces.Of(d, r.fire) == null) errors.Add(at + ".fire '" + r.fire + "' is not one of stream.places");
        }
    }
}
