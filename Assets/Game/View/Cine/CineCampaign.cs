using System;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The campaign's scenes, for the campaign screen to call: a leader card (a portrait painted in code in an oval
    /// brass frame, the leader's name and title, and a quote of the asked kind typed out) and a territory taken card
    /// (the territory's plate filled in the taker's ink and stamped). Lines come from campaign-text.json when present,
    /// with built-in fallbacks (<see cref="CineText"/>). Both play over whatever is on screen, are skipped with Esc,
    /// honour neither the Off setting nor the match (they are asked for), and call done when they end or are skipped.
    /// </summary>
    public static class CineCampaign
    {
        /// <summary>Quote kinds the campaign text uses.</summary>
        public static readonly string[] QuoteKinds = { "greet", "trade", "pact", "betray", "war", "win", "lose", "taunt" };

        public static bool Playing { get { return CineDirector.Current != null && CineDirector.Current.Playing; } }

        public static bool LeaderCard(string factionId, string quoteKind, int seed = 0, Action done = null)
        {
            var d = CineDirector.ForOverlay();
            return d != null && d.PlayLeader(factionId, quoteKind, seed, done);
        }

        public static bool TerritoryTaken(string territoryId, string factionId, Action done = null)
        {
            var d = CineDirector.ForOverlay();
            return d != null && d.PlayTerritory(territoryId, factionId, done);
        }

        public static void Skip() { if (CineDirector.Current != null) CineDirector.Current.Skip(); }
    }
}
