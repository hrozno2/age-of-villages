using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>Trades at the player's first finished Marketplace, for the buttons that offer one ("Buy wood" in the message
    /// list and the next step). The Marketplace's own trades are <see cref="MarketPanel"/>, on its card and the town board.</summary>
    public static class MarketTrades
    {
        /// <summary>Sends lots trades; false when there is no Marketplace or the first cannot go through.</summary>
        public static bool Trade(MatchRunner runner, PlacementController placement, Resource good, bool buying, int lots)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return false;
            var s = runner.Match.State; var d = runner.Match.Defs;
            int player = runner.HumanPlayer;
            var market = MarketSystem.FirstMarket(s, d, player);
            if (market == null) return false;
            var give = buying ? Resource.Gold : good;
            var get = buying ? good : Resource.Gold;
            if (MarketSystem.Check(s, d, player, market.Id, give, get) != TradeResult.Ok) return false;
            for (int i = 0; i < lots; i++) runner.Enqueue(new Sim.Trade { Player = player, MarketId = market.Id, Give = give, Get = get });
            return true;
        }
    }
}
