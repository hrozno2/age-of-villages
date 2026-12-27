using System;

namespace AgeOfVillages.Sim
{
    /// <summary>The light towers: the keepers' trail towers take only a part of every hit until the first of them falls.</summary>
    public static class BattleLights
    {
        /// <summary>Whether the towers still shield each other.</summary>
        public static bool Lit(MatchState s, GameDefs d)
        {
            if (!BattleTwists.Has(s, BattleTwist.Lights) || LaneSystem.DeathMarch(s, d)) return false;
            int foe = BattleTwists.Foe(s), standing = 0;
            foreach (var b in s.Buildings) if (b.Owner == foe && b.Hp > 0 && BattleMissions.Tower(d, b)) standing++;
            return standing >= s.Mission.StartTowers[foe];
        }

        public static int Taken(MatchState s, GameDefs d, Building b, int damage)
        {
            if (damage <= 1 || !BattleTwists.Has(s, BattleTwist.Lights) || b.Owner != BattleTwists.Foe(s) || !BattleMissions.Tower(d, b) || !Lit(s, d)) return damage;
            return Math.Max(1, damage * BattleTwists.Rules(d).lightPercent / 100);
        }
    }
}
