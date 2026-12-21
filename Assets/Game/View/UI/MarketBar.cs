using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Market round: "Buy" and "Sell" right on the resource bar, beside wood and food, once the town owns a finished
    /// Marketplace. A click trades one lot at the current price; shift-click or holding the button trades
    /// market.bulkLots lots. The price on the button is the live one (it rises with each purchase and drifts back).
    /// Without a Marketplace the buttons stay, greyed, and their hover card says to build one.
    /// </summary>
    public sealed class MarketBar : IHudPart
    {
        const long HoldMs = 450;
        static readonly Resource[] Goods = { Resource.Wood, Resource.Food };

        MatchRunner runner;
        PlacementController placement;
        readonly Button[] buy = new Button[2], sell = new Button[2];
        readonly Label[] buyText = new Label[2], sellText = new Label[2];
        readonly string[] shown = { "", "", "", "" };
        int shownLive = -1;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            for (int g = 0; g < 2; g++)
            {
                string word = Word(Goods[g]);
                foreach (var n in new[] { "bar-buy-" + word, "bar-sell-" + word, "bar-trade-" + word })
                {
                    var old = root.Q(n);
                    if (old != null) old.RemoveFromHierarchy();
                }
                var value = root.Q<Label>(word + "-value");
                VisualElement stat = value;
                while (stat != null && !stat.ClassListContains("stat")) stat = stat.parent;
                if (stat == null) continue;
                var box = HudArt.Box("bar-trade hangs-below", stat, "bar-trade-" + word);
                int k = g;
                buy[g] = Make(box, "bar-buy-" + word, true, k, out buyText[g]);
                sell[g] = Make(box, "bar-sell-" + word, false, k, out sellText[g]);
            }
            for (int i = 0; i < shown.Length; i++) shown[i] = "";
            shownLive = -1;
        }

        Button Make(VisualElement into, string name, bool buying, int good, out Label text)
        {
            var b = new Button { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("bar-trade__button");
            b.AddToClassList(buying ? "bar-trade__button--buy" : "bar-trade__button--sell");
            text = HudArt.Text("", "bar-trade__text", b);
            bool pressed = false, held = false;
            b.clicked += () =>
            {
                if (held) { held = false; return; }
                var kb = Keyboard.current;
                bool shift = kb != null && kb.shiftKey.isPressed;
                Trade(runner, placement, Goods[good], buying, shift ? Bulk(runner) : 1);
            };
            b.RegisterCallback<PointerDownEvent>(_ =>
            {
                pressed = true; held = false;
                b.schedule.Execute(() =>
                {
                    if (!pressed) return;
                    held = true;
                    Trade(runner, placement, Goods[good], buying, Bulk(runner));
                }).StartingIn(HoldMs);
            }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(_ => pressed = false, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerLeaveEvent>(_ => { pressed = false; });
            HoverCard.Attach(b, () => Card(Goods[good], buying));
            into.Add(b);
            return b;
        }

        static int Bulk(MatchRunner runner)
        {
            var d = runner.Match.Defs;
            return d.market != null && d.market.bulkLots > 0 ? d.market.bulkLots : 1;
        }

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

        CardInfo Card(Resource good, bool buying)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return null;
            var s = m.State; var d = m.Defs;
            int player = runner.HumanPlayer;
            int lot = MarketSystem.Lot(s, d);
            var c = new CardInfo { Icon = buying ? "buy" : "sell" };
            c.Title = (buying ? "Buy " : "Sell ") + lot + " " + Word(good);
            int price = buying ? MarketSystem.BuyPrice(s, d, player, good) : MarketSystem.SellPrice(s, d, player, good);
            int moved = MarketSystem.Live(s, d) ? MarketSystem.PressurePercent(s, player, good) : 0;
            if (buying) c.Effects.Add("+" + lot + " " + Word(good) + " for " + price + " gold");
            else c.Effects.Add("+" + price + " gold for " + lot + " " + Word(good));
            if (MarketSystem.Live(s, d))
            {
                var mr = d.market;
                c.Effects.Add(moved == 0 ? "At the base price"
                    : (moved > 0 ? "+" : "−") + Mathf.Abs(moved) + "% from your own trading; drifts back " + mr.driftPercentPerMinute + "% a minute");
                c.Effects.Add("Each " + (buying ? "purchase" : "sale") + " moves the price " + mr.stepPercent + "%");
                c.Hint = "Shift-click or hold: " + mr.bulkLots + " lots";
            }
            if (MarketSystem.FirstMarket(s, d, player) == null)
                c.Blocked = MarketSystem.HasMarket(s, d, player) ? "Your Marketplace is still being built" : "Build a Marketplace to trade";
            else
            {
                var market = MarketSystem.FirstMarket(s, d, player);
                var r = MarketSystem.Check(s, d, player, market.Id, buying ? Resource.Gold : good, buying ? good : Resource.Gold);
                if (r == TradeResult.CannotAfford) c.Blocked = "Not enough " + (buying ? "gold" : Word(good));
                else if (r == TradeResult.CoolingDown) c.Blocked = "Next trade in " + (market.Cooldown + 9) / 10 + " s";
                else if (r == TradeResult.Unstaffed) c.Blocked = "Needs its worker to trade";
            }
            return c;
        }

        readonly int[] shownPrice = { int.MinValue, int.MinValue };

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || buy[0] == null) return;
            var s = m.State; var d = m.Defs;
            int player = runner.HumanPlayer;
            var market = MarketSystem.FirstMarket(s, d, player);
            int live = market != null ? 1 : 0;
            for (int g = 0; g < 2; g++)
            {
                if (buy[g] == null) continue;
                int price = market != null ? MarketSystem.BuyPrice(s, d, player, Goods[g]) : int.MinValue;
                string st = "Sell";
                if (price != shownPrice[g] || shown[g * 2] == null)
                {
                    string bt = market != null ? "Buy " + price : "Buy";
                    if (bt != shown[g * 2]) { buyText[g].text = bt; shown[g * 2] = bt; }
                    shownPrice[g] = price;
                }
                if (st != shown[g * 2 + 1]) { sellText[g].text = st; shown[g * 2 + 1] = st; }
                bool canBuy = market != null && MarketSystem.Check(s, d, player, market.Id, Resource.Gold, Goods[g]) == TradeResult.Ok;
                bool canSell = market != null && MarketSystem.Check(s, d, player, market.Id, Goods[g], Resource.Gold) == TradeResult.Ok;
                buy[g].EnableInClassList("greyed", !canBuy);
                sell[g].EnableInClassList("greyed", !canSell);
            }
            if (live != shownLive)
            {
                for (int g = 0; g < 2; g++) if (buy[g] != null) buy[g].parent.EnableInClassList("bar-trade--none", market == null);
                shownLive = live;
            }
        }

        static string Word(Resource r) { return r.ToString().ToLowerInvariant(); }
    }
}
