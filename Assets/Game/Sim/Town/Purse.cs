using System;

namespace AgeOfVillages.Sim
{
    /// <summary>What a price takes out of the town's stocks, in whole units, and whether the town can pay it.</summary>
    public struct Payment { public int Wood, Gold, Food; public bool Ok; }

    /// <summary>
    /// Paying for everything a player orders. In the core game, with a Marketplace standing, surplus pays by itself: wood
    /// the town lacks is paid in gold, then gold it lacks in food or wood, whichever there is more of (defs "market").
    /// </summary>
    public static class Purse
    {
        /// <summary>What this price would really take now; the plain price, not Ok, when the town cannot pay it.</summary>
        public static Payment For(MatchState s, GameDefs d, int player, long wood, long gold)
        {
            var p = s.Players[player];
            var plain = new Payment { Wood = (int)wood, Gold = (int)gold, Ok = p.Wood >= wood * 1000 && p.Gold >= gold * 1000 };
            if (plain.Ok || !Stream.On(s) || MarketSystem.FirstMarket(s, d, player) == null) return plain;
            var r = d.market;
            int better = EconSystem.MarketPercent(s, d, player); // the Marketplace's levels
            long haveWood = p.Wood / 1000, haveGold = p.Gold / 1000, food = 0;
            if (haveWood < wood)
            {
                gold += Up((wood - haveWood) * r.buyWoodGold * (100 - better), r.lot * 100L);
                wood = haveWood;
            }
            if (haveGold < gold)
            {
                long due = Up((gold - haveGold) * r.lot * 100, r.surplusGold * (100L + better)), spare = haveWood - wood, haveFood = p.Food / 1000;
                gold = haveGold;
                if (Math.Max(spare, haveFood) - due < r.surplusKeep) return plain;
                if (haveFood >= spare) food = due; else wood += due;
            }
            return new Payment { Wood = (int)wood, Gold = (int)gold, Food = (int)food, Ok = true };
        }

        public static bool CanPay(MatchState s, GameDefs d, int player, long wood, long gold) { return For(s, d, player, wood, gold).Ok; }

        /// <summary>Takes the price from the town. The caller has asked <see cref="CanPay"/>.</summary>
        internal static void Pay(MatchState s, GameDefs d, int player, int wood, int gold)
        {
            var due = For(s, d, player, wood, gold);
            var p = s.Players[player];
            p.Wood -= due.Wood * 1000; p.Gold -= due.Gold * 1000; p.Food -= due.Food * 1000;
        }

        static long Up(long amount, long by) { return (amount + by - 1) / by; }
    }
}
