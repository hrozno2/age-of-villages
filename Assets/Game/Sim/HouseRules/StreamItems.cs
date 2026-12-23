namespace AgeOfVillages.Sim
{
    /// <summary>
    /// The core game has no hero gold (the owner's pick, 23 Dec): the town pays an item's whole cost when it queues it,
    /// and a hero hands nothing over when the item reaches it. What a hero earns (kills, towers, camps, events) goes
    /// straight home: heroGoldHomePercent of it joins the town's gold. Before, a hero paid the item's price to its town,
    /// so with both at 100 the town's gold comes out about as it was.
    /// </summary>
    public static class StreamItems
    {
        /// <summary>Only for a match that plays the core game: these defs are its own copy. The item's price joins its
        /// town cost (itemPricePercent of it), and the hero's price is nothing.</summary>
        internal static void Extend(GameDefs d)
        {
            var r = d.houseRules.stream;
            if (r.priced || d.shop == null || d.shop.items == null) return; // once for these defs
            r.priced = true;
            int pct = r.itemPricePercent;
            if (r.itemReserveGold > 0) d.shop.autoReserveGold = r.itemReserveGold; // the shop leaves the town this much for its buildings
            foreach (var it in d.shop.items)
            {
                it.costGold += it.price * pct / 100;
                it.price = 0;
            }
        }

        /// <summary>Every tick: each hero's purse goes home to its town.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            int pct = d.houseRules.stream.heroGoldHomePercent;
            foreach (var h in s.Heroes)
            {
                if (h.Purse <= 0) continue;
                if (h.Owner >= 0 && h.Owner < s.Players.Length) s.Players[h.Owner].Gold += (int)((long)h.Purse * pct / 100);
                h.Purse = 0;
            }
        }
    }
}
