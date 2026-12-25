namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The bot's fixed build orders, as building ids, worked through one at a time. A step the bot finds no valid site
    /// for is skipped. Food and housing are topped up ahead of the order (see <see cref="BotController"/>).
    /// </summary>
    public static class BotBuildOrders
    {
        public const string Farm = "farm", House = "house";

        public static readonly string[] EconomyFirst =
        {
            "farm", "sawmill", "goldmine", "house", "sawmill", "house", "goldmine", "farm", "sheriff", "house",
            "smithy", "range", "house", "windmill", "sheriff", "watchtower", "farm", "saloon", "generator", "stable",
            "watchtower", "range", "house", "teslaworkshop", "watchtower", "stable", "watchtower", "market",
        };

        public static readonly string[] EarlyDeputies =
        {
            "farm", "sawmill", "sheriff", "house", "goldmine", "sawmill", "house", "sheriff", "farm", "goldmine",
            "smithy", "house", "range", "watchtower", "house", "windmill", "farm", "stable", "watchtower", "saloon",
            "generator", "range", "teslaworkshop", "watchtower", "stable", "watchtower", "market",
        };

        public static readonly string[] TeslaRush =
        {
            "farm", "sawmill", "goldmine", "house", "goldmine", "sawmill", "sheriff", "house", "generator",
            "teslaworkshop", "farm", "house", "teslaworkshop", "smithy", "watchtower", "house", "farm", "range",
            "windmill", "watchtower", "stable", "saloon", "watchtower", "teslaworkshop", "watchtower",
            "range", "stable", "sheriff", "range", "stable", "teslaworkshop", "market",
        };

        /// <summary>Economy-first, early-deputies and tesla-rush, in that order.</summary>
        public static readonly string[][] All = { EconomyFirst, EarlyDeputies, TeslaRush };
    }
}
