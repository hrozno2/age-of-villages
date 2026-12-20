using System.Collections.Generic;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD v2: the shop takes the right column under the army header (Hud.uxml "shop-slot"), one scrolling column:
    /// crafters (− / +), the toggle, the craft queue and shelf, then the catalogue and the serving order. G opens it.
    /// The Hero Shop screen: one panel in the middle of the screen, clear of the hero panel and roster column on the
    /// left and the building card under them. It shows while the human's own shop is selected (click the shop; the
    /// building card keeps its workers row for staffing) and closes with its Close button or Esc (which clears the
    /// selection). Left: the recipes with cost, time, effect, price and why one cannot be made. Right: the craft queue
    /// with progress, the shelf, the "Craft what the team wants" toggle and the five heroes in serving order with
    /// buttons to move them, each with purse, owned items (and what they add) and next wanted item.
    /// </summary>
    public sealed class ShopPanel : IHudPart
    {
        const int RefreshTicks = 5;

        sealed class Recipe
        {
            public int Item;
            public Button Button;
            public Label Text, Effect, Reason, Name, Cost;
            public VisualElement Cell, Wants;
            public int WantMask = -1;
        }

        sealed class PathStep
        {
            public VisualElement Box, Link, Icon;
            public int Item = -2;
        }

        // Loop-shop round: one selectable row per build path of the hero.
        sealed class PathRow
        {
            public Button Box;
            public Label Name, Sig, Home, Next; // HUD theme round: Next, the next item along this path
            public VisualElement Steps;
            public readonly List<PathStep> List = new List<PathStep>();
            public int Index = -1;
        }

        sealed class HeroRow
        {
            public Label Name, Detail, Gold, Next;
            public Button Up, Down, Craft;
            public HeroPortrait Portrait;
            public VisualElement Path;
            public readonly List<PathStep> Steps = new List<PathStep>();
            public readonly List<PathRow> Paths = new List<PathRow>();
            public int NextItem = -1, Hero = -1, ShownDef = -1;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement panel, queueRows, heroRows, heroView, itemView;
        Label status, shelf, queueEmpty, autoNext;
        ShelfStrip shelfStrip; // loop-shop round: what waits for whom, and the supply wagon
        Button auto, byHeroTab, byItemTab, discount;
        Label discountLine;
        Label townLine; // HUD theme round: the town's build list for this posse, over the heroes
        bool byItem;
        int hoverItem = -1;
        readonly List<Recipe> recipes = new List<Recipe>();
        readonly List<HeroRow> heroes = new List<HeroRow>();
        readonly List<Label> queueLabels = new List<Label>();
        readonly List<VisualElement> queueBars = new List<VisualElement>();
        int shownTick = int.MinValue;
        bool shown;

        /// <summary>The panel, for tests.</summary>
        public VisualElement Panel { get { return panel; } }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var hud = root.Q("hud") ?? root;
            var old = hud.Q("shop-panel");
            if (old != null) old.RemoveFromHierarchy();
            recipes.Clear(); heroes.Clear(); queueLabels.Clear(); queueBars.Clear();
            shownTick = int.MinValue;
            shown = false;

            panel = new VisualElement { name = "shop-panel" };
            panel.AddToClassList("panel-paper");
            panel.AddToClassList("shop-panel");
            panel.AddToClassList("hidden");

            var head = new VisualElement();
            head.AddToClassList("shop-panel__head");
            var title = new Label("Hero Shop");
            title.AddToClassList("info-card__name");
            head.Add(title);
            var close = SmallButton("shop-close", "Close", () => { if (placement != null) placement.Select(0); });
            var crafters = new VisualElement();
            crafters.AddToClassList("shop-panel__hero-buttons");
            crafters.Add(SmallButton("shop-crafters-down", "−", () => Staff(-1)));
            crafters.Add(SmallButton("shop-crafters-up", "+", () => Staff(1)));
            head.Add(crafters);
            head.Add(close);
            panel.Add(head);
            status = new Label { name = "shop-status", pickingMode = PickingMode.Ignore };
            status.AddToClassList("info-card__status");
            panel.Add(status);
            var rule = new VisualElement();
            rule.AddToClassList("info-card__rule");
            panel.Add(rule);

            // Hero-first round: the toggle with what it makes next, the queue and shelf, then the two views.
            auto = new Button(ToggleAuto) { name = "shop-auto", focusable = false };
            auto.ClearClassList();
            auto.AddToClassList("trade-button");
            auto.AddToClassList("shop-auto");
            var autoText = new Label { pickingMode = PickingMode.Ignore };
            autoText.AddToClassList("trade-button__text");
            auto.Add(autoText);
            panel.Add(auto);
            autoNext = HudArt.Text("", "shop-auto__next", panel, "shop-auto-next");
            // Economy catch-up round: the discount toggle and why it is open or not (Badlands).
            discount = new Button(ToggleDiscount) { name = "shop-discount", focusable = false };
            discount.ClearClassList();
            discount.AddToClassList("trade-button");
            discount.AddToClassList("shop-auto");
            var discountText = new Label { pickingMode = PickingMode.Ignore };
            discountText.AddToClassList("trade-button__text");
            discount.Add(discountText);
            panel.Add(discount);
            discountLine = HudArt.Text("", "shop-auto__next", panel, "shop-discount-line");
            discountLine.style.whiteSpace = WhiteSpace.Normal;
            bool econ = EconSystem.Active(runner.Match.State, runner.Match.Defs);
            discount.EnableInClassList("hidden", !econ);
            discountLine.EnableInClassList("hidden", !econ);

            var work = HudArt.Box("shop-work", panel);
            var q = HudArt.Box("shop-work__cell", work);
            q.Add(Caption("CRAFTING"));
            queueRows = new VisualElement { name = "shop-queue" };
            q.Add(queueRows);
            queueEmpty = new Label("Nothing queued") { pickingMode = PickingMode.Ignore };
            queueEmpty.AddToClassList("workers-hint");
            queueRows.Add(queueEmpty);
            var sh = HudArt.Box("shop-work__cell", work);
            sh.Add(Caption("SHELF"));
            shelf = new Label { name = "shop-shelf", pickingMode = PickingMode.Ignore };
            shelf.AddToClassList("info-card__detail");
            shelf.AddToClassList("shop-shelf");
            sh.Add(shelf);
            shelfStrip = new ShelfStrip(panel, runner, () => Blocked);

            var tabs = HudArt.Box("shop-tabs", panel);
            byHeroTab = SmallButton("shop-view-hero", "By hero", () => SetView(false));
            byItemTab = SmallButton("shop-view-item", "By item", () => SetView(true));
            tabs.Add(byHeroTab); tabs.Add(byItemTab);

            var columns = new ScrollView(ScrollViewMode.Vertical);
            columns.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            columns.AddToClassList("shop-panel__columns");
            panel.Add(columns);

            // BY HERO: one row per hero in serving order, its build as a path of item icons.
            heroView = HudArt.Box("shop-by-hero", columns, "shop-by-hero");
            heroRows = heroView;
            townLine = HudArt.Text("", "shop-town hidden", heroView, "shop-town");
            int team = runner.Match.State.TeamSize;
            for (int k = 0; k < team; k++) AddHeroRow(k);

            // BY ITEM: the recipes as a small tree, basics left, what they build into right.
            var d = runner.Match.Defs;
            itemView = HudArt.Box("shop-by-item hidden", columns, "shop-by-item");
            var tiers = HudArt.Box("shop-tree", itemView);
            var cols = new VisualElement[3];
            for (int t = 0; t < 3; t++)
            {
                cols[t] = HudArt.Box("shop-tree__col", tiers);
                cols[t].Add(Caption(t == 0 ? "BASIC" : t == 1 ? "MID" : "BIG"));
            }
            int count = d.shop != null && d.shop.items != null ? d.shop.items.Count : 0;
            for (int i = 0; i < count; i++) AddRecipe(cols[Mathf.Clamp(d.shop.items[i].tier, 1, 3) - 1], i);
            SetView(byItem);

            (root.Q("shop-slot") ?? hud).Add(panel);
        }

        // Crafters up or down by one, as the building card's workers row would.
        void Staff(int delta)
        {
            if (Blocked) return;
            var b = ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer);
            if (b == null) return;
            int max = runner.Match.Defs.buildings[b.Def].workers;
            int count = Mathf.Clamp(b.Assigned + delta, 0, max);
            if (count == b.Assigned) return;
            runner.Enqueue(new SetWorkers { Player = runner.HumanPlayer, BuildingId = b.Id, Count = count });
            shownTick = int.MinValue;
        }

        static Label Caption(string text)
        {
            var c = new Label(text) { pickingMode = PickingMode.Ignore };
            c.AddToClassList("caption");
            c.AddToClassList("info-card__caption");
            c.AddToClassList("shop-panel__caption");
            return c;
        }

        static Button SmallButton(string name, string text, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("trade-button");
            b.AddToClassList("shop-panel__small");
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("trade-button__text");
            b.Add(l);
            return b;
        }

        void AddRecipe(VisualElement into, int item)
        {
            var r = new Recipe { Item = item };
            var it = runner.Match.Defs.shop.items[item];
            r.Cell = HudArt.Box("shop-item", into, "shop-item-" + it.id);
            r.Cell.pickingMode = PickingMode.Position;
            r.Button = new Button(() => Craft(r.Item)) { name = "shop-craft-" + it.id, focusable = false };
            r.Button.ClearClassList();
            r.Button.AddToClassList("shop-item__button");
            r.Button.Add(HudArt.Icon(HudArt.Item(it), "shop-item__icon"));
            r.Cell.Add(r.Button);
            var words = HudArt.Box("shop-item__words", r.Cell);
            r.Name = HudArt.Text(it.name, "shop-item__name", words);
            r.Cost = HudArt.Text("", "shop-item__cost", words);
            r.Wants = HudArt.Box("shop-item__wants", words);
            // The full lines stay on the button, hidden: the hover card and the tests read them.
            r.Text = new Label { pickingMode = PickingMode.Ignore };
            r.Text.AddToClassList("trade-button__text");
            r.Text.AddToClassList("action-button__hidden");
            r.Effect = new Label { pickingMode = PickingMode.Ignore };
            r.Effect.AddToClassList("buy-effect");
            r.Effect.AddToClassList("action-button__hidden");
            r.Reason = new Label { pickingMode = PickingMode.Ignore };
            r.Reason.AddToClassList("trade-button__short");
            r.Reason.AddToClassList("buy-reason");
            r.Reason.AddToClassList("action-button__hidden");
            r.Button.Add(r.Text); r.Button.Add(r.Effect); r.Button.Add(r.Reason);
            int id = item;
            Hover(r.Cell, id);
            recipes.Add(r);
        }

        // Hovering an item anywhere lights it, its parts and what it builds into, and the heroes who want it.
        void Hover(VisualElement target, int item)
        {
            HoverCard.Attach(target, () =>
            {
                var m = runner.Match;
                return m != null ? GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, item) : null;
            });
            target.RegisterCallback<PointerEnterEvent>(_ => { hoverItem = item; Light(); });
            target.RegisterCallback<PointerLeaveEvent>(_ => { if (hoverItem == item) { hoverItem = -1; Light(); } });
        }

        void Light()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var d = m.Defs;
            bool any = hoverItem >= 0;
            foreach (var r in recipes)
            {
                bool rel = any && (r.Item == hoverItem || HeroNeeds.PartOf(d, r.Item, hoverItem, 3) || HeroNeeds.PartOf(d, hoverItem, r.Item, 3));
                r.Cell.EnableInClassList("lit", rel);
                r.Cell.EnableInClassList("dim", any && !rel);
            }
            foreach (var row in heroes)
            {
                bool wants = false;
                foreach (var st in row.Steps)
                {
                    bool rel = any && st.Item >= 0 && (st.Item == hoverItem || HeroNeeds.PartOf(d, st.Item, hoverItem, 3) || HeroNeeds.PartOf(d, hoverItem, st.Item, 3));
                    st.Box.EnableInClassList("lit", rel);
                    if (st.Item == hoverItem) wants = true;
                }
                row.Path.parent.parent.EnableInClassList("lit", wants);
            }
        }

        void SetView(bool items)
        {
            byItem = items;
            heroView.EnableInClassList("hidden", items);
            itemView.EnableInClassList("hidden", !items);
            byHeroTab.EnableInClassList("current", !items);
            byItemTab.EnableInClassList("current", items);
            shownTick = int.MinValue;
        }

        /// <summary>Switches between the by-hero view (false) and the by-item tree (true), for tests and the tabs.</summary>
        public void ShowItems(bool items) { if (heroView != null) SetView(items); }

        void AddHeroRow(int position)
        {
            var row = new HeroRow();
            var box = new VisualElement { name = "shop-hero-" + position };
            box.AddToClassList("shop-panel__hero");
            row.Portrait = new HeroPortrait(true, "portrait--small");
            row.Portrait.Root.AddToClassList("shop-hero__portrait");
            box.Add(row.Portrait.Root);
            var body = HudArt.Box("shop-hero__body", box);
            var line = new VisualElement();
            line.AddToClassList("shop-panel__hero-line");
            row.Name = new Label { pickingMode = PickingMode.Ignore };
            row.Name.AddToClassList("info-row__value");
            row.Name.AddToClassList("shop-hero__name");
            line.Add(row.Name);
            row.Gold = HudArt.Text("", "shop-hero__gold", line);
            var buttons = new VisualElement();
            buttons.AddToClassList("shop-panel__hero-buttons");
            row.Up = SmallButton("shop-up-" + position, "▲", () => Move(position, true));
            row.Down = SmallButton("shop-down-" + position, "▼", () => Move(position, false));
            buttons.Add(row.Up); buttons.Add(row.Down);
            line.Add(buttons);
            body.Add(line);
            row.Path = HudArt.Box("shop-paths", body, "shop-path-" + position);
            var nextLine = HudArt.Box("shop-hero__next-line", body);
            row.Next = HudArt.Text("", "shop-hero__next", nextLine, "shop-next-" + position);
            row.Craft = SmallButton("shop-hero-craft-" + position, "Craft", () => CraftFor(row));
            row.Craft.AddToClassList("shop-hero__craft");
            nextLine.Add(row.Craft);
            row.Detail = new Label { pickingMode = PickingMode.Ignore };
            row.Detail.AddToClassList("info-card__detail");
            row.Detail.AddToClassList("action-button__hidden");
            body.Add(row.Detail);
            heroRows.Add(box);
            heroes.Add(row);
        }

        void CraftFor(HeroRow row)
        {
            if (Blocked || row.NextItem < 0) return;
            var m = runner.Match;
            int step = HeroNeeds.CraftStep(m.State, m.Defs, runner.HumanPlayer, row.NextItem);
            if (step < 0) return;
            var r = ShopSystem.CheckCraft(m.State, m.Defs, runner.HumanPlayer, step);
            if (r == ShopResult.CannotAfford)
            {
                var it = m.Defs.shop.items[step];
                ResourceWarning.Report("the " + it.name, it.costWood, 0, it.costGold);
                return;
            }
            Craft(step);
        }

        /// <summary>A hero's build as the path shows it: its comp's items, then its role's list, each once.</summary>
        public static List<int> BuildPath(MatchState s, GameDefs d, HeroState h)
        {
            var path = new List<int>();
            if (h == null || d.shop == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) return path;
            var comp = TeamComps.CompOf(s, d, h.Owner);
            if (comp != null && comp.items != null) foreach (var id in comp.items) Push(d, path, id);
            string role = d.heroes[h.Def].role;
            if (d.shop.wishLists != null)
                foreach (var wl in d.shop.wishLists)
                    if (wl.role == role && wl.items != null) foreach (var id in wl.items) Push(d, path, id);
            // Items owned that the lists do not name still show, first.
            for (int i = h.Items.Count - 1; i >= 0; i--) if (!path.Contains(h.Items[i])) path.Insert(0, h.Items[i]);
            return path;
        }

        static void Push(GameDefs d, List<int> path, string id)
        {
            int k = ShopSystem.ItemIndex(d, id);
            if (k >= 0 && !path.Contains(k)) path.Add(k);
        }

        bool Blocked { get { return runner == null || runner.Match == null || placement == null || placement.InputBlocked; } }

        void Craft(int item)
        {
            if (Blocked) return;
            runner.Enqueue(new QueueCraft { Player = runner.HumanPlayer, Item = item });
            shownTick = int.MinValue;
        }

        void ToggleAuto()
        {
            if (Blocked) return;
            var sp = ShopSystem.Of(runner.Match.State, runner.HumanPlayer);
            if (sp == null) return;
            runner.Enqueue(new SetShopAuto { Player = runner.HumanPlayer, On = !sp.Auto });
            shownTick = int.MinValue;
        }

        void ToggleDiscount()
        {
            if (Blocked) return;
            var s = runner.Match.State;
            if (!EconSystem.Active(s, runner.Match.Defs)) return;
            runner.Enqueue(new SetDiscount { Player = runner.HumanPlayer, On = !EconSystem.Side(s, runner.HumanPlayer).DiscountOn });
            shownTick = int.MinValue;
        }

        void Move(int position, bool up)
        {
            if (Blocked) return;
            var sp = ShopSystem.Of(runner.Match.State, runner.HumanPlayer);
            if (sp == null || position < 0 || position >= sp.Serving.Length) return;
            runner.Enqueue(new MoveServing { Player = runner.HumanPlayer, Hero = sp.Serving[position], Up = up });
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || panel == null) return;
            var s = m.State;
            int player = runner.HumanPlayer;
            var b = ShopSystem.BuildingOf(s, player);
            bool visible = b != null && placement != null && placement.SelectedBuildingId == b.Id;
            if (visible != shown)
            {
                panel.EnableInClassList("hidden", !visible);
                if (visible) HudSkin.Enter(panel); // HUD theme round
                shown = visible;
                shownTick = int.MinValue;
            }
            if (!visible) return;
            if (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            Fill(s, m.Defs, player, b);
        }

        void Fill(MatchState s, GameDefs d, int player, Building b)
        {
            var sp = ShopSystem.Of(s, player);
            var bd = d.buildings[b.Def];
            int speed = ShopSystem.SpeedPercent(d, b.Workers);
            status.text = b.Workers > 0
                ? b.Workers + " of " + bd.workers + " crafters, working at " + speed + "% speed"
                : "No crafters: press + above to put workers on the shop";
            auto.Q<Label>().text = (ShopSystemPaths(d) ? "Craft along the build paths: " : "Craft what the team wants: ") + (sp.Auto ? "ON" : "OFF");
            auto.EnableInClassList("current", sp.Auto);
            if (EconSystem.Active(s, d))
            {
                var side = EconSystem.Side(s, player);
                int allowed = EconSystem.AllowedPercent(s, d, player);
                discount.Q<Label>().text = "Catch-up discount: " + (side.DiscountOn ? (allowed > 0 ? "ON, " + allowed + "% off" : "ON, none open") : "OFF");
                discount.EnableInClassList("current", side.DiscountOn && allowed > 0);
                discountLine.text = EconSystem.DiscountLine(s, d, player);
            }

            bool blocked = Blocked;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                var it = d.shop.items[r.Item];
                r.Text.text = it.name + " — " + Cost(it) + " · " + Seconds(it.ticks) + " s";
                r.Effect.text = TierWord(it.tier) + ", sells for " + PriceText(d, sp, r.Item) + " gold: " + Effect(it);
                var result = ShopSystem.CheckCraft(s, d, player, r.Item);
                string why = Reason(result, s, d, player, it);
                r.Reason.text = why;
                r.Reason.EnableInClassList("hidden", why.Length == 0);
                bool on = result == ShopResult.Ok && !blocked;
                if (r.Button.enabledSelf != on) r.Button.SetEnabled(on);
                r.Cost.text = why.Length > 0 && result != ShopResult.CannotAfford ? why : Cost(it).Replace(" wood", "w").Replace(" gold", "g");
                r.Cell.EnableInClassList("shop-item--blocked", why.Length > 0);
                r.Cell.EnableInClassList("shop-item--shelf", sp.Shelf.Contains(r.Item));
                // Portrait badges for the heroes who want it next.
                int mask = 0;
                var wants = HeroNeeds.WantItem(s, d, player, r.Item);
                foreach (var h in wants) mask |= 1 << h.Slot;
                if (mask != r.WantMask)
                {
                    r.WantMask = mask;
                    r.Wants.Clear();
                    foreach (var h in wants)
                    {
                        var pt = new HeroPortrait(true, "portrait--badge");
                        pt.Show(d, h, true);
                        r.Wants.Add(pt.Root);
                    }
                }
            }
            NextLine(s, d, player, sp);

            // Queue: one line per entry, the head with its progress bar.
            queueEmpty.EnableInClassList("hidden", sp.Queue.Count > 0);
            while (queueLabels.Count < sp.Queue.Count)
            {
                var l = new Label { pickingMode = PickingMode.Ignore };
                l.AddToClassList("buy-job");
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("trade-cooldown");
                var fill = new VisualElement { pickingMode = PickingMode.Ignore };
                fill.AddToClassList("trade-cooldown__fill");
                track.Add(fill);
                queueRows.Add(l); queueRows.Add(track);
                queueLabels.Add(l); queueBars.Add(fill);
            }
            for (int i = 0; i < queueLabels.Count; i++)
            {
                bool used = i < sp.Queue.Count;
                queueLabels[i].EnableInClassList("hidden", !used);
                queueBars[i].parent.EnableInClassList("hidden", !used || i > 0);
                if (!used) continue;
                var it = d.shop.items[sp.Queue[i]];
                if (i == 0)
                {
                    int need = System.Math.Max(1, it.ticks) * 100;
                    int pct = sp.Progress * 100 / need;
                    string note = pct >= 100 ? " — done, waiting for room on the shelf" : b.Workers <= 0 ? " — paused, no crafters" : "";
                    queueLabels[i].text = it.name + " " + pct + "%" + note;
                    queueBars[i].style.width = Length.Percent(pct);
                }
                else queueLabels[i].text = (i + 1) + ". " + it.name;
            }

            var sb = new StringBuilder();
            for (int i = 0; i < sp.Shelf.Count; i++) sb.Append(i > 0 ? ", " : "").Append(d.shop.items[sp.Shelf[i]].name);
            shelf.text = (sp.Shelf.Count == 0 ? "Empty" : sb.ToString()) + "  (" + sp.Shelf.Count + " of " + d.shop.shelfSlots + " slots)";
            if (shelfStrip != null) shelfStrip.Fill(s, d, player, sp);

            if (townLine != null)
            {
                string line = PathFacts.TownLine(s, d, player, out int missing);
                if (townLine.text != line) townLine.text = line;
                townLine.EnableInClassList("hidden", line.Length == 0);
                townLine.EnableInClassList("shop-town--missing", missing > 0);
            }
            for (int k = 0; k < heroes.Count && k < sp.Serving.Length; k++)
            {
                var row = heroes[k];
                var h = Teams.At(s, player, sp.Serving[k]);
                string name = d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "Hero";
                row.Name.text = (k + 1) + ". " + name;
                row.Portrait.Show(d, h, HeroSystem.HeroUnit(s, h) != null);
                int next = ShopSystem.NextWanted(s, d, h, false);
                row.NextItem = next;
                if (BuildPaths.Count(d, h.Def) > 0) ShowPaths(row, s, d, sp, h, next);
                else ShowPath(row, s, d, h, BuildPath(s, d, h), next);
                string gold = h.Purse / 1000 + " gold";
                if (next >= 0)
                {
                    var it = d.shop.items[next];
                    bool afford = h.Purse >= ShopSystem.Price(d, sp, next);
                    row.Gold.text = gold + (afford ? "  ✔" : "");
                    row.Gold.EnableInClassList("shop-hero__gold--ok", afford);
                    var need = new HeroNeed { Kind = NeedKind.Item, Subject = next };
                    string why = sp.Shelf.Contains(next) ? "" : HeroNeeds.Blocked(s, d, player, need);
                    bool queued = sp.Queue.Contains(HeroNeeds.CraftStep(s, d, player, next));
                    string pathLine = BuildPaths.Count(d, h.Def) > 0 ? PathLine(s, d, player, sp, h, next) : null;
                    if (pathLine != null)
                    {
                        row.Next.text = pathLine;
                        bool stuck = PathBlocked(s, d, player, sp, h, next);
                        row.Next.EnableInClassList("shop-hero__next--blocked", stuck);
                        row.Craft.EnableInClassList("hidden", true);
                    }
                    else
                    row.Next.text = sp.Shelf.Contains(next)
                        ? it.name + " on the shelf" + (afford ? ", buying" : ", saving up (" + PriceText(d, sp, next) + ")")
                        : queued ? it.name + ": crafting" : why.Length > 0 ? it.name + ": " + char.ToLowerInvariant(why[0]) + why.Substring(1) : "Next: " + it.name + " — " + PriceText(d, sp, next) + " gold";
                    bool craftable = !sp.Shelf.Contains(next) && !queued && why.Length == 0;
                    if (pathLine == null)
                    {
                        row.Craft.EnableInClassList("hidden", !craftable);
                        row.Next.EnableInClassList("shop-hero__next--blocked", why.Length > 0);
                    }
                }
                else
                {
                    row.Gold.text = gold;
                    row.Next.text = h.Items.Count >= d.shop.heroSlots ? "All " + d.shop.heroSlots + " slots full" : "Wants nothing more";
                    row.Craft.EnableInClassList("hidden", true);
                }
                var detail = new StringBuilder("Owns: ");
                if (h.Items.Count == 0) detail.Append("nothing");
                for (int i = 0; i < h.Items.Count; i++) detail.Append(i > 0 ? ", " : "").Append(d.shop.items[h.Items[i]].name);
                row.Detail.text = detail.ToString();
                bool upOn = !blocked && k > 0, downOn = !blocked && k < sp.Serving.Length - 1;
                if (row.Up.enabledSelf != upOn) row.Up.SetEnabled(upOn);
                if (row.Down.enabledSelf != downOn) row.Down.SetEnabled(downOn);
            }
        }

        // ---------------- Loop-shop round: build paths ----------------

        static bool ShopSystemPaths(GameDefs d) { return BuildPaths.Active(d); }

        /// <summary>An item's price for this town's heroes: "240", or "204 (240, 15% off)" while the catch-up discount runs.</summary>
        public static string PriceText(GameDefs d, ShopPlayer sp, int item)
        {
            int full = d.shop.items[item].price, now = sp != null ? ShopSystem.PriceGold(d, sp, item) : full;
            return now == full ? full.ToString() : now + " (" + full + ", " + sp.Discount + "% off)";
        }

        void SelectPath(int position, int path)
        {
            if (Blocked) return;
            var sp = ShopSystem.Of(runner.Match.State, runner.HumanPlayer);
            if (sp == null || position < 0 || position >= sp.Serving.Length) return;
            runner.Enqueue(new SetBuildPath { Player = runner.HumanPlayer, Hero = sp.Serving[position], Path = path });
            shownTick = int.MinValue;
        }

        /// <summary>Picks a build path for the hero in the given serving position, as a click on its row would (tests).</summary>
        public void PickPath(int position, int path) { SelectPath(position, path); }

        // The hero's paths, one row each: name and the item icons, under them what the signature does and the building
        // its capstone needs (as on the pick's cards); the chosen one lit.
        void ShowPaths(HeroRow row, MatchState s, GameDefs d, ShopPlayer sp, HeroState h, int next)
        {
            int n = BuildPaths.Count(d, h.Def);
            int position = heroes.IndexOf(row);
            if (row.ShownDef != h.Def)
            {
                row.ShownDef = h.Def;
                row.Path.Clear();
                row.Paths.Clear();
                row.Steps.Clear();
                for (int k = 0; k < n; k++)
                {
                    int pick = k;
                    var pr = new PathRow { Index = k };
                    pr.Box = new Button(() => SelectPath(position, pick)) { name = "shop-path-" + position + "-" + k, focusable = false };
                    pr.Box.ClearClassList();
                    pr.Box.AddToClassList("shop-path-row");
                    var def = BuildPaths.Get(d, h.Def, k);
                    var top = HudArt.Box("shop-path-row__top", pr.Box);
                    var label = HudArt.Box("shop-path-row__label", top);
                    PathFacts.KindTag(def.kind, label, "shop-path-kind-" + position + "-" + k).AddToClassList("shop-path-row__kind"); // HUD theme round
                    pr.Name = HudArt.Text(def.name, "shop-path-row__name", label);
                    pr.Steps = HudArt.Box("shop-path", top);
                    if (def.signature != null && !string.IsNullOrEmpty(def.signature.text))
                        pr.Sig = HudArt.Text(def.signature.text, "shop-path-row__sig", pr.Box, "shop-path-sig-" + position + "-" + k);
                    pr.Home = HudArt.Text("", "shop-path-row__home", pr.Box, "shop-path-home-" + position + "-" + k);
                    pr.Next = HudArt.Text("", "shop-path-row__next", pr.Box, "shop-path-next-" + position + "-" + k);
                    var items = BuildPaths.Items(s, d, h.Def, k);
                    for (int i = 0; i < items.Length; i++)
                    {
                        var st = new PathStep();
                        st.Box = HudArt.Box("shop-step", pr.Steps);
                        st.Link = HudArt.Box("shop-step__link", st.Box);
                        st.Icon = HudArt.Box("shop-step__icon", st.Box);
                        st.Box.pickingMode = PickingMode.Position;
                        st.Item = items[i];
                        st.Icon.Add(HudArt.Icon(HudArt.Item(d.shop.items[items[i]]), "shop-step__image"));
                        st.Link.EnableInClassList("hidden", i == 0);
                        st.Link.EnableInClassList("joins", i > 0 && HeroNeeds.PartOf(d, items[i - 1], items[i], 3));
                        var step = st;
                        HoverCard.Attach(st.Box, () =>
                        {
                            var m = runner.Match;
                            return m != null && step.Item >= 0 ? GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, step.Item) : null;
                        });
                        st.Box.RegisterCallback<PointerEnterEvent>(_ => { hoverItem = step.Item; Light(); });
                        st.Box.RegisterCallback<PointerLeaveEvent>(_ => { if (hoverItem == step.Item) { hoverItem = -1; Light(); } });
                        pr.List.Add(st);
                        row.Steps.Add(st);
                    }
                    row.Path.Add(pr.Box);
                    row.Paths.Add(pr);
                }
            }
            int chosen = BuildPaths.ChosenIndex(s, d, h);
            bool blocked = Blocked;
            bool locked = Signatures.Active(d) && Signatures.Locked(s, d, h);
            foreach (var pr in row.Paths)
            {
                bool on = pr.Index == chosen;
                pr.Box.EnableInClassList("chosen", on);
                if (pr.Home != null)
                {
                    pr.Home.text = PathPicker.HomeText(s, d, runner.HumanPlayer, BuildPaths.Get(d, h.Def, pr.Index), out bool has);
                    pr.Home.EnableInClassList("shop-path-row__home--ok", has);
                    pr.Home.EnableInClassList("hidden", pr.Home.text.Length == 0);
                }
                if (pr.Next != null)
                {
                    string next1 = PathFacts.NextLine(s, d, h, pr.Index);
                    if (pr.Next.text != next1) pr.Next.text = next1;
                }
                bool off = blocked || (locked && !on); // hero paths round: a locked path's other rows are greyed
                if (pr.Box.enabledSelf == off) pr.Box.SetEnabled(!off);
                // The first item not owned on this path is its "next".
                int first = -1;
                foreach (var st in pr.List) if (first < 0 && !h.Items.Contains(st.Item)) first = st.Item;
                foreach (var st in pr.List)
                {
                    bool owned = h.Items.Contains(st.Item);
                    bool queued = !owned && on && QueuedFor(sp, h.Slot, st.Item);
                    bool waiting = !owned && on && !queued && ShopSystem.PendingItem(sp, h.Slot, st.Item);
                    st.Box.EnableInClassList("owned", owned);
                    st.Box.EnableInClassList("shelf", waiting);
                    st.Box.EnableInClassList("crafting", queued);
                    st.Box.EnableInClassList("next", !owned && !waiting && !queued && st.Item == first);
                    st.Box.EnableInClassList("later", !owned && !waiting && !queued && st.Item != first);
                }
            }
        }

        static bool QueuedFor(ShopPlayer sp, int slot, int item)
        {
            for (int i = 0; i < sp.Queue.Count && i < sp.QueueFor.Count; i++) if (sp.QueueFor[i] == slot && sp.Queue[i] == item) return true;
            return false;
        }

        static bool OnShelfFor(ShopPlayer sp, int slot, int item)
        {
            for (int i = 0; i < sp.Shelf.Count && i < sp.ShelfFor.Count; i++) if (sp.ShelfFor[i] == slot && sp.Shelf[i] == item) return true;
            return false;
        }

        /// <summary>
        /// The words under a hero's paths: where its next item stands and, when the shop cannot make it, why (the first
        /// blocker: workshop, hall tier, crafters, wood or gold, the hero's own gold, the queue).
        /// </summary>
        public static string PathLine(MatchState s, GameDefs d, int player, ShopPlayer sp, HeroState h, int next)
        {
            var it = d.shop.items[next];
            if (OnShelfFor(sp, h.Slot, next))
                return (long)h.Purse >= ShopSystem.Price(d, sp, next) ? it.name + " on the shelf: home or wagon hands it over"
                    : it.name + " on the shelf, needs hero gold (" + h.Purse / 1000 + " of " + ShopSystem.PriceGold(d, sp, next) + ")";
            if (sp.Wagon.Cart != null && ShopSystem.PendingItem(sp, h.Slot, next)) return it.name + " is on the supply wagon";
            if (QueuedFor(sp, h.Slot, next)) return "Crafting " + it.name + (sp.Queue.Count > 0 && sp.Queue[0] == next && sp.QueueFor[0] == h.Slot ? " now" : ", in the queue");
            string why = PathWhy(s, d, player, sp, h, next);
            return why.Length > 0 ? "Next " + it.name + ": " + why : "Next " + it.name + ": starts soon";
        }

        static bool PathBlocked(MatchState s, GameDefs d, int player, ShopPlayer sp, HeroState h, int next)
        {
            if (ShopSystem.PendingItem(sp, h.Slot, next)) return (long)h.Purse < ShopSystem.Price(d, sp, next) && OnShelfFor(sp, h.Slot, next);
            return PathWhy(s, d, player, sp, h, next).Length > 0;
        }

        static string PathWhy(MatchState s, GameDefs d, int player, ShopPlayer sp, HeroState h, int next)
        {
            var it = d.shop.items[next];
            int blocker = ShopSystem.Blocker(s, d, player, next);
            if (blocker >= 0)
            {
                var b = d.shop.items[blocker];
                var lockedBy = ShopSystem.Locked(s, d, player, blocker);
                string what = lockedBy == ShopResult.NeedsTier ? "a " + BuyPanel.TierName(d, b.tier) + " hall"
                    : "a finished " + BuildingName(d, ShopSystem.FamilyBuilding(d, b.family));
                return blocker == next ? "needs " + what : "its " + b.name + " needs " + what;
            }
            var shop = ShopSystem.BuildingOf(s, player);
            if (shop == null) return "your shop is gone";
            if (shop.Workers <= 0) return "no crafters at the shop";
            if (!sp.Auto) return "auto-craft is off";
            // Shop-stuck fix: the gold the craft starts at, from the purse not yet promised to its waiting items.
            long need = ShopSystem.CraftAheadGold(d, sp, next), spare = ShopSystem.SpareGold(d, sp, h);
            if (spare < need) return "saving hero gold (" + System.Math.Max(0, spare / 1000) + " of " + need / 1000 + " to start)";
            int step = HeroNeeds.CraftStep(s, d, player, next);
            if (step < 0) return "";
            var r = ShopSystem.CheckCraft(s, d, player, step);
            if (r == ShopResult.CannotAfford)
            {
                var p = s.Players[player];
                var st = d.shop.items[step];
                int w = st.costWood + d.shop.autoReserveWood - p.Wood / 1000, g = st.costGold + d.shop.autoReserveGold - p.Gold / 1000;
                return "town needs " + (w > 0 && g > 0 ? w + " wood, " + g + " gold" : w > 0 ? w + " more wood" : g + " more gold");
            }
            if (r == ShopResult.QueueFull) return "the craft queue is full";
            if (r == ShopResult.NeedsParts || step != next) return "making its parts first";
            return "";
        }

        static string BuildingName(GameDefs d, string id)
        {
            int def = DefIndex.Building(d, id);
            return def >= 0 ? d.buildings[def].name : "workshop";
        }

        const int PathMax = 7;

        void ShowPath(HeroRow row, MatchState s, GameDefs d, HeroState h, List<int> path, int next)
        {
            while (row.Steps.Count < PathMax)
            {
                var st = new PathStep();
                st.Box = HudArt.Box("shop-step", row.Path);
                st.Link = HudArt.Box("shop-step__link", st.Box);
                st.Icon = HudArt.Box("shop-step__icon", st.Box);
                st.Box.pickingMode = PickingMode.Position;
                var step = st;
                HoverCard.Attach(st.Box, () =>
                {
                    var m = runner.Match;
                    return m != null && step.Item >= 0 ? GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, step.Item) : null;
                });
                st.Box.RegisterCallback<PointerEnterEvent>(_ => { hoverItem = step.Item; Light(); });
                st.Box.RegisterCallback<PointerLeaveEvent>(_ => { if (hoverItem == step.Item) { hoverItem = -1; Light(); } });
                row.Steps.Add(st);
            }
            for (int i = 0; i < row.Steps.Count; i++)
            {
                var st = row.Steps[i];
                int item = i < path.Count ? path[i] : -1;
                st.Box.EnableInClassList("hidden", item < 0);
                if (item < 0) { st.Item = -1; continue; }
                if (item != st.Item)
                {
                    st.Item = item;
                    st.Icon.Clear();
                    st.Icon.Add(HudArt.Icon(HudArt.Item(d.shop.items[item]), "shop-step__image"));
                }
                bool owned = h.Items.Contains(item);
                st.Box.EnableInClassList("owned", owned);
                st.Box.EnableInClassList("next", item == next);
                st.Box.EnableInClassList("later", !owned && item != next);
                // The link before an icon shows when the item is built from the one before it.
                bool joins = i > 0 && HeroNeeds.PartOf(d, path[i - 1], item, 3);
                st.Link.EnableInClassList("hidden", i == 0);
                st.Link.EnableInClassList("joins", joins);
            }
        }

        // The toggle's line: what the shop makes next on its own and for whom.
        void NextLine(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            string text = "";
            if (!sp.Auto) text = "Off: the shop crafts only what you queue";
            else if (BuildPaths.Active(d)) text = PathsNextLine(s, d, player, sp);
            else
            {
                for (int k = 0; k < sp.Serving.Length && text.Length == 0; k++)
                {
                    var h = Teams.At(s, player, sp.Serving[k]);
                    int buy = ShopSystem.NextBuy(s, d, h);
                    if (buy < 0 || sp.Shelf.Contains(buy)) continue;
                    int step = HeroNeeds.CraftStep(s, d, player, buy);
                    if (step < 0) continue;
                    text = "Next: " + d.shop.items[step].name + " for " + d.heroes[h.Def].name;
                }
                if (text.Length == 0) text = "Nothing to make: every hero has what the town can craft";
            }
            if (autoNext.text != text) autoNext.text = text;
        }

        /// <summary>
        /// Shop-stuck fix: the toggle's line with build paths, from the step's own rule (ShopSystem.AutoNext), so it
        /// never names a craft the shop will not start. When nothing starts, it says the heroes' purses are the wait:
        /// items are paid from the hero's own gold, never the town's.
        /// </summary>
        public static string PathsNextLine(MatchState s, GameDefs d, int player, ShopPlayer sp)
        {
            int item = ShopSystem.AutoNext(s, d, player, out int slot, out bool saving);
            var who = slot >= 0 ? Teams.At(s, player, slot) : null;
            if (item >= 0 && who != null)
                return "Next: " + d.shop.items[item].name + " for " + d.heroes[who.Def].name + (saving ? " (town saving up)" : "");
            int poor = 0;
            for (int i = 0; i < sp.Shelf.Count; i++)
            {
                int f = ShopSystem.For(sp, i);
                var h = f >= 0 ? Teams.At(s, player, f) : null;
                if (h != null && (long)h.Purse < ShopSystem.Price(d, sp, sp.Shelf[i])) poor++;
            }
            if (poor > 0) return "Waiting on hero gold (" + poor + " on the shelf); town gold cannot pay";
            bool locked = false;
            for (int k = 0; k < sp.Serving.Length; k++)
            {
                var h = Teams.At(s, player, sp.Serving[k]);
                var path = BuildPaths.ChosenItems(s, d, h);
                if (path == null || h.Items.Count + ShopSystem.Pending(sp, h.Slot) >= d.shop.heroSlots) continue;
                foreach (var x in path)
                {
                    if (h.Items.Contains(x) || ShopSystem.PendingItem(sp, h.Slot, x)) continue;
                    if (ShopSystem.Blocker(s, d, player, x) >= 0) { locked = true; continue; }
                    return "Waiting on hero gold: crafts start at " + d.shopLoop.craftAheadPercent + "% of the price";
                }
            }
            return locked ? "Nothing to make yet: the next items need a workshop or hall" : "Nothing to make: every hero has what the town can craft";
        }

        static string Cost(ShopItemDef it)
        {
            if (it.costWood > 0 && it.costGold > 0) return it.costWood + " wood, " + it.costGold + " gold";
            if (it.costWood > 0) return it.costWood + " wood";
            return it.costGold + " gold";
        }

        static string Seconds(int ticks) { return (ticks / 10).ToString(); }

        static string TierWord(int tier) { return tier <= 1 ? "Basic" : tier == 2 ? "Mid" : "Big"; }

        /// <summary>Plain words for what an item adds.</summary>
        public static string Effect(ShopItemDef it)
        {
            var parts = new List<string>();
            if (it.damage != 0) parts.Add("+" + it.damage + " damage");
            if (it.hp != 0) parts.Add("+" + it.hp + " health");
            if (it.attackSpeedPercent != 0) parts.Add("+" + it.attackSpeedPercent + "% attack speed");
            if (it.speed != 0) parts.Add("+" + it.speed * 10 / 24 + "% move speed");
            if (it.regenPercent != 0) parts.Add("+" + it.regenPercent + "% health a minute");
            if (it.cooldownPercent != 0) parts.Add("ability " + it.cooldownPercent + "% sooner");
            if (it.towerDamagePercent != 0) parts.Add("+" + it.towerDamagePercent + "% damage to buildings");
            if (it.hazardWardPercent != 0) parts.Add("-" + it.hazardWardPercent + "% lava burn and ice slip"); // hazards round
            return parts.Count == 0 ? "no effect" : string.Join(", ", parts);
        }

        static string HeroEffect(GameDefs d, HeroState h)
        {
            var sum = new ShopItemDef
            {
                damage = ShopSystem.DamageBonus(d, h), hp = ShopSystem.HpBonus(d, h), speed = ShopSystem.SpeedBonus(d, h),
                attackSpeedPercent = ShopSystem.AttackSpeedPercent(d, h), regenPercent = ShopSystem.RegenPercent(d, h),
                cooldownPercent = ShopSystem.CooldownPercent(d, h), towerDamagePercent = ShopSystem.TowerDamagePercent(d, h),
                hazardWardPercent = ShopSystem.HazardWardPercent(d, h), // hazards round
            };
            return Effect(sum);
        }

        /// <summary>Plain words for why a recipe cannot be crafted now; "" when it can.</summary>
        public static string Reason(ShopResult r, MatchState s, GameDefs d, int player, ShopItemDef it)
        {
            switch (r)
            {
                case ShopResult.Ok: return "";
                case ShopResult.NoShop: return "Your shop is gone";
                case ShopResult.NeedsTier: return "Needs your hall to be a " + BuyPanel.TierName(d, it.tier);
                case ShopResult.NeedsBuilding:
                {
                    int def = DefIndex.Building(d, ShopSystem.FamilyBuilding(d, it.family));
                    return "Needs a finished " + (def >= 0 ? d.buildings[def].name : "building");
                }
                case ShopResult.NeedsParts:
                {
                    var names = new List<string>();
                    if (it.parts != null)
                        foreach (var p in it.parts)
                        {
                            int i = ShopSystem.ItemIndex(d, p);
                            names.Add(i >= 0 ? d.shop.items[i].name : p);
                        }
                    return "Needs " + string.Join(" and ", names) + " on the shelf";
                }
                case ShopResult.QueueFull: return "The craft queue is full";
                case ShopResult.CannotAfford:
                {
                    var p = s.Players[player];
                    bool wood = p.Wood < it.costWood * 1000, gold = p.Gold < it.costGold * 1000;
                    return wood && gold ? "Not enough wood and gold" : gold ? "Not enough gold" : "Not enough wood";
                }
                default: return "Can't craft that";
            }
        }
    }
}
