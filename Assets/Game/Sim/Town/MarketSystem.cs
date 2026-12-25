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
            if (Live(s, d))
            {
                int drift = d.market.driftPercentPerMinute * 100 / 600;
                foreach (var p in s.Players) { p.MarketWood = Toward0(p.MarketWood, drift); p.MarketFood = Toward0(p.MarketFood, drift); p.MarketStone = Toward0(p.MarketStone, drift); }
            }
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
            bool selling = get == Resource.Gold && Good(s, d, give), buying = give == Resource.Gold && Good(s, d, get);
            if (!selling && !buying) return TradeResult.BadTrade;
            var b = Find(s, marketId);
            if (b == null || d.buildings[b.Def].id != MarketId) return TradeResult.NotMarket;
            if (player < 0 || player >= s.Players.Length || b.Owner != player) return TradeResult.NotOwned;
            if (!b.Complete) return TradeResult.Unfinished;
            if (Live(s, d))
            {
                if (b.Hp <= 0) return TradeResult.NotMarket;
                if (d.market.needsWorker && !Staffed(d.buildings[b.Def], b)) return TradeResult.Unstaffed;
                long cost = selling ? d.market.lot * 1000L : BuyPrice(s, d, player, get) * 1000L;
                return Stock(s.Players[player], give) < cost ? TradeResult.CannotAfford : TradeResult.Ok;
            }
            if (!Staffed(d.buildings[b.Def], b)) return TradeResult.Unstaffed;
            if (b.Cooldown > 0) return TradeResult.CoolingDown;
            var r = d.rules;
            int price = selling ? r.marketLot * 1000 : r.marketBuyGold * 1000;
            if (Stock(s.Players[player], give) < price) return TradeResult.CannotAfford;
            return TradeResult.Ok;
        }

        // Wood and food; in the core game stone too.
        static bool Good(MatchState s, GameDefs d, Resource r) { return r == Resource.Wood || r == Resource.Food || (r == Resource.Stone && StreamStone.On(s, d) && Live(s, d)); }

        /// <summary>Makes the trade if <see cref="Check"/> allows it; otherwise changes nothing.</summary>
        public static void Trade(MatchState s, GameDefs d, int player, int marketId, Resource give, Resource get)
        {
            if (Check(s, d, player, marketId, give, get) != TradeResult.Ok) return;
            var p = s.Players[player];
            bool selling = get == Resource.Gold;
            if (Live(s, d))
            {
                var mr = d.market;
                Resource good = selling ? give : get;
                if (selling) { Add(p, give, -mr.lot * 1000); Add(p, Resource.Gold, SellPrice(s, d, player, give) * 1000); }
                else { Add(p, Resource.Gold, -BuyPrice(s, d, player, get) * 1000); Add(p, get, mr.lot * 1000); }
                int now = Pressure(p, good) + (selling ? -mr.stepPercent : mr.stepPercent) * 100;
                SetPressure(p, good, System.Math.Max(-mr.maxSellDropPercent * 100, System.Math.Min(mr.maxPercent * 100, now)));
                return;
            }
            var r = d.rules;
            Add(p, give, -(selling ? r.marketLot : r.marketBuyGold) * 1000);
            Add(p, get, (selling ? r.marketSellGold : r.marketLot) * 1000);
            Find(s, marketId).Cooldown = r.marketCooldownTicks;
        }

        // ---------------- Market round: the live market (Badlands) ----------------

        /// <summary>Whether this match trades by the live rules (defs "market"): no cooldown, a lot at the current price,
        /// each purchase raises the town's price a step, each sale lowers it, and both drift back over time.</summary>
        public static bool Live(MatchState s, GameDefs d)
        {
            return d.market != null && d.market.lot > 0 && s.Map != null && (!d.market.badlandsOnly || s.Map.Layout == MapLayout.Badlands);
        }

        /// <summary>Wood or food in one trade.</summary>
        public static int Lot(MatchState s, GameDefs d) { return Live(s, d) ? d.market.lot : d.rules.marketLot; }

        /// <summary>Gold one lot of wood or food costs this player now.</summary>
        public static int BuyPrice(MatchState s, GameDefs d, int player, Resource good)
        {
            if (!Live(s, d)) return d.rules.marketBuyGold;
            int basePrice = good == Resource.Food ? d.market.buyFoodGold : good == Resource.Stone ? d.market.buyStoneGold : d.market.buyWoodGold;
            int price = Scale(basePrice, Pressure(s.Players[player], good));
            int better = EconSystem.MarketPercent(s, d, player); // economy catch-up round: market levels
            return better > 0 ? System.Math.Max(1, price * (100 - better) / 100) : price;
        }

        /// <summary>Gold one lot of wood or food fetches for this player now.</summary>
        public static int SellPrice(MatchState s, GameDefs d, int player, Resource good)
        {
            if (!Live(s, d)) return d.rules.marketSellGold;
            int basePrice = good == Resource.Food ? d.market.sellFoodGold : good == Resource.Stone ? d.market.sellStoneGold : d.market.sellWoodGold;
            int price = System.Math.Max(1, Scale(basePrice, Pressure(s.Players[player], good)));
            int better = EconSystem.MarketPercent(s, d, player); // economy catch-up round: market levels
            return better > 0 ? price * (100 + better) / 100 : price;
        }

        /// <summary>The price change from this town's own trading, in whole percent (+12: 12% dearer than the base).</summary>
        public static int PressurePercent(MatchState s, int player, Resource good)
        {
            return Pressure(s.Players[player], good) / 100;
        }

        /// <summary>The player's first standing, finished marketplace, or null.</summary>
        public static Building FirstMarket(MatchState s, GameDefs d, int player)
        {
            int market = DefIndex.Building(d, MarketId);
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Def == market && b.Owner == player && b.Complete && b.Hp > 0) return b;
            }
            return null;
        }

        /// <summary>Whether the player has a marketplace at all (finished or not).</summary>
        public static bool HasMarket(MatchState s, GameDefs d, int player)
        {
            int market = DefIndex.Building(d, MarketId);
            for (int i = 0; i < s.Buildings.Count; i++) { var b = s.Buildings[i]; if (b.Def == market && b.Owner == player && b.Hp > 0) return true; }
            return false;
        }

        /// <summary>The bot's market (live rules only): with more than botBuyAboveGold banked, it buys a lot of whichever
        /// of wood and food is under botBuyBelowStock (the lower first), while the price stays under botMaxPercent above base
        /// and the purchase leaves botKeepGold. At most one trade per call. Commands only.</summary>
        public static void BotThink(MatchState s, GameDefs d, int player, System.Collections.Generic.List<Command> output)
        {
            if (!Live(s, d)) return;
            var mr = d.market;
            var p = s.Players[player];
            if (p.Gold < mr.botBuyAboveGold * 1000L) return;
            var b = FirstMarket(s, d, player);
            if (b == null) return;
            Resource want = Resource.None;
            if (p.Wood < mr.botBuyBelowStock * 1000L && (p.Food >= mr.botBuyBelowStock * 1000L || p.Wood <= p.Food)) want = Resource.Wood;
            else if (p.Food < mr.botBuyBelowStock * 1000L) want = Resource.Food;
            if (StreamStone.On(s, d) && p.Stone < mr.botBuyBelowStock * 1000L && (want == Resource.None || p.Stone < Stock(p, want))) want = Resource.Stone;
            if (want == Resource.None || PressurePercent(s, player, want) >= mr.botMaxPercent) return;
            if (p.Gold - BuyPrice(s, d, player, want) * 1000L < mr.botKeepGold * 1000L) return;
            if (Check(s, d, player, b.Id, Resource.Gold, want) != TradeResult.Ok) return;
            output.Add(new Trade { Player = player, MarketId = b.Id, Give = Resource.Gold, Get = want });
        }

        static int Scale(int basePrice, int pressure)
        {
            return (int)(((long)basePrice * (10000 + pressure) + 5000) / 10000);
        }

        static int Toward0(int v, int step)
        {
            if (step <= 0) return v;
            return v > 0 ? System.Math.Max(0, v - step) : System.Math.Min(0, v + step);
        }

        static int Pressure(PlayerState p, Resource r) { return r == Resource.Food ? p.MarketFood : r == Resource.Wood ? p.MarketWood : r == Resource.Stone ? p.MarketStone : 0; }

        static void SetPressure(PlayerState p, Resource r, int v)
        {
            if (r == Resource.Food) p.MarketFood = v; else if (r == Resource.Wood) p.MarketWood = v; else if (r == Resource.Stone) p.MarketStone = v;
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
                case Resource.Stone: return p.Stone;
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
                case Resource.Stone: p.Stone += milli; break;
            }
        }
    }

    /// <summary>The "market" block of defs.json (market round). Missing or lot 0: the old cooldown market everywhere.</summary>
    [System.Serializable]
    public class MarketRules
    {
        /// <summary>Only Badlands trades by these rules; the old layouts keep rules.market*.</summary>
        public bool badlandsOnly = true;
        /// <summary>Wood or food per trade; the HUD's bulk click (shift or hold) makes bulkLots trades.</summary>
        public int lot, bulkLots;
        /// <summary>Base gold per lot, before this town's own trading moves the price.</summary>
        public int buyWoodGold, buyFoodGold, buyStoneGold, sellWoodGold, sellFoodGold, sellStoneGold;
        /// <summary>Each purchase makes the next stepPercent dearer (a sale that much cheaper), up to maxPercent dearer
        /// or maxSellDropPercent cheaper; the change drifts back by driftPercentPerMinute.</summary>
        public int stepPercent, maxPercent, maxSellDropPercent, driftPercentPerMinute;
        /// <summary>Whether the market must be staffed to trade.</summary>
        public bool needsWorker;
        /// <summary>Bot: buys with more than botBuyAboveGold banked, for a stock under botBuyBelowStock, while the price is
        /// under botMaxPercent above base, keeping botKeepGold.</summary>
        public int botBuyAboveGold, botBuyBelowStock, botMaxPercent, botKeepGold;
    }

    /// <summary>The "hud" block of defs.json: numbers the HUD reads (warnings, chat pacing, the comparison hints).</summary>
    [System.Serializable]
    public class HudRules
    {
        /// <summary>Gold over idleGold for idleSeconds while wood or food is the limit: the bar warns.</summary>
        public int idleGold, idleSeconds;
        /// <summary>Wood or food under this counts as short (for the idle-gold warning).</summary>
        public int shortWood, shortFood;
        /// <summary>A blocked purchase stays named on the bar this long.</summary>
        public int blockedSeconds;
        /// <summary>At most one chat line per side per chatGapSeconds in the feed (deaths, kills, towers always show).</summary>
        public int chatGapSeconds;
        /// <summary>The hint shows when your heroes trail by this many levels on average, or this many items in all.</summary>
        public int hintLevelsBehind, hintItemsBehind;
        /// <summary>The building the level hint suggests (a def id) and what it says it does.</summary>
        public string levelHelpBuilding, levelHelpText;
        /// <summary>A met hero need flashes on its card this long.</summary>
        public int metFlashSeconds;
        /// <summary>Glue round (PlayHints): a moment's hint line shows this long, then the line stays quiet playHintGapSeconds;
        /// an enemy call is news for enemyCallHintSeconds; the Thunderbird hint comes bossHintSoonSeconds before it rises;
        /// the once-a-match call reminder from callReminderMinute when the side has callReminderDeathsBehind more hero
        /// deaths (or the enemy took the Thunderbird); the off-focus hint from focusHintMinute. Each kind's cooldown.</summary>
        public int playHintShowSeconds, playHintGapSeconds, enemyCallHintSeconds, enemyCallHintCooldownSeconds, bossHintSoonSeconds,
            bossHintCooldownSeconds, callReminderMinute, callReminderDeathsBehind, focusHintMinute, focusHintCooldownSeconds;
        /// <summary>Loss-feedback round (HeroPrompt, Badlands): an empty wave marched and no soldier building stands
        /// promptNoSoldiersSeconds into the match (its fix builds promptSoldierBuilding); a hero has waited on a building
        /// promptAskSeconds; no hero item by minute promptNoItemsMinute while the enemy's have some. A dismissed prompt
        /// comes back after promptAgainSeconds.</summary>
        public int promptNoSoldiersSeconds, promptAskSeconds, promptNoItemsMinute, promptAgainSeconds;
        public string promptSoldierBuilding;
    }
}
