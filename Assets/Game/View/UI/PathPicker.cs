using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hero paths round (Badlands): the three-card pick. Opens by itself when one of the human's heroes asks for a build
    /// (its starter delivered, or at 2:00), and from the hero's path row in the posse column at any time until the path
    /// locks. A card: path name, what its signature does, the building its capstone needs ("Needs a Stable", ticked when
    /// the town has one) and the six items as icons. A click picks it; the x hides the panel (the hero then picks its
    /// team's default by itself when the wait runs out). The match does not pause.
    /// </summary>
    public sealed class PathPicker : IHudPart
    {
        public const string RegionName = "path-picker";

        static PathPicker current;

        MatchRunner runner;
        HudController hudc;
        VisualElement panel, cards, hudRoot;
        Label title, sub;
        int slot = -1, shownDef = -1, shownSlot = -1;
        bool manual;
        bool[] dismissed = new bool[Teams.MaxSize];
        Match boundTo;
        readonly Card[] shown = new Card[3];

        sealed class Card
        {
            public Button Box;
            public Label Name, Text, Home;
            public int Path;
        }

        /// <summary>The part built last (tests).</summary>
        public static PathPicker Current { get { return current; } }

        /// <summary>Whether the panel shows.</summary>
        public bool IsOpen { get { return panel != null && !panel.ClassListContains("hidden"); } }

        /// <summary>The team slot the panel picks for (-1: closed).</summary>
        public int Slot { get { return IsOpen ? slot : -1; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            current = this;
            runner = matchRunner;
            var old = root.Q(RegionName);
            if (old != null) old.RemoveFromHierarchy();
            panel = HudArt.Box("region path-picker hidden", null, RegionName);
            panel.pickingMode = PickingMode.Position;
            var head = HudArt.Box("path-picker__head", panel);
            var words = HudArt.Box("path-picker__words", head);
            title = HudArt.Text("", "path-picker__title", words, "path-picker-title");
            sub = HudArt.Text("", "path-picker__sub", words, "path-picker-sub");
            var close = new Button(Close) { name = "path-picker-close", focusable = false, text = "x" };
            close.ClearClassList();
            close.AddToClassList("hero-prompt__close");
            close.AddToClassList("path-picker__close");
            head.Add(close);
            cards = HudArt.Box("path-picker__cards", panel, "path-picker-cards");
            var hud = root.Q("hud") ?? root;
            hud.Add(panel);
            hudRoot = hud;
            slot = shownDef = shownSlot = -1;
            manual = false;
            dismissed = new bool[Teams.MaxSize];
            boundTo = null;
        }

        /// <summary>Opens the pick for the hero in this team slot (the posse row's button), unless its path is locked.</summary>
        public void Open(int teamSlot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Signatures.Active(m.Defs)) return;
            var h = Teams.At(m.State, runner.HumanPlayer, teamSlot);
            if (h == null || BuildPaths.Count(m.Defs, h.Def) == 0 || Signatures.Locked(m.State, m.Defs, h)) return;
            slot = teamSlot;
            manual = true;
            panel.RemoveFromClassList("hidden");
            Refresh();
        }

        /// <summary>The x: hides the panel; a hero still without a path does not open it again by itself.</summary>
        public void Close()
        {
            if (slot >= 0 && slot < dismissed.Length) dismissed[slot] = true;
            slot = -1;
            manual = false;
            if (panel != null) panel.AddToClassList("hidden");
        }

        /// <summary>Picks the card's path for the hero shown (a click on the card; tests).</summary>
        public void Choose(int card)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || slot < 0 || card < 0 || card >= shown.Length || shown[card] == null) return;
            runner.Enqueue(new SetBuildPath { Player = runner.HumanPlayer, Hero = slot, Path = shown[card].Path });
            slot = -1;
            manual = false;
            panel.AddToClassList("hidden");
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || panel == null) return;
            var s = m.State; var d = m.Defs;
            if (boundTo != m) { boundTo = m; dismissed = new bool[Teams.MaxSize]; slot = -1; manual = false; panel.AddToClassList("hidden"); }
            int me = runner.HumanPlayer;
            var sp = s.Shop != null && me >= 0 && me < s.Shop.Players.Length ? s.Shop.Players[me] : null;
            if (sp != null && sp.AskedAt.Length < sp.Path.Length) sp = null;
            if (!Signatures.Active(d) || sp == null || s.Winner != Winner.None) { panel.AddToClassList("hidden"); return; }
            // A shown hero that got its path (or locked) closes; then the first hero that asks and was not waved off opens.
            if (slot >= 0)
            {
                var hs = Teams.At(s, me, slot);
                bool done = hs == null || Signatures.Locked(s, d, hs) || (!manual && sp.Path[slot] >= 0);
                if (done) { slot = -1; manual = false; }
            }
            if (slot < 0)
                for (int k = 0; k < sp.Path.Length && k < dismissed.Length; k++)
                    if (sp.Path[k] < 0 && k < sp.AskedAt.Length && sp.AskedAt[k] >= 0 && !dismissed[k]) { slot = k; break; }
            // The Hero Shop has its own path rows, and the held scoreboard covers the middle: the pick waits behind them.
            if (hudc == null) hudc = Object.FindAnyObjectByType<HudController>();
            bool behind = (hudc != null && hudc.State != null && hudc.State.ShopOpen) || (hudRoot != null && hudRoot.ClassListContains("hud--scoreboard"));
            panel.EnableInClassList("hidden", slot < 0 || behind);
            if (slot < 0 || behind) return;
            var h = Teams.At(s, me, slot);
            if (h.Def != shownDef || slot != shownSlot) Fill(m, h);
            string name = MatchEvents.HeroName(d, h.Def);
            title.text = name + ": pick a build";
            var r = Signatures.Rules(d);
            if (sp.Path[slot] < 0)
            {
                int left = sp.AskedAt[slot] >= 0 ? sp.AskedAt[slot] + r.timeoutTicks - s.Tick : r.timeoutTicks;
                sub.text = "Wait " + HudArt.Seconds(System.Math.Max(0, left)) + " s and the hero picks one. A build locks at " + r.lockItems + " items.";
            }
            else sub.text = "You can change it until the hero owns " + r.lockItems + " items of it.";
            int chosen = sp.Path[slot];
            for (int k = 0; k < shown.Length; k++)
            {
                var c = shown[k];
                if (c == null) continue;
                c.Box.EnableInClassList("chosen", c.Path == chosen);
                var p = BuildPaths.Get(d, h.Def, c.Path);
                int home = Signatures.HomeDef(d, p);
                bool has = home >= 0 && Signatures.HasComplete(s, me, home);
                c.Home.text = home >= 0 ? "Needs a " + d.buildings[home].name + (has ? " ✔" : "") : "";
                c.Home.EnableInClassList("path-card__home--ok", has);
            }
        }

        /// <summary>"for 5 s" keeps its number and unit on one line.</summary>
        public static string Keep(string text) { return System.Text.RegularExpressions.Regex.Replace(text ?? "", @"(\d) s\b", "$1\u00a0s"); }

        void Fill(Match m, HeroState h)
        {
            var s = m.State; var d = m.Defs;
            cards.Clear();
            shownDef = h.Def; shownSlot = slot;
            int n = System.Math.Min(shown.Length, BuildPaths.Count(d, h.Def));
            for (int k = 0; k < shown.Length; k++) shown[k] = null;
            for (int k = 0; k < n; k++)
            {
                int pick = k;
                var p = BuildPaths.Get(d, h.Def, k);
                var c = new Card { Path = k };
                c.Box = new Button(() => Choose(pick)) { name = "path-card-" + k, focusable = false };
                c.Box.ClearClassList();
                c.Box.AddToClassList("path-card");
                c.Name = HudArt.Text(p.name, "path-card__name", c.Box, "path-card-name-" + k);
                c.Text = HudArt.Text(p.signature != null ? Keep(p.signature.text) : "", "path-card__text", c.Box, "path-card-text-" + k);
                c.Home = HudArt.Text("", "path-card__home", c.Box, "path-card-home-" + k);
                var icons = HudArt.Box("path-card__items", c.Box);
                var items = BuildPaths.Items(s, d, h.Def, k);
                for (int i = 0; i < items.Length; i++)
                {
                    var icon = HudArt.Icon(HudArt.Item(d.shop.items[items[i]]), "path-card__item");
                    icon.EnableInClassList("path-card__item--stage", i == 2 || i == 5);
                    icons.Add(icon);
                }
                cards.Add(c.Box);
                shown[k] = c;
            }
        }
    }
}
