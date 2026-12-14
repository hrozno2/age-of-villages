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
            public Label Text, Effect, Reason;
        }

        sealed class HeroRow
        {
            public Label Name, Detail;
            public Button Up, Down;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement panel, queueRows, heroRows;
        Label status, shelf, queueEmpty;
        Button auto;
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

            var columns = new ScrollView(ScrollViewMode.Vertical);
            columns.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            columns.AddToClassList("shop-panel__columns");
            panel.Add(columns);

            var left = new VisualElement();
            left.AddToClassList("shop-panel__recipes");
            columns.Add(left);
            left.Add(Caption("RECIPES"));
            var d = runner.Match.Defs;
            int count = d.shop != null && d.shop.items != null ? d.shop.items.Count : 0;
            for (int i = 0; i < count; i++) AddRecipe(left, i);

            var right = new VisualElement();
            right.AddToClassList("shop-panel__side");
            columns.Insert(0, right);
            auto = new Button(ToggleAuto) { name = "shop-auto", focusable = false };
            auto.ClearClassList();
            auto.AddToClassList("trade-button");
            var autoText = new Label { pickingMode = PickingMode.Ignore };
            autoText.AddToClassList("trade-button__text");
            auto.Add(autoText);
            right.Add(auto);

            right.Add(Caption("CRAFTING"));
            queueRows = new VisualElement { name = "shop-queue" };
            right.Add(queueRows);
            queueEmpty = new Label("Nothing queued") { pickingMode = PickingMode.Ignore };
            queueEmpty.AddToClassList("workers-hint");
            queueRows.Add(queueEmpty);

            right.Add(Caption("SHELF"));
            shelf = new Label { name = "shop-shelf", pickingMode = PickingMode.Ignore };
            shelf.AddToClassList("info-card__detail");
            right.Add(shelf);

            right.Add(Caption("SERVING ORDER (first served first)"));
            heroRows = new VisualElement();
            right.Add(heroRows);
            int team = runner.Match.State.TeamSize;
            for (int k = 0; k < team; k++) AddHeroRow(k);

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
            r.Button = new Button(() => Craft(r.Item)) { name = "shop-craft-" + it.id, focusable = false };
            r.Button.ClearClassList();
            r.Button.AddToClassList("trade-button");
            r.Button.AddToClassList("buy-button");
            r.Text = new Label { pickingMode = PickingMode.Ignore };
            r.Text.AddToClassList("trade-button__text");
            r.Effect = new Label { pickingMode = PickingMode.Ignore };
            r.Effect.AddToClassList("buy-effect");
            r.Reason = new Label { pickingMode = PickingMode.Ignore };
            r.Reason.AddToClassList("trade-button__short");
            r.Reason.AddToClassList("buy-reason");
            r.Button.Add(r.Text); r.Button.Add(r.Effect); r.Button.Add(r.Reason);
            into.Add(r.Button);
            recipes.Add(r);
        }

        void AddHeroRow(int position)
        {
            var row = new HeroRow();
            var box = new VisualElement { name = "shop-hero-" + position };
            box.AddToClassList("shop-panel__hero");
            var line = new VisualElement();
            line.AddToClassList("shop-panel__hero-line");
            row.Name = new Label { pickingMode = PickingMode.Ignore };
            row.Name.AddToClassList("info-row__value");
            line.Add(row.Name);
            var buttons = new VisualElement();
            buttons.AddToClassList("shop-panel__hero-buttons");
            row.Up = SmallButton("shop-up-" + position, "▲", () => Move(position, true));
            row.Down = SmallButton("shop-down-" + position, "▼", () => Move(position, false));
            buttons.Add(row.Up); buttons.Add(row.Down);
            line.Add(buttons);
            box.Add(line);
            row.Detail = new Label { pickingMode = PickingMode.Ignore };
            row.Detail.AddToClassList("info-card__detail");
            box.Add(row.Detail);
            heroRows.Add(box);
            heroes.Add(row);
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
            auto.Q<Label>().text = "Craft what the team wants: " + (sp.Auto ? "ON" : "OFF");
            auto.EnableInClassList("current", sp.Auto);

            bool blocked = Blocked;
            for (int i = 0; i < recipes.Count; i++)
            {
                var r = recipes[i];
                var it = d.shop.items[r.Item];
                r.Text.text = it.name + " — " + Cost(it) + " · " + Seconds(it.ticks) + " s";
                r.Effect.text = TierWord(it.tier) + ", sells for " + it.price + " gold: " + Effect(it);
                var result = ShopSystem.CheckCraft(s, d, player, r.Item);
                string why = Reason(result, s, d, player, it);
                r.Reason.text = why;
                r.Reason.EnableInClassList("hidden", why.Length == 0);
                bool on = result == ShopResult.Ok && !blocked;
                if (r.Button.enabledSelf != on) r.Button.SetEnabled(on);
            }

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

            for (int k = 0; k < heroes.Count && k < sp.Serving.Length; k++)
            {
                var row = heroes[k];
                var h = Teams.At(s, player, sp.Serving[k]);
                string name = d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "Hero";
                row.Name.text = (k + 1) + ". " + name + " — " + h.Purse / 1000 + " gold";
                int next = ShopSystem.NextWanted(s, d, h, false);
                var detail = new StringBuilder("Owns: ");
                if (h.Items.Count == 0) detail.Append("nothing");
                for (int i = 0; i < h.Items.Count; i++) detail.Append(i > 0 ? ", " : "").Append(d.shop.items[h.Items[i]].name);
                if (h.Items.Count > 0) detail.Append(" (").Append(HeroEffect(d, h)).Append(")");
                detail.Append("\nWants: ");
                if (next < 0) detail.Append(h.Items.Count >= d.shop.heroSlots ? "nothing, all " + d.shop.heroSlots + " slots full" : "nothing more");
                else
                {
                    var it = d.shop.items[next];
                    detail.Append(it.name).Append(" (").Append(it.price).Append(" gold)");
                    if (sp.Shelf.Contains(next)) detail.Append(h.Purse >= it.price * 1000 ? ", on the shelf" : ", on the shelf, saving up");
                }
                row.Detail.text = detail.ToString();
                bool upOn = !blocked && k > 0, downOn = !blocked && k < sp.Serving.Length - 1;
                if (row.Up.enabledSelf != upOn) row.Up.SetEnabled(upOn);
                if (row.Down.enabledSelf != downOn) row.Down.SetEnabled(downOn);
            }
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
            return parts.Count == 0 ? "no effect" : string.Join(", ", parts);
        }

        static string HeroEffect(GameDefs d, HeroState h)
        {
            var sum = new ShopItemDef
            {
                damage = ShopSystem.DamageBonus(d, h), hp = ShopSystem.HpBonus(d, h), speed = ShopSystem.SpeedBonus(d, h),
                attackSpeedPercent = ShopSystem.AttackSpeedPercent(d, h), regenPercent = ShopSystem.RegenPercent(d, h),
                cooldownPercent = ShopSystem.CooldownPercent(d, h), towerDamagePercent = ShopSystem.TowerDamagePercent(d, h),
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
