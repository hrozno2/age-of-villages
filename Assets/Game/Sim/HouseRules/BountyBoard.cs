namespace AgeOfVillages.Sim
{
    /// <summary>
    /// House rule, the Bounty Board. On a timer a Wanted mark lands on each side's richest living hero (its purse plus
    /// what its items cost); allied towns are one side and share one mark. While the mark is up, the town whose hero is credited with the kill gets a free upgrade
    /// step: its next hall tier, building level, research or tower upgrade costs nothing. A kill no hero had a hand in
    /// pays nobody and leaves the mark up. Heroes that are not careful go for the marked enemy when it is near.
    /// </summary>
    public static class BountyBoard
    {
        static bool On(MatchState s) { return HouseRules.On(s, HouseRule.BountyBoard); }

        /// <summary>The index of the player's marked hero, or -1.</summary>
        public static int Marked(MatchState s, int player)
        {
            var m = s.HouseRules.Marked;
            return player >= 0 && player < m.Length ? m[player] : -1;
        }

        public static bool IsMarked(MatchState s, HeroState h) { return h != null && On(s) && Marked(s, h.Owner) == h.Index; }

        /// <summary>Free upgrade steps the player has waiting.</summary>
        public static int FreeSteps(MatchState s, int player)
        {
            var f = s.HouseRules.FreeSteps;
            return player >= 0 && player < f.Length ? f[player] : 0;
        }

        /// <summary>The price the player pays for an upgrade step now: nothing while it has a free one (the work takes as long).</summary>
        public static TechPrice Price(MatchState s, int player, TechPrice price)
        {
            if (FreeSteps(s, player) > 0) { price.Wood = 0; price.Gold = 0; price.Stone = 0; }
            return price;
        }

        /// <summary>The player starts an upgrade step: the price it pays, with a free step used up if it had one.</summary>
        internal static TechPrice Spend(MatchState s, int player, TechPrice price)
        {
            if (FreeSteps(s, player) <= 0) return price;
            s.HouseRules.FreeSteps[player]--;
            s.HouseRules.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.FreeStepUsed, Player = player, Hero = -1, Gold = price.Gold });
            price.Wood = 0; price.Gold = 0; price.Stone = 0;
            return price;
        }

        /// <summary>What a hero is worth in whole gold: its purse and its items at list price.</summary>
        public static int Worth(GameDefs d, HeroState h)
        {
            int sum = h.Purse / 1000;
            if (d.shop != null && d.shop.items != null)
                for (int i = 0; i < h.Items.Count; i++) sum += d.shop.items[h.Items[i]].price;
            return sum;
        }

        internal static void Step(MatchState s, GameDefs d)
        {
            var st = s.HouseRules;
            var r = d.houseRules.bounty;
            for (int p = 0; p < st.Marked.Length; p++)
                if (st.Marked[p] >= 0 && (--st.MarkTicks[p] <= 0 || SeatSystem.IsOut(s, p))) TearDown(s, p);
            if (s.Tick < st.NextPosting) return;
            st.NextPosting = s.Tick + r.everyTicks;
            for (int p = 0; p < st.Marked.Length; p++)
            {
                bool posted = false; // an allied seat before this one: the side has its mark
                for (int q = 0; q < p; q++) posted |= !Sides.Hostile(s, p, q);
                if (posted) continue;
                int best = -1, worth = 0;
                for (int i = 0; i < s.Heroes.Length; i++)
                {
                    var h = s.Heroes[i];
                    if (Sides.Hostile(s, h.Owner, p) || HeroSystem.HeroUnit(s, h) == null) continue;
                    int w = Worth(d, h);
                    if (best < 0 || w > worth) { best = i; worth = w; }
                }
                if (best < 0) continue;
                int owner = s.Heroes[best].Owner;
                st.Marked[owner] = best;
                st.MarkTicks[owner] = r.markTicks;
                st.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Posted, Player = owner, Hero = best, Gold = worth, At = HeroSystem.HeroUnit(s, s.Heroes[best]).Pos });
            }
        }

        static void TearDown(MatchState s, int player)
        {
            var st = s.HouseRules;
            st.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.TornDown, Player = player, Hero = st.Marked[player] });
            st.Marked[player] = -1;
            st.MarkTicks[player] = 0;
        }

        internal static void HeroDown(MatchState s, GameDefs d, HeroState h, Vec2i at)
        {
            if (!IsMarked(s, h)) return;
            var t = TeamSystem.Of(s, h);
            int killer = t != null ? t.LastKiller : -1;
            if (killer < 0 || killer >= s.Heroes.Length || !Sides.Hostile(s, s.Heroes[killer].Owner, h.Owner)) return;
            var st = s.HouseRules;
            int winner = s.Heroes[killer].Owner;
            st.Marked[h.Owner] = -1;
            st.MarkTicks[h.Owner] = 0;
            st.FreeSteps[winner] = System.Math.Min(d.houseRules.bounty.maxFreeSteps, st.FreeSteps[winner] + 1);
            st.Claimed[winner]++;
            st.Add(new HouseRuleEvent { Tick = s.Tick, Kind = HouseRuleEventKind.Claimed, Player = winner, Hero = h.Index, At = at });
        }

        /// <summary>The marked hero of the other side, for this player's heroes to hunt, or -1.</summary>
        public static int Quarry(MatchState s, int player)
        {
            if (!On(s)) return -1;
            for (int p = 0; p < s.Players.Length; p++)
                if (Sides.Hostile(s, player, p) && Marked(s, p) >= 0) return Marked(s, p);
            return -1;
        }

        /// <summary>The marked hero on the player's own side (its own or an ally's), or -1.</summary>
        public static int Guarded(MatchState s, int player)
        {
            if (!On(s)) return -1;
            for (int p = 0; p < s.Players.Length; p++)
                if (!Sides.Hostile(s, player, p) && Marked(s, p) >= 0) return Marked(s, p);
            return -1;
        }
    }
}
