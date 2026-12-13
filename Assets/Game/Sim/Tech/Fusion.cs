namespace AgeOfVillages.Sim
{
    /// <summary>
    /// Star fusion (stream C): fuseCount tokens of one unit at one star forge into one token of the next star, in the
    /// named slot, at a complete, staffed Smithy of at least fuseSmithyLevel. A player forges one token at a time; a
    /// forge whose Smithy is lost (destroyed, unstaffed) is cancelled and the tokens go back as they were.
    /// </summary>
    public static class Fusion
    {
        /// <summary>The building def id of the forge.</summary>
        public const string SmithyId = "smithy";

        /// <summary>
        /// Whether the player can fuse the token in this slot now: Unknown, NoToken, Forging (a forge runs), MaxStar,
        /// TooFew, NeedsSmithy, NeedsSmithyLevel, in that order.
        /// </summary>
        public static TechResult Check(MatchState s, GameDefs d, int player, int slot)
        {
            var tp = TechOf(s, player);
            if (tp == null || slot < 0 || slot >= s.Players[player].BoardSlots.Length) return TechResult.Unknown;
            if (s.Players[player].BoardSlots[slot] == -1) return TechResult.NoToken;
            if (tp.ForgeSlot >= 0) return TechResult.Forging;
            int star = Board.Star(s, player, slot);
            if (star >= MaxStar(d)) return TechResult.MaxStar;
            if (Board.Matches(s, player, slot) < FuseCount(d) - 1) return TechResult.TooFew;
            int best = BestSmithy(s, d, player);
            if (best < 1) return TechResult.NeedsSmithy;
            if (best < SmithyLevel(d, star + 1)) return TechResult.NeedsSmithyLevel;
            return TechResult.Ok;
        }

        /// <summary>Whether the token in this slot is being forged.</summary>
        public static bool Forging(MatchState s, int player, int slot)
        {
            var tp = TechOf(s, player);
            return tp != null && slot >= 0 && tp.ForgeSlot == slot;
        }

        /// <summary>The percent a token of this star scales hp and damage by: starPercent[star - 1]; 100 when the list is missing or short.</summary>
        public static int StarPercent(GameDefs d, int star)
        {
            var list = d.tech == null ? null : d.tech.starPercent;
            if (list == null || star < 1 || star > list.Count) return 100;
            return list[star - 1];
        }

        /// <summary>The highest star: the length of starPercent, at least 1.</summary>
        public static int MaxStar(GameDefs d)
        {
            var list = d.tech == null ? null : d.tech.starPercent;
            return list == null || list.Count < 1 ? 1 : list.Count;
        }

        /// <summary>
        /// Fuses the token in the slot with the fuseCount - 1 other matching ones, taken from the highest slot down: those
        /// slots are emptied (their living creeps stay), and the slot goes up one star and starts forging. The caller has
        /// checked it with Check.
        /// </summary>
        internal static void Start(MatchState s, GameDefs d, int player, int slot)
        {
            var p = s.Players[player];
            var tp = s.Tech.Players[player];
            int unit = p.BoardSlots[slot], star = Board.Star(s, player, slot);
            int take = FuseCount(d) - 1;
            tp.ForgeTaken = 0;
            for (int i = p.BoardSlots.Length - 1; i >= 0 && take > 0; i--)
            {
                if (i == slot || p.BoardSlots[i] != unit || Board.Star(s, player, i) != star) continue;
                Board.Set(s, player, i, -1, 1);
                if (i < 31) tp.ForgeTaken |= 1 << i;
                take--;
            }
            Board.Set(s, player, slot, unit, star + 1);
            tp.ForgeSlot = slot;
            tp.ForgeTicks = 0;
            tp.ForgeTotal = At(d.tech.fuseTicks, star);
        }

        /// <summary>
        /// Advances each player's forge by one tick and ends those that are done. A forge with no Smithy good enough
        /// for it is undone (Undo) rather than left paused, so the slot never sits locked with nothing to show why.
        /// </summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            var players = s.Tech.Players;
            for (int player = 0; player < players.Length; player++)
            {
                var tp = players[player];
                if (tp.ForgeSlot < 0) continue;
                if (BestSmithy(s, d, player) < SmithyLevel(d, Board.Star(s, player, tp.ForgeSlot))) { Undo(s, d, player); continue; }
                tp.ForgeTicks++;
                if (tp.ForgeTicks >= tp.ForgeTotal) Cancel(s, player);
            }
        }

        /// <summary>Ends the player's forge, whether done or broken: the slot keeps whatever token it holds now.</summary>
        internal static void Cancel(MatchState s, int player)
        {
            var tp = s.Tech.Players[player];
            tp.ForgeSlot = -1;
            tp.ForgeTicks = 0;
            tp.ForgeTotal = 0;
            tp.ForgeTaken = 0;
        }

        /// <summary>
        /// Cancels the player's forge and undoes the fuse: the slot goes back down one star and each slot the fuse
        /// emptied gets its token back if it is still empty (otherwise that token stays a spare in the tray).
        /// </summary>
        internal static void Undo(MatchState s, GameDefs d, int player)
        {
            var tp = s.Tech.Players[player];
            int slot = tp.ForgeSlot;
            var p = s.Players[player];
            if (slot < 0 || slot >= p.BoardSlots.Length) { Cancel(s, player); return; }
            int unit = p.BoardSlots[slot], star = Board.Star(s, player, slot) - 1;
            int taken = tp.ForgeTaken;
            Cancel(s, player);
            if (unit < 0 || star < 1) return;
            Board.Set(s, player, slot, unit, star);
            for (int i = 0; i < p.BoardSlots.Length && i < 31; i++)
                if ((taken & (1 << i)) != 0 && p.BoardSlots[i] == -1) Board.Set(s, player, i, unit, star);
        }

        // The highest level among the player's complete Smithies that are staffed (or take no workers); 0 for none.
        static int BestSmithy(MatchState s, GameDefs d, int player)
        {
            int best = 0;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player || !b.Complete) continue;
                var def = d.buildings[b.Def];
                if (def.id != SmithyId || (def.workers > 0 && b.Workers <= 0)) continue;
                int level = TownTech.Level(s, b);
                if (level > best) best = level;
            }
            return best;
        }

        // The Smithy level a token of this star needs to be forged: fuseSmithyLevel[star - 1], at least 1.
        static int SmithyLevel(GameDefs d, int star)
        {
            int level = At(d.tech == null ? null : d.tech.fuseSmithyLevel, star - 1);
            return level < 1 ? 1 : level;
        }

        static int FuseCount(GameDefs d)
        {
            return d.tech == null || d.tech.fuseCount < 2 ? 2 : d.tech.fuseCount;
        }

        static TechPlayer TechOf(MatchState s, int player)
        {
            var players = s.Tech == null ? null : s.Tech.Players;
            if (players == null || player < 0 || player >= players.Length || player >= s.Players.Length) return null;
            return players[player];
        }

        static int At(System.Collections.Generic.List<int> list, int i)
        {
            return list == null || i < 0 || i >= list.Count ? 0 : list[i];
        }
    }
}
