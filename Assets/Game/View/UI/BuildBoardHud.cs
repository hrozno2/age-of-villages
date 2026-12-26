using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's perks (owner, 25 Dec): the faction is picked before the match and brings its play style; in the match
    /// there are only two perks to pick, one of two each time the Town Hall grows to level 2 and 3. A Perks button on the
    /// bottom bar glows while one waits and never opens anything by itself (owner, 24 Dec); the window it opens shows the
    /// faction's emblem and name and the two pairs as large cards with a picture. A click on one that can be taken sends the
    /// <see cref="PickBranch"/>; Esc, the x or the button closes it. Hidden in every match without factions.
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
            public Label Tag;
            public bool On;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement block, window, body;
        Button button;
        StyleEmblem buttonEmblem;
        Label buttonSub;
        readonly Option[,] pairs = new Option[2, 2]; // the step (Town, Boomtown), then the option
        readonly Label[] steps = new Label[2];
        int shownBuild = -1;
        bool asked;
        Match boundTo;
        bool shows, ready, wasOpen;
        int shownTick = int.MinValue;
        // What the board showed last: the picks and the hall, so its words change only with them.
        int shownKey = int.MinValue;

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
            shownKey = int.MinValue;
            shownTick = int.MinValue;
            shownBuild = -1;
            asked = false;

            // The button: its own block in the bottom bar, before the trail block.
            block = HudArt.Box("console-section bb-block", null, BlockName);
            block.pickingMode = PickingMode.Position;
            button = new Button(Toggle) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("bb-button");
            buttonEmblem = new StyleEmblem("bb-button__emblem");
            button.Add(buttonEmblem);
            HudArt.Text("Perks", "bb-button__title", button);
            buttonSub = HudArt.Text("", "bb-button__sub", button, "build-board-button-sub");
            button.tooltip = "One of two to pick each time your Town Hall grows, at level 2 and at level 3";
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
            StreamControls.Word("Perks", 18, head, "build-board-title").AddToClassList("build-board__title");
            var gap = new VisualElement(); gap.style.flexGrow = 1; head.Add(gap);
            StreamControls.Small(head, "build-board-close", "Close (Esc)", () => Open = false);
            body = HudArt.Box("build-board__body", window);
            WindowFrame.Attach(window);
            window.style.display = DisplayStyle.None;
            hud.Add(window);
        }

        // The button's hover: everything the faction and the perks do for the town.
        CardInfo StyleCard()
        {
            var m = runner != null ? runner.Match : null;
            string faction = m != null ? StyleTag.Mine(m.State, m.Defs, runner.HumanPlayer) : null;
            return faction == null ? PanelKit.Words("Perks", "board", button.tooltip) : PanelKit.Words(faction, "board", StyleTag.All(m.State, m.Defs, runner.HumanPlayer).ToArray());
        }

        // The window for the player's faction: who they are, then the two pairs.
        void Make(GameDefs d, int build)
        {
            shownBuild = build;
            var b = BuildBoard.Rules(d).builds[build];
            buttonEmblem.Set(b);
            body.Clear();
            var who = HudArt.Box("bb-faction", body, "build-board-faction");
            var emblem = new StyleEmblem("bb-faction__emblem");
            emblem.Set(b);
            who.Add(emblem);
            var words = HudArt.Box("bb-faction__words", who);
            HudArt.Text(b.faction, "bb-faction__name", words);
            HudArt.Text(b.text, "bb-faction__text", words);
            for (int step = 0; step < 2; step++)
            {
                steps[step] = HudArt.Text("", "bb-step", body, "build-board-step-" + step);
                var row = HudArt.Box("bb-pair", body);
                for (int k = 0; k < 2; k++)
                {
                    int at = step, o = k;
                    pairs[step, k] = MakeOption(row, "build-board-" + (step == 0 ? "town-" : "boom-") + build + "-" + k, d, (step == 0 ? b.town : b.boomtown)[k], () => Send(new PickBranch { Step = at, Option = o }));
                }
            }
        }

        static Option MakeOption(VisualElement parent, string name, GameDefs d, BoardOption o, System.Action click)
        {
            var x = new Option();
            x.Box = new Button(() => { if (x.On) click(); }) { name = name, focusable = false };
            x.Box.ClearClassList();
            x.Box.AddToClassList("bb-option");
            var icon = new DrawnIcon(FactionCards.PerkIcon(d, o));
            icon.AddToClassList("bb-option__icon");
            x.Box.Add(icon);
            HudArt.Text(o.name, "bb-option__name", x.Box);
            HudArt.Text(o.text, "bb-option__text", x.Box);
            x.Tag = HudArt.Text("", "bb-option__tag", x.Box);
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
            bool on = BuildBoard.On(s, d) && s.Winner == Winner.None;
            if (boundTo != m) { boundTo = m; Open = false; shownKey = int.MinValue; shownTick = int.MinValue; }
            block.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            // One board at a time where the town board stands: the one opened last stays.
            if (Open && !wasOpen) StreamBoard.SetOpen(false);
            else if (Open && StreamBoard.Open) Open = false;
            wasOpen = Open;
            shows = on && Open;
            window.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) { ready = false; return; }
            int me = runner.HumanPlayer, build = BuildBoard.BuildOf(s, me);
            if (build < 0)
            {
                // A match that began without a faction (an old save): the people's first one, once.
                if (!asked) { asked = true; Send(new PickBuild { Build = BuildBoard.Rules(d).builds.IndexOf(FactionCards.FindOrFirst(d, StreamRaces.Of(s, d, me), null)) }); }
                ready = false;
                return;
            }
            if (build != shownBuild) { Make(d, build); shownKey = int.MinValue; shownTick = int.MinValue; }
            if (s.Tick != shownTick || shownTick == int.MinValue)
            {
                ready = BuildBoard.CanPickBranch(s, d, me, 0) || BuildBoard.CanPickBranch(s, d, me, 1);
                int key = (BuildBoard.BranchOf(s, me, 0) + 1) * 64 + (BuildBoard.BranchOf(s, me, 1) + 1) * 8 + Mathf.Clamp(TownTech.HallTier(s, me), 0, 7);
                if (key != shownKey) { shownKey = key; Show(s, d, me); }
                shownTick = s.Tick;
            }
            // The glow: a slow pulse while a choice waits; one class flip a beat, nothing made.
            button.EnableInClassList(ReadyClass, ready);
            button.EnableInClassList(BrightClass, ready && ((int)(Time.unscaledTime / PulseSeconds) & 1) == 0);
            button.EnableInClassList("bb-button--open", shows);
        }

        void Show(MatchState s, GameDefs d, int me)
        {
            var r = BuildBoard.Rules(d);
            buttonSub.text = ready ? "Pick 1 of 2" : "";
            for (int step = 0; step < 2; step++)
            {
                int picked = BuildBoard.BranchOf(s, me, step), level = step == 0 ? r.townTier : r.boomtownTier;
                bool can = BuildBoard.CanPickBranch(s, d, me, step);
                PanelKit.Set(steps[step], picked >= 0 ? "Town Hall level " + level : can ? "Town Hall level " + level + ": pick one now, for the whole match" : "When your Town Hall is level " + level + " you pick one of these");
                for (int k = 0; k < 2; k++)
                    State(pairs[step, k], picked >= 0 ? picked == k ? Can.Chosen : Can.Other : can ? Can.Open : Can.Locked, picked == k ? "Yours" : can ? "Pick" : "");
            }
        }

        enum Can { Open, Chosen, Other, Locked }

        static void State(Option o, Can can, string tag)
        {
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
