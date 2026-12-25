using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's town board (B, or the Town button): one page from which every building in town is raised. One row a
    /// line of <see cref="TownLines"/>, and only lines of which something stands and whose next level the Town Hall
    /// allows; a line of soldiers stays, as its trail is set here. Over them, only while a tower's kind is to be chosen,
    /// the notice that leads to it: the one thing done at a building. At the foot: everything the stock pays for, the
    /// feast, and every new soldier onto one trail for a while. Its look is TownBoard.uss. Hidden in every other match.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StreamBoard : IHudPart
    {
        public const string WindowName = "town-board";
        const int RefreshTicks = 5;

        /// <summary>Whether the board is open; the Town button and B flip it.</summary>
        public static bool Open { get; private set; }
        public static void Toggle() { Open = !Open; }
        public static void SetOpen(bool on) { Open = on; }

        /// <summary>Esc: closes the board and says whether it was open.</summary>
        public static bool CloseOnEscape() { bool was = Open; Open = false; return was; }

        /// <summary>How many towers wait for the player to choose their kind: the mark on the Town button.</summary>
        public static int Waiting { get; private set; }

        sealed class Row
        {
            public int Line;
            public VisualElement Box, Dots, Pay, Bar, Fill, Trails;
            public Label Text, Short, BarText, TrailWord;
            public PriceTag Price;
            public Button Buy, Trail;
            public readonly List<Single> Singles = new List<Single>();
        }

        // The trails of one building of a line, or (Id 0) of all of them.
        sealed class Single
        {
            public int Id;
            public VisualElement Box;
            public Label Name;
            public Button Show;
            public readonly List<Button> Lanes = new List<Button>();
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement window, notice;
        ScrollView scroll;
        Label noticeTitle, noticeText, allWait;
        Button buyAll, feast;
        Label feastText;
        PriceTag feastPrice;
        readonly VisualElement[] groups = new VisualElement[3];
        readonly List<Row> rows = new List<Row>();
        readonly List<Button> allHere = new List<Button>();
        readonly List<Building> waiting = new List<Building>();
        readonly List<int> kinds = new List<int>();
        int shownTick = int.MinValue, unfolded = -1;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Open = false; Waiting = 0;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            var old = root.Q(WindowName);
            if (old != null) old.RemoveFromHierarchy();
            window = HudArt.Box("town-board", null, WindowName);
            window.pickingMode = PickingMode.Position;
            Wood.Nail(window, false);

            var head = HudArt.Box("tb-head", window);
            HudArt.Text("Town", "tb-title", head, "town-board-title");
            var close = Press(head, "board-close", "", () => Open = false);
            close.AddToClassList("tb-close");
            HudArt.Text("Close", "tb-word", close); // a button with children is as wide as they are, not as its own text
            HudArt.Text("B", "key-badge tb-close__key", close);

            notice = HudArt.Box("tb-notice", window, "board-notice");
            foreach (var icon in new[] { "gatlingtower", "sharpshootertower" })
                HudArt.Box("tb-notice__round", notice).Add(new DrawnIcon(icon, HudArt.Cream));
            var words = HudArt.Box("tb-notice__words", notice);
            noticeTitle = HudArt.Text("", "tb-notice__title", words, "board-notice-title");
            noticeText = HudArt.Text("", "tb-notice__text", words, "board-notice-text");
            Press(notice, "board-show-me", "Show me", ShowMe, true);

            scroll = new ScrollView(ScrollViewMode.Vertical) { name = "board-rows", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("tb-rows");
            window.Add(scroll);
            for (int g = 0; g < groups.Length; g++) groups[g] = HudArt.Box("tb-group", scroll.contentContainer);

            var foot = HudArt.Box("tb-foot", window);
            buyAll = Press(foot, "board-buy-all", "Buy all I can pay", BuyAll);
            feast = Press(foot, "board-feast", "", FeastButton.Press);
            feastText = HudArt.Text("Feast", "tb-word", feast);
            feastPrice = new PriceTag("tb-price");
            feast.Add(feastPrice);
            HudArt.Box("tb-gap", foot);
            allWait = HudArt.Text("", "tb-foot__caption", foot, "board-all-wait");
            allHere.Clear();
            for (int l = 0; l < 3; l++) { int lane = l; allHere.Add(TrailButton(foot, "board-all-here-" + l, lane, () => { if (!Blocked()) Send(new SendAll { Player = runner.HumanPlayer, Lane = lane }); })); }

            HoverCard.Tooltips(window);
            window.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(window);
            rows.Clear();
            shownTick = int.MinValue; unfolded = -1;
            if (!Stream.On(runner.Match.State)) return;
            // The rows are made while the match loads: the towns, homes and camps, the soldiers with what makes them stronger, the defences.
            var d = runner.Match.Defs;
            int group = 0;
            for (int i = 0; i < TownLines.List(d).Count; i++)
            {
                if (group == 0 && Soldiers(d, i) >= 0) group = 1;
                if (TownLines.List(d)[i].id == "towers") group = 2;
                rows.Add(MakeRow(d, i, groups[group]));
            }
        }

        // The unit this line's building sends, or -1.
        static int Soldiers(GameDefs d, int line) { return DefIndex.Unit(d, d.buildings[First(d, line)].unlocksUnit); }

        static int First(GameDefs d, int line) { return Mathf.Max(0, DefIndex.Building(d, TownLines.List(d)[line].buildings[0])); }

        static bool IsStation(GameDefs d, int line) { return d.houseRules.stream.places != null && TownLines.List(d)[line].buildings[0] == d.houseRules.stream.places.station; }

        Row MakeRow(GameDefs d, int line, VisualElement parent)
        {
            var l = TownLines.List(d)[line];
            var r = new Row { Line = line, Box = HudArt.Box("tb-line", parent, "board-line-" + l.id) };
            var top = HudArt.Box("tb-row", r.Box);
            var icon = new DrawnIcon(BuildingIcons.Key(d, First(d, line)), HudArt.Cream);
            icon.AddToClassList("tb-row__icon");
            top.Add(icon);
            HudArt.Text(l.name, "tb-row__name", top);
            r.Dots = HudArt.Box("tb-dots", top);
            for (int i = 0; i < 3; i++) HudArt.Box("tb-dot", r.Dots);
            r.Text = HudArt.Text("", "tb-row__text", top);
            if (Soldiers(d, line) >= 0 || IsStation(d, line))
            {
                r.Trail = Press(top, "board-trail-" + l.id, "", () => { unfolded = unfolded == line ? -1 : line; shownTick = int.MinValue; });
                r.Trail.AddToClassList("tb-trail");
                r.TrailWord = HudArt.Text("", "tb-word", r.Trail);
                r.Trail.tooltip = "Where they go: choose the trail, for all of them or for one building";
                var arrow = new DrawnIcon("down", HudArt.Brass); arrow.AddToClassList("tb-trail__arrow");
                r.Trail.Add(arrow);
                r.Trails = HudArt.Box("tb-singles", r.Box, "board-trails-" + l.id);
            }
            HudArt.Box("tb-gap", top);
            r.Pay = HudArt.Box("tb-pay", top);
            var price = HudArt.Box("tb-pay__price", r.Pay);
            r.Price = new PriceTag("tb-price");
            price.Add(r.Price);
            r.Short = HudArt.Text("", "tb-pay__short", price);
            r.Buy = Press(r.Pay, "board-buy-" + l.id, "Buy", () => Buy(line), true);
            r.Buy.AddToClassList("tb-buy");
            r.Bar = HudArt.Box("tb-bar", top);
            r.Fill = HudArt.Box("tb-bar__fill", r.Bar);
            r.BarText = HudArt.Text("", "tb-bar__text", r.Bar);
            return r;
        }

        // A button of the wood look (Wood.uss); the gold one is the thing to do.
        static Button Press(VisualElement parent, string name, string text, System.Action click, bool gold = false)
        {
            var b = new Button(click) { name = name, text = text, focusable = false };
            b.ClearClassList();
            b.AddToClassList("menu-button"); b.AddToClassList("menu-button--small"); b.AddToClassList("tb-button");
            if (gold) b.AddToClassList("menu-button--primary");
            parent.Add(b);
            return b;
        }

        // A trail's button: its word, and its colour down the left edge (none for all trails or the weakest).
        static Button TrailButton(VisualElement parent, string name, int lane, System.Action click)
        {
            var b = Press(parent, name, "", click);
            b.AddToClassList("tb-trail");
            Trail(b, b, lane, 3);
            return b;
        }

        static void Trail(Button b, TextElement word, int lane, int lanes)
        {
            Set(word, lane < 0 ? "Weakest trail" : StreamControls.TrailWord(lane, lanes));
            b.style.borderLeftColor = lane >= 0 && lane < lanes ? LaneColours.Of(lane) : HudArt.NeutralDark;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (window == null || m == null) return;
            var s = m.State;
            bool on = Stream.On(s) && s.Winner == Winner.None;
            if (on) Keys();
            bool shows = on && Open;
            if (shows != (window.style.display == DisplayStyle.Flex)) { Show(window, shows); shownTick = int.MinValue; }
            if (!on || (s.Tick < shownTick + RefreshTicks && s.Tick >= shownTick)) return;
            shownTick = s.Tick;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            TownLines.OpenChoices(s, d, me, waiting);
            Waiting = waiting.Count;
            if (!shows) return;
            PanelKit.Runner = runner;
            FillNotice(s, d);
            foreach (var r in rows) Fill(s, d, me, r);
            foreach (var g in groups) Show(g, Any(g));
            FillFoot(s, d, me);
        }

        static bool Any(VisualElement group)
        {
            foreach (var c in group.Children()) if (c.style.display != DisplayStyle.None) return true;
            return false;
        }

        void Keys()
        {
            var kb = Keyboard.current;
            if (kb == null || (placement != null && placement.InputBlocked)) return;
            var panel = window.panel;
            if (panel != null && panel.focusController.focusedElement is TextField) return;
            if (kb.bKey.wasPressedThisFrame) { Open = !Open; shownTick = int.MinValue; }
        }

        // ---- The notice ----

        void FillNotice(MatchState s, GameDefs d)
        {
            Show(notice, waiting.Count > 0);
            if (waiting.Count == 0) return;
            var b = waiting[0];
            TownTech.UpgradesOf(d, b.Def, kinds);
            string or = "";
            foreach (int k in kinds) or += (or.Length > 0 ? " or " : "") + d.buildings[k].name;
            Set(noticeTitle, waiting.Count == 1 ? "1 tower waits for your choice" : waiting.Count + " towers wait for your choice");
            Set(noticeText, d.buildings[b.Def].name + " by the " + LaneColours.Trail(s.Map, NearTrail(s, b)) + ": " + or);
        }

        // The trail that passes closest to the building.
        static int NearTrail(MatchState s, Building b)
        {
            int best = 0; long least = long.MaxValue;
            var at = Geo.TileCenter(b.Origin);
            for (int l = 0; l < s.Map.Lanes.Length; l++)
                foreach (var w in s.Map.Lanes[l].Waypoints)
                {
                    long sq = Geo.DistSq(at, Geo.TileCenter(w));
                    if (sq < least) { least = sq; best = l; }
                }
            return best;
        }

        // To the first tower that waits: the view goes there and its card opens.
        void ShowMe()
        {
            if (waiting.Count == 0 || placement == null) return;
            var b = waiting[0];
            Open = false;
            MatchNews.Look(WorldSpace.TileCenter(b.Origin));
            placement.Select(b.Id);
        }

        // ---- The rows ----

        void Fill(MatchState s, GameDefs d, int me, Row r)
        {
            var now = TownLines.Of(s, d, me, r.Line);
            Show(r.Box, now.At != null && (now.Next || r.Trail != null));
            if (now.At == null || (!now.Next && r.Trail == null)) return;
            var l = TownLines.List(d)[r.Line];
            for (int i = 0; i < r.Dots.childCount; i++) r.Dots[i].EnableInClassList("tb-dot--full", i < now.Level);
            r.Dots.style.visibility = IsStation(d, r.Line) ? Visibility.Hidden : Visibility.Visible;
            Set(r.Text, now.Next ? Words(s, d, me, l, now.Level) : "");
            bool raising = now.Next && now.Total > 0 && now.Left > 0, paid = now.Check == TechResult.Ok;
            Show(r.Pay, now.Next && !raising);
            Show(r.Bar, raising);
            if (raising)
            {
                r.Fill.style.width = Length.Percent(100f * (now.Total - now.Left) / now.Total);
                Set(r.BarText, "Growing, " + HudArt.Clock(HudArt.Seconds(now.Left)));
            }
            else if (now.Next)
            {
                r.Price.Set(now.Price.Wood, now.Price.Gold);
                bool hall = l.id == TownLines.Hall; // short of its price, it can be put in line and is bought the moment the town can pay
                if (hall) { Set(r.Buy, paid ? "Grow" : TownTech.HallWaits(s, me) ? "Take out" : "Put in line"); r.Buy.tooltip = BuyPanel.HallHint(s, d, me); }
                Set(r.Short, paid ? "" : hall && TownTech.HallWaits(s, me) ? BuyPanel.InLine(s, d, me) : now.Check == TechResult.CannotAfford ? BuyPanel.Reason(now.Check, s, d, me, 0, now.Price) : "Under way");
                r.Buy.SetEnabled((hall ? BuyPanel.HallBlocked(s, d, me).Length == 0 : paid) && !InputBlocked);
            }
            if (r.Trail == null) return;
            FillTrails(s, d, me, r);
        }

        // What the line's next level brings: which of its buildings stand, and what they get.
        static string Words(MatchState s, GameDefs d, int me, TownLine l, int level)
        {
            if (l.id == TownLines.Hall) return HallWords(s, d, me, level + 1);
            string gain = l.gains.Count == 0 ? "" : l.gains[Mathf.Min(level - 1, l.gains.Count - 1)];
            gain = "<color=#A6D98A>" + gain + "</color>";
            if (l.buildings.Count == 1 || l.id == TownLines.Wall || l.id == "towers") return gain;
            string names = "";
            foreach (var id in l.buildings)
            {
                int n = 0;
                foreach (var b in s.Buildings) if (b.Owner == me && b.Complete && b.Hp > 0 && d.buildings[b.Def].id == id) n++;
                if (n > 0) names += (names.Length > 0 ? ", " : "") + (n > 1 ? HudController.Plural(d.buildings[DefIndex.Building(d, id)].name) : d.buildings[DefIndex.Building(d, id)].name);
            }
            return names + ": " + gain;
        }

        // More ground, higher levels, and the buildings the next Town Hall opens.
        static string HallWords(MatchState s, GameDefs d, int me, int tier)
        {
            string opens = "";
            for (int b = 0; b < d.buildings.Count; b++)
                if (string.IsNullOrEmpty(d.buildings[b].upgradeOf) && Stream.Offered(s, d, b, me) && BuildBoard.HallTierFor(s, d, me, b) == tier) opens += ", " + d.buildings[b].name;
            return "More ground, higher levels" + (opens.Length > 0 ? "<color=#A6D98A>" + opens + "</color>" : "");
        }

        void Buy(int line)
        {
            if (Blocked()) return;
            var now = TownLines.Of(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, line);
            if (now.Buy is BuyHallTier) Send(new BuyHallTier { Player = runner.HumanPlayer, Wait = true });
            else if (now.Next && now.Check == TechResult.Ok) Send(now.Buy);
        }

        // ---- The trails ----

        void FillTrails(MatchState s, GameDefs d, int me, Row r)
        {
            int lanes = Lanes.Count(s.Map);
            bool train = IsStation(d, r.Line), folded = unfolded != r.Line;
            var ids = new List<int>();
            if (!train) foreach (int id in StreamOrders.SoldierBuildings(s, me)) if (TownLines.LineOf(s, TownTech.Find(s, id).Def) == r.Line) ids.Add(id);
            int shared = train ? s.HouseRules.TrainLane[me] : StreamOrders.SharedLane(s, ids);
            if (train || shared >= 0) Trail(r.Trail, r.TrailWord, shared, lanes);
            else { Set(r.TrailWord, "Mixed"); r.Trail.style.borderLeftColor = HudArt.NeutralDark; }
            r.Trail.EnableInClassList("tb-trail--open", !folded);
            Show(r.Trails, !folded);
            if (folded) return;
            // The first row sets all of them; each building's own comes after it, once there are two.
            int need = ids.Count > 1 ? ids.Count + 1 : 1;
            while (r.Singles.Count < need) r.Singles.Add(MakeSingle(r, train));
            for (int i = 0; i < r.Singles.Count; i++)
            {
                var one = r.Singles[i];
                Show(one.Box, i < need);
                if (i >= need) continue;
                one.Id = i == 0 ? 0 : ids[i - 1];
                for (int l = 0; l < one.Lanes.Count; l++) one.Lanes[l].name = "board-trail-" + (one.Id != 0 ? one.Id.ToString() : TownLines.List(d)[r.Line].id) + "-" + l;
                Set(one.Name, train ? "The next train goes to" : i == 0 ? ids.Count > 1 ? "All " + ids.Count + " go to" : "They go to" : d.buildings[TownTech.Find(s, one.Id).Def].name + " " + i);
                one.Show.style.visibility = one.Id != 0 ? Visibility.Visible : Visibility.Hidden;
                int lane = one.Id != 0 ? Stream.LaneOf(s, one.Id) : shared;
                for (int l = 0; l < one.Lanes.Count; l++) one.Lanes[l].EnableInClassList("current", l == (train ? lane + 1 : lane));
            }
        }

        Single MakeSingle(Row r, bool train)
        {
            var one = new Single { Box = HudArt.Box("tb-single", r.Trails) };
            one.Name = HudArt.Text("", "tb-single__name", one.Box);
            one.Show = Press(one.Box, "", "Show", () =>
            {
                var b = TownTech.Find(runner.Match.State, one.Id);
                if (b == null) return;
                Open = false;
                MatchNews.Look(WorldSpace.TileCenter(b.Origin));
                placement.Select(b.Id);
            });
            // A train: the weakest trail or one of the three; a soldier building: one of the three, or all.
            int lanes = Lanes.Count(runner.Match.State.Map);
            for (int l = 0; l <= lanes; l++)
            {
                int lane = train ? l - 1 : l;
                var b = TrailButton(one.Box, "", lane, () => To(r, one, lane, train));
                Trail(b, b, lane, lanes);
                one.Lanes.Add(b);
            }
            return one;
        }

        void To(Row r, Single one, int lane, bool train)
        {
            if (Blocked()) return;
            var s = runner.Match.State;
            int me = runner.HumanPlayer;
            if (train) { Send(new SetTrainLane { Player = me, Lane = lane }); return; }
            var ids = new List<int>();
            if (one.Id != 0) ids.Add(one.Id);
            else foreach (int id in StreamOrders.SoldierBuildings(s, me)) if (TownLines.LineOf(s, TownTech.Find(s, id).Def) == r.Line) ids.Add(id);
            StreamControls.Send(runner, StreamOrders.SetLane(s, me, ids, lane));
            Again();
        }

        // ---- The foot ----

        void FillFoot(MatchState s, GameDefs d, int me)
        {
            buyAll.SetEnabled(!InputBlocked && TownLines.BuyAll(s, d, me).Count > 0);
            var side = EconSystem.Side(s, me);
            var can = EconSystem.CheckFeast(s, d, me);
            Show(feast, can != EconResult.Off);
            Set(feastText, can == EconResult.Active ? "Feasting " + HudArt.Clock(HudArt.Seconds(side.FeastTicks)) : can == EconResult.Cooldown ? "Feast in " + HudArt.Clock(HudArt.Seconds(side.FeastCooldown)) : "Feast");
            feastPrice.Set(0, 0, can == EconResult.Ok || can == EconResult.CannotAfford ? d.econ.helps.feastFood : 0);
            feast.SetEnabled(can == EconResult.Ok && !InputBlocked);
            var h = s.HouseRules;
            bool any = StreamOrders.SoldierBuildings(s, me).Count > 0;
            Set(allWait, h.AllTicks[me] > 0 ? "All here for " + HudArt.Clock(HudArt.Seconds(h.AllTicks[me])) : h.AllWait[me] > 0 ? "All here again in " + HudArt.Clock(HudArt.Seconds(h.AllWait[me])) : "All here:");
            Show(allWait, any);
            for (int l = 0; l < allHere.Count; l++)
            {
                Show(allHere[l], any && l < Lanes.Count(s.Map));
                allHere[l].EnableInClassList("current", h.AllTicks[me] > 0 && h.AllLane[me] == l);
                allHere[l].SetEnabled(h.AllWait[me] <= 0 && !InputBlocked);
                allHere[l].tooltip = "For " + HudArt.Seconds(d.houseRules.stream.allTicks) + " seconds every new soldier of the town goes down the " + StreamActions.LaneName(l);
            }
        }

        void BuyAll()
        {
            if (Blocked()) return;
            StreamControls.Send(runner, TownLines.BuyAll(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            Again();
        }

        // ---- Small things ----

        bool InputBlocked { get { return placement != null && placement.InputBlocked; } }

        bool Blocked() { return runner.Match == null || InputBlocked; }

        void Send(Command c) { runner.Enqueue(c); Again(); }

        void Again() { shownTick = runner.Match.State.Tick - RefreshTicks + 1; } // the orders land on the next tick

        static void Show(VisualElement e, bool on)
        {
            var want = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != want) e.style.display = want;
        }

        static void Set(TextElement e, string text) { if (e.text != text) e.text = text; }

        /// <summary>Whom a workshop makes stronger, in words.</summary>
        public static string Schools(StreamWorkshop w) { return w.schools.Contains("help") ? "Helpers" : w.schools.Contains("magic") ? "Fighters and magic soldiers" : "Fighters"; }
    }
}
