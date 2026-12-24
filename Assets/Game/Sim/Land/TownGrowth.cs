using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Land round: a town's building ground grows with its hall. On the Badlands family the build zone's radius is
    /// land.townRadius[tier - 1]; every other map, and a defs file without the list, keeps rules.buildZoneRadius. The
    /// Town Wall's line moves out by the same tiles, when its next level is built (<see cref="FortSystem"/>).
    /// </summary>
    public static class TownGrowth
    {
        public static bool On(MatchState s, GameDefs d)
        {
            return s.Map.Layout == MapLayout.Badlands && d.land != null && d.land.townRadius != null && d.land.townRadius.Count > 0;
        }

        /// <summary>The build zone's radius in tiles for a town whose hall has this tier.</summary>
        public static int RadiusAt(MatchState s, GameDefs d, int tier)
        {
            if (!On(s, d)) return d.rules.buildZoneRadius;
            var list = Stream.On(s) ? d.houseRules.stream.townRadius : d.land.townRadius;
            return list[Math.Max(1, Math.Min(tier, list.Count)) - 1];
        }

        /// <summary>The player's build zone radius now, in tiles.</summary>
        public static int Radius(MatchState s, GameDefs d, int player) { return RadiusAt(s, d, Step(s, d, player)); }

        /// <summary>The widest a build zone gets on this map.</summary>
        public static int MaxRadius(MatchState s, GameDefs d) { return RadiusAt(s, d, int.MaxValue); }

        /// <summary>The outline tier: how many different sizes the town has, 1 where it never grows.</summary>
        public static int Tiers(MatchState s, GameDefs d) { return On(s, d) ? d.land.townRadius.Count : 1; }

        /// <summary>The player's size step: the hall tier, within the sizes there are, and never smaller than its Town Wall.</summary>
        public static int Step(MatchState s, GameDefs d, int player)
        {
            var f = FortSystem.Side(s, player);
            return Math.Max(1, Math.Min(Math.Max(TownTech.HallTier(s, player), f == null ? 0 : f.RingTier), Tiers(s, d)));
        }

        /// <summary>The size step a Town Wall bought now is built for: the core game has one wall, at the town's last edge.</summary>
        public static int WallStep(MatchState s, GameDefs d, int player) { return Stream.On(s) ? Tiers(s, d) : Step(s, d, player); }

        /// <summary>A number that changes whenever the player's building land does (its size, or a wall bought): the view then draws the border again.</summary>
        public static int Shape(MatchState s, GameDefs d, int player) { return Step(s, d, player) * 2 + (FortSystem.WallLevel(s, player) > 0 ? 1 : 0); }

        /// <summary>How many tiles further out than at tier 1 the town's edge lies.</summary>
        public static int Reach(MatchState s, GameDefs d, int tier) { return RadiusAt(s, d, tier) - RadiusAt(s, d, 1); }

        /// <summary>Every town's shape in one number: the view draws the zones again when it changes.</summary>
        public static int Key(MatchState s, GameDefs d)
        {
            int key = 0;
            for (int p = 0; p < s.Players.Length; p++) key = key * 16 + Shape(s, d, p);
            return key;
        }

        /// <summary>TechJobs calls it when a hall tier is done: what was worked out for the smaller town (guard paths,
        /// the bots' sites ruled out) is keyed on the occupancy's version, so it goes up.</summary>
        internal static void Grown(MatchState s, GameDefs d) { if (On(s, d)) s.Occupancy.Version++; }

        internal static void Validate(GameDefs d, List<string> errors)
        {
            if (d.land == null || d.land.townRadius == null) return;
            for (int i = 0; i < d.land.townRadius.Count; i++)
                if (d.land.townRadius[i] < 4 || (i > 0 && d.land.townRadius[i] < d.land.townRadius[i - 1])) errors.Add("land.townRadius: entry " + i + " must be 4 or more and no smaller than the one before");
        }
    }
}
