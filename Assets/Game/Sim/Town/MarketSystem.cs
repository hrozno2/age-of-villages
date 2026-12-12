namespace AgeOfVillages.Sim
{
    /// <summary>Why a marketplace trade is refused, or Ok. Checked in this order.</summary>
    public enum TradeResult : byte { Ok, BadTrade, NotMarket, NotOwned, Unfinished, Unstaffed, CoolingDown, CannotAfford }

    /// <summary>
    /// Marketplaces. A complete market staffed by all its def's workers trades once per cooldown: rules.marketLot wood
    /// or food for rules.marketSellGold gold, or rules.marketBuyGold gold for rules.marketLot wood or food. Each market
    /// has its own cooldown (Building.Cooldown), so more markets trade faster.
    /// </summary>
    public static class MarketSystem
    {
        public const string MarketId = "market";

        /// <summary>Counts every market's cooldown down by one tick.</summary>
        public static void Step(MatchState s, GameDefs d)
        {
            int market = DefIndex.Building(d, MarketId);
            if (market < 0) return;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Cooldown > 0 && b.Def == market) b.Cooldown--;
            }
        }

        /// <summary>Whether this trade would go through now. Read-only; for the command, the HUD and the bot.</summary>
        public static TradeResult Check(MatchState s, GameDefs d, int player, int marketId, Resource give, Resource get)
        {
            bool selling = get == Resource.Gold && (give == Resource.Wood || give == Resource.Food);
            bool buying = give == Resource.Gold && (get == Resource.Wood || get == Resource.Food);
            if (!selling && !buying) return TradeResult.BadTrade;
            var b = Find(s, marketId);
            if (b == null || d.buildings[b.Def].id != MarketId) return TradeResult.NotMarket;
            if (player < 0 || player >= s.Players.Length || b.Owner != player) return TradeResult.NotOwned;
            if (!b.Complete) return TradeResult.Unfinished;
            if (!Staffed(d.buildings[b.Def], b)) return TradeResult.Unstaffed;
            if (b.Cooldown > 0) return TradeResult.CoolingDown;
            var r = d.rules;
            int price = selling ? r.marketLot * 1000 : r.marketBuyGold * 1000;
            if (Stock(s.Players[player], give) < price) return TradeResult.CannotAfford;
            return TradeResult.Ok;
        }

        /// <summary>Makes the trade if <see cref="Check"/> allows it; otherwise changes nothing.</summary>
        public static void Trade(MatchState s, GameDefs d, int player, int marketId, Resource give, Resource get)
        {
            if (Check(s, d, player, marketId, give, get) != TradeResult.Ok) return;
            var r = d.rules;
            var p = s.Players[player];
            bool selling = get == Resource.Gold;
            Add(p, give, -(selling ? r.marketLot : r.marketBuyGold) * 1000);
            Add(p, get, (selling ? r.marketSellGold : r.marketLot) * 1000);
            Find(s, marketId).Cooldown = r.marketCooldownTicks;
        }

        // Fully staffed now: its workers were at work last tick and are still assigned (a SetWorkers earlier in this
        // tick may have taken them off), and it has power if it needs it.
        static bool Staffed(BuildingDef def, Building b)
        {
            return b.Workers >= def.workers && b.Assigned >= def.workers && (!def.requiresPower || b.Powered);
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        static int Stock(PlayerState p, Resource r)
        {
            switch (r)
            {
                case Resource.Food: return p.Food;
                case Resource.Wood: return p.Wood;
                case Resource.Gold: return p.Gold;
                default: return 0;
            }
        }

        static void Add(PlayerState p, Resource r, int milli)
        {
            switch (r)
            {
                case Resource.Food: p.Food += milli; break;
                case Resource.Wood: p.Wood += milli; break;
                case Resource.Gold: p.Gold += milli; break;
            }
        }
    }
}
