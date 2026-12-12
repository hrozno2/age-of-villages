namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The formation board: rows x cols slots, slot = row * cols + col, row 0 the front. Each slot holds a unit def
    /// index or -1. Tokens come from complete military buildings; each filled, active slot enlists one person.
    /// </summary>
    public static class Board
    {
        public static int Row(GameDefs d, int slot) { return slot / d.rules.boardCols; }

        public static int Col(GameDefs d, int slot) { return slot % d.rules.boardCols; }

        /// <summary>
        /// tokensPerMilitaryBuilding for each complete building of the player that unlocks this unit; a building that
        /// requires power counts only while powered. 0 for an unknown player or unit.
        /// </summary>
        public static int TokensOwned(MatchState s, GameDefs d, int player, int unitDef)
        {
            if (!IsUnit(d, unitDef)) return 0;
            string id = d.units[unitDef].id;
            int buildings = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete) continue;
                var def = d.buildings[b.Def];
                if (string.IsNullOrEmpty(def.unlocksUnit) || def.unlocksUnit != id) continue;
                if (def.requiresPower && !b.Powered) continue;
                buildings++;
            }
            return buildings * d.rules.tokensPerMilitaryBuilding;
        }

        /// <summary>Slots holding this unit def, active or not.</summary>
        public static int TokensPlaced(PlayerState p, int unitDef)
        {
            int count = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
                if (p.BoardSlots[i] == unitDef) count++;
            return count;
        }

        /// <summary>
        /// Brings the board in line with the town: clears tokens the player no longer owns (highest slot first), then
        /// recomputes from scratch which filled slots are active, deactivating from the highest slot (the back row)
        /// until no more are active than there are people. Enlisted is the active count.
        /// </summary>
        public static void Refresh(MatchState s, GameDefs d, int player)
        {
            var p = s.Players[player];
            int unitCount = d.units == null ? 0 : d.units.Count;
            for (int u = 0; u < unitCount; u++)
            {
                int excess = TokensPlaced(p, u) - TokensOwned(s, d, player, u);
                for (int i = p.BoardSlots.Length - 1; i >= 0 && excess > 0; i--)
                {
                    if (p.BoardSlots[i] != u) continue;
                    p.BoardSlots[i] = -1;
                    excess--;
                }
            }

            int active = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
            {
                p.SlotActive[i] = p.BoardSlots[i] != -1;
                if (p.SlotActive[i]) active++;
            }
            int people = p.Population > 0 ? p.Population : 0;
            for (int i = p.BoardSlots.Length - 1; i >= 0 && active > people; i--)
            {
                if (!p.SlotActive[i]) continue;
                p.SlotActive[i] = false;
                active--;
            }
            p.Enlisted = active;
        }

        /// <summary>
        /// Sum over the traits whose stat is this one ("Hp", "Damage" or "AttackSpeed"): the trait counts the active
        /// slots whose unit carries it, and gives the percent of the highest threshold that count reaches.
        /// </summary>
        public static int TraitPercent(MatchState s, GameDefs d, int player, string stat)
        {
            if (d.traits == null) return 0;
            var p = s.Players[player];
            int total = 0;
            for (int t = 0; t < d.traits.Count; t++)
            {
                var trait = d.traits[t];
                if (trait.stat != stat || trait.thresholds == null || trait.percents == null) continue;

                int count = 0;
                for (int i = 0; i < p.BoardSlots.Length; i++)
                    if (p.SlotActive[i] && IsUnit(d, p.BoardSlots[i]) && Carries(d.units[p.BoardSlots[i]], trait.id)) count++;

                int best = -1, percent = 0;
                int levels = trait.thresholds.Count < trait.percents.Count ? trait.thresholds.Count : trait.percents.Count;
                for (int k = 0; k < levels; k++)
                {
                    int threshold = trait.thresholds[k];
                    if (count >= threshold && threshold > best) { best = threshold; percent = trait.percents[k]; }
                }
                total += percent;
            }
            return total;
        }

        static bool IsUnit(GameDefs d, int unitDef)
        {
            return d.units != null && unitDef >= 0 && unitDef < d.units.Count;
        }

        static bool Carries(UnitDef unit, string traitId)
        {
            if (unit.traits == null) return false;
            for (int i = 0; i < unit.traits.Count; i++)
                if (unit.traits[i] == traitId) return true;
            return false;
        }
    }
}
