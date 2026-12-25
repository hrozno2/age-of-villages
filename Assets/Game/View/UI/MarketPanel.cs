using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The trades on the info card of the human's selected marketplace: six buttons (the two for stone only where there is stone) with the exact exchange on each
    /// ("100 wood → 25 gold"), and a cooldown bar. A button is disabled while <see cref="MarketSystem.Check"/> refuses
    /// its trade, or while the match is paused or over; the reason shows under the buttons (one the market as a whole
    /// has, such as cooling down), or on the button itself when the town cannot pay. A click sends <see cref="Trade"/>.
    /// </summary>
    public sealed class MarketPanel
    {
        static readonly Resource[] Gives = { Resource.Wood, Resource.Food, Resource.Gold, Resource.Gold, Resource.Stone, Resource.Gold };
        static readonly Resource[] Gets = { Resource.Gold, Resource.Gold, Resource.Wood, Resource.Food, Resource.Gold, Resource.Stone };

        readonly MatchRunner runner;
        readonly PlacementController placement;
        readonly VisualElement root, fill;
        readonly Button[] buttons = new Button[6];
        readonly Label[] shorts = new Label[6];
        readonly PriceTag[] gives = new PriceTag[6], gets = new PriceTag[6];
        readonly Label status;
        int marketId;
        bool labelled;

        public MarketPanel(VisualElement container, MatchRunner runner, PlacementController placement)
        {
            this.runner = runner;
            this.placement = placement;
            root = container;
            root.Clear();

            var caption = new Label("Trade");
            caption.AddToClassList("caption");
            caption.AddToClassList("info-card__caption");
            root.Add(caption);
            for (int i = 0; i < buttons.Length; i++)
            {
                int trade = i;
                var b = new Button(() => Send(trade)) { name = TradeName(Gives[i], Gets[i]), focusable = false };
                b.ClearClassList();
                b.AddToClassList("trade-button");
                // What goes and what comes, as prices; the words stay for the tests.
                gives[i] = new PriceTag("trade-button__give");
                var arrow = new DrawnIcon("trade", HudArt.Brass);
                arrow.AddToClassList("trade-button__arrow");
                gets[i] = new PriceTag("trade-button__get");
                b.Add(gives[i]); b.Add(arrow); b.Add(gets[i]);
                var text = new Label { pickingMode = PickingMode.Ignore };
                text.AddToClassList("trade-button__text");
                text.AddToClassList("action-button__hidden");
                var why = new Label { pickingMode = PickingMode.Ignore };
                why.AddToClassList("trade-button__short");
                b.Add(text); b.Add(why);
                root.Add(b);
                buttons[i] = b;
                shorts[i] = why;
            }

            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("trade-cooldown");
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("trade-cooldown__fill");
            track.Add(fill);
            root.Add(track);
            status = new Label { name = "trade-status" };
            status.AddToClassList("trade-status");
            root.Add(status);
            root.AddToClassList("hidden");
        }

        /// <summary>"trade-sell-wood", "trade-buy-food" and so on: the button for that trade.</summary>
        public static string TradeName(Resource give, Resource get)
        {
            return give == Resource.Gold ? "trade-buy-" + Word(get) : "trade-sell-" + Word(give);
        }

        /// <summary>Shows the trades for this building, or hides them (null, the enemy's, or not a marketplace).</summary>
        public void Show(Match m, Building b)
        {
            var s = m.State;
            var d = m.Defs;
            bool visible = b != null && b.Owner == runner.HumanPlayer && d.buildings[b.Def].id == MarketSystem.MarketId;
            int id = visible ? b.Id : 0;
            if (id != marketId) root.EnableInClassList("hidden", !visible);
            marketId = id;
            if (!visible) return;
            if (MarketSystem.Live(s, d)) LiveLabel(s, d);
            else if (!labelled) Label(d.rules);

            bool stone = StreamStone.On(s, d);
            for (int i = 4; i < 6; i++) buttons[i].EnableInClassList("hidden", !stone);
            bool blocked = placement == null || placement.InputBlocked;
            TradeResult shared = TradeResult.Ok;
            for (int i = 0; i < (stone ? 6 : 4); i++) // a trade that is not there gives no reason
            {
                var result = MarketSystem.Check(s, d, runner.HumanPlayer, b.Id, Gives[i], Gets[i]);
                bool on = result == TradeResult.Ok && !blocked;
                if (buttons[i].enabledSelf != on) buttons[i].SetEnabled(on);
                string why = result == TradeResult.CannotAfford ? "not enough " + Word(Gives[i]) : "";
                if (shorts[i].text != why) shorts[i].text = why;
                Tags(s, d, i, result != TradeResult.CannotAfford);
                shorts[i].AddToClassList("action-button__hidden"); // the red price says it
                if (result != TradeResult.Ok && result != TradeResult.CannotAfford) shared = result;
            }

            int total = MarketSystem.Live(s, d) ? 0 : d.rules.marketCooldownTicks;
            float ready = total > 0 ? 1f - b.Cooldown / (float)total : 1f;
            fill.style.width = Length.Percent(ready * 100f);
            string text = StatusText(shared, b);
            if (status.text != text) status.text = text;
            status.EnableInClassList("hidden", text.Length == 0);
        }

        void Tags(MatchState s, GameDefs d, int i, bool canPay)
        {
            bool live = MarketSystem.Live(s, d), selling = Gets[i] == Resource.Gold;
            var good = selling ? Gives[i] : Gets[i];
            int lot = live ? MarketSystem.Lot(s, d) : d.rules.marketLot;
            int give = selling ? lot : live ? MarketSystem.BuyPrice(s, d, runner.HumanPlayer, good) : d.rules.marketBuyGold;
            int get = !selling ? lot : live ? MarketSystem.SellPrice(s, d, runner.HumanPlayer, good) : d.rules.marketSellGold;
            gives[i].SetOne(Gives[i], give, canPay);
            gets[i].SetOne(Gets[i], get, true);
        }

        // Market round: the live prices, which move with every trade.
        void LiveLabel(MatchState s, GameDefs d)
        {
            int lot = MarketSystem.Lot(s, d);
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selling = Gets[i] == Resource.Gold;
                var good = selling ? Gives[i] : Gets[i];
                int give = selling ? lot : MarketSystem.BuyPrice(s, d, runner.HumanPlayer, good);
                int get = selling ? MarketSystem.SellPrice(s, d, runner.HumanPlayer, good) : lot;
                string text = give + " " + Word(Gives[i]) + " → " + get + " " + Word(Gets[i]);
                var l = buttons[i].Q<Label>(className: "trade-button__text");
                if (l.text != text) l.text = text;
            }
            labelled = false;
        }

        void Label(RulesDef r)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                bool selling = Gets[i] == Resource.Gold;
                int give = selling ? r.marketLot : r.marketBuyGold;
                int get = selling ? r.marketSellGold : r.marketLot;
                buttons[i].Q<Label>(className: "trade-button__text").text =
                    give + " " + Word(Gives[i]) + " → " + get + " " + Word(Gets[i]);
            }
            labelled = true;
        }

        static string StatusText(TradeResult r, Building b)
        {
            switch (r)
            {
                case TradeResult.Unfinished: return "Trades once it is finished.";
                case TradeResult.Unstaffed: return "Needs its worker to trade.";
                case TradeResult.CoolingDown: return "Next trade in " + ((b.Cooldown + 9) / 10) + " s";
                default: return "";
            }
        }

        void Send(int trade)
        {
            if (marketId == 0 || runner.Match == null || placement == null || placement.InputBlocked) return;
            runner.Enqueue(new Trade { Player = runner.HumanPlayer, MarketId = marketId, Give = Gives[trade], Get = Gets[trade] });
        }

        static string Word(Resource r)
        {
            return r.ToString().ToLowerInvariant();
        }
    }
}
