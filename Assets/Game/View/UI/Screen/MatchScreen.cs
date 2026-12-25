using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What holds the match screen together (docs/superpowers/specs/2026-12-20-ui-redesign-design.md), built last of the
    /// HUD's parts: the small buttons under the stocks that open the rest; the town drawer, where the rows of single rules
    /// and peoples stand; the next wave as one line per trail; the one-panel-at-a-time rule (opening one closes the one
    /// before, Escape closes the one that is open); the trails drawn while the board is open; the hover cards of the score,
    /// the people and the wave. It moves what other parts built and never writes their texts.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MatchScreen : IHudPart
    {
        public const string ToolsName = "tools-row", DrawerName = "town-drawer", TownButton = "tool-town", ShopButton = "tool-shop", SpeedButton = "tool-speed", TownBoardButton = "board-open";

        /// <summary>The panels that open when asked for, one at a time.</summary>
        enum Panel { Hero, Board, Shop, Plan, Stats, Town }
        const int Panels = 6;

        // The rows that used to hang under the resource strip, each where its part put it; here they stand in one list.
        // The weather's line is not one of them: it stays under the clock, where the coming weather can be read at a glance.
        static readonly string[] DrawerRows =
        {
            PeoplesHud.RowName, GrovesGalleriesHud.PanelName, LatticeHud.PanelName, BargainsHud.PanelName, FrontierHud.RowName, HouseRulesHud.RowName,
        };

        public static MatchScreen Current { get; private set; }

        MatchRunner runner;
        HudController hud;
        BoardPanel board;
        PlacementController placement;
        VisualElement root, hudElement, drawer, lanesBox;
        Button town, shop, speed;
        Label townSub, shopSub, townMark; // the core game's
        bool shownFast;
        readonly List<VisualElement> rows = new List<VisualElement>();
        readonly bool[] was = new bool[Panels];
        readonly LaneMarks marks = new LaneMarks();
        Match boundTo;
        int shownTick = -1;
        static int escapeFrame = -1;

        sealed class LaneCard { public VisualElement Box; public Label Name, Count; public int Shown = -1; }
        readonly List<LaneCard> cards = new List<LaneCard>();

        /// <summary>Whether the trails are marked on the ground and the minimap now (for tests).</summary>
        public bool TrailsShown { get { return marks.Shown; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { escapeFrame = -1; Current = null; }

        public void Build(VisualElement root, MatchRunner runner)
        {
            Current = this;
            this.root = root;
            this.runner = runner;
            hudElement = root.Q("hud") ?? root;
            hud = Object.FindAnyObjectByType<HudController>();
            board = Object.FindAnyObjectByType<BoardPanel>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { ToolsName, DrawerName })
            {
                var old = root.Q(n);
                // What other parts own inside it was rebuilt outside it by now; a stale copy goes with the old box.
                if (old != null) old.RemoveFromHierarchy();
            }
            if (CoreScreen.On(runner)) BuildRound(); else BuildTools();
            BuildDrawer();
            BuildWave();
            BuildHovers();
            boundTo = null;
            shownTick = -1;
            for (int i = 0; i < Panels; i++) was[i] = false;
        }

        // ---------------- The small buttons ----------------

        void BuildTools()
        {
            var tools = HudArt.Box("region tools-row", null, ToolsName);
            var dock = root.Q("resource-dock");
            if (dock != null) hudElement.Insert(hudElement.IndexOf(dock) + 1, tools); else hudElement.Add(tools);
            town = Tool(tools, TownButton, "set", "Town", null, () => hud.State.SetTown(!hud.State.TownOpen),
                () => new CardInfo { Title = "Town rules", Icon = "set", Hint = "What this match adds: your people's own powers, the weather, the freight and the house rules." });
            shop = Tool(tools, ShopButton, "craft", "Shop", GameKeys.Shop.Name, ToggleShop,
                () => new CardInfo { Title = "Hero Shop", Icon = "craft", Hint = "Press " + GameKeys.Shop.Name + ". Gear for your heroes, made in town. A wagon takes it to the front.", Blocked = ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer) == null ? "Build a Hero Shop first" : "" });
            speed = Tool(tools, SpeedButton, "stat-speed", "Speed", GameKeys.Speed.Name, ToggleSpeed,
                () => PanelKit.Words(runner.Fast ? "Fast: twice the speed" : "Normal speed", "stat-speed", "Press " + GameKeys.Speed.Name + " to change it. Esc pauses."));
            speed.style.display = runner.MayBeFast ? DisplayStyle.Flex : DisplayStyle.None;
            shownFast = false;
            // The town plan's and the statistics' own buttons, which their parts made, stand in the same row.
            var plan = root.Q(TownPlanPanel.ToggleName);
            if (plan != null) tools.Add(plan);
            var stats = root.Q(AdvancedStats.ToggleName);
            if (stats != null)
            {
                tools.Add(stats);
                var b = stats.Q(AdvancedStats.OpenButton);
                if (b != null && b.Q<DrawnIcon>() == null) b.Insert(0, new DrawnIcon("stat-growth"));
            }
        }

        // The core game: the two round buttons beside Play Style's (BuildBoardHud), in the bottom bar. The Shop's place
        // is kept free until the shop opens, so nothing beside it moves.
        void BuildRound()
        {
            var tools = HudArt.Box("console-section", null, ToolsName);
            tools.pickingMode = PickingMode.Position;
            speed = null;
            town = Tool(tools, TownBoardButton, "board", "Town", GameKeys.Board.Name, StreamBoard.Toggle,
                () => new CardInfo { Title = "Your town", Icon = "board", Hint = "Press " + GameKeys.Board.Name + ". Upgrade what you have built, and send each kind of soldier down a trail." });
            shop = Tool(tools, ShopButton, "craft", "Shop", GameKeys.Shop.Name, ToggleShop,
                () => new CardInfo { Title = "Hero Shop", Icon = "craft", Hint = "Press " + GameKeys.Shop.Name + ". Gear for your heroes, made in town. A wagon takes it to the front.",
                    Effects = { ShopSystem.Of(runner.Match.State, runner.HumanPlayer).Auto ? ShopPanel.PathsNextLine(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, ShopSystem.Of(runner.Match.State, runner.HumanPlayer)) : "Makes only what you order" } });
            shop.style.visibility = Visibility.Hidden;
            townSub = HudArt.Text("", "tool-button__sub", town, "board-open-sub");
            townMark = HudArt.Text("", "tb-mark", town, "town-mark"); // towers that wait for a choice
            shopSub = HudArt.Text("", "tool-button__sub", shop, "tool-shop-sub");
            var dock = root.Q("build-dock");
            var strip = dock.Q(StreamControls.StripName);
            dock.Insert(strip != null ? dock.IndexOf(strip) : dock.childCount, tools);
        }

        Button Tool(VisualElement row, string name, string icon, string word, string key, System.Action click, System.Func<CardInfo> card)
        {
            var b = new Button(() => { if (hud != null && runner.Match != null) click(); }) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("tool-button");
            b.Add(new DrawnIcon(icon));
            HudArt.Text(word, "tool-button__word", b); // the core game shows the word, the others the picture (HudCore.uss)
            if (key != null) HudArt.Text(key, "key-badge tool-button__key", b);
            HoverCard.Attach(b, () => runner.Match != null ? card() : null);
            row.Add(b);
            return b;
        }

        // Under Town its level; under Shop what it does with the town's gold: how long the item takes, or how much of the next one's price is there.
        void FillRound(MatchState s, GameDefs d, int me)
        {
            PanelKit.Set(townSub, "Level " + TownTech.HallTier(s, me));
            PanelKit.Set(townMark, StreamBoard.Waiting > 0 ? StreamBoard.Waiting.ToString() : "");
            townMark.style.display = StreamBoard.Waiting > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            var sp = ShopSystem.Of(s, me);
            if (sp == null || shop.style.visibility == Visibility.Hidden) return;
            string text = "";
            int speed = ShopSystem.SpeedPercent(d, ShopSystem.BuildingOf(s, me)?.Workers ?? 0);
            if (sp.Queue.Count > 0) text = speed <= 0 ? "No workers" : "Ready in " + HudArt.Clock(HudArt.Seconds(Mathf.Max(0, d.shop.items[sp.Queue[0]].ticks * 100 - sp.Progress) / speed));
            else if (sp.Auto && !TownTech.HallWaits(s, me))
            {
                int item = ShopSystem.AutoNext(s, d, me, out _, out bool saving);
                if (item >= 0 && saving) text = s.Players[me].Gold / 1000 + " of " + (StreamItems.Price(s, d, me, item, out _) + d.shop.autoReserveGold);
            }
            PanelKit.Set(shopSub, text);
        }

        void ToggleSpeed() { if (runner.MayBeFast && !runner.Paused) runner.Fast = !runner.Fast; }

        void ToggleShop()
        {
            if (placement == null || placement.InputBlocked) return;
            var b = ShopSystem.BuildingOf(runner.Match.State, runner.HumanPlayer);
            if (b != null) placement.Select(placement.SelectedBuildingId == b.Id ? 0 : b.Id);
        }

        // ---------------- The town drawer ----------------

        void BuildDrawer()
        {
            drawer = HudArt.Box("region town-drawer panel-wood", null, DrawerName);
            drawer.pickingMode = PickingMode.Position;
            var head = HudArt.Box("panel-head", drawer);
            HudArt.Text("This town", "panel-head__title", head);
            var close = new Button(() => hud.State.SetTown(false)) { name = "town-drawer-close", text = "x", focusable = false };
            close.ClearClassList();
            close.AddToClassList("panel-close");
            head.Add(close);
            hudElement.Add(drawer);
            rows.Clear();
            foreach (var n in DrawerRows)
            {
                var e = root.Q(n);
                if (e == null) continue;
                var st = e.style;
                st.position = Position.Relative;
                st.left = st.right = st.top = st.bottom = StyleKeyword.Auto;
                st.marginLeft = st.marginTop = st.marginRight = 0;
                st.marginBottom = 4;
                st.width = StyleKeyword.Auto;
                st.maxWidth = StyleKeyword.None;
                st.translate = StyleKeyword.None;
                e.AddToClassList("town-drawer__row");
                drawer.Add(e);
                rows.Add(e);
            }
        }

        bool DrawerHasRows()
        {
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].style.display.value != DisplayStyle.None && !rows[i].ClassListContains("hidden")) return true;
            return false;
        }

        // ---------------- The next wave, a line per trail ----------------

        void BuildWave()
        {
            lanesBox = root.Q("wave-lanes");
            lanesBox.Clear();
            cards.Clear();
            var m = runner.Match;
            var map = m.State.Map;
            int lanes = Lanes.Count(map);
            for (int l = 0; l < lanes; l++)
            {
                int lane = l;
                var c = new LaneCard();
                c.Box = HudArt.Box("wave-lane", lanesBox, "wave-lane-" + l);
                c.Box.pickingMode = PickingMode.Position;
                c.Box.style.borderLeftColor = LaneColours.Of(l);
                c.Name = HudArt.Text(LaneColours.Name(map, l), "wave-lane__name", c.Box);
                c.Count = HudArt.Text("", "wave-lane__count", c.Box, "wave-count-" + l);
                c.Box.RegisterCallback<ClickEvent>(_ => { if (board != null) board.Toggle(); });
                HoverCard.Attach(c.Box, () => LaneCardInfo(lane));
                cards.Add(c);
            }
        }

        CardInfo LaneCardInfo(int lane)
        {
            var m = runner.Match;
            if (m == null) return null;
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var p = s.Players[me];
            var c = new CardInfo { Title = LaneColours.Trail(s.Map, lane), Icon = "board" };
            if (s.TeamSize > 1) c.Effects.Add(LaneColours.Riders(s, d, me, lane));
            if (Stream.On(s))
            {
                foreach (var b in s.Buildings)
                    if (b.Owner == me && (Stream.LaneOf(s, b.Id) == lane || Stream.LaneOf(s, b.Id) == Lanes.Count(s.Map))) c.Effects.Add(d.buildings[b.Def].name + (Stream.Works(d, b) ? " sends here" : ": not sending now"));
                c.Hint = "Click a soldier building to pick its trail.";
                return c;
            }
            int none = 0, any = 0;
            for (int u = 0; u < d.units.Count; u++)
            {
                int n = 0;
                for (int i = 0; i < p.BoardSlots.Length; i++)
                    if (p.BoardSlots[i] == u && Lanes.OfSlot(d, s.Map, i) == lane) { n++; if (!p.SlotActive[i]) none++; }
                if (n > 0) c.Effects.Add(n + " " + d.units[u].name + (n == 1 ? "" : "s"));
                any += n;
            }
            if (any == 0) c.Blocked = "No soldiers march here";
            else if (none > 0) c.Blocked = none + (none == 1 ? " place has" : " places have") + " no recruit: the town has too few people";
            c.Hint = "Click to set who marches where (" + GameKeys.Board.Name + ").";
            return c;
        }

        void ShowWave(Match m)
        {
            var d = m.Defs; var p = m.State.Players[runner.HumanPlayer];
            bool stream = Stream.On(m.State); // the core game: how many of ours are on the trail now
            for (int l = 0; l < cards.Count; l++)
            {
                var c = cards[l];
                int full = 0, wait = 0;
                if (stream) foreach (var u in m.State.Units) if (u.Owner == runner.HumanPlayer && !u.IsHero && u.Lane == l) full++;
                for (int i = 0; i < p.BoardSlots.Length && !stream; i++)
                {
                    if (p.BoardSlots[i] < 0 || Lanes.OfSlot(d, m.State.Map, i) != l) continue;
                    if (p.SlotActive[i]) full++; else wait++;
                }
                int key = full * 100 + wait;
                if (key == c.Shown) continue;
                c.Shown = key;
                // How many march there; "3 of 4" while places have no recruit.
                c.Count.text = full + wait == 0 ? "none" : wait == 0 ? full.ToString() : full + " of " + (full + wait);
                c.Box.EnableInClassList("wave-lane--short", wait > 0);
                c.Box.EnableInClassList("wave-lane--empty", full + wait == 0);
            }
        }

        // ---------------- Hovers ----------------

        void BuildHovers()
        {
            var centre = root.Q("score-centre");
            if (centre != null)
            {
                centre.pickingMode = PickingMode.Position;
                HoverCard.Attach(centre, () => Current != null ? Current.ScoreCard() : null);
            }
            var people = root.Q("population-value");
            while (people != null && !people.ClassListContains("stat")) people = people.parent;
            if (people != null && !people.ClassListContains("carded"))
            {
                people.AddToClassList("carded");
                HoverCard.Attach(people, () => Current != null ? Current.PeopleCard() : null);
            }
            var wave = root.Q("wave-timer");
            if (wave != null && !wave.ClassListContains("carded"))
            {
                wave.AddToClassList("carded");
                HoverCard.Attach(wave, () => Current != null ? Current.WaveCard() : null);
            }
        }

        CardInfo ScoreCard()
        {
            var m = runner.Match;
            if (m == null) return null;
            var s = m.State;
            var c = new CardInfo { Title = "How long the match has run" + (runner.Speed > 1 ? ", now at double speed" : ""), Icon = "stat-speed" };
            var lead = root.Q<Label>("score-lead");
            if (lead != null && lead.text.Length > 0 && !Stream.On(s)) c.Effects.Add("Hero gold: " + (lead.text.StartsWith("even") ? "even" : lead.text + (lead.text[0] == '+' ? " ahead" : " behind")));
            var boss = root.Q<Label>("score-boss-time");
            if (boss != null && boss.parent != null && !boss.parent.ClassListContains("hidden"))
                c.Effects.Add(!Stream.On(s) ? (boss.text == "up" ? "The Thunderbird is up" : "The Thunderbird rises in " + boss.text) : boss.text == "up" ? MatchEvents.BossName(s, m.Defs) + " is up" : "The next great monster comes in " + boss.text);
            var ending = root.Q<Label>("ending-clock");
            if (ending != null && ending.text.Length > 0 && !ending.ClassListContains("hidden")) c.Effects.Add(EventFeed.Sentence(ending.text));
            var weather = root.Q<Label>("weather-readout");
            if (weather != null && weather.style.display.value != DisplayStyle.None && weather.text.Length > 0) c.Effects.Add(EventFeed.Sentence(weather.text));
            c.Hint = "Hold " + GameKeys.Score.Name + " for every hero.";
            return c;
        }

        CardInfo PeopleCard()
        {
            var m = runner.Match;
            if (m == null) return null;
            var s = m.State; int me = runner.HumanPlayer;
            var p = s.Players[me];
            int workers = 0;
            foreach (var b in s.Buildings) if (b.Owner == me) workers += b.Workers;
            int free = EconomySystem.FreeWorkers(s, m.Defs, me);
            var c = new CardInfo { Title = p.Population + " people, houses for " + p.PopulationCap, Icon = "workers" };
            c.Effects.Add(workers + " at work, " + p.Enlisted + " enlisted, " + free + " free");
            var feeds = root.Q<Label>("feeds-value");
            if (feeds != null && !feeds.ClassListContains("hidden") && feeds.text.Length > 6) c.Effects.Add("Your food buildings feed " + feeds.text.Substring(6));
            if (p.Population >= p.PopulationCap) c.Blocked = "No room: build a House";
            else c.Hint = "The town grows while there is food and room.";
            return c;
        }

        CardInfo WaveCard()
        {
            var m = runner.Match;
            if (m == null) return null;
            var f = WaveForecast.For(m.State, m.Defs, runner.HumanPlayer);
            var c = new CardInfo { Title = "The next wave", Icon = "board" };
            if (f.Active == 0) c.Blocked = "The board is empty";
            else if (f.Wanted == 0) c.Effects.Add("All " + f.Active + " soldiers are on the field");
            else
            {
                c.Effects.Add(f.Spawning + " of " + f.Wanted + " recruits ride, for " + f.WantedFood + " food and " + f.WantedGold + " gold");
                if (f.Spawning < f.Wanted) c.Blocked = "Not enough " + (f.ShortOfFood && f.ShortOfGold ? "food and gold" : f.ShortOfFood ? "food" : "gold");
            }
            c.Hint = "Press " + GameKeys.Board.Name + " to set who marches where.";
            return c;
        }

        // ---------------- One at a time ----------------

        /// <summary>Whether one of the big windows is open.</summary>
        public static bool AnyOpen { get { var c = Current; if (c != null) foreach (bool on in c.was) if (on) return true; return false; } }

        bool IsOpen(Panel p)
        {
            switch (p)
            {
                case Panel.Hero: return hud.State.HeroOpen;
                case Panel.Board: return (board != null && board.Open) || StreamBoard.Open || BuildBoardHud.Open; // the core game's two boards
                case Panel.Shop: return hud.State.ShopOpen;
                case Panel.Plan: return TownPlanPanel.Current != null && TownPlanPanel.Current.Open;
                case Panel.Stats: return AdvancedStats.IsOpen;
                default: return hud.State.TownOpen;
            }
        }

        void Close(Panel p)
        {
            switch (p)
            {
                case Panel.Hero: hud.State.SetHero(false); break;
                case Panel.Board: if (board != null) board.SetOpen(false); StreamBoard.SetOpen(false); BuildBoardHud.SetOpen(false); break;
                case Panel.Shop: if (placement != null) placement.Select(0); break;
                case Panel.Plan: TownPlanPanel.Current.SetOpen(false); break;
                case Panel.Stats: AdvancedStats.Current.SetOpen(false); break;
                default: hud.State.SetTown(false); break;
            }
        }

        /// <summary>Escape on this frame: closes the hero card or the town drawer and says whether it did
        /// (the board, the shop, the plan and the statistics close themselves).</summary>
        public static bool CloseOnEscape(int frame)
        {
            if (escapeFrame == frame) return true;
            var c = Current;
            if (c == null || c.hud == null) return false;
            var st = c.hud.State;
            if (!st.HeroOpen && !st.TownOpen) return false;
            st.SetHero(false); st.SetTown(false);
            escapeFrame = frame;
            return true;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || drawer == null) return;
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            if (board == null) board = Object.FindAnyObjectByType<BoardPanel>();
            if (GameKeys.Speed.Pressed && !(root.panel.focusController.focusedElement is TextField)) ToggleSpeed();
            if (speed != null && runner.Fast != shownFast) { shownFast = runner.Fast; speed.EnableInClassList("current", shownFast); }
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            if (hud == null) return;
            int fresh = -1;
            for (int i = 0; i < Panels; i++)
            {
                bool open = IsOpen((Panel)i);
                if (open && !was[i]) fresh = i;
                was[i] = open;
            }
            if (fresh >= 0)
                for (int i = 0; i < Panels; i++)
                    if (i != fresh && was[i]) { Close((Panel)i); was[i] = false; }
            marks.Set(was[(int)Panel.Board], runner, hud.Minimap);

            if (m.State.Tick == shownTick && boundTo == m) return;
            boundTo = m;
            shownTick = m.State.Tick;
            ShowWave(m);
            if (m.State.Tick % 5 != 0) return;
            if (speed == null) // the core game: its town board, and the shop once it sells something
            {
                town.EnableInClassList("tool-button--open", StreamBoard.Open);
                shop.EnableInClassList("tool-button--open", hud.State.ShopOpen);
                if (ShopSystem.BuildingOf(m.State, runner.HumanPlayer) != null && ShopSystem.OpensAt(m.State, m.Defs, runner.HumanPlayer) == 0) shop.style.visibility = Visibility.Visible;
                if (m.State.Tick % 10 == 0) FillRound(m.State, m.Defs, runner.HumanPlayer);
                return;
            }
            bool rule = DrawerHasRows();
            town.EnableInClassList("hidden", !rule);
            if (!rule && hud.State.TownOpen) hud.State.SetTown(false);
            shop.EnableInClassList("greyed", ShopSystem.BuildingOf(m.State, runner.HumanPlayer) == null);
            town.EnableInClassList("tool-button--open", hud.State.TownOpen);
            shop.EnableInClassList("tool-button--open", hud.State.ShopOpen);
        }
    }
}
