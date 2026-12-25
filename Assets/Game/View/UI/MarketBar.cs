using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>A trade by hand, for the next-step line's button. Surplus pays by itself now (see <see cref="Purse"/>).</summary>
    public static class MarketBar
    {
        /// <summary>Sends lots trades at the player's first finished Marketplace; false when there is none or the
        /// first cannot go through.</summary>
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
