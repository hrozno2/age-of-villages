namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The lane shield: a lane structure (laneTier above 0) takes only rules.shieldedDamagePercent of the damage
    /// aimed at it while some other standing building of its owner has a lower, non-zero laneTier. So the inner tower
    /// is shielded while the outer stands, and the hall while either tower stands. CombatSystem reads it from the
    /// state at the start of the damage step, so a tower that falls this tick still shields this tick.
    /// </summary>
    public static class LaneShield
    {
        public static bool Shielded(MatchState s, GameDefs d, Building b)
        {
            int tier = d.buildings[b.Def].laneTier;
            if (tier <= 0) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var o = s.Buildings[i];
                if (o.Owner != b.Owner || o.Hp <= 0) continue;
                int t = d.buildings[o.Def].laneTier;
                if (t >= 1 && t < tier) return true;
            }
            return false;
        }

        internal static int ShieldedDamage(GameDefs d, int damage)
        {
            return (int)((long)damage * d.rules.shieldedDamagePercent / 100);
        }
    }
}
