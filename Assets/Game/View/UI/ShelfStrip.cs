using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Loop-shop round, in the Hero Shop panel: the shelf as icons, each with the portrait of the hero it waits for, a
    /// line saying how many wait and where those heroes are, and the "Send supply wagon" button with its cost, a
    /// cooldown ring and a hover card. Built by <see cref="ShopPanel"/>, filled on its refresh.
    /// </summary>
    public sealed class ShelfStrip
    {
        readonly MatchRunner runner;
        readonly Func<bool> blocked;
        readonly VisualElement icons;
        readonly Label line, count;
        readonly PriceTag cost;
        readonly VisualElement sendCell;
        readonly Button send;
        readonly CooldownRing ring;
        readonly List<VisualElement> slots = new List<VisualElement>();
        readonly List<int> shownItem = new List<int>(), shownFor = new List<int>();

        public Button SendButton { get { return send; } }

        public ShelfStrip(VisualElement panel, MatchRunner runner, Func<bool> blocked)
        {
            this.runner = runner;
            this.blocked = blocked;
            var box = HudArt.Box("pn-well shelf-strip", panel, "shelf-strip");
            count = HudArt.Text("", "shelf-strip__title", box, "shelf-strip-count");
            icons = HudArt.Box("shelf-strip__icons", box, "shelf-strip-icons");
            line = HudArt.Text("", "shelf-strip__line", box, "shelf-strip-line");
            send = new Button(Send) { name = "shop-send-wagon", focusable = false };
            send.ClearClassList();
            send.AddToClassList("trade-button");
            send.AddToClassList("shelf-strip__send");
            ring = new CooldownRing();
            ring.AddToClassList("shelf-strip__ring");
            send.Add(ring);
            HudArt.Text("Wagon", "trade-button__text shelf-strip__send-text", send);
            cost = new PriceTag("shelf-strip__cost");
            send.Add(cost);
            // A disabled button takes no pointer events, so the hover card lives on its cell.
            sendCell = HudArt.Box("shelf-strip__cell", box);
            sendCell.pickingMode = PickingMode.Position;
            sendCell.Add(send);
            HoverCard.Attach(sendCell, Card);
        }

        void Send()
        {
            if (blocked() || runner.Match == null) return;
            runner.Enqueue(new SendSupplyWagon { Player = runner.HumanPlayer });
        }

        CardInfo Card() { return WagonCard(runner.Match, runner.HumanPlayer); }

        /// <summary>The wagon's hover card for a player (public for the layout test).</summary>
        public static CardInfo WagonCard(Match m, int player)
        {
            if (m == null || m.Defs.shopLoop == null || m.Defs.shopLoop.wagon == null) return null;
            var w = m.Defs.shopLoop.wagon;
            var c = new CardInfo { Title = "Supply wagon", Icon = "stagecoach", Wood = w.costWood, Gold = w.costGold };
            c.Effects.Add("Takes every shelved item to its hero in the field, all at once");
            c.Effects.Add("Heroes in town take theirs from the shelf by themselves");
            c.Needs.Add("Keeps to the trails; enemy heroes near its road go for it. Lost, it drops nothing and its items go back on the shelf");
            if (w.escortPercent > 0 && !AgeOfVillages.Sim.Stream.On(m.State)) c.Needs.Add("Hauler escorts ride along: it takes " + w.escortPercent + "% of the damage and the deputy shoots back");
            c.Needs.Add("Ready again " + HudArt.Seconds(w.cooldownTicks) + " s after it leaves");
            c.Blocked = Why(m.State, m.Defs, player);
            return c;
        }

        /// <summary>Why the wagon cannot go now, "" when it can.</summary>
        public static string Why(MatchState s, GameDefs d, int player)
        {
            switch (SupplyWagons.Check(s, d, player))
            {
                case WagonResult.Ok: return "";
                case WagonResult.NoShop: return "Your shop is gone";
                case WagonResult.Out: return "The wagon is on the road";
                case WagonResult.Cooldown: return "Ready in " + HudArt.Seconds(SupplyWagons.Of(s, player).Cooldown) + " s";
                case WagonResult.Nothing: return "Nothing waits for a hero in the field";
                default: return "Not enough gold";
            }
        }

        public void Fill(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            var w = d.shopLoop != null ? d.shopLoop.wagon : null;
            bool on = w != null, core = Stream.On(s);
            sendCell.EnableInClassList("hidden", !on);
            count.parent.EnableInClassList("hidden", core && sp.Shelf.Count == 0); // the core game: nothing to say about an empty shelf
            PanelKit.Set(count, core ? "Ready" : "Shelf " + sp.Shelf.Count + " / " + d.shop.shelfSlots);
            // Icons: one per shelf entry, with the hero it waits for.
            while (slots.Count < sp.Shelf.Count)
            {
                var cell = HudArt.Box("pn-slot shelf-item", icons);
                cell.pickingMode = PickingMode.Position;
                int at = slots.Count;
                HoverCard.Attach(cell, () =>
                {
                    var m = runner.Match;
                    var shop = m != null ? ShopSystem.Of(m.State, runner.HumanPlayer) : null;
                    if (shop == null || at >= shop.Shelf.Count) return null;
                    var card = GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, shop.Shelf[at]);
                    int slot = ShopSystem.For(shop, at);
                    card.Hint = slot >= 0 ? "Waiting for " + m.Defs.heroes[Teams.At(m.State, runner.HumanPlayer, slot).Def].name : Stream.On(m.State) ? "Nobody needs it now" : "A part for a bigger item";
                    return card;
                });
                slots.Add(cell); shownItem.Add(-2); shownFor.Add(-2);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                bool used = i < sp.Shelf.Count;
                slots[i].EnableInClassList("hidden", !used);
                if (!used) continue;
                int item = sp.Shelf[i], slot = ShopSystem.For(sp, i);
                if (item == shownItem[i] && slot == shownFor[i]) continue;
                shownItem[i] = item; shownFor[i] = slot;
                slots[i].Clear();
                slots[i].Add(CoreShop.Icon(d.shop.items[item], "pn-slot__image"));
                slots[i].EnableInClassList("shelf-item--part", slot < 0);
                if (slot >= 0)
                {
                    var pt = new HeroPortrait(true, "portrait--badge");
                    pt.Show(d, Teams.At(s, player, slot), true);
                    pt.Root.AddToClassList("shelf-item__who");
                    slots[i].Add(pt.Root);
                }
            }
            var cart = sp.Wagon.Cart;
            string text = !core ? cart != null ? "Wagon out with " + cart.Items.Count : sp.Shelf.Count == 0 ? "Empty" : ""
                : sp.ShelfFor.TrueForAll(slot => slot < 0) ? "Nobody needs it now"
                : cart == null ? "Waiting for a hero to come home, or for the wagon"
                : cart.Items.Count == 0 ? "The wagon is on its way back" : "The wagon is out with " + cart.Items.Count + (cart.Items.Count == 1 ? " item" : " items");
            if (line.text != text) line.text = text;
            if (!on) return;
            string why = Why(s, d, player);
            cost.Set(w.costWood, w.costGold);
            bool ok = why.Length == 0 && !blocked();
            if (send.enabledSelf != ok) send.SetEnabled(ok);
            send.EnableInClassList("shelf-strip__send--ready", ok);
            float frac = sp.Wagon.Cooldown > 0 && w.cooldownTicks > 0 ? sp.Wagon.Cooldown / (float)w.cooldownTicks : 0f;
            ring.Set(frac);
        }

        /// <summary>A ring that empties as the cooldown runs out (full: just sent).</summary>
        sealed class CooldownRing : VisualElement
        {
            float frac = -1f;

            public CooldownRing()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            public void Set(float f)
            {
                if (Mathf.Abs(f - frac) < 0.005f) return;
                frac = f;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (r.width <= 0f) return;
                var p = ctx.painter2D;
                var c = new Vector2(r.width / 2f, r.height / 2f);
                float rad = Mathf.Min(r.width, r.height) / 2f - 2f;
                p.lineWidth = 3f;
                p.strokeColor = new Color(0.16f, 0.1f, 0.06f, 0.6f);
                p.BeginPath(); p.Arc(c, rad, 0f, 360f); p.Stroke();
                p.strokeColor = frac > 0f ? HudArt.Noon : new Color(0.56f, 0.88f, 0.42f);
                p.BeginPath(); p.Arc(c, rad, -90f, -90f + 360f * (frac > 0f ? 1f - frac : 1f)); p.Stroke();
            }
        }
    }
}
