namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The lane shield: a lane structure (laneTier above 0) takes only rules.shieldedDamagePercent of the damage
    /// aimed at it while some other standing building of its owner has a lower, non-zero laneTier. So the inner tower
    /// is shielded while the outer stands, and the hall while either tower stands. On a map with lanes (Badlands) the
    /// rule is per lane instead: the outer tower (tier 1) is never shielded, an inner tower (tier 2) is shielded while
    /// its own lane's outer tower of the same owner stands, and the hall (tier 3) while every lane still has a standing
    /// inner tower of its owner, so it opens as soon as any one inner tower falls. CombatSystem reads it from the
    /// state at the start of the damage step, so a tower that falls this tick still shields this tick.
    /// </summary>
    public static class LaneShield
    {
        public static bool Shielded(MatchState s, GameDefs d, Building b)
        {
            int tier = d.buildings[b.Def].laneTier;
            if (tier <= 0 || LaneSystem.DeathMarch(s, d)) return false;
            if (LaneRoutes.Active(s)) return ShieldedPerLane(s, d, b, tier);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var o = s.Buildings[i];
                if (o.Owner != b.Owner || o.Hp <= 0) continue;
                int t = d.buildings[o.Def].laneTier;
                if (t >= 1 && t < tier) return true;
            }
            return false;
        }

        // Badlands: tier 1 is open, tier 2 needs its own lane's tier 1, tier 3 needs a tier 2 in every lane.
        static bool ShieldedPerLane(MatchState s, GameDefs d, Building b, int tier)
        {
            if (tier == 1) return false;
            int lanes = s.Map.Lanes.Length;
            long covered = 0; // bit per lane that has a standing inner tower
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var o = s.Buildings[i];
                if (o.Owner != b.Owner || o.Hp <= 0) continue;
                int t = d.buildings[o.Def].laneTier;
                if (tier == 2)
                {
                    if (t == 1 && o.Lane == b.Lane) return true;
                }
                else if (t == 2 && o.Lane >= 0 && o.Lane < lanes) covered |= 1L << o.Lane;
            }
            long all = 0; // the lanes that end at its town: all of them with two seats
            for (int l = 0; l < lanes; l++) if (Lanes.Ends(s, l, b.Owner)) all |= 1L << l;
            return tier >= 3 && covered == all;
        }

        // On a map with lanes the percent weakens from High noon on (see LaneSystem.ShieldedDamagePercent).
        internal static int ShieldedDamage(MatchState s, GameDefs d, int damage)
        {
            return (int)((long)damage * LaneSystem.ShieldedDamagePercent(s, d) / 100);
        }
    }
}
