using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's town board (B, or the Board button; owner, 25 Dec): the build bar's four tabs, and under each one a card
    /// for every kind of building the player has built. A card is its picture with how many there are, its name beside it and
    /// under the name its upgrades as buttons with their price; what an upgrade does is said on hover. A greyed button says why.
    /// Buildings of one kind take their next level together, as many as can be paid for. An upgrade that is another choice for
    /// each building (the Watchtowers') is one button that goes from one to the next (<see cref="UpgradeWalk"/>).
    /// The pointer on a card lights up those buildings on the map; a click on its picture goes there, one after the other.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StreamBoard : IHudPart
    {
        public const string WindowName = "town-board";
        const int RefreshTicks = 5;
        // Cards for more than one def: the towers on the trails, and the Town Wall with its gates.
        const int TrailTowers = -1, TownWall = -2;

        /// <summary>Whether the board is open; the Board button and B flip it.</summary>
        public static bool Open { get; private set; }
        public static void Toggle() { SetOpen(!Open); }
        public static void SetOpen(bool on) { Open = on; if (on) UpgradeWalk.Stop(); }

        /// <summary>Esc: leaves the choosing of upgrades or closes the board, and says whether it did.</summary>
        public static bool CloseOnEscape()
        {
            if (UpgradeWalk.Stop()) return true;
            bool was = Open; Open = false; return was;
        }

        /// <summary>A button that buys: its word and its price, a lock while it cannot be bought yet, the effect or the reason on hover.</summary>
        internal sealed class Buy
        {
            public readonly Button Button;
            readonly Label text;
            readonly PriceTag price = new PriceTag("tb-buy__price");
            readonly VisualElement locked, fill;
            long tipKey = long.MinValue;

            public Buy(VisualElement parent, string name, System.Action click)
            {
                Button = new Button(click) { name = name, focusable = false };
                Button.ClearClassList();
                Button.AddToClassList("tb-buy");
                fill = HudArt.Box("tb-buy__fill", Button); // behind the words
                fill.style.display = DisplayStyle.None;
                locked = HudArt.Icon("icon-i-lock", "tb-buy__lock");
                Button.Add(locked);
                text = HudArt.Text("", "tb-buy__text", Button);
                Button.Add(price);
                parent.Add(Button);
            }

            /// <summary>A running job: its word and how far it is, and the button fills up from the left.</summary>
            public void Run(string word, int percent)
            {
                Show(word + ": " + percent + "%", new TechPrice(), false, false, false);
                fill.style.width = Length.Percent(percent);
                fill.style.display = DisplayStyle.Flex;
            }

            public void Show(string word, TechPrice p, bool priced, bool on, bool lockIt)
            {
                fill.style.display = DisplayStyle.None;
                PanelKit.Set(text, word);
                if (priced) price.Set(p.Wood, p.Gold, 0, p.Stone);
                price.style.display = priced ? DisplayStyle.Flex : DisplayStyle.None;
                if (Button.enabledSelf != on) Button.SetEnabled(on);
                locked.EnableInClassList("hidden", on || !lockIt);
            }

            /// <summary>Whether the hover words have to be made again.</summary>
            public bool TipIsOld(long key) { if (key == tipKey) return false; tipKey = key; return true; }
        }

        sealed class Card
        {
            public int Key, Tab, Order, Looked;
            public int Rows = 2; // how high it is, about: lines of buttons under its name
            public bool Fresh = true; // not filled in yet
            public VisualElement Box;
            public Label Count, Level;
            public Buy LevelUp, Walk, Repair;
            public VisualElement Trails, Own;             // the soldiers' trail; what only this building can do
            public readonly List<Button> TrailButtons = new List<Button>();
            public Button Priority;
            public MarketPanel Market;
            public readonly List<BuildingAction> Actions = new List<BuildingAction>();
            public readonly List<Button> ActionButtons = new List<Button>();
            public string ActionKey; // null: not asked yet; asking makes garbage, so one card a refresh does
            public readonly List<Buy> Upgrades = new List<Buy>();
            public readonly List<int> UpgradeIds = new List<int>();
            public readonly List<int> Ids = new List<int>(); // the buildings it stands for, in the order they were placed
        }

        MatchRunner runner;
        PlacementController placement;
        OverlayView overlay;
        UpgradeWalk walk;
        VisualElement window;
        VisualElement grid; // three cards to a row, all of a row as high as its highest, so every edge lines up
        Label empty;
        Buy repairAll, repairTab;
        VisualElement allHere;
        readonly List<Button> allHereButtons = new List<Button>();
        readonly List<int> every = new List<int>();
        readonly List<Button> tabs = new List<Button>();
        readonly Dictionary<int, Card> cards = new Dictionary<int, Card>();
        readonly List<Card> now = new List<Card>(), shown = new List<Card>();
        readonly List<int> group = new List<int>(), into = new List<int>();
        readonly ActionContext context = new ActionContext();
        Card hovered;
        int tab, turn, aheadTick, shownTick = int.MinValue;
        bool wasOpen, half;
        Match boundTo;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Open = false;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            overlay = runner.GetComponent<OverlayView>();
            var old = root.Q(WindowName);
            if (old != null) old.RemoveFromHierarchy();
            var hud = root.Q("hud") ?? root;
            window = new VisualElement { name = WindowName, pickingMode = PickingMode.Position };
            PanelKit.Frame(window);

            var head = HudArt.Box("tb-head", window);
            var star = new DrawnIcon("sheriff", HudArt.Brass);
            star.AddToClassList("tb-head__star");
            head.Add(star);
            HudArt.Text("Town board", "pn-title tb-head__title", head, "town-board-title");
            // What is for the whole town: repairs, and (under the tabs) every new soldier onto one trail.
            var tools = HudArt.Box("tb-tools", head);
            repairAll = new Buy(tools, "board-repair-all", () => Repair(-1));
            repairTab = new Buy(tools, "board-repair-tab", () => Repair(tab));
            var close = new Button(() => Open = false) { name = "board-close", focusable = false };
            close.ClearClassList();
            close.AddToClassList("tb-close");
            HudArt.Text("Close (B)", "tb-close__text", close);
            head.Add(close);

            var row = HudArt.Box("tb-tabs", window);
            tabs.Clear();
            for (int t = 0; t < BuildBar.CoreTabs.Length; t++)
            {
                int index = t;
                var b = new Button(() => Select(index)) { name = "board-tab-" + BuildBar.CoreTabs[t].ToLowerInvariant(), focusable = false };
                b.ClearClassList();
                b.AddToClassList("tb-tab");
                HudArt.Text(BuildBar.CoreTabs[t], "tb-tab__name", b);
                HudArt.Text("F" + (t + 1), "tb-tab__key", b);
                row.Add(b);
                tabs.Add(b);
            }
            allHere = HudArt.Box("tb-allhere", window, "board-all-here");
            HudArt.Text("Every new soldier to one trail:", "tb-allhere__word", allHere);
            allHereButtons.Clear();
            for (int l = 0; l < 3; l++)
            {
                int lane = l;
                allHereButtons.Add(Small(allHere, "board-all-here-" + l, StreamControls.TrailWord(l, 3), () => { if (Blocked()) return; runner.Enqueue(new SendAll { Player = runner.HumanPlayer, Lane = lane }); Again(); }));
            }
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "board-cards", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("tb-scroll");
            window.Add(scroll);
            scroll.contentContainer.AddToClassList("tb-grid");
            grid = scroll.contentContainer;
            empty = HudArt.Text("Nothing built here yet", "tb-empty", window, "board-empty");

            HoverCard.Tooltips(window);
            window.style.display = DisplayStyle.None;
            hud.Add(window);
            WindowFrame.Attach(window);
            walk = new UpgradeWalk(hud, runner);
            Forget();
        }

        static Button Small(VisualElement parent, string name, string word, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("tb-small");
            HudArt.Text(word, "tb-small__text", b);
            parent.Add(b);
            return b;
        }

        // Another match: other buildings, and maybe other numbers for them.
        void Forget()
        {
            grid.Clear();
            cards.Clear(); shown.Clear();
            hovered = null;
            shownTick = int.MinValue;
        }

        void Select(int index)
        {
            tab = index;
            Hover(null);
            shownTick = int.MinValue;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (window == null || m == null) return;
            if (boundTo != m) { boundTo = m; UpgradeWalk.Stop(); Forget(); }
            var s = m.State;
            bool on = Stream.On(s) && s.Winner == Winner.None;
            if (on) Keys();
            bool shows = on && Open;
            var display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (window.style.display.value != display) window.style.display = display;
            if (!shows && hovered != null) Hover(null);
            PanelKit.Runner = runner;
            walk.Refresh(on);
            if (!shows) { wasOpen = false; if (on) MakeAhead(s, m.Defs, runner.HumanPlayer); return; }
            if (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            bool all = shownTick == int.MinValue || !wasOpen; // just opened, turned or clicked
            wasOpen = true;
            shownTick = s.Tick;
            for (int t = 0; t < tabs.Count; t++) tabs[t].EnableInClassList("current", t == tab);
            Sort(s, m.Defs, runner.HumanPlayer);
            bool blocked = placement != null && placement.InputBlocked;
            turn = shown.Count > 0 ? (turn + 1) % shown.Count : 0;
            half = !half; // every card once a second, half of them at a time
            for (int i = 0; i < shown.Count; i++)
                if (all || i == turn || shown[i].Fresh || i % 2 == 0 == half) Fill(s, m.Defs, runner.HumanPlayer, shown[i], blocked, all || i == turn);
            FillTools(s, m.Defs, runner.HumanPlayer, blocked);
            if (hovered != null && overlay != null) overlay.Light(hovered.Ids); // one more built, one fallen
        }

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null || (placement != null && placement.InputBlocked)) return;
            var panel = window.panel;
            if (panel != null && panel.focusController.focusedElement is TextField) return;
            if (kb.bKey.wasPressedThisFrame) { Toggle(); shownTick = int.MinValue; }
            // The bar's own keys: both turn to the same tab.
            for (int t = 0; Open && t < tabs.Count; t++) if (kb[Key.F1 + t].wasPressedThisFrame) Select(t);
        }

        // ---- Which cards there are ----

        static int KeyOf(MatchState s, GameDefs d, Building b)
        {
            return Walls.IsPieceDef(s, b.Def) ? TownWall : d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].id != Placement.TownHallId ? TrailTowers : b.Def;
        }

        // While the board is closed one card at a time is made for what has been built, so the first opening does not stutter.
        void MakeAhead(MatchState s, GameDefs d, int me)
        {
            if (s.Tick < aheadTick + RefreshTicks && s.Tick >= aheadTick) return;
            aheadTick = s.Tick;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || b.Hp <= 0 || !b.Complete) continue;
                int key = KeyOf(s, d, b);
                if (cards.ContainsKey(key)) continue;
                cards[key] = Make(d, key, b.Def);
                return;
            }
        }

        // Puts every finished building of the player on its card and lays out the open tab's.
        void Sort(MatchState s, GameDefs d, int me)
        {
            foreach (var card in cards.Values) card.Ids.Clear();
            foreach (var b in s.Buildings)
            {
                if (b.Owner != me || b.Hp <= 0 || !b.Complete) continue;
                int key = KeyOf(s, d, b);
                if (!cards.TryGetValue(key, out var card)) cards[key] = card = Make(d, key, b.Def);
                card.Ids.Add(b.Id);
            }
            now.Clear();
            foreach (var card in cards.Values) if (card.Tab == tab && card.Ids.Count > 0) now.Add(card);
            now.Sort((a, b) => a.Rows != b.Rows && a.Order >= 0 && b.Order >= 0 ? b.Rows - a.Rows : a.Order - b.Order); // cards of one height stand together
            empty.EnableInClassList("hidden", now.Count > 0);
            bool same = now.Count == shown.Count;
            for (int i = 0; same && i < now.Count; i++) same = now[i] == shown[i];
            if (same) return;
            grid.Clear();
            shown.Clear();
            foreach (var card in now) { shown.Add(card); grid.Add(card.Box); }
            if (hovered != null && !shown.Contains(hovered)) Hover(null);
        }

        Card Make(GameDefs d, int key, int def)
        {
            string id = d.buildings[def].id, name = key == TownWall ? "Town Wall" : key == TrailTowers ? "Trail towers" : d.buildings[def].name;
            var card = new Card { Key = key, Tab = Mathf.Max(0, BuildBar.TabOf(BuildBar.CoreTabs, d.buildings[def].category)) };
            // The hall first, then as in the bar, the towers on the trails and the wall last.
            card.Order = id == Placement.TownHallId ? -1 : key < 0 ? 100000 - key : BuildBar.Group(d, def) * 1000 + def;
            card.Box = HudArt.Box("tb-card", null, "board-card-" + (key == TownWall ? "townwall" : key == TrailTowers ? "trailtowers" : id));
            card.Box.pickingMode = PickingMode.Position;
            card.Box.RegisterCallback<PointerEnterEvent>(_ => Hover(card));
            card.Box.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == card) Hover(null); });

            var picture = new Button(() => GoTo(card)) { focusable = false };
            picture.ClearClassList();
            picture.AddToClassList("tb-card__picture");
            picture.Add(new DrawnIcon(key == TownWall ? "wall" : key == TrailTowers ? "stat-tower" : BuildingIcons.Key(d, def), HudArt.Cream));
            card.Count = HudArt.Text("", "tb-card__count", picture);
            card.Box.Add(picture);

            var side = HudArt.Box("tb-card__side", card.Box);
            var line = HudArt.Box("tb-card__line", side);
            HudArt.Text(name, "tb-card__name", line);
            card.Level = HudArt.Text("", "tb-card__level", line);
            if (key >= 0 && d.buildings[def].workers > 0) card.Priority = Small(line, "board-priority-" + id, "☆", () => Mark(card));

            // Its own next step: the hall's, the wall's, the building's level. The Hero Shop has none.
            bool shop = d.shop != null && d.shop.building != null && d.shop.building.id == id;
            if (key != TrailTowers && !shop) card.LevelUp = new Buy(side, id == Placement.TownHallId ? "board-hall-up" : "board-level-" + (key == TownWall ? "townwall" : id), () => LevelUp(card));
            TownTech.UpgradesOf(d, def, into);
            if (shop) card.Walk = null;
            if (shop) Small(HudArt.Box("tb-row", side), "board-open-shop", "Open the shop (G)", () => { if (Blocked() || card.Ids.Count == 0) return; Open = false; placement.Select(card.Ids[0]); });
            if (key >= 0 && into.Count > 0) card.Walk = new Buy(side, "board-choose-" + id, () => { if (!Blocked()) { Open = false; Hover(null); walk.Start(def); } });
            var list = d.houseRules.stream.upgrades;
            for (int i = 0; i < list.Count && key < 0; i++)
            {
                if (list[i].stat.StartsWith("tower") != (key == TrailTowers)) continue;
                int upgrade = i;
                card.Upgrades.Add(new Buy(side, "board-buy-" + list[i].id, () => { if (Blocked()) return; runner.Enqueue(new BuyUpgrade { Player = runner.HumanPlayer, Upgrade = upgrade }); Again(); }));
                card.UpgradeIds.Add(i);
            }
            // Its soldiers' trail, its Priority, its trades and what else its own card offers.
            if (!string.IsNullOrEmpty(d.buildings[def].unlocksUnit) && key >= 0)
            {
                card.Trails = HudArt.Box("tb-row", side);
                for (int l = 0; l < 4; l++)
                {
                    int button = l;
                    card.TrailButtons.Add(Small(card.Trails, "board-trail-" + id + "-" + l, "", () => Trail(card, button)));
                }
            }
            if (id == MarketSystem.MarketId) card.Market = new MarketPanel(HudArt.Box("tb-market", side), runner, placement);
            if (key >= 0) card.Own = HudArt.Box("tb-row", side);
            card.Rows += card.Upgrades.Count + (card.Walk != null ? 1 : 0) + (card.Trails != null ? 1 : 0) + (card.Market != null ? 3 : 0);
            if (id != Placement.TownHallId) card.Repair = new Buy(side, "board-repair-" + (key == TownWall ? "townwall" : key == TrailTowers ? "trailtowers" : id), () => Repair(card));
            return card;
        }

        void Hover(Card card)
        {
            if (hovered != null) hovered.Box.RemoveFromClassList("tb-card--lit");
            hovered = card;
            if (card != null) card.Box.AddToClassList("tb-card--lit");
            if (overlay != null) overlay.Light(card != null ? card.Ids : null);
        }

        // The next one of its buildings each time.
        void GoTo(Card card)
        {
            if (card.Ids.Count == 0) return;
            int id = card.Ids[card.Looked++ % card.Ids.Count];
            var b = runner.Match.State.Buildings.Find(x => x.Id == id);
            if (b != null) MatchNews.Look(WorldSpace.TileCenter(b.Origin));
        }

        // ---- What a card says ----

        void Fill(MatchState s, GameDefs d, int me, Card card, bool blocked, bool own)
        {
            card.Fresh = false;
            int n = card.Key == TownWall ? 1 : card.Ids.Count;
            PanelKit.Set(card.Count, n > 1 ? "×" + n : "");
            card.Count.EnableInClassList("hidden", n < 2);
            if (card.Key == TownWall) FillWall(s, d, me, card, blocked);
            else if (card.Key >= 0 && d.buildings[card.Key].id == Placement.TownHallId) FillHall(s, d, me, card, blocked);
            else if (card.LevelUp != null) FillLevel(s, d, me, card, blocked);
            for (int i = 0; i < card.Upgrades.Count; i++) FillUpgrade(s, d, me, card.Upgrades[i], card.UpgradeIds[i], blocked);
            if (card.Walk != null) walk.FillButton(s, d, me, card.Walk, card.Key, blocked);
            if (card.Trails != null) FillTrails(s, card, blocked);
            if (card.Priority != null) FillPriority(s, card, blocked);
            if (card.Market != null) card.Market.Show(runner.Match, s.Buildings.Find(x => x.Id == card.Ids[0]));
            if (card.Own != null && (own || card.ActionKey == null)) FillOwn(s, d, me, card, blocked);
            if (card.Repair != null)
            {
                // Only while something is damaged: a town in good shape has no repair buttons.
                bool hurt = FillRepair(s, d, me, card.Repair, "Repair", card.Key == TownWall ? none : card.Ids, card.Key == TownWall, blocked);
                card.Repair.Button.style.display = hurt ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        static readonly List<int> none = new List<int>();

        // The two repair buttons for many buildings, and on the Military tab every new soldier onto one trail.
        void FillTools(MatchState s, GameDefs d, int me, bool blocked)
        {
            Gather(-1, out bool wall);
            FillRepair(s, d, me, repairAll, "Repair everything", every, wall, blocked);
            Gather(tab, out wall);
            FillRepair(s, d, me, repairTab, "Repair " + BuildBar.CoreTabs[tab], every, wall, blocked);
            bool soldiers = BuildBar.CoreTabs[tab] == "Military" && StreamOrders.SoldierBuildings(s, me).Count > 0;
            allHere.style.display = soldiers ? DisplayStyle.Flex : DisplayStyle.None;
            if (!soldiers) return;
            int wait = s.HouseRules.AllWait[me], lanes = Lanes.Count(s.Map);
            for (int l = 0; l < allHereButtons.Count; l++)
            {
                var b = allHereButtons[l];
                b.style.display = l < lanes ? DisplayStyle.Flex : DisplayStyle.None;
                bool heroes = l == BattleTwists.HeroTrail(s), may = wait <= 0 && !blocked && !heroes;
                if (b.enabledSelf != may) b.SetEnabled(may);
                b.tooltip = heroes ? "This trail is for heroes only" : wait > 0 ? "Again in " + (wait + 9) / 10 + " s" : "For " + d.houseRules.stream.allTicks / 10 + " s every new soldier takes this trail, none the others";
            }
        }

        // The buildings of a tab's cards (-1: of all), into `every`; the wall apart, since it is mended whole.
        void Gather(int ofTab, out bool wall)
        {
            every.Clear();
            wall = false;
            foreach (var card in cards.Values)
            {
                if ((ofTab >= 0 && card.Tab != ofTab) || card.Ids.Count == 0) continue;
                if (card.Key == TownWall) wall = true; else every.AddRange(card.Ids);
            }
        }

        // True when anything among them is damaged.
        static bool FillRepair(MatchState s, GameDefs d, int me, Buy buy, string word, List<int> ids, bool wall, bool blocked)
        {
            var list = StreamOrders.Repair(s, d, me, ids, wall, out var price, out bool hurt);
            buy.Show(word, price, list.Count > 0, list.Count > 0 && !blocked, false);
            buy.Button.tooltip = list.Count > 0 ? "The worst damaged first, as many as you can pay for" : hurt ? "Not enough wood, stone or gold, or repaired a moment ago" : "Nothing is damaged";
            return hurt;
        }

        void Repair(int ofTab)
        {
            if (Blocked()) return;
            Gather(ofTab, out bool wall);
            Send(every, wall);
        }

        void Repair(Card card) { if (!Blocked()) Send(card.Key == TownWall ? none : card.Ids, card.Key == TownWall); }

        void Send(List<int> ids, bool wall)
        {
            StreamControls.Send(runner, StreamOrders.Repair(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, ids, wall, out _, out _));
            Again();
        }

        static int LaneOf(int button, int lanes) { return button >= 3 ? lanes : button; }

        void FillTrails(MatchState s, Card card, bool blocked)
        {
            int lanes = Lanes.Count(s.Map), shared = StreamOrders.SharedLane(s, card.Ids);
            for (int l = 0; l < card.TrailButtons.Count; l++)
            {
                var b = card.TrailButtons[l];
                int lane = LaneOf(l, lanes);
                b.style.display = (l >= 3 ? lanes > 1 : l < lanes) ? DisplayStyle.Flex : DisplayStyle.None;
                PanelKit.Set(b.Q<Label>(), StreamControls.TrailWord(lane, lanes));
                b.EnableInClassList("current", shared == lane);
                if (b.enabledSelf == blocked) b.SetEnabled(!blocked);
                b.tooltip = lane >= lanes ? "Its soldiers share all trails" : "Its soldiers go down the " + StreamActions.LaneName(lane);
            }
        }

        void Trail(Card card, int button)
        {
            if (Blocked()) return;
            var s = runner.Match.State;
            StreamControls.Send(runner, StreamOrders.SetLane(s, runner.HumanPlayer, card.Ids, LaneOf(button, Lanes.Count(s.Map))));
            Again();
        }

        bool AllMarked(MatchState s, Card card) { foreach (var b in s.Buildings) if (!b.Priority && card.Ids.Contains(b.Id)) return false; return true; }

        void FillPriority(MatchState s, Card card, bool blocked)
        {
            bool marked = AllMarked(s, card);
            PanelKit.Set(card.Priority.Q<Label>(), marked ? "★" : "☆");
            card.Priority.EnableInClassList("current", marked);
            if (card.Priority.enabledSelf == blocked) card.Priority.SetEnabled(!blocked);
            card.Priority.tooltip = "Priority: gets its workers before your other buildings";
        }

        void Mark(Card card)
        {
            if (Blocked()) return;
            bool on = !AllMarked(runner.Match.State, card);
            foreach (int id in card.Ids) runner.Enqueue(new SetPriority { Player = runner.HumanPlayer, BuildingId = id, On = on });
            Again();
        }

        // Whatever else the building's own card offers (the train's trail, a Meeting House's boons, the Hags' book, striking
        // camp), for the building the card showed last, so nothing is to be had only by a click on the map.
        void FillOwn(MatchState s, GameDefs d, int me, Card card, bool blocked)
        {
            int at = card.Looked > 0 ? (card.Looked - 1) % card.Ids.Count : 0;
            var b = s.Buildings.Find(x => x.Id == card.Ids[at]);
            if (b == null) return;
            var c = new ActionContext { S = s, D = d, B = b, Player = me, Runner = runner, Placement = placement };
            card.Actions.Clear();
            string key = "";
            foreach (var a in BuildingActions.For(c))
                if (!OnTheCard(a.Name)) { card.Actions.Add(a); key += a.Name + "|"; }
            if (key != card.ActionKey)
            {
                card.ActionKey = key;
                card.Own.Clear();
                card.ActionButtons.Clear();
                for (int i = 0; i < card.Actions.Count; i++)
                {
                    int index = i;
                    var a = card.Actions[i];
                    string word = a.Name.StartsWith("train-lane-") ? a.Cost() : char.ToUpperInvariant(a.What[0]) + a.What.Substring(1);
                    card.ActionButtons.Add(Small(card.Own, "board-" + a.Name, word, () => { if (Blocked() || card.Actions[index].Run == null) return; card.Actions[index].Run(); Again(); }));
                }
            }
            for (int i = 0; i < card.Actions.Count; i++)
            {
                string why = card.Actions[i].Blocked();
                bool on = why.Length == 0 && !blocked;
                if (card.ActionButtons[i].enabledSelf != on) card.ActionButtons[i].SetEnabled(on);
                card.ActionButtons[i].EnableInClassList("current", why == "Done");
                card.ActionButtons[i].tooltip = why.Length > 0 && why != "Done" ? why : card.Actions[i].Title();
            }
        }

        // What the cards have buttons of their own for; Demolish is in the bottom bar.
        static bool OnTheCard(string action)
        {
            return action == "buy-level" || action == "buy-tier" || action == "buy-town-wall" || action == "repair-town-wall" || action == "econ-repair-tower"
                || action == DemolishActions.DemolishName || action == DemolishActions.CancelName || action.StartsWith("buy-upgrade-") || action.StartsWith("send-");
        }

        void FillHall(MatchState s, GameDefs d, int me, Card card, bool blocked)
        {
            int tier = TownTech.HallTier(s, me);
            PanelKit.Set(card.Level, "Lv " + tier);
            if (tier >= TownTech.MaxTier(d)) { card.LevelUp.Show("Top level", new TechPrice(), false, false, false); return; }
            var e = TownTech.Entry(s, card.Ids[0]);
            if (e != null && e.Job == TechJob.Tier) { card.LevelUp.Run(TownTech.TierName(d, tier + 1), Percent(e)); return; }
            string why = BuyPanel.HallBlocked(s, d, me);
            bool waits = TownTech.HallWaits(s, me);
            card.LevelUp.Show(waits ? BuyPanel.InLine(s, d, me) : "Grow to " + TownTech.TierName(d, tier + 1), BountyBoard.Price(s, me, TownTech.TierPrice(d, tier + 1)), !waits, why.Length == 0 && !blocked, true);
            string hint = BuyPanel.HallHint(s, d, me);
            card.LevelUp.Button.tooltip = why.Length > 0 ? why : hint.Length > 0 ? hint : "More ground to build on, higher levels for your buildings, and one more perk";
        }

        // The buildings of the kind that stand lowest and are free to rise.
        int Lowest(MatchState s, Card card, out BuildingTech busy, out int top)
        {
            int low = int.MaxValue;
            top = 1;
            busy = null;
            group.Clear();
            foreach (int id in card.Ids)
            {
                var e = TownTech.Entry(s, id);
                int level = e == null ? 1 : e.Level;
                top = Mathf.Max(top, level);
                if (e != null && e.Job != TechJob.None) { if (e.Job == TechJob.Level) busy = e; continue; }
                if (level < low) { low = level; group.Clear(); }
                if (level == low) group.Add(id);
            }
            return low;
        }

        // Buildings of one kind at different levels: how many stand at each, "1 at Lv 1, 2 at Lv 3". The button raises the lowest.
        static string Mixed(MatchState s, Card card)
        {
            string text = "";
            for (int level = 1; level <= 9; level++)
            {
                int n = 0;
                foreach (int id in card.Ids) { var e = TownTech.Entry(s, id); if ((e == null ? 1 : e.Level) == level) n++; }
                if (n > 0) text += (text.Length > 0 ? " · " : "") + n + "×Lv" + level;
            }
            return text;
        }

        void FillLevel(MatchState s, GameDefs d, int me, Card card, bool blocked)
        {
            int low = Lowest(s, card, out var busy, out int top);
            int least = busy != null ? Mathf.Min(low, busy.Level) : Mathf.Min(low, top);
            PanelKit.Set(card.Level, least < top ? Mixed(s, card) : "Lv " + top);
            if (group.Count == 0 || low >= d.tech.maxLevel)
            {
                if (busy != null) card.LevelUp.Run("Level " + busy.JobWhat, Percent(busy));
                else card.LevelUp.Show(group.Count == 0 ? "Being upgraded" : "Top level", new TechPrice(), false, false, false);
                card.LevelUp.Button.tooltip = "";
                return;
            }
            var ups = StreamOrders.LevelUp(s, d, me, group);
            var one = StreamOrders.LevelPrice(s, d, me, group[0]);
            var price = one;
            if (ups.Count > 0)
            {
                price = new TechPrice();
                foreach (var c in ups) { var p = StreamOrders.LevelPrice(s, d, me, ((BuyLevel)c).BuildingId); price.Wood += p.Wood; price.Stone += p.Stone; price.Gold += p.Gold; }
            }
            card.LevelUp.Show("Level " + (low + 1) + (ups.Count > 1 ? " ×" + ups.Count : ""), price, true, ups.Count > 0 && !blocked, true);
            var r = TownTech.CheckLevel(s, d, me, group[0]);
            var pl = s.Players[me];
            long key = ((ups.Count * 1000L + group.Count) * 100 + low) * 100 + (int)r;
            if (ups.Count == 0) key = -((key * 100003 + pl.Wood / 1000) * 1009 + pl.Stone / 1000) * 1009 - pl.Gold / 1000;
            if (!card.LevelUp.TipIsOld(key)) return;
            var b = s.Buildings.Find(x => x.Id == group[0]);
            if (ups.Count == 0) card.LevelUp.Button.tooltip = BuyPanel.Reason(r, s, d, me, group[0], one, low + 1);
            else card.LevelUp.Button.tooltip = (group.Count > 1 ? ups.Count + " of " + group.Count + " at the lowest level, as many as you can pay for. Each: " : "") + BuyPanel.LevelEffect(s, d, b, low);
        }

        void FillWall(MatchState s, GameDefs d, int me, Card card, bool blocked)
        {
            var f = FortSystem.Side(s, me);
            if (f == null || d.fort == null) return;
            var levels = d.fort.wallLevels;
            PanelKit.Set(card.Level, f.Level > 0 ? levels[f.Level - 1].name : "");
            if (f.Pending != 0) { card.LevelUp.Run(levels[f.Pending - 1].name, 100 - f.JobTicks * 100 / Mathf.Max(1, FortSystem.LevelPrice(d, f.Pending).Ticks)); return; }
            if (f.Level >= FortSystem.MaxLevel(d)) { card.LevelUp.Show("Top level", new TechPrice(), false, false, false); return; }
            var r = f.Level == 0 ? FortSystem.CheckBuy(s, d, me) : FortSystem.CheckUpgrade(s, d, me);
            var price = FortSystem.LevelPrice(d, f.Level + 1);
            card.LevelUp.Show(levels[f.Level].name, price, true, r == FortResult.Ok && !blocked, r != FortResult.Busy);
            context.S = s; context.D = d; context.Player = me; context.Runner = runner; context.Placement = placement;
            card.LevelUp.Button.tooltip = r == FortResult.Ok ? levels[f.Level].text : FortActions.Reason(context, r, price, f.Level + 1);
        }

        void FillUpgrade(MatchState s, GameDefs d, int me, Buy buy, int upgrade, bool blocked)
        {
            var u = d.houseRules.stream.upgrades[upgrade];
            bool done = StreamUpgrades.Done(s, me, upgrade);
            var job = StreamUpgrades.Job(s, me);
            if (job != null && job.Upgrade != upgrade) job = null;
            var r = StreamUpgrades.Check(s, d, me, upgrade);
            var price = new TechPrice { Wood = u.costWood, Stone = u.costStone, Gold = u.costGold };
            string word = done ? u.name + ": done" : u.name;
            if (job != null && !done) buy.Run(u.name, 100 - job.Ticks * 100 / Mathf.Max(1, u.ticks));
            else buy.Show(word, price, !done, r == UpgradeResult.Ok && !blocked, !done);
            buy.Button.EnableInClassList("tb-buy--done", done);
            buy.Button.tooltip = r == UpgradeResult.Ok || done || job != null ? u.text : Why(s, d, me, r, u);
        }

        static string Why(MatchState s, GameDefs d, int me, UpgradeResult r, StreamUpgrade u)
        {
            switch (r)
            {
                case UpgradeResult.Busy: return "One at a time: another one is under way";
                case UpgradeResult.NeedsLevel: return "Needs Town Hall level " + u.needsLevel + " (" + TownTech.TierName(d, u.needsLevel) + ")";
                case UpgradeResult.NeedsEarlier: return "Needs the one before it";
                case UpgradeResult.CannotAfford: return GameCards.Short(s.Players[me], u.costWood, u.costGold, u.costStone);
                default: return "Not here";
            }
        }

        static int Percent(BuildingTech e) { return e.JobTotal > 0 ? e.JobTicks * 100 / e.JobTotal : 0; }

        /// <summary>Whom a workshop makes stronger, in words.</summary>
        public static string Schools(StreamWorkshop w) { return w.schools.Contains("help") ? "Helpers" : w.schools.Contains("magic") ? "Fighters and magic soldiers" : "Fighters"; }

        // ---- What the buttons do ----

        bool Blocked() { return runner.Match == null || (placement != null && placement.InputBlocked); }

        void Again() { wasOpen = false; shownTick = runner.Match.State.Tick - RefreshTicks + 1; } // the orders land on the next tick

        void LevelUp(Card card)
        {
            if (Blocked() || card.Ids.Count == 0) return;
            var s = runner.Match.State; var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            if (card.Key == TownWall) runner.Enqueue(FortSystem.WallLevel(s, me) == 0 ? (Command)new BuyTownWall { Player = me } : new UpgradeTownWall { Player = me });
            else if (d.buildings[card.Key].id == Placement.TownHallId) runner.Enqueue(new BuyHallTier { Player = me, Wait = true });
            else { Lowest(s, card, out _, out _); StreamControls.Send(runner, StreamOrders.LevelUp(s, d, me, group)); }
            Again();
        }
    }
}
