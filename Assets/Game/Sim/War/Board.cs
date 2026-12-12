namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The formation board: rows x cols slots, slot = row * cols + col, row 0 the front. Each slot holds a unit def
    /// index or -1. Tokens come from complete military buildings; each filled, active slot enlists one person, and
    /// so does each soldier still on the field.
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
        /// Automatic enlisting. Tokens the town gains since it last looked (TokensSeen) go onto the board that tick,
        /// each in the first empty slot of the unit's preferred row, then the middle row, then the other, left to right,
        /// as long as Population - Enlisted - 1 stays at least autoEnlistMinWorkers. A gained token that the worker
        /// floor keeps off waits in HeldBack for the player to place by hand: it is never placed automatically later.
        /// HeldBack only shrinks as the spare tokens do (the player places one, or the town loses it). A gained token
        /// with no empty slot left does not wait. So a slot the player clears is never refilled with the same token.
        /// </summary>
        public static void AutoEnlist(MatchState s, GameDefs d, int player)
        {
            var p = s.Players[player];
            int unitCount = d.units == null ? 0 : d.units.Count;
            int workers = p.Population - p.Enlisted;
            for (int u = 0; u < unitCount; u++)
            {
                int owned = TokensOwned(s, d, player, u);
                int gained = owned > p.TokensSeen[u] ? owned - p.TokensSeen[u] : 0;
                p.TokensSeen[u] = owned;

                while (gained > 0 && workers - 1 >= d.rules.autoEnlistMinWorkers)
                {
                    int slot = EmptySlot(d, p, d.units[u].preferredRow);
                    if (slot < 0) { gained = 0; break; }
                    p.BoardSlots[slot] = u;
                    gained--;
                    workers--;
                }
                if (gained > 0 && EmptySlot(d, p, d.units[u].preferredRow) >= 0) p.HeldBack[u] += gained;

                int spare = owned - TokensPlaced(p, u);
                if (p.HeldBack[u] > spare) p.HeldBack[u] = spare > 0 ? spare : 0;
            }
        }

        // The first empty slot, left to right, in the preferred row, then the middle row, then the other; -1 if none.
        static int EmptySlot(GameDefs d, PlayerState p, string preferredRow)
        {
            int rows = d.rules.boardRows, cols = d.rules.boardCols;
            int first = preferredRow == "Back" ? rows - 1 : preferredRow == "Middle" ? rows / 2 : 0;
            int last = rows - 1 - first;
            for (int k = 0; k < 3; k++)
            {
                int row = k == 0 ? first : k == 1 ? rows / 2 : last;
                if (k > 0 && (row == first || (k == 2 && row == rows / 2))) continue;
                for (int c = 0; c < cols; c++)
                    if (p.BoardSlots[row * cols + c] == -1) return row * cols + c;
            }
            // Boards with more than three rows: any empty slot, front to back.
            for (int i = 0; i < p.BoardSlots.Length; i++)
                if (p.BoardSlots[i] == -1) return i;
            return -1;
        }

        /// <summary>
        /// Brings the board in line with the town: clears tokens the player no longer owns (highest slot first), then
        /// recomputes from scratch which filled slots are active. A soldier on the field holds its person whatever its
        /// slot shows now (cleared, or holding a moved token), so it stays enlisted until it dies. A filled slot with no
        /// living soldier needs a recruit from the people left over; such slots deactivate from the highest (the back
        /// row) until the recruits fit. Enlisted is the soldiers on the field plus those recruits.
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

            int fielded = 0, recruits = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
            {
                p.SlotActive[i] = p.BoardSlots[i] != -1;
                if (HasLivingUnit(s, p.SlotUnitId[i])) fielded++;
                else if (p.SlotActive[i]) recruits++;
            }
            int people = p.Population > 0 ? p.Population : 0;
            int room = people > fielded ? people - fielded : 0;
            for (int i = p.BoardSlots.Length - 1; i >= 0 && recruits > room; i--)
            {
                if (!p.SlotActive[i] || HasLivingUnit(s, p.SlotUnitId[i])) continue;
                p.SlotActive[i] = false;
                recruits--;
            }
            p.Enlisted = fielded + recruits;
        }

        static bool HasLivingUnit(MatchState s, int unitId)
        {
            if (unitId == 0) return false;
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Id == unitId) return s.Units[i].Hp > 0;
            return false;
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
