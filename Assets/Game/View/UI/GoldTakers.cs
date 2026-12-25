using System.Collections.Generic;
using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>The core game: what pays with the town's gold by itself, for the words at the gold (<see cref="ResourceTicker"/>).</summary>
    public sealed class GoldTakers
    {
        int shopSeen, ruleSeen, guns;
        bool hallWaited;

        /// <summary>The last thing paid by itself, e.g. "Boots for your Prospector, 75"; null before the first.</summary>
        public string Last { get; private set; }

        /// <summary>What takes gold by itself now, a line each, the largest sum first.</summary>
        public static List<string> Now(MatchState s, GameDefs d, int me)
        {
            var found = new List<(int Gold, string Line)>();
            if (!Stream.On(s)) return new List<string>();
            var sp = ShopSystem.Of(s, me);
            if (TownTech.HallWaits(s, me))
            {
                int price = HallPrice(s, d, me);
                found.Add((price, "Town Hall level " + (TownTech.HallTier(s, me) + 1) + ": " + price + ", as soon as you have it"));
            }
            else if (sp != null && sp.Auto && ShopSystem.BuildingOf(s, me) != null)
            {
                int item = ShopSystem.AutoNext(s, d, me, out _, out bool saving), price = item < 0 ? 0 : StreamItems.Price(s, d, me, item, out _);
                found.Add((price, item < 0 ? "Hero Shop: gear for your heroes, piece by piece"
                    : "Hero Shop: " + d.shop.items[item].Label + ", " + price + (saving ? ", once you have " + (price + d.shop.autoReserveGold) : "")));
            }
            var herd = Herd(s, d, me);
            if (herd != null) found.Add((herd.stampedeGold, herd.name + ": " + herd.stampedeGold + " every " + CardInfo.Time(herd.stampedeTicks)));
            var due = StreamHags.Good(s, d, me);
            if (due != null && due.goldBack > 0) found.Add((due.goldBack, due.name + ": " + due.goldBack + ", once"));
            found.Sort((a, b) => b.Gold.CompareTo(a.Gold));
            return found.ConvertAll(f => f.Line);
        }

        static BoardOption Herd(MatchState s, GameDefs d, int me) { return BuildBoard.First(s, d, me, o => o.stampedeTicks > 0 && o.stampedeGold > 0); }

        static int HallPrice(MatchState s, GameDefs d, int me) { return BountyBoard.Price(s, me, TownTech.TierPrice(d, TownTech.HallTier(s, me) + 1)).Gold; }

        /// <summary>Every tick shown: notes what was paid by itself since the last one. fell: how much the gold fell.</summary>
        public void Look(MatchState s, GameDefs d, int me, int fell, bool fresh)
        {
            if (!Stream.On(s)) return;
            if (fresh) { Last = null; shopSeen = s.Shop.Total; ruleSeen = s.HouseRules.Total; }
            for (shopSeen = System.Math.Max(shopSeen, s.Shop.Dropped); shopSeen < s.Shop.Total; shopSeen++)
            {
                var e = s.Shop.Events[shopSeen - s.Shop.Dropped];
                if (e.Player != me || e.Kind != ShopEventKind.Queued || !e.Auto) continue;
                var sp = ShopSystem.Of(s, me);
                int at = sp.Queue.LastIndexOf(e.Item), slot = at < 0 ? -1 : sp.QueueFor[at];
                if (slot >= 0) Last = d.shop.items[e.Item].Label + " for your " + HeroNeeds.Name(s, d, me, slot) + ", " + StreamItems.LeftFor(d, Teams.At(s, me, slot), e.Item);
            }
            for (ruleSeen = System.Math.Max(ruleSeen, s.HouseRules.Dropped); ruleSeen < s.HouseRules.Total; ruleSeen++)
            {
                var e = s.HouseRules.Events[ruleSeen - s.HouseRules.Dropped];
                if (e.Player != me || e.Kind != HouseRuleEventKind.BargainDue) continue;
                var paid = d.houseRules.stream.deep.covens.bargains[e.Gold];
                if (paid.goldBack > 0) Last = paid.name + ", " + paid.goldBack;
            }
            var herd = Herd(s, d, me);
            int wait = herd == null ? 0 : s.HouseRules.BoardStampede[me];
            if (herd != null && wait < guns && fell >= herd.stampedeGold / 2) Last = herd.name + ", " + herd.stampedeGold;
            guns = wait;
            bool waits = TownTech.HallWaits(s, me);
            if (hallWaited && !waits && fell >= HallPrice(s, d, me) / 2) Last = "Town Hall level " + (TownTech.HallTier(s, me) + 1) + ", " + HallPrice(s, d, me);
            hallWaited = waits;
        }
    }
}
