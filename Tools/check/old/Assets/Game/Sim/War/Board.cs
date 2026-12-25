namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The formation board: rows x cols slots, slot = row * cols + col, row 0 the front. Each slot holds a unit def
    /// index or -1, and its token's star apart, in TechPlayer.Stars; a k-star token stands for Weight(k) tokens. Tokens come from complete military buildings; each filled, active slot enlists one person, and
    /// so does each soldier still on the field.
    /// </summary>
    public static class Board
    {
        public static int Row(GameDefs d, int slot) { return slot / d.rules.boardCols; }

        /// <summary>A soldier leaving the field frees its slot on its town's board. A fighter the Sweep turned
        /// (<see cref="Lattice.HomeOwner"/>) holds a slot on the board of the town it was turned from, not its owner's.</summary>
        public static void FreeSlot(MatchState s, Unit u)
        {
            int owner = Lattice.HomeOwner(s, u);
            if (owner < 0 || owner >= s.Players.Length) return;
            var slots = s.Players[owner].SlotUnitId;
            if (u.Slot >= 0 && u.Slot < slots.Length && slots[u.Slot] == u.Id) slots[u.Slot] = 0;
        }

        public static int Col(GameDefs d, int slot) { return slot % d.rules.boardCols; }

        /// <summary>
        /// The tokens of each of the player's buildings that unlock this unit (<see cref="TownTech.TokensOf"/>:
        /// tokensPerMilitaryBuilding, plus levelTokens for each level above 1, while complete and, if it needs power,
        /// powered). 0 for an unknown player or unit.
        /// </summary>
        public static int TokensOwned(MatchState s, GameDefs d, int player, int unitDef)
        {
            if (!IsUnit(d, unitDef)) return 0;
            string id = d.units[unitDef].id;
            int tokens = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || d.buildings[b.Def].unlocksUnit != id) continue;
                tokens += TownTech.TokensOf(s, d, b);
            }
            return tokens + EconSystem.HiredTokens(s, d, player, unitDef); // economy catch-up round: hired hands
        }

        /// <summary>The tokens on the board of this unit def, active or not: the sum of the weights of its slots.</summary>
        public static int TokensPlaced(MatchState s, GameDefs d, int player, int unitDef)
        {
            var p = s.Players[player];
            int count = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
                if (p.BoardSlots[i] == unitDef) count += Weight(d, Star(s, player, i));
            return count;
        }

        /// <summary>The star of the slot's token (TechPlayer.Stars), 1..3; 1 for an empty slot or when there is no tech state.</summary>
        public static int Star(MatchState s, int player, int slot)
        {
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players == null || player < 0 || player >= players.Length) return 1;
            var stars = players[player].Stars;
            if (stars == null || slot < 0 || slot >= stars.Length || stars[slot] < 1) return 1;
            return stars[slot];
        }

        /// <summary>How many 1-star tokens a token of this star stands for: fuseCount^(star - 1), so 1, 3, 9.</summary>
        public static int Weight(GameDefs d, int star)
        {
            int f = d.tech == null || d.tech.fuseCount < 1 ? 1 : d.tech.fuseCount;
            int w = 1;
            for (int k = 1; k < star; k++) w *= f;
            return w;
        }

        /// <summary>The other slots holding the same unit at the same star whose token is not forging; 0 for an empty slot.</summary>
        public static int Matches(MatchState s, int player, int slot)
        {
            if (player < 0 || player >= s.Players.Length) return 0;
            var p = s.Players[player];
            if (slot < 0 || slot >= p.BoardSlots.Length || p.BoardSlots[slot] == -1) return 0;
            int unit = p.BoardSlots[slot], star = Star(s, player, slot), count = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
                if (i != slot && p.BoardSlots[i] == unit && Star(s, player, i) == star && !Fusion.Forging(s, player, i)) count++;
            return count;
        }

        /// <summary>
        /// The SetBoardSlot rule. -1 always clears (a living unit from the slot stays on the field; a fused token's
        /// weight goes back to the spare tokens as 1-star ones). A unit def needs a free token of its type and goes on
        /// as a 1-star. A slot whose token is forging refuses both.
        /// </summary>
        public static void Place(MatchState s, GameDefs d, int player, int slot, int unitDef)
        {
            if (player < 0 || player >= s.Players.Length) return;
            var p = s.Players[player];
            if (slot < 0 || slot >= p.BoardSlots.Length || Fusion.Forging(s, player, slot)) return;
            if (unitDef == -1) { Set(s, player, slot, -1, 1); return; }
            if (!IsUnit(d, unitDef) || p.BoardSlots[slot] == unitDef) return;
            if (TokensPlaced(s, d, player, unitDef) + 1 > TokensOwned(s, d, player, unitDef)) return;
            Set(s, player, slot, unitDef, 1);
        }

        /// <summary>
        /// Swaps two slots' tokens with their stars (the MoveBoardToken rule); each slot keeps its SlotUnitId. False,
        /// with nothing changed, for the same slot, a slot out of range, an empty From or a forging slot at either end.
        /// </summary>
        public static bool Move(MatchState s, GameDefs d, int player, int from, int to)
        {
            if (player < 0 || player >= s.Players.Length) return false;
            var p = s.Players[player];
            int n = p.BoardSlots.Length;
            if (from == to || from < 0 || from >= n || to < 0 || to >= n || p.BoardSlots[from] == -1) return false;
            if (Fusion.Forging(s, player, from) || Fusion.Forging(s, player, to)) return false;
            int unit = p.BoardSlots[to], star = Star(s, player, to);
            Set(s, player, to, p.BoardSlots[from], Star(s, player, from));
            Set(s, player, from, unit, star);
            return true;
        }

        // Writes a slot's unit and star (the star only when there is tech state).
        internal static void Set(MatchState s, int player, int slot, int unitDef, int star)
        {
            s.Players[player].BoardSlots[slot] = unitDef;
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players != null && player < players.Length && players[player].Stars != null && slot < players[player].Stars.Length)
                players[player].Stars[slot] = unitDef == -1 ? 1 : star;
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
                    Set(s, player, slot, u, 1);
                    gained--;
                    workers--;
                }
                if (gained > 0 && EmptySlot(d, p, d.units[u].preferredRow) >= 0) p.HeldBack[u] += gained;

                int spare = owned - TokensPlaced(s, d, player, u);
                if (p.HeldBack[u] > spare) p.HeldBack[u] = spare > 0 ? spare : 0;
            }
        }

        // The first empty slot, left to right, in the preferred row, then the middle row, then the other; -1 if none.
        internal static int EmptySlot(GameDefs d, PlayerState p, string preferredRow)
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
        /// Brings the board in line with the town: takes back tokens the player no longer owns (see TakeBack), then
        /// recomputes from scratch which filled slots are active; a slot whose token is forging never is. A soldier on the field holds its person whatever its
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
                int excess = TokensPlaced(s, d, player, u) - TokensOwned(s, d, player, u);
                if (excess > 0) TakeBack(s, d, player, u, excess);
            }

            int fielded = 0, recruits = 0;
            for (int i = 0; i < p.BoardSlots.Length; i++)
            {
                p.SlotActive[i] = p.BoardSlots[i] != -1 && !Fusion.Forging(s, player, i);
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

        // Clears `excess` tokens of the unit the player no longer owns: the highest 1-star slot first; with no 1-star
        // left, the fused slot with the lowest star, highest slot first. A fused token worth more than the excess
        // breaks: what is left goes back as pieces, largest star first, the first in the same slot and the rest in
        // EmptySlot order (a piece with no empty slot stays spare). Breaking the forging token cancels the forge.
        static void TakeBack(MatchState s, GameDefs d, int player, int u, int excess)
        {
            var p = s.Players[player];
            while (excess > 0)
            {
                int slot = -1;
                for (int i = p.BoardSlots.Length - 1; i >= 0 && slot < 0; i--)
                    if (p.BoardSlots[i] == u && Star(s, player, i) == 1) slot = i;
                if (slot >= 0)
                {
                    Set(s, player, slot, -1, 1);
                    excess--;
                    continue;
                }

                int lowest = int.MaxValue;
                for (int i = p.BoardSlots.Length - 1; i >= 0; i--)
                    if (p.BoardSlots[i] == u && Star(s, player, i) < lowest) { lowest = Star(s, player, i); slot = i; }
                if (slot < 0) return;

                int weight = Weight(d, lowest);
                if (Fusion.Forging(s, player, slot)) Fusion.Cancel(s, player);
                Set(s, player, slot, -1, 1);
                if (weight <= excess) { excess -= weight; continue; }

                int left = weight - excess;
                excess = 0;
                int at = slot;
                for (int star = lowest - 1; star >= 1 && left > 0; star--)
                {
                    int w = Weight(d, star);
                    while (left >= w)
                    {
                        left -= w;
                        if (at < 0) at = EmptySlot(d, p, d.units[u].preferredRow);
                        if (at < 0) continue; // no room: its tokens stay spare
                        Set(s, player, at, u, star);
                        at = -1;
                    }
                }
            }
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
            if (d.traits == null || Stream.On(s)) return 0; // the core game has no bonds (owner, 24 Dec)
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
