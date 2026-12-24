using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's build board (docs/superpowers/specs/2026-12-24-build-board-design.md): a Build button on the bottom
    /// bar that glows while a choice waits (<see cref="BuildBoard.Open"/>) and never opens anything by itself (owner,
    /// 24 Dec), and the board it opens: the three builds side by side, each with its look, its words, its Town pair and its
    /// Boomtown pair under it (locked ones dimmed with "at Town" / "at Boomtown", chosen ones marked), and the perks at the
    /// foot with the points held and when the next comes. A click on what can be taken sends the pick; Esc, the x or the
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
            HudArt.Text("Build", "bb-button__title", button);
            buttonSub = HudArt.Text("", "bb-button__sub", button, "build-board-button-sub");
            button.tooltip = "Your build: one big choice at the start, one at Town, one at Boomtown, and perks for points";
            block.Add(button);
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
            title = StreamControls.Word("Your build", 18, head, "build-board-title");
            title.AddToClassList("build-board__title");
            var gap = new VisualElement(); gap.style.flexGrow = 1; head.Add(gap);
            StreamControls.Small(head, "build-board-close", "Close (Esc)", () => Open = false);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("build-board__scroll");
            window.Add(scroll);
            var cols = HudArt.Box("build-board__cols", scroll);
            var m = runner != null ? runner.Match : null;
            var r = m != null && BuildBoard.On(m.State, m.Defs) ? BuildBoard.Rules(m.Defs) : null;
            columns.Clear();
            for (int i = 0; r != null && i < r.builds.Count; i++)
                if (BuildBoard.Offers(m.State, m.Defs, runner.HumanPlayer, i)) columns.Add(MakeColumn(cols, r.builds[i], i));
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

        Column MakeColumn(VisualElement parent, BoardBuild b, int i)
        {
            var c = new Column { Build = i };
            c.Box = HudArt.Box("bb-col", parent, "build-board-col-" + i);
            var swatch = HudArt.Box("bb-swatch", c.Box);
            var colours = LookColours(b.look);
            for (int k = 0; k < 8; k++) HudArt.Box("bb-swatch__cell", swatch).style.backgroundColor = colours[k % colours.Length];
            c.Head = MakeOption(c.Box, "bb-option bb-option--build", "build-board-build-" + i, b, () => Send(new PickBuild { Build = i }));
            HudArt.Text("At Town", "bb-step", c.Box);
            for (int k = 0; k < 2 && b.town != null && k < b.town.Count; k++) { int o = k; c.Town[k] = MakeOption(c.Box, "bb-option", "build-board-town-" + i + "-" + k, b.town[k], () => Send(new PickBranch { Step = 0, Option = o })); }
            HudArt.Text("At Boomtown", "bb-step", c.Box);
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

        /// <summary>The colour strip over a build's card, by its look: the town's roofs, then what trims them.</summary>
        public static Color[] LookColours(string look)
        {
            switch (look)
            {
                case "ironroofs": return new[] { Palette.Iron, Palette.Tin };
                case "redbarns": return new[] { Palette.BarnRed, Palette.Whitewash };
                case "stripedcanvas": return new[] { Palette.Canvas, Palette.BarnRed };
                case "spikedhides": return new[] { Palette.Leather, Palette.Bone };
                case "scrapplate": return new[] { Palette.Copper, Palette.Iron };
                case "hidetents": return new[] { Palette.Hay, Palette.Leather };
                case "livingwood": return new[] { Palette.Leaf, Palette.Bark };
                case "silverleaf": return new[] { Palette.Birch, Palette.Sage };
                case "leafsails": return new[] { Palette.PineLight, Palette.Whitewash };
                case "icegate": return new[] { Palette.IceDark, Palette.Electric };
                case "rimewall": return new[] { Palette.IceStone, Palette.Snow };
                case "snowdrift": return new[] { Palette.Snow, Palette.IceDark };
                case "stormcopper": return new[] { Palette.Copper, Palette.Electric };
                case "glassgrid": return new[] { Palette.Lapis, Palette.Snow };
                case "lanternarch": return new[] { Palette.GoldFleck, Palette.Lapis };
                case "kettlesmoke": return new[] { Palette.FeltBlack, Palette.HagGlow };
                case "crookedthatch": return new[] { Palette.Hay, Palette.HagShawl };
                case "nightstalls": return new[] { Palette.HagShawl, Palette.GoldFleck };
                default: return new[] { Palette.Tin };
            }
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
            buttonSub.text = choice == BoardChoice.Build ? "Pick one" : choice == BoardChoice.Town ? "Town pick" : choice == BoardChoice.Boomtown ? "Boomtown pick"
                : choice == BoardChoice.Perk ? "Buy a perk" : build >= 0 ? r.builds[build].name : "";
            title.text = choice == BoardChoice.Build ? "Pick your build" : choice == BoardChoice.Town ? "Your town is a Town: pick one of two"
                : choice == BoardChoice.Boomtown ? "Your town is a Boomtown: pick one of two" : choice == BoardChoice.Perk ? "A perk is yours to buy" : "Your build";
            foreach (var c in columns)
            {
                bool mine = build == c.Build, other = build >= 0 && !mine;
                c.Box.EnableInClassList("bb-col--chosen", mine);
                c.Box.EnableInClassList("bb-col--other", other);
                State(c.Head, build < 0 ? Can.Open : mine ? Can.Chosen : Can.Other, build < 0 ? "Pick" : mine ? "Yours" : "");
                for (int k = 0; k < 2; k++)
                {
                    Branch(c.Town[k], mine, town, k, BuildBoard.CanPickBranch(s, d, me, 0), other, "at Town");
                    Branch(c.Boom[k], mine, boom, k, BuildBoard.CanPickBranch(s, d, me, 1), other, "at Boomtown");
                }
            }
            int count = BuildBoard.PerkCount(s, me), most = BuildBoard.PerkMost(d), points = BuildBoard.Points(s, d, me);
            BuildBoard.NextPointAt(s, d, me, out int counted, out int needed);
            int left = Mathf.Max(0, needed - counted);
            pointsText.text = "Points: " + points + "   ·   a perk costs " + r.perkCost + "   ·   " + count + " of " + most + " bought"
                + (count >= most ? "" : "   ·   next point after " + left + " more building" + (left == 1 ? "" : "s"));
            for (int i = 0; i < perks.Length; i++)
            {
                if (BuildBoard.HasPerk(s, me, i)) State(perks[i], Can.Chosen, "Yours");
                else if (BuildBoard.CanPickPerk(s, d, me, i)) State(perks[i], Can.Open, "Buy");
                else State(perks[i], count >= most ? Can.Other : Can.Locked, ""); // the price is on the line above
            }
        }

        enum Can { Open, Chosen, Other, Locked }

        // One option of a pair: chosen, the other one, open to take now, or locked until the hall's tier.
        static void Branch(Option o, bool mine, int picked, int k, bool can, bool other, string when)
        {
            if (o == null) return;
            if (other) State(o, Can.Other, "");
            else if (mine && picked >= 0) State(o, picked == k ? Can.Chosen : Can.Other, picked == k ? "Yours" : "");
            else if (mine && can) State(o, Can.Open, "Pick");
            else State(o, Can.Locked, when);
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
