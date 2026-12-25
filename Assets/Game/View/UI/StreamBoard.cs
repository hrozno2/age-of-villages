using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's town board (B, or the strip's Board button): one window at the right with two pages. Buildings:
    /// the Town Hall with its next step first (every level waits for it), then a row for every soldier building and workshop the player owns, with its name (a click shows it on the map), level, trail buttons, its next
    /// level and its next upgrade (the University's only), each with the price; over them one trail and "level up all" for the lot. Upgrades:
    /// every workshop level and, once a University stands, its upgrades (soldier research went to the build board), one click each, greyed with the reason when it cannot be bought.
    /// Hidden in every other match.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StreamBoard : IHudPart
    {
        public const string WindowName = "town-board";
        const int RefreshTicks = 5;
        /// <summary>The rows made while the match loads; a town with more buildings makes the rest when the board shows them.</summary>
        const int RowsAhead = 16;

        /// <summary>Whether the board is open; the strip's button and B flip it.</summary>
        public static bool Open { get; private set; }
        public static void Toggle() { Open = !Open; }
        public static void SetOpen(bool on) { Open = on; }
        /// <summary>Opens the board on its Buildings page, whatever page was read last.</summary>
        public static void ShowBuildings() { Open = true; upgradesShown = false; }

        /// <summary>Esc: closes the board and says whether it was open.</summary>
        public static bool CloseOnEscape() { bool was = Open; Open = false; return was; }

        sealed class Line
        {
            public int Id, Upgrade = -1;
            public VisualElement Row, Trails;
            public Label Name;
            public readonly List<Button> Lanes = new List<Button>();
            public Button Level, Up;
            public Label LevelText, UpText;
            public PriceTag LevelPrice, UpPrice;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement window, buildingsPage, upgradesPage, rows, upRows, university;
        Button tabBuildings, tabUpgrades;
        readonly List<Button> allLanes = new List<Button>();
        Button allLevel;
        Label allLevelText, allWhy;
        PriceTag allPrice;
        Label hallName, hallText, hallWhy, trailHead, universityHead;
        Button hallUp;
        PriceTag hallPrice;
        readonly List<Line> lines = new List<Line>(), upLines = new List<Line>();
        static bool upgradesShown;
        int shownTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Open = upgradesShown = false;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var old = root.Q(WindowName);
            if (old != null) old.RemoveFromHierarchy();
            window = StreamControls.Panel(WindowName);
            var w = window.style;
            w.position = Position.Absolute; w.top = 106; w.right = 8; w.width = 620; w.bottom = 236;
            w.paddingLeft = w.paddingRight = 8; w.paddingTop = 6; w.paddingBottom = 6;

            var head = StreamControls.Row(window);
            head.style.marginTop = 0; head.style.flexShrink = 0;
            var title = StreamControls.Word("Town board", 18, head, "town-board-title");
            title.style.color = HudArt.Brass; title.style.unityFontStyleAndWeight = FontStyle.Bold; title.style.marginRight = 12;
            tabBuildings = StreamControls.Small(head, "board-tab-buildings", "Buildings", () => { upgradesShown = false; shownTick = int.MinValue; });
            tabUpgrades = StreamControls.Small(head, "board-tab-upgrades", "Upgrades", () => { upgradesShown = true; shownTick = int.MinValue; });
            var gap = new VisualElement(); gap.style.flexGrow = 1; head.Add(gap);
            StreamControls.Small(head, "board-close", "Close (B)", () => Open = false);

            buildingsPage = new VisualElement { name = "board-buildings" };
            buildingsPage.style.flexGrow = 1; buildingsPage.style.flexShrink = 1;
            window.Add(buildingsPage);
            var hall = StreamControls.Row(buildingsPage);
            hall.name = "board-hall";
            hall.style.flexShrink = 0;
            hallName = StreamControls.Word("", 14, hall, "board-hall-name");
            hallName.style.marginRight = 10; hallName.style.flexShrink = 0;
            hallUp = Priced(hall, "board-hall-up", out hallText, out hallPrice, () => { if (!Blocked()) { runner.Enqueue(new BuyHallTier { Player = runner.HumanPlayer, Wait = true }); Again(); } });
            hallUp.style.flexShrink = 0;
            hallWhy = Why(hall, "board-hall-why");
            hallWhy.style.flexShrink = 1; hallWhy.style.whiteSpace = WhiteSpace.Normal; hallWhy.style.marginLeft = 6;
            var all = StreamControls.Row(buildingsPage);
            all.style.flexShrink = 0;
            StreamControls.Word("All:", 14, all).style.width = 40;
            allLanes.Clear();
            for (int l = 0; l < 4; l++) { int lane = l; allLanes.Add(StreamControls.Small(all, "board-all-trail-" + l, "", () => AllTo(lane))); }
            allLevel = Priced(all, "board-level-all", out allLevelText, out allPrice, LevelAll);
            allLevel.style.marginLeft = 10;
            allWhy = Why(buildingsPage, "board-level-why");
            allWhy.style.flexShrink = 0;
            var cols = StreamControls.Row(buildingsPage);
            cols.style.flexShrink = 0;
            Head(cols, "Building", 166); trailHead = Head(cols, "Trail", 240); Head(cols, "Next level", 166);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "board-rows", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1; scroll.style.flexShrink = 1;
            buildingsPage.Add(scroll);
            rows = scroll.contentContainer;

            upgradesPage = new VisualElement { name = "board-upgrades" };
            upgradesPage.style.flexGrow = 1; upgradesPage.style.flexShrink = 1;
            window.Add(upgradesPage);
            var upScroll = new ScrollView(ScrollViewMode.Vertical) { name = "board-upgrade-rows", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            upScroll.style.flexGrow = 1; upScroll.style.flexShrink = 1;
            upgradesPage.Add(upScroll);
            upRows = upScroll.contentContainer;

            HoverCard.Tooltips(window);
            window.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(window);
            lines.Clear(); upLines.Clear();
            shownTick = int.MinValue;
            if (!Stream.On(runner.Match.State)) return;
            while (lines.Count < RowsAhead) AddLine();
            LayOutUpgrades(runner.Match.Defs);
        }

        // Why a closed button is closed.
        static Label Why(VisualElement parent, string name)
        {
            var l = StreamControls.Word("", 13, parent, name);
            l.style.color = new Color(1f, 0.62f, 0.5f);
            return l;
        }

        static Label Head(VisualElement row, string text, int width)
        {
            var l = StreamControls.Word(text, 13, row);
            l.style.width = width; l.style.color = HudArt.Brass;
            return l;
        }

        static Button Priced(VisualElement parent, string name, out Label text, out PriceTag price, System.Action click)
        {
            var bt = StreamControls.Small(parent, name, "", click);
            bt.style.flexWrap = Wrap.NoWrap;
            bt.Insert(0, HudArt.Icon("icon-i-lock", "board-lock"));
            text = bt.Q<Label>();
            price = new PriceTag();
            price.style.marginLeft = 4;
            bt.Add(price);
            return bt;
        }

        // A button that buys: open, or closed with a lock and a dim face (its reason is the tooltip); closed without a lock when there is nothing left to buy.
        static void SetBuy(Button bt, bool on, bool locked)
        {
            StreamControls.SetOn(bt, on, 0.5f);
            bt.Q(className: "board-lock").EnableInClassList("hidden", on || !locked);
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (window == null || m == null) return;
            var s = m.State;
            bool on = Stream.On(s) && s.Winner == Winner.None;
            if (on) Keys();
            bool shows = on && Open;
            window.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shows) return;
            if (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick) return;
            shownTick = s.Tick;
            buildingsPage.style.display = upgradesShown ? DisplayStyle.None : DisplayStyle.Flex;
            upgradesPage.style.display = upgradesShown ? DisplayStyle.Flex : DisplayStyle.None;
            tabBuildings.EnableInClassList("current", !upgradesShown);
            tabUpgrades.EnableInClassList("current", upgradesShown);
            var d = m.Defs;
            int me = runner.HumanPlayer;
            PanelKit.Runner = runner;
            if (upgradesShown) FillUpgrades(s, d, me); else FillBuildings(s, d, me);
        }

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null || (placement != null && placement.InputBlocked)) return;
            var panel = window.panel;
            if (panel != null && panel.focusController.focusedElement is TextField) return;
            if (kb.bKey.wasPressedThisFrame) { Open = !Open; shownTick = int.MinValue; }
        }

        // ---- Buildings ----

        // Every soldier building and workshop of ours, in the order they were placed.
        static List<int> Owned(MatchState s, GameDefs d, int me)
        {
            var ids = new List<int>();
            foreach (var b in s.Buildings)
                if (b.Owner == me && b.Hp > 0 && (Stream.LaneOf(s, b.Id) >= 0 || Sells(d.houseRules.stream, d.buildings[b.Def].id))) ids.Add(b.Id);
            return ids;
        }

        // Whether this kind of building has levels or upgrades that make soldiers stronger.
        static bool Sells(StreamRules r, string id)
        {
            foreach (var w in r.workshops) if (w.id == id) return true;
            foreach (var u in r.upgrades) if (u.building == id) return true;
            return false;
        }

        void FillBuildings(MatchState s, GameDefs d, int me)
        {
            var ids = Owned(s, d, me);
            while (lines.Count < ids.Count) AddLine();
            for (int i = 0; i < lines.Count; i++) Assign(lines[i], i < ids.Count ? ids[i] : 0);
            int lanes = Lanes.Count(s.Map);
            bool blocked = placement != null && placement.InputBlocked;
            var soldiers = StreamOrders.SoldierBuildings(s, me);
            int shared = Stream.IsHome(s, me) ? -1 : StreamOrders.SharedLane(s, soldiers);
            for (int l = 0; l < allLanes.Count; l++) LaneButton(allLanes[l], l, lanes, soldiers.Count > 0 && shared == (l >= 3 ? lanes : l), soldiers.Count > 0 && !blocked);
            int tier = TownTech.HallTier(s, me);
            var grow = TownTech.CheckTier(s, d, me);
            var cost = BountyBoard.Price(s, me, TownTech.TierPrice(d, tier + 1));
            hallName.text = TownTech.TierName(d, tier);
            hallText.text = grow == TechResult.MaxTier ? "The last level" : TownTech.HallWaits(s, me) ? BuyPanel.InLine(s, d, me) : "Grow to level " + (tier + 1);
            hallPrice.Set(cost.Wood, cost.Gold);
            hallPrice.style.display = grow == TechResult.MaxTier ? DisplayStyle.None : DisplayStyle.Flex;
            string hint = BuyPanel.HallHint(s, d, me);
            SetBuy(hallUp, BuyPanel.HallBlocked(s, d, me).Length == 0 && !blocked, grow != TechResult.MaxTier);
            hallUp.tooltip = hint.Length > 0 ? hint : "More ground to build on, higher levels for your buildings, and one more choice";
            hallWhy.text = grow == TechResult.MaxTier || TownTech.HallWaits(s, me) ? "" : BuyPanel.Reason(grow, s, d, me, 0, cost); // in line, the button itself says what is missing
            var ups = StreamOrders.LevelUp(s, d, me, ids);
            int wood = 0, gold = 0;
            foreach (var c in ups) { var p = StreamOrders.LevelPrice(s, d, me, ((BuyLevel)c).BuildingId); wood += p.Wood; gold += p.Gold; }
            allLevelText.text = ups.Count > 0 ? "Level up " + ups.Count + " of " + ids.Count : "Level up all";
            allPrice.Set(wood, gold);
            allPrice.style.display = ups.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            SetBuy(allLevel, ups.Count > 0 && !blocked, ids.Count > 0);
            allLevel.tooltip = "Starts the next level of as many of them as your wood and gold pay for, cheapest first";
            allWhy.text = ids.Count == 0 ? "No soldier buildings or workshops yet" : ups.Count > 0 ? "" : StreamControls.WhyNoLevel(s, d, me, ids);
            for (int i = 0; i < ids.Count; i++) FillLine(s, d, me, lines[i], lanes, blocked);
            trailHead.text = lines.FindIndex(0, ids.Count, x => x.Upgrade >= 0) >= 0 ? "Trail or next upgrade" : "Trail"; // a University has no trail: its upgrade stands there
        }

        // A row, once made, is kept: it shows whichever building stands at its place in the list, or nothing.
        void AddLine()
        {
            var line = new Line();
            var row = line.Row = StreamControls.Row(rows);
            row.style.display = DisplayStyle.None;
            row.style.paddingTop = row.style.paddingBottom = 2;
            if (lines.Count % 2 == 1) row.style.backgroundColor = new Color(1f, 1f, 1f, 0.05f);
            line.Name = StreamControls.Word("", 14, row);
            line.Name.style.width = 166; line.Name.style.overflow = Overflow.Hidden;
            line.Name.style.flexShrink = 0;
            line.Name.pickingMode = PickingMode.Position;
            line.Name.AddToClassList("board-row__name");
            line.Name.tooltip = "Show it on the map";
            line.Name.RegisterCallback<ClickEvent>(_ => { var b = runner.Match.State.Buildings.Find(x => x.Id == line.Id); if (b != null) MatchNews.Look(WorldSpace.TileCenter(b.Origin)); });
            var trails = line.Trails = new VisualElement(); trails.style.flexDirection = FlexDirection.Row; trails.style.width = 240; trails.style.flexShrink = 0;
            row.Add(trails);
            for (int l = 0; l < 4; l++)
            {
                int lane = l;
                var bt = StreamControls.Small(trails, "", "", () => OneTo(line.Id, lane));
                bt.style.paddingLeft = bt.style.paddingRight = 3; bt.style.marginRight = 2;
                line.Lanes.Add(bt);
            }
            line.Up = Priced(row, "", out line.UpText, out line.UpPrice, () => Upgrade(line));
            line.Up.style.width = 237; line.Up.style.flexShrink = 0; line.Up.style.overflow = Overflow.Hidden; // with its gap as wide as the trails
            line.Level = Priced(row, "", out line.LevelText, out line.LevelPrice, () => Level(line.Id));
            line.Level.style.width = 162; line.Level.style.flexShrink = 0;
            line.UpText.style.flexShrink = 1; line.UpText.style.overflow = Overflow.Hidden; line.UpText.style.textOverflow = TextOverflow.Ellipsis;
            line.UpPrice.style.flexShrink = 0;
            lines.Add(line);
        }

        // Which building the row stands for; 0 hides it.
        static void Assign(Line line, int id)
        {
            if (line.Id == id) return;
            line.Id = id;
            line.Row.style.display = id != 0 ? DisplayStyle.Flex : DisplayStyle.None;
            line.Row.name = "board-row-" + id;
            for (int l = 0; l < line.Lanes.Count; l++) line.Lanes[l].name = "board-trail-" + id + "-" + l;
            line.Level.name = "board-level-" + id;
            line.Up.name = "board-upgrade-" + id;
        }

        void FillLine(MatchState s, GameDefs d, int me, Line line, int lanes, bool blocked)
        {
            var b = s.Buildings.Find(x => x.Id == line.Id);
            if (b == null) return;
            int level = TownTech.Level(s, b);
            string name = d.buildings[b.Def].name + "  Lv " + level;
            if (line.Name.text != name) line.Name.text = name;
            int lane = Stream.LaneOf(s, b.Id);
            line.Trails.style.visibility = lane >= 0 ? Visibility.Visible : Visibility.Hidden; // a workshop sends nobody
            for (int l = 0; l < line.Lanes.Count; l++) LaneButton(line.Lanes[l], l, lanes, lane == (l >= 3 ? lanes : l), !blocked);

            var r = TownTech.CheckLevel(s, d, me, b.Id);
            var e = TownTech.Entry(s, b.Id);
            var price = StreamOrders.LevelPrice(s, d, me, b.Id);
            if (e != null && e.Job == TechJob.Level) { line.LevelText.text = "Lv " + e.JobWhat + " " + (e.JobTotal > 0 ? e.JobTicks * 100 / e.JobTotal : 0) + "%"; line.LevelPrice.style.display = DisplayStyle.None; }
            else if (r == TechResult.MaxLevel) { line.LevelText.text = "Top level"; line.LevelPrice.style.display = DisplayStyle.None; }
            else { line.LevelText.text = "Lv " + (level + 1); line.LevelPrice.Set(price.Wood, price.Gold); line.LevelPrice.style.display = DisplayStyle.Flex; }
            SetBuy(line.Level, r == TechResult.Ok && !blocked, r != TechResult.MaxLevel && r != TechResult.Busy);
            line.Level.tooltip = r == TechResult.Ok ? "Buy level " + (level + 1) + ": " + BuyPanel.Price(price) : BuyPanel.Reason(r, s, d, me, b.Id, price, level + 1);

            // The next upgrade here: one under way at this building, else the first that is not done and has its forerunner.
            var ups = d.houseRules.stream.upgrades;
            var job = StreamUpgrades.Job(s, b.Id);
            int next = job != null ? job.Upgrade : -1;
            for (int i = 0; next < 0 && i < ups.Count; i++)
            {
                if (ups[i].building != d.buildings[b.Def].id) continue;
                var ur = StreamUpgrades.Check(s, d, me, b.Id, i);
                if (ur == UpgradeResult.Done || ur == UpgradeResult.NeedsEarlier) continue;
                next = i;
            }
            line.Upgrade = next;
            line.Up.style.display = next >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            line.Trails.style.display = next >= 0 ? DisplayStyle.None : DisplayStyle.Flex; // the University sends nobody: its upgrade stands there
            if (next < 0) return;
            var u = ups[next];
            var res = StreamUpgrades.Check(s, d, me, b.Id, next);
            if (job != null) { line.UpText.text = u.name + " " + (100 - job.Ticks * 100 / Mathf.Max(1, u.ticks)) + "%"; line.UpPrice.style.display = DisplayStyle.None; }
            else { line.UpText.text = u.name; line.UpPrice.Set(u.costWood, u.costGold); line.UpPrice.style.display = DisplayStyle.Flex; }
            SetBuy(line.Up, res == UpgradeResult.Ok && !blocked, job == null);
            line.Up.tooltip = u.text + (res == UpgradeResult.Ok || job != null ? "" : " (" + Why(res, u) + ")");
        }

        // ---- Upgrades ----

        void FillUpgrades(MatchState s, GameDefs d, int me)
        {
            var r = d.houseRules.stream;
            bool blocked = placement != null && placement.InputBlocked;
            // Its rows are for a town that has one: a wall of what nobody can buy helps nobody.
            bool stands = s.Buildings.Exists(b => b.Owner == me && b.Complete && b.Hp > 0 && r.upgrades.Exists(u => u.building == d.buildings[b.Def].id));
            university.style.display = stands ? DisplayStyle.Flex : DisplayStyle.None;
            universityHead.text = stands ? "University upgrades" : "Build a University for more upgrades";
            foreach (var line in upLines)
            {
                if (line.Upgrade >= 0) { if (stands) FillUpgrade(s, d, me, line, blocked); continue; }
                // A workshop's level: the best of the player's workshops of that kind.
                var w = r.workshops[line.Id];
                int def = DefIndex.Building(d, w.id);
                Building best = null;
                foreach (var b in s.Buildings) if (b.Owner == me && b.Def == def && b.Hp > 0 && (best == null || TownTech.Level(s, b) > TownTech.Level(s, best))) best = b;
                int level = best != null ? TownTech.Level(s, best) : 0;
                line.Name.text = d.buildings[def].name + (best != null ? "  Lv " + level : "") + ": +" + w.percent + "% for " + School(w.school) + " each level"
                    + (best != null ? " (now +" + StreamKinds.SchoolPercent(s, d, me, w.school) + "%)" : "");
                if (best == null) { line.UpText.text = "Build one"; line.UpPrice.style.display = DisplayStyle.None; SetBuy(line.Up, false, true); line.Up.tooltip = "You have no " + d.buildings[def].name; continue; }
                line.Upgrade = -1; line.Up.userData = best.Id;
                var tr = TownTech.CheckLevel(s, d, me, best.Id);
                var price = StreamOrders.LevelPrice(s, d, me, best.Id);
                line.UpText.text = tr == TechResult.MaxLevel ? "Top level" : "Lv " + (level + 1);
                line.UpPrice.Set(price.Wood, price.Gold);
                line.UpPrice.style.display = tr == TechResult.MaxLevel ? DisplayStyle.None : DisplayStyle.Flex;
                SetBuy(line.Up, tr == TechResult.Ok && !blocked, tr != TechResult.MaxLevel && tr != TechResult.Busy);
                line.Up.tooltip = tr == TechResult.Ok ? "Buy the next level" : BuyPanel.Reason(tr, s, d, me, best.Id, price, level + 1);
            }
        }

        public static string School(string school) { return school == "body" ? "fighters" : school == "magic" ? "magic soldiers" : school == "help" ? "helpers" : school; }

        void LayOutUpgrades(GameDefs d)
        {
            upRows.Clear();
            upLines.Clear();
            var r = d.houseRules.stream;
            StreamControls.Word("Workshop levels", 13, upRows).style.color = HudArt.Brass;
            for (int i = 0; i < r.workshops.Count; i++)
            {
                var line = new Line { Id = i, Upgrade = -1 };
                UpgradeRow(upRows, line, "board-workshop-" + r.workshops[i].id, () => WorkshopLevel(line));
            }
            universityHead = StreamControls.Word("", 13, upRows, "board-university-head");
            universityHead.style.color = HudArt.Brass;
            university = new VisualElement { name = "board-university" };
            upRows.Add(university);
            for (int i = 0; i < r.upgrades.Count; i++)
            {
                int k = i;
                var line = new Line { Id = -1, Upgrade = i };
                UpgradeRow(university, line, "board-buy-" + r.upgrades[i].id, () => BuyAnywhere(k));
            }
        }

        void UpgradeRow(VisualElement parent, Line line, string name, System.Action click)
        {
            var row = StreamControls.Row(parent);
            row.style.paddingTop = row.style.paddingBottom = 1;
            if (upLines.Count % 2 == 1) row.style.backgroundColor = new Color(1f, 1f, 1f, 0.05f);
            line.Name = StreamControls.Word("", 13, row);
            line.Name.style.flexGrow = 1; line.Name.style.flexShrink = 1; line.Name.style.whiteSpace = WhiteSpace.Normal;
            line.Up = Priced(row, name, out line.UpText, out line.UpPrice, click);
            line.Up.style.width = 150; line.Up.style.flexShrink = 0;
            upLines.Add(line);
        }

        void FillUpgrade(MatchState s, GameDefs d, int me, Line line, bool blocked)
        {
            var u = d.houseRules.stream.upgrades[line.Upgrade];
            int def = DefIndex.Building(d, u.building);
            string at = def >= 0 ? d.buildings[def].name : u.building;
            line.Name.text = u.name + ": " + u.text + "  (" + at + ")";
            var job = s.HouseRules.Researching.Find(j => j.Player == me && j.Upgrade == line.Upgrade);
            StreamOrders.UpgradeAt(s, d, me, line.Upgrade, out var r);
            line.UpPrice.Set(u.costWood, u.costGold);
            line.UpPrice.style.display = DisplayStyle.Flex;
            if (StreamUpgrades.Done(s, me, line.Upgrade)) { line.UpText.text = "Done"; line.UpPrice.style.display = DisplayStyle.None; }
            else if (job != null) { line.UpText.text = (100 - job.Ticks * 100 / Mathf.Max(1, u.ticks)) + "%"; line.UpPrice.style.display = DisplayStyle.None; }
            else line.UpText.text = r == UpgradeResult.Ok ? "Buy" : "";
            line.Up.EnableInClassList("current", StreamUpgrades.Done(s, me, line.Upgrade));
            SetBuy(line.Up, r == UpgradeResult.Ok && !blocked, job == null && !StreamUpgrades.Done(s, me, line.Upgrade));
            line.Up.tooltip = r == UpgradeResult.Ok ? "Buy it at your " + at : r == UpgradeResult.Unknown ? "Needs a " + at : Why(r, u);
        }

        static string Why(UpgradeResult r, StreamUpgrade u)
        {
            switch (r)
            {
                case UpgradeResult.Ok: return "";
                case UpgradeResult.Busy: return "Every building that sells it is busy";
                case UpgradeResult.Done: return "Under way";
                case UpgradeResult.NeedsLevel: return "Needs building level " + u.needsLevel;
                case UpgradeResult.NeedsEarlier: return "Needs the one before it";
                case UpgradeResult.Unfinished: return "Not finished yet";
                case UpgradeResult.CannotAfford: return "Not enough wood or gold";
                default: return "Not here";
            }
        }

        // ---- What the buttons do ----

        static void LaneButton(Button bt, int l, int lanes, bool current, bool enabled)
        {
            int lane = l >= 3 ? lanes : l;
            bt.style.display = (l >= 3 ? lanes > 1 : l < lanes) ? DisplayStyle.Flex : DisplayStyle.None;
            var label = bt.Q<Label>();
            string word = StreamControls.TrailWord(lane, lanes);
            if (label.text != word) label.text = word;
            bt.EnableInClassList("current", current);
            StreamControls.SetOn(bt, enabled);
        }

        bool Blocked() { return runner.Match == null || (placement != null && placement.InputBlocked); }

        int LaneOf(int l) { int lanes = Lanes.Count(runner.Match.State.Map); return l >= 3 ? lanes : l; }

        void Again() { shownTick = runner.Match.State.Tick - RefreshTicks + 1; } // the orders land on the next tick

        void AllTo(int l)
        {
            if (Blocked()) return;
            var s = runner.Match.State;
            StreamControls.SetTrail(runner, StreamOrders.SoldierBuildings(s, runner.HumanPlayer), LaneOf(l));
            Again();
        }

        void OneTo(int id, int l)
        {
            if (Blocked()) return;
            StreamControls.SetTrail(runner, new List<int> { id }, LaneOf(l));
            Again();
        }

        void LevelAll()
        {
            if (Blocked()) return;
            var m = runner.Match;
            StreamControls.Send(runner, StreamOrders.LevelUp(m.State, m.Defs, runner.HumanPlayer, Owned(m.State, m.Defs, runner.HumanPlayer)));
            Again();
        }

        void Level(int id)
        {
            if (Blocked()) return;
            runner.Enqueue(new BuyLevel { Player = runner.HumanPlayer, BuildingId = id });
            Again();
        }

        void Upgrade(Line line)
        {
            if (Blocked() || line.Upgrade < 0) return;
            runner.Enqueue(new BuyUpgrade { Player = runner.HumanPlayer, BuildingId = line.Id, Upgrade = line.Upgrade });
            Again();
        }

        void BuyAnywhere(int upgrade)
        {
            if (Blocked()) return;
            var m = runner.Match;
            var c = StreamOrders.BuyUpgrade(m.State, m.Defs, runner.HumanPlayer, upgrade);
            if (c != null) runner.Enqueue(c);
            Again();
        }

        void WorkshopLevel(Line line)
        {
            if (Blocked() || !(line.Up.userData is int id)) return;
            runner.Enqueue(new BuyLevel { Player = runner.HumanPlayer, BuildingId = id });
            Again();
        }
    }
}
