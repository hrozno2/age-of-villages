using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hero paths round (Badlands): one pick panel for the whole posse. A row of hero tabs across the top (each the
    /// hero's name and "Pick a build", its countdown while it asks, its path's name once picked, or "Locked"), and the
    /// three cards of the selected hero below: path name, what its signature does, the building its capstone needs
    /// ("Needs a Stable", ticked when the town has one) and the six items as icons. It opens by itself when a hero asks
    /// (its starter delivered, or 2:00 plus its slot's stagger) on the hero asking longest; a card click picks and moves
    /// on to the next hero still asking, and the panel closes itself when none is left. The posse column's path row
    /// opens it on that hero at any time until its path locks. The x hides it until another hero asks; a hero left
    /// unpicked takes its team's default by itself when its own wait runs out. The match does not pause.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PathPicker : IHudPart
    {
        public const string RegionName = "path-picker";

        static PathPicker current;

        MatchRunner runner;
        HudController hudc;
        VisualElement panel, tabsRow, cards, hudRoot;
        Label title, sub, town; // HUD theme round: town, the posse's build list under the cards
        int slot = -1, shownDef = -1, shownSlot = -1, askedSeen;
        int factsTick = int.MinValue, factsDef = -1;
        bool open, manual;
        Match boundTo;
        readonly Card[] shown = new Card[3];
        Tab[] tabs = new Tab[0];
        // Per slot: the tick a pick was sent from here (it lands on the next step), so the panel moves on at once.
        int[] sentAt = new int[0];

        sealed class Card
        {
            public Button Box;
            public Label Name, Text, Home, Next;
            public int Path;
        }

        sealed class Tab
        {
            public Button Box;
            public Label Name, State;
        }

        /// <summary>The part built last (tests).</summary>
        public static PathPicker Current { get { return current; } }

        /// <summary>Whether the panel shows.</summary>
        public bool IsOpen { get { return panel != null && !panel.ClassListContains("hidden"); } }

        /// <summary>The team slot whose cards show (-1: closed).</summary>
        public int Slot { get { return IsOpen ? slot : -1; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            current = this;
            runner = matchRunner;
            var old = root.Q(RegionName);
            if (old != null) old.RemoveFromHierarchy();
            panel = HudArt.Box("region path-picker hidden", null, RegionName);
            panel.pickingMode = PickingMode.Position;
            PanelKit.Frame(panel);
            var head = HudArt.Box("path-picker__head", panel);
            var words = HudArt.Box("path-picker__words", head);
            title = HudArt.Text("", "path-picker__title", words, "path-picker-title");
            sub = HudArt.Text("", "path-picker__sub", words, "path-picker-sub");
            head.Add(PanelKit.Close("path-picker-close", Close));
            tabsRow = HudArt.Box("path-picker__tabs", panel, "path-picker-tabs");
            cards = HudArt.Box("path-picker__cards", panel, "path-picker-cards");
            town = HudArt.Text("", "path-picker__town action-button__hidden", panel, "path-picker-town");
            var hud = root.Q("hud") ?? root;
            hud.Add(panel);
            hudRoot = hud;
            slot = shownDef = shownSlot = -1;
            factsTick = int.MinValue; factsDef = -1;
            open = false;
            askedSeen = 0;
            tabs = new Tab[0];
            sentAt = new int[0];
            boundTo = null;
        }

        /// <summary>Opens the panel on the hero in this team slot (the posse row's button), unless its path is locked.</summary>
        public void Open(int teamSlot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Signatures.Active(m.Defs)) return;
            if (StreamSquadPath.Active(m.State, m.Defs)) // the core game: one card for the whole squad
            {
                if (BuildBoard.On(m.State, m.Defs) || StreamSquadPath.Locked(m.State, m.Defs, runner.HumanPlayer)) return; // the build sets the card
                slot = System.Math.Max(0, teamSlot);
                open = manual = true;
                Refresh();
                return;
            }
            var h = Teams.At(m.State, runner.HumanPlayer, teamSlot);
            if (h == null || BuildPaths.Count(m.Defs, h.Def) == 0 || Signatures.Locked(m.State, m.Defs, h)) return;
            slot = teamSlot;
            open = true;
            manual = true;
            Refresh();
        }

        /// <summary>The x: hides the panel until another hero asks.</summary>
        public void Close()
        {
            open = false;
            if (panel != null) panel.AddToClassList("hidden");
        }

        /// <summary>Shows this hero's cards (a click on its tab), unless its path is locked.</summary>
        public void SelectTab(int teamSlot)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var h = Teams.At(m.State, runner.HumanPlayer, teamSlot);
            if (h == null || Signatures.Locked(m.State, m.Defs, h)) return;
            slot = teamSlot;
            Refresh();
        }

        /// <summary>Picks the card's path for the hero shown (a click on the card; tests), then moves to the next hero
        /// still asking, or closes when none is left.</summary>
        public void Choose(int card)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || slot < 0 || card < 0 || card >= shown.Length || shown[card] == null) return;
            if (StreamSquadPath.Active(m.State, m.Defs))
            {
                runner.Enqueue(new SetSquadPath { Player = runner.HumanPlayer, Card = shown[card].Path });
                Close();
                return;
            }
            runner.Enqueue(new SetBuildPath { Player = runner.HumanPlayer, Hero = slot, Path = shown[card].Path });
            if (slot < sentAt.Length) sentAt[slot] = m.State.Tick;
            int next = NextAsking(m, slot);
            slot = next;
            if (next < 0) Close();
            else Refresh();
        }

        // Still waiting on a pick: no path, and no pick sent from here that has yet to land.
        bool Waiting(MatchState s, ShopPlayer sp, int k)
        {
            if (sp.Path[k] >= 0) return false;
            return k >= sentAt.Length || sentAt[k] == int.MinValue || s.Tick - sentAt[k] > 5;
        }

        // The hero asking longest (other than skip), or -1.
        int NextAsking(Match m, int skip)
        {
            var s = m.State;
            var sp = Player(m);
            if (sp == null) return -1;
            int best = -1, bestAt = int.MaxValue;
            for (int k = 0; k < sp.Path.Length && k < sp.AskedAt.Length; k++)
            {
                if (k == skip || sp.AskedAt[k] < 0 || !Waiting(s, sp, k)) continue;
                if (sp.AskedAt[k] < bestAt) { best = k; bestAt = sp.AskedAt[k]; }
            }
            return best;
        }

        ShopPlayer Player(Match m)
        {
            var s = m.State;
            int me = runner.HumanPlayer;
            var sp = s.Shop != null && me >= 0 && me < s.Shop.Players.Length ? s.Shop.Players[me] : null;
            return sp != null && sp.AskedAt.Length >= sp.Path.Length ? sp : null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || panel == null) return;
            var s = m.State; var d = m.Defs;
            if (boundTo != m) { boundTo = m; slot = -1; open = false; manual = false; askedSeen = 0; tabs = new Tab[0]; shownSlot = -1; panel.AddToClassList("hidden"); }
            var sp = Player(m);
            if (!Signatures.Active(d) || sp == null || s.Winner != Winner.None) { panel.AddToClassList("hidden"); return; }
            if (BuildBoard.On(s, d)) { panel.AddToClassList("hidden"); return; } // the core game's build board sets the squad's card
            if (StreamSquadPath.Active(s, d)) { RefreshSquad(m); return; }
            if (sentAt.Length != sp.Path.Length) { sentAt = new int[sp.Path.Length]; for (int k = 0; k < sentAt.Length; k++) sentAt[k] = int.MinValue; }
            // Match screen redesign: a new ask no longer opens the panel over the fight. The hero's face is marked and the
            // message list offers the pick (MatchNews); Open does the rest.
            int asked = 0;
            for (int k = 0; k < sp.Path.Length && k < sp.AskedAt.Length; k++) if (sp.AskedAt[k] >= 0) asked++;
            askedSeen = asked;
            // Opened by an ask: it follows the heroes still asking (one that picked itself is passed over) and closes
            // when none is left.
            if (open && !manual)
            {
                if (slot < 0 || !Waiting(s, sp, slot)) slot = NextAsking(m, -1);
                if (slot < 0) open = false;
            }
            if (open && slot >= 0)
            {
                var hs = Teams.At(s, runner.HumanPlayer, slot);
                if (hs == null || Signatures.Locked(s, d, hs)) slot = NextAsking(m, slot);
            }
            if (open && slot < 0) { slot = NextAsking(m, -1); if (slot < 0) open = false; }
            // The Hero Shop has its own path rows, and the held scoreboard covers the middle: the pick waits behind them.
            if (hudc == null) hudc = Object.FindAnyObjectByType<HudController>();
            bool behind = (hudc != null && hudc.State != null && hudc.State.ShopOpen) || (hudRoot != null && hudRoot.ClassListContains("hud--scoreboard"));
            bool showing = open && slot >= 0 && !behind;
            if (showing && panel.ClassListContains("hidden")) HudSkin.Enter(panel); // HUD theme round
            panel.EnableInClassList("hidden", !showing);
            if (!showing) return;
            if (tabs.Length != sp.Path.Length) MakeTabs(m, sp.Path.Length);
            var r = Signatures.Rules(d);
            for (int k = 0; k < tabs.Length; k++)
            {
                var t = tabs[k];
                var hk = Teams.At(s, runner.HumanPlayer, k);
                if (hk == null) continue;
                PanelKit.Set(t.Name, HudArt.ShortName(MatchEvents.HeroName(d, hk.Def)));
                bool locked = Signatures.Locked(s, d, hk);
                var p = Signatures.PathOf(s, d, hk);
                bool asks = sp.AskedAt[k] >= 0 && Waiting(s, sp, k);
                string state;
                if (locked && p != null) state = "Locked: " + p.name;
                else if (p != null) state = p.name;
                else if (!Waiting(s, sp, k)) state = "Picked";
                else if (asks) state = "Asks · " + HudArt.Seconds(System.Math.Max(0, sp.AskedAt[k] + r.timeoutTicks - s.Tick)) + " s";
                else state = "Pick a build";
                PanelKit.Set(t.State, state);
                t.Box.EnableInClassList("path-tab--asking", asks);
                t.Box.EnableInClassList("path-tab--picked", p != null);
                t.Box.EnableInClassList("path-tab--locked", locked);
                t.Box.EnableInClassList("selected", k == slot);
            }
            var h = Teams.At(s, runner.HumanPlayer, slot);
            if (h.Def != shownDef || slot != shownSlot) Fill(m, h);
            string name = MatchEvents.HeroName(d, h.Def);
            PanelKit.Set(title, name + ": pick a build");
            if (sp.Path[slot] < 0 && sp.AskedAt[slot] >= 0)
            {
                int left = sp.AskedAt[slot] + r.timeoutTicks - s.Tick;
                PanelKit.Set(sub, "The hero picks one itself in " + HudArt.Seconds(System.Math.Max(0, left)) + " s");
            }
            else if (sp.Path[slot] < 0) PanelKit.Set(sub, "It locks at " + r.lockItems + " items");
            else PanelKit.Set(sub, "You can change it until " + r.lockItems + " items");
            int chosen = sp.Path[slot];
            for (int k = 0; k < shown.Length; k++)
            {
                var c = shown[k];
                if (c == null) continue;
                c.Box.EnableInClassList("chosen", c.Path == chosen);
                var p = BuildPaths.Get(d, h.Def, c.Path);
                c.Home.text = HomeText(s, d, runner.HumanPlayer, p, out bool has);
                c.Home.EnableInClassList("path-card__home--ok", has);
            }
            // HUD theme round: the next items and the town's list, once every few ticks (they change on a purchase).
            if (s.Tick >= factsTick + 5 || s.Tick < factsTick || h.Def != factsDef)
            {
                factsTick = s.Tick; factsDef = h.Def;
                for (int k = 0; k < shown.Length; k++)
                {
                    var c = shown[k];
                    if (c == null) continue;
                    string next = PathFacts.NextLine(s, d, h, c.Path);
                    if (c.Next.text != next) c.Next.text = next;
                }
                string line = PathFacts.TownLine(s, d, runner.HumanPlayer, out int missing);
                if (town.text != line) town.text = line;
            }
        }

        // The core game: three squad cards, each naming what every hero of the posse rides on it.
        const int SquadShown = -2;

        void RefreshSquad(Match m)
        {
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            if (open && StreamSquadPath.Locked(s, d, me)) open = false;
            if (hudc == null) hudc = Object.FindAnyObjectByType<HudController>();
            bool behind = (hudc != null && hudc.State != null && hudc.State.ShopOpen) || (hudRoot != null && hudRoot.ClassListContains("hud--scoreboard"));
            bool showing = open && !behind;
            if (showing && panel.ClassListContains("hidden")) HudSkin.Enter(panel);
            panel.EnableInClassList("hidden", !showing);
            if (!showing) return;
            tabsRow.AddToClassList("hidden");
            if (shownSlot != SquadShown) FillSquad(m);
            PanelKit.Set(title, "Your posse: one path for all five");
            int card = StreamSquadPath.CardOf(s, me), asked = StreamSquadPath.AskedAt(s, me);
            var r = Signatures.Rules(d);
            if (card < 0 && asked >= 0) PanelKit.Set(sub, "They pick one themselves in " + HudArt.Seconds(System.Math.Max(0, asked + r.timeoutTicks - s.Tick)) + " s");
            else if (card < 0) PanelKit.Set(sub, "Each hero rides its own version of the card");
            else PanelKit.Set(sub, "You can change it until a hero owns " + r.lockItems + " items of its path");
            for (int k = 0; k < shown.Length; k++) if (shown[k] != null) shown[k].Box.EnableInClassList("chosen", shown[k].Path == card);
        }

        void FillSquad(Match m)
        {
            var s = m.State; var d = m.Defs;
            cards.Clear();
            shownSlot = SquadShown; shownDef = -1;
            var list = StreamSquadPath.Cards(d);
            for (int k = 0; k < shown.Length; k++)
            {
                shown[k] = null;
                if (k >= list.Count) continue;
                int pick = k;
                var sc = list[k];
                var c = new Card { Path = k };
                c.Box = new Button(() => Choose(pick)) { name = "path-card-" + k, focusable = false };
                c.Box.ClearClassList();
                c.Box.AddToClassList("path-card");
                c.Box.AddToClassList("squad-card");
                c.Box.AddToClassList(PathFacts.KindClass(sc.kind).Replace("path-kind--", "path-card--"));
                var head = HudArt.Box("path-card__head", c.Box);
                var picture = HudArt.Box("path-card__picture", head);
                picture.Add(HudArt.Icon(PathFacts.KindIcon(sc.kind), "path-card__kind-image"));
                var words = HudArt.Box("path-card__words", head);
                c.Name = HudArt.Text(sc.name, "path-card__name", words, "path-card-name-" + k);
                HudArt.Text(sc.text, "path-card__kind", words, "path-card-kind-" + k);
                var lines = HudArt.Box("squad-card__lines", c.Box, "squad-card-lines-" + k);
                for (int slotK = 0; slotK < s.TeamSize; slotK++)
                {
                    var h = Teams.At(s, runner.HumanPlayer, slotK);
                    int path = h != null ? StreamSquadPath.PathFor(d, k, h.Def) : -1;
                    var p = path >= 0 ? BuildPaths.Get(d, h.Def, path) : null;
                    if (p == null) continue;
                    HudArt.Text(HudArt.ShortName(MatchEvents.HeroName(d, h.Def)) + ": " + p.name, "squad-card__hero", lines, "squad-card-hero-" + k + "-" + slotK);
                    HudArt.Text(p.signature != null ? p.signature.text : "", "squad-card__does", lines, "squad-card-does-" + k + "-" + slotK);
                }
                cards.Add(c.Box);
                shown[k] = c;
            }
        }

        /// <summary>"Needs a Stable", with a tick when the town has one ("" for a path without a home).</summary>
        public static string HomeText(MatchState s, GameDefs d, int player, BuildPathDef p, out bool has)
        {
            int home = p != null ? Signatures.HomeDef(d, p) : -1;
            has = home >= 0 && Signatures.HasComplete(s, player, home);
            return home >= 0 ? "Needs a " + d.buildings[home].name + (has ? " ✔" : "") : "";
        }

        void MakeTabs(Match m, int n)
        {
            tabsRow.Clear();
            tabs = new Tab[n];
            for (int k = 0; k < n; k++)
            {
                int pick = k;
                var t = tabs[k] = new Tab();
                t.Box = new Button(() => SelectTab(pick)) { name = "path-tab-" + k, focusable = false };
                t.Box.ClearClassList();
                t.Box.AddToClassList("path-tab");
                t.Name = HudArt.Text("", "path-tab__name", t.Box, "path-tab-name-" + k);
                t.State = HudArt.Text("", "path-tab__state", t.Box, "path-tab-state-" + k);
                tabsRow.Add(t.Box);
            }
        }

        CardInfo PathCard(int path)
        {
            var m = runner != null ? runner.Match : null;
            var h = m != null && slot >= 0 ? Teams.At(m.State, runner.HumanPlayer, slot) : null;
            return h != null && path < BuildPaths.Count(m.Defs, h.Def) ? PathFacts.Card(m.State, m.Defs, runner.HumanPlayer, h, path) : null;
        }

        void Fill(Match m, HeroState h)
        {
            var s = m.State; var d = m.Defs;
            cards.Clear();
            shownDef = h.Def; shownSlot = slot;
            factsTick = int.MinValue;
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
                c.Box.AddToClassList(PathFacts.KindClass(p.kind).Replace("path-kind--", "path-card--")); // HUD theme round
                // HUD theme round: kind, name, what the signature does, its home building and the next item, so the
                // three cards differ at a glance.
                // The picture of its kind and its name big, one sentence, then its home and its six items. The rest (what
                // comes next, when it locks) is the hover card.
                var top = HudArt.Box("path-card__top", c.Box, "path-card-top-" + k);
                top.pickingMode = PickingMode.Position;
                HoverCard.Attach(top, () => PathCard(pick));
                var head = HudArt.Box("path-card__head", top);
                var picture = HudArt.Box("path-card__picture", head);
                picture.Add(HudArt.Icon(PathFacts.KindIcon(p.kind), "path-card__kind-image"));
                var words = HudArt.Box("path-card__words", head);
                c.Name = HudArt.Text(p.name, "path-card__name", words, "path-card-name-" + k);
                HudArt.Text(string.IsNullOrEmpty(p.kind) ? "Utility" : p.kind, "path-card__kind", words, "path-card-kind-" + k);
                c.Text = HudArt.Text(p.signature != null ? p.signature.text : "", "path-card__text", top, "path-card-text-" + k);
                var icons = HudArt.Box("path-card__items", c.Box);
                var items = BuildPaths.Items(s, d, h.Def, k);
                for (int i = 0; i < items.Length; i++)
                {
                    int item = items[i];
                    var slotBox = HudArt.Box("pn-slot path-card__item", icons);
                    slotBox.EnableInClassList("path-card__item--stage", i == 2 || i == 5);
                    slotBox.pickingMode = PickingMode.Position;
                    slotBox.Add(HudArt.Icon(HudArt.Item(d.shop.items[item]), "pn-slot__image"));
                    HoverCard.Attach(slotBox, () => runner.Match != null ? GameCards.ForItem(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, item) : null);
                }
                c.Home = HudArt.Text("", "path-card__home", c.Box, "path-card-home-" + k);
                c.Next = HudArt.Text("", "action-button__hidden", c.Box, "path-card-next-" + k);
                cards.Add(c.Box);
                shown[k] = c;
            }
        }
    }
}
