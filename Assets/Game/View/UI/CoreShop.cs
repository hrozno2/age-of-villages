using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's Hero Shop. First the finished items and the boots the chosen play style sells, each with its name
    /// and who takes it; one press behind, every item as a picture with its price, on five shelves by what it is for.
    /// Beside both the picked item in full: the one button that orders it, with the hero it is for and how far the making
    /// is, then its stats, its effect, what it is made of and builds into. Its parts keep their places whatever is picked.
    /// </summary>
    public sealed class CoreShop
    {
        static readonly string[] Shelves = { "Attack", "Magic", "Defence", "Support", "Boots" };
        static readonly string[] StandIns = { "item-attack", "item-magic", "item-defence", "item-support", "item-boots" };
        static readonly Color[] Tints = { new Color(1f, 0.76f, 0.52f), new Color(0.82f, 0.72f, 1f), new Color(0.8f, 0.88f, 0.94f), new Color(0.7f, 0.92f, 0.68f), new Color(0.95f, 0.84f, 0.5f) };

        /// <summary>Which shelf an item stands on (an index into Attack, Magic, Defence, Support, Boots): the first that fits.</summary>
        public static int Shelf(ShopItemDef it)
        {
            if (it.speed > 0 && it.damage == 0) return 4;
            if (it.manaRegen > 0) return 3;
            if (it.abilityPower > 0 || it.magicPen > 0) return 1;
            if (it.damage > 0 || it.attackSpeedPercent > 0 || it.armorPen > 0 || it.lifeStealPercent > 0 || it.towerDamagePercent > 0) return 0;
            return it.hp > 0 || it.armor > 0 || it.magicResist > 0 ? 2 : 3;
        }

        /// <summary>The item's drawn picture: its own by its id, else its shelf's.</summary>
        public static string Glyph(ShopItemDef it) { return DrawnIcon.Known(it.id) ? it.id : StandIns[Shelf(it)]; }

        /// <summary>The colour of its shelf.</summary>
        public static Color Tint(ShopItemDef it) { return Tints[Shelf(it)]; }

        public static DrawnIcon Icon(ShopItemDef it, string cls)
        {
            var icon = new DrawnIcon(Glyph(it), Tint(it));
            icon.AddToClassList(cls);
            return icon;
        }

        sealed class Cell { public int Item, For = -2; public VisualElement Box; public PriceTag Price; public Label Who; }

        readonly MatchRunner runner;
        readonly System.Action<int> craft;
        readonly List<Cell> cells = new List<Cell>(), best = new List<Cell>(); // every item; the finished ones and the boots
        readonly VisualElement page, shelves, first;
        readonly Button turn, style;
        readonly Label how;
        bool all; // the second page: every item
        readonly int[] prices, takers; // now, and the team slot of who takes it
        readonly bool[] wanted;
        int picked = -1, shown = -1;
        // The open page's changing words.
        PriceTag cost;
        Label whole, who, why, making;
        VisualElement bar;
        Button make;

        public CoreShop(VisualElement into, MatchRunner runner, System.Action<int> craft)
        {
            this.runner = runner;
            this.craft = craft;
            var d = runner.Match.Defs;
            var top = HudArt.Box("core-shop__top", into);
            how = HudArt.Text("", "core-shop__how", top, "shop-how");
            turn = StreamControls.Small(top, "shop-all-items", "", () => Turn(!all));
            turn.AddToClassList("core-shop__turn");
            prices = new int[d.shop.items.Count];
            takers = new int[prices.Length];
            wanted = new bool[prices.Length];
            var row = HudArt.Box("core-shop", into);
            var list = HudArt.Box("core-shop__shelves", row, "shop-list");
            page = HudArt.Box("core-shop__page", row, "shop-page");
            first = HudArt.Box("core-shop__best", list, "shop-best");
            style = StreamControls.Small(first, "shop-pick-style", "Choose your play style", () => BuildBoardHud.SetOpen(true));
            for (int tier = 3; tier >= 2; tier--)
                for (int i = 0; i < d.shop.items.Count; i++)
                    if (tier == 3 ? d.shop.items[i].tier == 3 : d.shop.items[i].tier < 3 && Shelf(d.shop.items[i]) == 4) AddBest(d, i);
            shelves = HudArt.Box("", list, "shop-shelves");
            for (int k = 0; k < Shelves.Length; k++)
            {
                var items = new List<int>();
                for (int i = 0; i < d.shop.items.Count; i++) if (Shelf(d.shop.items[i]) == k) items.Add(i);
                if (items.Count == 0) continue;
                items.Sort((a, b) => d.shop.items[a].tier != d.shop.items[b].tier ? d.shop.items[a].tier - d.shop.items[b].tier : a - b);
                var shelf = HudArt.Box("core-shelf", shelves, "shop-shelf-" + k);
                HudArt.Text(Shelves[k], "core-shelf__name", shelf).style.color = Tints[k];
                var row1 = HudArt.Box("core-shelf__items", shelf);
                foreach (int i in items) AddCell(row1, d, i);
            }
            Turn(false);
        }

        // From the play style's best items to every item and back.
        void Turn(bool every)
        {
            all = every;
            first.EnableInClassList("hidden", all);
            shelves.EnableInClassList("hidden", !all);
            PanelKit.Set(turn.Q<Label>(), all ? "Back" : "All parts and recipes");
            if (picked >= 0) Pick(picked);
        }

        void AddBest(GameDefs d, int item)
        {
            var it = d.shop.items[item];
            var c = new Cell { Item = item };
            var b = new Button(() => Pick(item)) { name = "shop-best-" + it.id, focusable = false };
            b.ClearClassList();
            b.AddToClassList("best-item");
            b.Add(Icon(it, "best-item__icon"));
            var words = HudArt.Box("best-item__words", b);
            HudArt.Text(it.name, "best-item__name", words);
            c.Who = HudArt.Text("", "best-item__who", words);
            c.Price = new PriceTag("core-item__price");
            b.Add(c.Price);
            c.Price.Set(0, StreamItems.Total(d, item));
            c.Box = b;
            first.Add(b);
            best.Add(c);
        }

        void AddCell(VisualElement into, GameDefs d, int item)
        {
            var it = d.shop.items[item];
            var c = new Cell { Item = item };
            var b = new Button(() => Pick(item)) { name = "shop-item-" + it.id, focusable = false };
            b.ClearClassList();
            b.AddToClassList("core-item");
            b.AddToClassList("core-item--tier" + it.tier);
            b.Add(Icon(it, "core-item__icon"));
            c.Price = new PriceTag("core-item__price");
            b.Add(c.Price);
            HudArt.Text("not sold", "core-item__not", b);
            c.Price.Set(0, StreamItems.Total(d, item)); // the tag's parts are made here, while the match loads; Fill writes the price of now
            c.Box = b;
            into.Add(b);
            HoverCard.Attach(b, () => Words(it));
            cells.Add(c);
        }

        /// <summary>Opens an item's page.</summary>
        public void Pick(int item)
        {
            picked = item;
            var s = runner.Match.State;
            Fill(s, runner.Match.Defs, runner.HumanPlayer, ShopSystem.Of(s, runner.HumanPlayer));
        }

        public void Fill(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            if (sp == null || cells.Count == 0) return;
            bool chosen = !BuildBoard.On(s, d) || BuildBoard.BuildOf(s, player) >= 0;
            if (picked < 0) picked = sp.Queue.Count > 0 ? sp.Queue[0] : chosen ? best.Find(c => !BuildBoard.OffSale(s, d, player, c.Item)).Item : cells[0].Item;
            PanelKit.Set(how, BrokenUp(s, d, player) ?? (!chosen ? "Pick your play style first: it decides what the shop sells."
                : all ? "Every part and every item. Green: a hero needs it next." : "The best items of your play style. Green: a hero needs it next."));
            style.style.display = chosen ? DisplayStyle.None : DisplayStyle.Flex;
            // Each hero is asked once a refresh, not once a cell; green as HeroNeeds.WantItem has it.
            StreamItems.Prices(s, d, player, prices, takers);
            System.Array.Clear(wanted, 0, wanted.Length);
            for (int k = 0; k < s.TeamSize; k++)
            {
                int next = ShopSystem.Pending(sp, k) > 0 ? -1 : ShopSystem.NextWanted(s, d, Teams.At(s, player, k), false);
                if (next >= 0) wanted[next] = true;
            }
            foreach (var c in cells)
            {
                c.Price.Set(0, prices[c.Item]);
                c.Box.EnableInClassList("core-item--off", BuildBoard.OffSale(s, d, player, c.Item));
                c.Box.EnableInClassList("core-item--picked", c.Item == picked);
                c.Box.EnableInClassList("core-item--wanted", wanted[c.Item]);
            }
            foreach (var c in best)
            {
                bool sold = chosen && !BuildBoard.OffSale(s, d, player, c.Item);
                c.Box.EnableInClassList("hidden", !sold);
                if (!sold || all) continue;
                c.Price.Set(0, prices[c.Item]);
                c.Box.EnableInClassList("core-item--picked", c.Item == picked);
                c.Box.EnableInClassList("core-item--wanted", wanted[c.Item]);
                if (takers[c.Item] == c.For) continue;
                c.For = takers[c.Item];
                c.Who.text = HeroNeeds.For(s, d, player, c.For);
            }
            var item = d.shop.items[picked];
            if (picked != shown) Page(d, item);
            shown = picked;
            int total = StreamItems.Total(d, picked);
            cost.Set(0, prices[picked]);
            Line(whole, prices[picked] != total ? total + " with all its parts" : "");
            PanelKit.Set(who, HeroNeeds.WhoGets(s, d, player, picked));
            Line(why, ShopPanel.Reason(ShopSystem.CheckCraft(s, d, player, picked), s, d, player, item));
            Making(s, d, player, sp);
            if (make.enabledSelf != (why.text.Length == 0)) make.SetEnabled(why.text.Length == 0);
        }

        // How far the picked item is: "Making it: 40 seconds" with its bar, or how many are made before it.
        void Making(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            int at = sp.Queue.IndexOf(picked), need = System.Math.Max(1, d.shop.items[picked].ticks) * 100, speed = ShopSystem.SpeedPercent(d, ShopSystem.BuildingOf(s, player).Workers);
            string text = sp.Shelf.Contains(picked) ? "One is ready and waits for its hero." : "";
            if (at == 0) text = speed <= 0 ? "Making it: nobody works here" : sp.Progress >= need ? "Done: it waits for room" : "Making it: " + HudArt.Seconds((need - sp.Progress) / speed) + " seconds";
            else if (at > 0) text = "Waiting: " + (at == 1 ? "one item is" : at + " items are") + " made before it";
            PanelKit.Set(making, text);
            bar.parent.style.visibility = at == 0 ? Visibility.Visible : Visibility.Hidden;
            if (at == 0) bar.style.width = Length.Percent(Mathf.Min(100f, 100f * sp.Progress / need));
        }

        // An item no hero needed any more, for a while after the shop broke it up; null without one.
        const int BrokenUpTicks = 300;
        static string BrokenUp(MatchState s, GameDefs d, int player)
        {
            for (int i = s.Shop.Events.Count - 1; i >= 0 && s.Shop.Events[i].Tick > s.Tick - BrokenUpTicks; i--)
            {
                var e = s.Shop.Events[i];
                if (e.Player == player && e.Kind == ShopEventKind.Scrapped) return "Broken up, no hero needed it: " + d.shop.items[e.Item].name + ". " + e.Gold + " gold came back.";
            }
            return null;
        }

        static void Line(Label l, string text)
        {
            PanelKit.Set(l, text);
            l.EnableInClassList("hidden", text.Length == 0);
        }

        // The picked item's page, made once a pick; Fill writes what changes on it.
        void Page(GameDefs d, ShopItemDef item)
        {
            page.Clear();
            var head = HudArt.Box("shop-page__head", page);
            head.Add(Icon(item, "shop-page__icon"));
            var words = HudArt.Box("shop-page__words", head);
            HudArt.Text(item.name, "shop-page__name", words, "shop-page-name");
            HudArt.Text(item.job, "shop-page__job", words, "shop-page-job");
            cost = new PriceTag();
            words.Add(cost);
            whole = HudArt.Text("", "shop-page__who", words);
            var order = HudArt.Box("shop-page__order", page);
            make = new Button(() => craft(picked)) { name = "shop-make", focusable = false, text = "Make" };
            make.ClearClassList();
            make.AddToClassList("shop-page__make");
            order.Add(make);
            who = HudArt.Text("", "shop-page__for", order, "shop-page-who");
            var state = HudArt.Box("shop-page__state", page);
            why = HudArt.Text("", "shop-page__why", state, "shop-page-why");
            making = HudArt.Text("", "shop-page__making", state, "shop-page-making");
            bar = HudArt.Box("pn-bar__fill", HudArt.Box("pn-bar", state));
            HudArt.Text(string.Join("\n", ShopPanel.EffectLines(item)), "shop-page__stats", page, "shop-page-stats");
            if (item.parts != null && item.parts.Count > 0)
            {
                HudArt.Text("Made from", "shop-page__caption", page);
                Tree(HudArt.Box("shop-tree-row", page, "shop-page-parts"), d, item);
            }
            var into = d.shop.items.FindAll(x => x.parts != null && x.parts.Contains(item.id));
            if (into.Count == 0) return;
            HudArt.Text("Builds into", "shop-page__caption", page);
            var row = HudArt.Box("shop-tree-row", page, "shop-page-into");
            foreach (var x in into) Step(row, d, x);
        }

        // The item's parts side by side, each with its own parts under it.
        void Tree(VisualElement row, GameDefs d, ShopItemDef item)
        {
            foreach (var id in item.parts)
            {
                int k = ShopSystem.ItemIndex(d, id);
                if (k < 0) continue;
                var branch = HudArt.Box("shop-branch", row);
                Step(branch, d, d.shop.items[k]);
                if (d.shop.items[k].parts != null && d.shop.items[k].parts.Count > 0) Tree(HudArt.Box("shop-tree-row shop-tree-row--under", branch), d, d.shop.items[k]);
            }
        }

        void Step(VisualElement into, GameDefs d, ShopItemDef it)
        {
            int k = d.shop.items.IndexOf(it);
            var b = new Button(() => Pick(k)) { name = "shop-step-" + it.id, focusable = false };
            b.ClearClassList();
            b.AddToClassList("shop-tree-step");
            b.Add(Icon(it, "shop-tree-step__icon"));
            into.Add(b);
            HoverCard.Attach(b, () => Words(it));
        }

        // An item under the pointer: its name with its job, then what it gives.
        static CardInfo Words(ShopItemDef it)
        {
            var c = PanelKit.Words(it.Label, Glyph(it), ShopPanel.EffectLines(it).ToArray());
            c.Wiki = "item:" + it.id;
            return c;
        }
    }
}
