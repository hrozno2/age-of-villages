using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's page of the Hero Shop: every item as a picture with its price, on five shelves by what it is for,
    /// and beside them the picked item in full: its stats, its effect, what it is made of and builds into, and the one button
    /// that orders it, with the hero it is for beside it. What the build board keeps off sale is dim, with the reason on its page.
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

        public static DrawnIcon Icon(ShopItemDef it, string cls)
        {
            var icon = new DrawnIcon(Glyph(it), Tints[Shelf(it)]);
            icon.AddToClassList(cls);
            return icon;
        }

        sealed class Cell { public int Item; public VisualElement Box; public PriceTag Price; }

        readonly MatchRunner runner;
        readonly System.Action<int> craft;
        readonly List<Cell> cells = new List<Cell>();
        readonly VisualElement page;
        readonly Label how;
        readonly int[] prices;
        readonly bool[] wanted;
        int picked = -1, shown = -1, shownBuild = -1;
        // The open page's changing words.
        PriceTag cost;
        Label whole, who, why;
        Button make;

        public CoreShop(VisualElement into, MatchRunner runner, System.Action<int> craft)
        {
            this.runner = runner;
            this.craft = craft;
            var d = runner.Match.Defs;
            how = HudArt.Text("", "core-shop__how", into);
            prices = new int[d.shop.items.Count];
            wanted = new bool[prices.Length];
            var row = HudArt.Box("core-shop", into);
            var list = HudArt.Box("core-shop__shelves", row);
            page = HudArt.Box("core-shop__page", row, "shop-page");
            for (int k = 0; k < Shelves.Length; k++)
            {
                var items = new List<int>();
                for (int i = 0; i < d.shop.items.Count; i++) if (Shelf(d.shop.items[i]) == k) items.Add(i);
                if (items.Count == 0) continue;
                items.Sort((a, b) => d.shop.items[a].tier != d.shop.items[b].tier ? d.shop.items[a].tier - d.shop.items[b].tier : a - b);
                var shelf = HudArt.Box("core-shelf", list, "shop-shelf-" + k);
                HudArt.Text(Shelves[k], "core-shelf__name", shelf).style.color = Tints[k];
                var row1 = HudArt.Box("core-shelf__items", shelf);
                foreach (int i in items) AddCell(row1, d, i);
            }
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
            if (picked < 0) picked = sp.Queue.Count > 0 ? sp.Queue[0] : cells[0].Item;
            PanelKit.Set(how, "Click an item to read it or have it made. Green: a hero needs it next. Dim: "
                + (BuildBoard.BuildOf(s, player) < 0 ? "pick your play style first, it decides what the shop sells." : "your play style does not sell it. " + StyleTag.Coloured("Violet: comes from your play style, " + StyleTag.Mine(s, d, player) + ".")));
            // Each hero is asked once a refresh, not once a cell; green as HeroNeeds.WantItem has it.
            StreamItems.Prices(s, d, player, prices);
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
                c.Box.EnableInClassList("core-item--style", StyleTag.Item(s, d, player, c.Item) != null);
                c.Box.EnableInClassList("core-item--picked", c.Item == picked);
                c.Box.EnableInClassList("core-item--wanted", wanted[c.Item]);
            }
            var item = d.shop.items[picked];
            int build = BuildBoard.BuildOf(s, player);
            if (picked != shown || build != shownBuild) Page(d, item);
            shown = picked; shownBuild = build;
            int total = StreamItems.Total(d, picked);
            cost.Set(0, prices[picked]);
            Line(whole, prices[picked] != total ? total + " with all its parts" : "");
            PanelKit.Set(who, HeroNeeds.WhoGets(s, d, player, picked));
            Line(why, ShopPanel.Reason(ShopSystem.CheckCraft(s, d, player, picked), s, d, player, item));
            if (make.enabledSelf != (why.text.Length == 0)) make.SetEnabled(why.text.Length == 0);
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
            string style = StyleTag.Item(runner.Match.State, d, runner.HumanPlayer, picked);
            StyleTag.Set(StyleTag.Make(words, "shop-page__style"), style != null ? "Play style: " + style : null);
            cost = new PriceTag();
            words.Add(cost);
            whole = HudArt.Text("", "shop-page__who", words);
            HudArt.Text(string.Join("\n", ShopPanel.EffectLines(item)), "shop-page__stats", page, "shop-page-stats");
            var order = HudArt.Box("shop-page__order", page);
            make = new Button(() => craft(picked)) { name = "shop-make", focusable = false, text = "Make" };
            make.ClearClassList();
            make.AddToClassList("shop-page__make");
            order.Add(make);
            who = HudArt.Text("", "shop-page__for", order, "shop-page-who");
            why = HudArt.Text("", "shop-page__why", page, "shop-page-why");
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
        CardInfo Words(ShopItemDef it)
        {
            var c = PanelKit.Words(it.Label, Glyph(it), ShopPanel.EffectLines(it).ToArray());
            var m = runner.Match;
            if (m != null) c.From = StyleTag.Item(m.State, m.Defs, runner.HumanPlayer, m.Defs.shop.items.IndexOf(it));
            return c;
        }
    }
}
