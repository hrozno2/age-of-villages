using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>Hag Covens: every word the player reads about the Bargain, built from the rules' numbers (defs.json bargains).</summary>
    public static class BargainsText
    {
        static string Tiles(int n) { return n == 1 ? "1 tile" : n + " tiles"; }
        static string Clock(int ticks) { return HudArt.Clock(HudArt.Seconds(ticks)); }

        public static string Reason(GameDefs d, BargainResult r)
        {
            switch (r)
            {
                case BargainResult.Ok: return "";
                case BargainResult.NoLedger: return "Needs a " + d.bargains.ledger.name;
                case BargainResult.NotOffered: return "That page has turned";
                case BargainResult.AllSigned: return "All " + d.bargains.maxBargains + " Bargains are signed";
                case BargainResult.NeedsHero: return "Pick the hero who signs";
                case BargainResult.Cooling: return "Not ready yet";
                case BargainResult.OutOfMap: return "Off the edge of the map";
                case BargainResult.NoWater: return "Pick a ford or a pond, or ground within " + Tiles(d.bargains.blackWaterLedgerTiles) + " of your " + d.bargains.ledger.name;
                case BargainResult.TooFar: return "Too far: within " + Tiles(d.bargains.blackWaterReachTiles) + " of one of your own";
                case BargainResult.NoTarget: return "No enemy hero under " + d.bargains.calledInHpPercent + "% health is out of its town";
                case BargainResult.CannotAfford: return "Not enough gold";
                default: return "Only the covens can do this";
            }
        }

        public static string WaterNote(GameDefs d)
        {
            var r = d.bargains;
            return "Turn it black: enemies at " + r.blackWaterSpeedPercent + "% speed, and towers cannot see your own in it, for " + CardInfo.Time(r.blackWaterTicks);
        }

        /// <summary>"A Little Blood (Outlaw)": a signed Bargain, with its hero when it bound one.</summary>
        public static string SignedName(MatchState s, GameDefs d, SignedBargain g)
        {
            string name = d.bargains.list[g.Bargain].name;
            var h = g.Hero >= 0 ? Teams.At(s, g.Owner, g.Hero) : null;
            return h == null ? name : name + " (" + HudArt.ShortName(MatchEvents.HeroName(d, h.Def)) + ")";
        }

        /// <summary>The panel's card: how the book works, then each signed Bargain with what it gives and takes.</summary>
        public static CardInfo BookCard(MatchState s, GameDefs d, int player)
        {
            var r = d.bargains;
            var c = new CardInfo { Title = r.name };
            if (Bargains.Plays(s, player))
            {
                c.Effects.Add("While a " + r.ledger.name + " stands, its book lies open at " + r.offers + " Bargains: sign one, up to " + r.maxBargains + " a match");
                c.Effects.Add("Gift and price both hold for the whole match. Nothing undoes them");
                c.Effects.Add("The book closes for " + CardInfo.Time(r.signWaitTicks) + " after a signing; an unsigned page turns after " + CardInfo.Time(r.pageTicks));
            }
            foreach (var g in s.Bargains.Signed)
            {
                var b = r.list[g.Bargain];
                c.Effects.Add((g.Owner == player ? "Yours: " : "Theirs: ") + SignedName(s, d, g) + ". " + b.boon + " " + b.price);
            }
            return c;
        }

        public static CardInfo ReadCard(MatchState s, GameDefs d, int player)
        {
            var c = new CardInfo { Title = "Read the book", CostNote = "Free" };
            for (int k = 0; k < d.bargains.offers; k++)
            {
                int i = Bargains.Offered(s, d, player, k);
                if (i >= 0) c.Effects.Add(d.bargains.list[i].name + ": " + d.bargains.list[i].boon + " " + d.bargains.list[i].price);
            }
            c.Blocked = ReadBlocked(s, d, player);
            return c;
        }

        /// <summary>Why the book cannot be read now; "" when a page lies open.</summary>
        public static string ReadBlocked(MatchState s, GameDefs d, int player)
        {
            if (Bargains.SignedCount(s, player) >= d.bargains.maxBargains) return Reason(d, BargainResult.AllSigned);
            if (Bargains.Ledger(s, d, player) == null) return Reason(d, BargainResult.NoLedger);
            int left = Bargains.SignTicksLeft(s, player);
            if (left > 0) return "The book opens again in " + Clock(left);
            return Bargains.Offered(s, d, player, 0) < 0 ? "The book is being opened" : "";
        }

        public static CardInfo WaterCard(MatchState s, GameDefs d, int player)
        {
            var r = d.bargains;
            var c = new CardInfo { Title = r.blackWaterName, Gold = r.blackWaterCostGold, Ticks = r.blackWaterCooldownTicks };
            c.Effects.Add("Turns a ford or a pond, or the ground by your " + r.ledger.name + ", into bog for " + CardInfo.Time(r.blackWaterTicks));
            c.Effects.Add("Enemies cross it at " + r.blackWaterSpeedPercent + "% speed");
            c.Effects.Add("Towers cannot see your heroes and fighters in it");
            int left = Bargains.WaterTicksLeft(s, player);
            if (left > 0) c.Blocked = "Ready in " + Clock(left);
            else if (s.Players[player].Gold < r.blackWaterCostGold * 1000) c.Blocked = "Not enough gold";
            c.Hint = "Click, then pick the water";
            return c;
        }

        public static CardInfo CallCard(MatchState s, GameDefs d, int player)
        {
            var r = d.bargains;
            var c = new CardInfo { Title = r.calledInName, Gold = r.calledInCostGold, Ticks = r.calledInCooldownTicks };
            c.Effects.Add("Drags the richest enemy hero under " + r.calledInHpPercent + "% health to your town hall's doorstep");
            c.Effects.Add("A hero inside its own town is out of reach");
            int left = Bargains.CallTicksLeft(s, player);
            if (left > 0) c.Blocked = "Ready in " + Clock(left);
            else c.Blocked = Reason(d, Bargains.CheckCall(s, d, player));
            var h = Bargains.Plays(s, player) ? Bargains.Debtor(s, d, player) : null;
            if (h != null && c.Blocked.Length == 0) c.Hint = "Now: " + HudArt.ShortName(MatchEvents.HeroName(d, h.Def)) + (Stream.On(s) ? "" : ", carrying " + h.Purse / 1000 + " gold"); // the core game: heroes carry none
            return c;
        }

        /// <summary>Adds the Ledger House's lines to its building card.</summary>
        public static void AddTo(CardInfo c, GameDefs d, BuildingDef bd)
        {
            var r = d.bargains;
            if (r == null || r.ledger == null || bd.id != r.ledger.id) return;
            c.Effects.Add("Opens the covens' book: " + r.offers + " Bargains at a time, up to " + r.maxBargains + " signed a match");
            c.Effects.Add("Each is a gift and a price, and both hold for the whole match");
            c.Effects.Add("One to a town. Signed Bargains outlast it");
        }

        /// <summary>The figure a unit is drawn as: the covens' beast is a great bear, whatever its rules are built on.</summary>
        public static string Figure(MatchState s, Unit u, string id) { return Bargains.IsBeast(s, u) ? "grizzly" : id; }
    }
}
