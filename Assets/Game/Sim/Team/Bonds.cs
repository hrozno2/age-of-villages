namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Bonds (stream B): which creeps a hero is bonded to, and how many of them stand by it. A creep is told by its
    /// def id, never by object identity, because a creep's def may be a per-player copy.
    /// </summary>
    public static class Bonds
    {
        /// <summary>
        /// True if the creep is of the kind the hero is bonded to. False for heroes and for units without a valid def.
        /// Trait: the creep's unit def lists the trait. Row: the creep's board row matches (a creep with no slot is in
        /// no row). Unit: the def id matches.
        /// </summary>
        public static bool IsBonded(GameDefs d, HeroDef hero, Unit creep)
        {
            if (hero == null || hero.bond == null || creep == null || creep.IsHero) return false;
            if (d.units == null || creep.Def < 0 || creep.Def >= d.units.Count) return false;
            var def = d.units[creep.Def];
            var bond = hero.bond;
            switch (bond.kind)
            {
                case "Trait":
                    if (def.traits == null) return false;
                    for (int i = 0; i < def.traits.Count; i++)
                        if (def.traits[i] == bond.id) return true;
                    return false;
                case "Row":
                    {
                        if (creep.Slot < 0 || d.rules.boardCols <= 0) return false;
                        int row = creep.Slot / d.rules.boardCols;
                        int want = bond.id == "Front" ? 0 : bond.id == "Middle" ? d.rules.boardRows / 2
                            : bond.id == "Back" ? d.rules.boardRows - 1 : -1;
                        return want >= 0 && row == want;
                    }
                case "Unit":
                    return def.id == bond.id;
                default:
                    return false;
            }
        }

        /// <summary>
        /// True on a map with lanes if the creep is the hero's owner's, alive, bonded to the hero's def, in the hero's lane and within
        /// bondRadius of the hero unit.
        /// </summary>
        public static bool Counts(MatchState s, GameDefs d, HeroState h, Unit heroUnit, Unit creep)
        {
            if (h == null || heroUnit == null || creep == null) return false;
            // Bonds exist only on maps with lanes; OneLane and ThreeLanes play as they always did.
            if (s.Map.Lanes == null || s.Map.Lanes.Length == 0) return false;
            if (Stream.On(s)) return false; // the core game has no bonds (owner, 24 Dec)
            if (creep.Owner != h.Owner || creep.Hp <= 0 || creep.Lane != h.Lane) return false;
            if (d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return false;
            if (!IsBonded(d, d.heroes[h.Def], creep)) return false;
            long radius = d.team == null ? 0 : d.team.bondRadius;
            return Geo.DistSq(creep.Pos, heroUnit.Pos) <= radius * radius;
        }

        /// <summary>The number of creeps that <see cref="Counts"/>, at most cap.</summary>
        public static int CountNear(MatchState s, GameDefs d, HeroState h, Unit heroUnit, int cap)
        {
            int n = 0;
            if (cap <= 0) return 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                if (!Counts(s, d, h, heroUnit, s.Units[i])) continue;
                if (++n >= cap) break;
            }
            return n;
        }
    }
}
