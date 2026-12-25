using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's build board (docs/superpowers/specs/2026-12-24-build-board-design.md): a Play Style button on the bottom
    /// bar that glows while a choice waits (<see cref="BuildBoard.Open"/>) and never opens anything by itself (owner,
    /// 24 Dec), and the board it opens: the three builds side by side, each with its look, its words, its pairs
    /// for hall levels 2 and 3 under it (locked ones dimmed, chosen ones marked), and the perks at the
    /// foot with when the next one comes. A click on what can be taken sends the pick; Esc, the x or the
    /// button closes it. It reads the match only; every change is a <see cref="PickBuild"/>, <see cref="PickBranch"/> or
    /// <see cref="PickPerk"/>. Hidden in every match without a board.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BuildBoardHud : IHudPart
    {
        public const string ButtonName = "build-board-button", WindowName = "build-board", BlockName = "build-board-block";
        public const string ReadyClass = "bb-button--ready", BrightClass = "bb-button--bright";
        const int RefreshTicks = 5;
        const float PulseSeconds = 0.55f;

        /// <summary>Whether the board shows; only a click (the button, a tip's button) opens it.</summary>
        public static bool Open { get; private set; }
        public static void SetOpen(bool on) { Open = on; }
        public static void Toggle() { Open = !Open; }

        /// <summary>The part built last (tests).</summary>
        public static BuildBoardHud Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; Current = null; }

        /// <summary>Esc on this frame: closes the board and says whether it did.</summary>
        public static bool CloseOnEscape(int frame)
        {
            if (!Open || Current == null || !Current.shows) return false;
            Open = false;
            return true;
        }

        sealed class Option
        {
            public Button Box;
            public Label Name, Text, Tag;
            public bool On;
        }

        sealed class Column
        {
            public int Build;
            public VisualElement Box;
            public Option Head;
            public readonly Option[] Town = new Option[2], Boom = new Option[2];
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement block, window, perkRow;
        Button button;
        Label buttonSub, pointsText, title;
        readonly System.Collections.Generic.List<Column> columns = new System.Collections.Generic.List<Column>(); // this people's builds
        Option[] perks = new Option[0];
        Match boundTo;
        bool shows, ready, wasOpen;
        int shownTick = int.MinValue;
        // What the board showed last: the picks, the points and the hall, so its words change only with them.
        long shownKey = long.MinValue;

        /// <summary>Whether the button glows now (tests).</summary>
        public bool Ready { get { return ready; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Current = this;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { BlockName, WindowName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var hud = root.Q("hud") ?? root;
            Open = false;
            boundTo = null;
            shownKey = long.MinValue;
            shownTick = int.MinValue;

            // The button: its own block in the bottom bar, before the trail block.
            block = HudArt.Box("console-section bb-block", null, BlockName);
            block.pickingMode = PickingMode.Position;
            button = new Button(Toggle) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("bb-button");
            HudArt.Text("Play\nStyle", "bb-button__title", button);
            buttonSub = HudArt.Text("", "bb-button__sub", button, "build-board-button-sub");
            button.tooltip = "How your town fights: one big choice at the start for the whole match, and one of two each time your Town Hall grows";
            block.Add(button);
            HoverCard.Attach(button, StyleCard);
            block.style.display = DisplayStyle.None;
            var dock = root.Q("build-dock");
            var strip = dock != null ? dock.Q(StreamControls.StripName) : null;
            if (dock == null) hud.Add(block);
            else if (strip != null) dock.Insert(dock.IndexOf(strip), block);
            else dock.Add(block);

            // The board.
            window = StreamControls.Panel(WindowName);
            window.AddToClassList("build-board");
            var head = StreamControls.Row(window);
            head.AddToClassList("build-board__head");
            title = StreamControls.Word("Your play style", 18, head, "build-board-title");
            title.AddToClassList("build-board__title");
            var gap = new VisualElement(); gap.style.flexGrow = 1; head.Add(gap);
            StreamControls.Small(head, "build-board-close", "Close (Esc)", () => Open = false);
            HudArt.Text("Yours for the whole match. You cannot change it later.", "build-board__final", window, "build-board-final");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("build-board__scroll");
            window.Add(scroll);
            var cols = HudArt.Box("build-board__cols", scroll);
            var m = runner != null ? runner.Match : null;
            var r = m != null && BuildBoard.On(m.State, m.Defs) ? BuildBoard.Rules(m.Defs) : null;
            columns.Clear();
            for (int i = 0; r != null && i < r.builds.Count; i++)
                if (BuildBoard.Offers(m.State, m.Defs, runner.HumanPlayer, i)) columns.Add(MakeColumn(cols, m.Defs, r.builds[i], i));
            var foot = HudArt.Box("build-board__perks", window, "build-board-perks");
            var perkHead = HudArt.Box("build-board__perk-head", foot);
            HudArt.Text("Perks", "build-board__caption", perkHead);
            pointsText = HudArt.Text("", "build-board__points", perkHead, "build-board-points");
            perkRow = HudArt.Box("build-board__perk-row", foot);
            perks = new Option[r != null ? r.perks.Count : 0];
            for (int i = 0; i < perks.Length; i++)
            {
                int k = i;
                perks[i] = MakeOption(perkRow, "bb-option bb-option--perk", "build-board-perk-" + i, r.perks[i], () => Send(new PickPerk { Perk = k }));
            }
            window.style.display = DisplayStyle.None;
            hud.Add(window);
        }

        // The button's hover: before the pick what a play style is, then everything the picks do for the town.
        CardInfo StyleCard()
        {
            var m = runner != null ? runner.Match : null;
            string style = m != null ? StyleTag.Mine(m.State, m.Defs, runner.HumanPlayer) : null;
            if (style == null) return PanelKit.Words("Play Style", "board", button.tooltip);
            return PanelKit.Words("What your play style gives you", "board", StyleTag.All(m.State, m.Defs, runner.HumanPlayer).ToArray());
        }

        Column MakeColumn(VisualElement parent, GameDefs d, BoardBuild b, int i)
        {
            var c = new Column { Build = i };
            c.Box = HudArt.Box("bb-col", parent, "build-board-col-" + i);
            var swatch = HudArt.Box("bb-swatch", c.Box);
            var colours = PlaceholderModels.LookColours(b.look);
            for (int k = 0; k < 9; k++) HudArt.Box("bb-swatch__cell", swatch).style.backgroundColor = colours[k % colours.Length];
            c.Head = MakeOption(c.Box, "bb-option bb-option--build", "build-board-build-" + i, b, () => Send(new PickBuild { Build = i }));
            HudArt.Text(TownTech.TierName(d, BuildBoard.Rules(d).townTier) + ": pick 1", "bb-step", c.Box);
            for (int k = 0; k < 2 && b.town != null && k < b.town.Count; k++) { int o = k; c.Town[k] = MakeOption(c.Box, "bb-option", "build-board-town-" + i + "-" + k, b.town[k], () => Send(new PickBranch { Step = 0, Option = o })); }
            HudArt.Text(TownTech.TierName(d, BuildBoard.Rules(d).boomtownTier) + ": pick 1", "bb-step", c.Box);
            for (int k = 0; k < 2 && b.boomtown != null && k < b.boomtown.Count; k++) { int o = k; c.Boom[k] = MakeOption(c.Box, "bb-option", "build-board-boom-" + i + "-" + k, b.boomtown[k], () => Send(new PickBranch { Step = 1, Option = o })); }
            return c;
        }

        static Option MakeOption(VisualElement parent, string cls, string name, BoardOption o, System.Action click)
        {
            var x = new Option();
            x.Box = new Button(() => { if (x.On) click(); }) { name = name, focusable = false };
            x.Box.ClearClassList();
            foreach (var c in cls.Split(' ')) x.Box.AddToClassList(c);
            var top = HudArt.Box("bb-option__top", x.Box);
            x.Name = HudArt.Text(o.name, "bb-option__name", top);
            x.Tag = HudArt.Text("", "bb-option__tag", top);
            x.Text = HudArt.Text(o.text, "bb-option__text", x.Box);
            parent.Add(x.Box);
            return x;
        }

        void Send(Command c)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || (placement != null && placement.InputBlocked)) return;
            c.Player = runner.HumanPlayer;
            runner.Enqueue(c);
            shownTick = int.MinValue; // look again on the next tick, when it has landed
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (window == null || m == null) return;
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            var s = m.State; var d = m.Defs;
            bool on = BuildBoard.On(s, d) && s.Winner == Winner.None && columns.Count > 0;
            if (boundTo != m) { boundTo = m; Open = false; shownKey = long.MinValue; shownTick = int.MinValue; }
            block.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            // One board at a time where the town board stands: the one opened last stays.
            if (Open && !wasOpen) StreamBoard.SetOpen(false);
            else if (Open && StreamBoard.Open) Open = false;
            wasOpen = Open;
            shows = on && Open;
            window.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) { ready = false; return; }
            int me = runner.HumanPlayer;
            if (s.Tick != shownTick || shownTick == int.MinValue)
            {
                var choice = BuildBoard.Open(s, d, me);
                ready = choice != BoardChoice.None;
                long key = Key(s, d, me);
                if (key != shownKey) { shownKey = key; Show(s, d, me, choice); }
                shownTick = s.Tick;
            }
            // The glow: a slow pulse while a choice waits; one class flip a beat, nothing made.
            button.EnableInClassList(ReadyClass, ready);
            button.EnableInClassList(BrightClass, ready && ((int)(Time.unscaledTime / PulseSeconds) & 1) == 0);
            button.EnableInClassList("bb-button--open", shows);
        }

        // Everything the board's words depend on, in one number.
        static long Key(MatchState s, GameDefs d, int me)
        {
            int perksMask = 0;
            var r = BuildBoard.Rules(d);
            for (int i = 0; i < r.perks.Count && i < 16; i++) if (BuildBoard.HasPerk(s, me, i)) perksMask |= 1 << i;
            BuildBoard.NextPointAt(s, d, me, out int counted, out int needed);
            long k = BuildBoard.BuildOf(s, me) + 1;
            k = k * 4 + BuildBoard.BranchOf(s, me, 0) + 1;
            k = k * 4 + BuildBoard.BranchOf(s, me, 1) + 1;
            k = k * 65536 + perksMask;
            k = k * 64 + Mathf.Clamp(BuildBoard.Points(s, d, me), 0, 63);
            k = k * 8 + Mathf.Clamp(TownTech.HallTier(s, me), 0, 7);
            k = k * 256 + Mathf.Clamp(needed - counted, 0, 255);
            return k;
        }

        void Show(MatchState s, GameDefs d, int me, BoardChoice choice)
        {
            var r = BuildBoard.Rules(d);
            int build = BuildBoard.BuildOf(s, me);
            int town = BuildBoard.BranchOf(s, me, 0), boom = BuildBoard.BranchOf(s, me, 1);
            buttonSub.text = choice == BoardChoice.Build ? "Pick one" : choice == BoardChoice.Town || choice == BoardChoice.Boomtown ? "Pick 1 of 2"
                : choice == BoardChoice.Perk ? "Pick a perk" : build >= 0 ? r.builds[build].name : "";
            title.text = choice == BoardChoice.Build ? "Pick your play style" : choice == BoardChoice.Town ? TownTech.TierName(d, r.townTier) + ": pick one of two"
                : choice == BoardChoice.Boomtown ? TownTech.TierName(d, r.boomtownTier) + ": pick one of two" : choice == BoardChoice.Perk ? "Pick a perk" : "Your play style";
            foreach (var c in columns)
            {
                bool mine = build == c.Build, other = build >= 0 && !mine;
                c.Box.EnableInClassList("bb-col--chosen", mine);
                c.Box.EnableInClassList("bb-col--other", other);
                State(c.Head, build < 0 ? Can.Open : mine ? Can.Chosen : Can.Other, build < 0 ? r.builds[c.Build].firstPick ? "Good first pick" : "Pick" : mine ? "Yours" : "");
                for (int k = 0; k < 2; k++)
                {
                    Branch(c.Town[k], mine, town, k, BuildBoard.CanPickBranch(s, d, me, 0), other);
                    Branch(c.Boom[k], mine, boom, k, BuildBoard.CanPickBranch(s, d, me, 1), other);
                }
            }
            int count = BuildBoard.PerkCount(s, me), most = BuildBoard.PerkMost(d), missing = r.perkCost - BuildBoard.Points(s, d, me);
            BuildBoard.NextPointAt(s, d, me, out int counted, out int needed);
            int left = Mathf.Max(0, needed - counted) + (missing - 1) * r.pointEvery; // buildings until the points pay for one
            pointsText.text = count >= most ? "Small bonuses. You have all you can own." : "Small bonuses, " + most + " at most. "
                + (missing <= 0 ? "Pick one now." : "After " + left + " more building" + (left == 1 ? "" : "s") + " you may pick one.");
            for (int i = 0; i < perks.Length; i++)
            {
                if (BuildBoard.HasPerk(s, me, i)) State(perks[i], Can.Chosen, "Yours");
                else if (BuildBoard.CanPickPerk(s, d, me, i)) State(perks[i], Can.Open, "Pick");
                else State(perks[i], count >= most ? Can.Other : Can.Locked, ""); // when it opens is on the line above
            }
        }

        enum Can { Open, Chosen, Other, Locked }

        // One option of a pair: chosen, the other one, open to take now, or locked until the hall's tier.
        static void Branch(Option o, bool mine, int picked, int k, bool can, bool other)
        {
            if (o == null) return;
            if (other) State(o, Can.Other, "");
            else if (mine && picked >= 0) State(o, picked == k ? Can.Chosen : Can.Other, picked == k ? "Yours" : "");
            else if (mine && can) State(o, Can.Open, "Pick");
            else State(o, Can.Locked, ""); // the heading over the pair says when
        }

        static void State(Option o, Can can, string tag)
        {
            if (o == null) return;
            o.Box.EnableInClassList("bb-option--open", can == Can.Open);
            o.Box.EnableInClassList("bb-option--chosen", can == Can.Chosen);
            o.Box.EnableInClassList("bb-option--other", can == Can.Other);
            o.Box.EnableInClassList("bb-option--locked", can == Can.Locked);
            o.On = can == Can.Open; // only what can be taken now takes a click
            if (o.Tag.text != tag) o.Tag.text = tag;
            o.Tag.EnableInClassList("hidden", tag.Length == 0);
        }
    }
}
