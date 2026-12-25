using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// UI declutter round (owner: "advanced stats should be in an advanced stats board, and the default ui should only
    /// show whats absolutely neccesary"): the Advanced stats board over the world box, closed by default, opened and
    /// closed by its button under the score ("stats-open") or I, closed by Esc or its x; open or closed is remembered
    /// for the session. It holds what is information rather than a decision, in four groups: Teams (yours against
    /// theirs, kills, team morale with Praise and Flame, their five, the recent feed), Heroes (each of your five: level,
    /// health, damage, range, deaths, purse, lane, stance, focus, what it is doing), Economy (income per minute, free
    /// people, what the farms feed, enlisted) and Town and Defence (the comp read-out, hall tier, Town plan, Town Wall
    /// and fort numbers). The comp read-out, the morale row, the rates and the free, feeds and enlisted labels are the
    /// HUD's own elements moved in here, so the parts that fill them keep doing so. Regions "stats-toggle" and
    /// "stats-board"; it never reaches the warning line or the build bar.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class AdvancedStats : IHudPart
    {
        public const string BoardName = "stats-board", ToggleName = "stats-toggle", OpenButton = "stats-open", CloseButton = "stats-close";
        const int RecentLines = 8;

        /// <summary>The HUD elements moved into the board, by name.</summary>
        public static readonly string[] Moved = { "food-rate", "wood-rate", "gold-rate", "free-value", "feeds-value", "enlisted-value", "comp-readout", "chat-strip" };

        /// <summary>The board's state for the session: closed until the player opens it.</summary>
        static bool remembered;

        // Domain reload is off in the editor: each play starts with the board closed and no Esc used.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { remembered = false; EscapeUsedFrame = -1; Current = null; }

        /// <summary>The part built last (for the pause menu's Esc and the tutorial).</summary>
        public static AdvancedStats Current { get; private set; }

        /// <summary>The frame an Esc closed the board (the pause menu then leaves that Esc alone).</summary>
        public static int EscapeUsedFrame { get; private set; } = -1;

        MatchRunner runner;
        PlacementController placement;
        VisualElement hud, board, toggleRegion;
        Button toggle;
        bool open, planWasOpen;
        int shownTick = int.MinValue, keyFrame = -1;

        // Teams
        readonly Label[] tally = new Label[5];
        readonly Label[] enemies = new Label[5];
        VisualElement moraleMount, recentBox;
        readonly List<string> recent = new List<string>();
        bool recentDirty = true;
        MatchEvents events;
        // Heroes
        readonly Label[] heroHead = new Label[5], heroStats = new Label[5], heroOrders = new Label[5];
        // Town and Defence
        VisualElement compMount, enlisted;
        Label hall, plan, wall, sections, escorts, fortified;
        // Glue round: the storage limit and the town's helps.
        Label storage;
        readonly Label[] helps = new Label[3];

        /// <summary>Whether the board is open.</summary>
        public bool Open { get { return open; } }

        /// <summary>Whether the board is open, for scripts that have no instance (the tutorial).</summary>
        public static bool IsOpen { get { return Current != null && Current.open; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            Current = this;
            placement = Object.FindAnyObjectByType<PlacementController>();
            hud = root.Q("hud") ?? root;

            // The board is kept across rebuilds: the elements other parts fill were moved into it.
            board = hud.Q(BoardName);
            if (board == null)
            {
                board = HudArt.Box("region stats-board panel-wood", null, BoardName);
                board.pickingMode = PickingMode.Position;
            }
            // The HUD's own elements this board holds: found (wherever they are now) before the old body goes.
            var keep = new Dictionary<string, VisualElement>();
            foreach (var n in Moved) keep[n] = root.Q(n);
            foreach (var n in Moved) if (keep[n] != null) keep[n].RemoveFromHierarchy();
            foreach (var mine in new[] { "stats-head", "stats-body" })
            {
                var old = board.Q(mine);
                if (old != null) old.RemoveFromHierarchy();
            }
            var oldToggle = hud.Q(ToggleName);
            if (oldToggle != null) oldToggle.RemoveFromHierarchy();

            var head = HudArt.Box("stats-board__head", board, "stats-head");
            HudArt.Text("Statistics", "caption stats-board__title", head);
            HudArt.Text(GameKeys.Stats.Name + " or Esc closes", "stats-board__hint", head);
            head.Add(PanelKit.Close(CloseButton, () => SetOpen(false)));

            var body = new ScrollView(ScrollViewMode.Vertical) { name = "stats-body" };
            body.AddToClassList("stats-board__body");
            body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            board.Add(body);
            var cols = HudArt.Box("stats-board__cols", body);
            var teams = HudArt.Box("stats-col", cols, "stats-col-teams");
            var heroes = HudArt.Box("stats-col", cols, "stats-col-heroes");
            var town = HudArt.Box("stats-col", cols, "stats-col-town");

            // Teams
            var t = Section(teams, "Teams", "stats-teams");
            string[] keys = { "Level", "Items", "Hero gold", "Towers", "Kills" };
            for (int i = 0; i < keys.Length; i++) tally[i] = Row(t, keys[i], "stats-tally-" + i);
            moraleMount = HudArt.Box("stats-morale", t, "stats-morale");
            HudArt.Text("Their five", "caption stats-sub", t);
            for (int i = 0; i < enemies.Length; i++) enemies[i] = HudArt.Text("", "stats-line", t, "stats-enemy-" + i);
            var r = Section(teams, "Recent", "stats-recent-section");
            recentBox = HudArt.Box("stats-recent", r, "stats-recent");

            // Heroes
            var h = Section(heroes, "Heroes", "stats-heroes");
            for (int i = 0; i < heroHead.Length; i++)
            {
                var box = HudArt.Box("stats-hero", h, "stats-hero-" + i);
                heroHead[i] = HudArt.Text("", "stats-hero__head", box, "stats-hero-head-" + i);
                heroStats[i] = HudArt.Text("", "stats-line", box, "stats-hero-stats-" + i);
                heroOrders[i] = HudArt.Text("", "stats-line stats-line--dim", box, "stats-hero-orders-" + i);
            }

            // Economy, Town, Defence
            var e = Section(town, "Economy", "stats-economy");
            Move(keep["food-rate"], Row(e, "Food per minute", null));
            Move(keep["wood-rate"], Row(e, "Wood per minute", null));
            Move(keep["gold-rate"], Row(e, "Gold per minute", null));
            Move(keep["free-value"], Row(e, "People without work", null));
            Move(keep["feeds-value"], Row(e, "People the farms feed", null));
            Move(enlisted = keep["enlisted-value"], Row(e, "Enlisted", null));
            // The bar's ENLISTED block keeps only its icon and caption once its number left: it goes too.
            var enlistedStat = root.Q("resource-bar");
            if (enlistedStat != null)
                foreach (var stat in enlistedStat.Query(className: "stat").ToList())
                    if (stat.Q(className: "icon-enlisted") != null) stat.AddToClassList("stats-moved");

            storage = Row(e, "Storage limit", "stats-storage");
            helps[0] = Row(e, "Bounty posters", "stats-help-bounty");
            helps[1] = Row(e, "Hired hands", "stats-help-hire");
            helps[2] = Row(e, "Provisions", "stats-help-provisions");

            var tw = Section(town, "Town", "stats-town");
            compMount = HudArt.Box("stats-comp", tw, "stats-comp");
            Move(keep["comp-readout"], compMount);
            hall = Row(tw, "Hall", "stats-hall");
            plan = Row(tw, "Town plan", "stats-plan");
            var df = Section(town, "Defence", "stats-defence");
            wall = Row(df, "Town Wall", "stats-wall");
            sections = Row(df, "Sections", "stats-sections");
            escorts = Row(df, "Escorts", "stats-escorts");
            fortified = Row(df, "Fortified camps", "stats-fortified");
            Move(keep["chat-strip"], moraleMount);

            PanelKit.Frame(board);
            if (board.parent != hud) hud.Add(board);
            // The button sits under the score, where the you-against-them strip was.
            toggleRegion = HudArt.Box("region stats-toggle", null, ToggleName);
            toggle = new Button(() => SetOpen(!open)) { name = OpenButton, focusable = false };
            toggle.ClearClassList();
            toggle.AddToClassList("stats-toggle__button");
            HudArt.Text(CoreScreen.On(runner) ? "Stats" : "Advanced stats", "stats-toggle__text", toggle);
            HudArt.Text(GameKeys.Stats.Name, "key-badge stats-toggle__key", toggle);
            HoverCard.Attach(toggle, () => new CardInfo
            {
                Title = "Advanced stats", Icon = "plan",
                Hint = "Press " + GameKeys.Stats.Name + ". " + (runner != null && runner.Match != null && AgeOfVillages.Sim.Stream.On(runner.Match.State)
                    ? "You against them, your income, each hero's numbers, the wall and what happened last."
                    : "Yours against theirs, income per minute, morale, each hero's numbers, the comp, the wall and the recent feed."),
            });
            toggleRegion.Add(toggle);
            var header = hud.Q("score-header");
            if (header != null) hud.Insert(hud.IndexOf(header) + 1, toggleRegion); else hud.Add(toggleRegion);

            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
            recentDirty = true;
            shownTick = int.MinValue;
            open = remembered;
            Apply();
        }

        static VisualElement Section(VisualElement col, string title, string name)
        {
            var box = HudArt.Box("stats-section", col, name);
            HudArt.Text(title, "caption stats-section__title", box);
            return box;
        }

        // A key on the left and the value on the right; the value label is returned (its row when name is null and
        // a moved label takes the value's place).
        static Label Row(VisualElement parent, string key, string name)
        {
            var row = HudArt.Box("stats-row", parent);
            HudArt.Text(key, "stats-row__key", row);
            if (name == null) { row.AddToClassList("stats-row--moved"); return HudArt.Text("", "stats-row__slot hidden", row); }
            return HudArt.Text("", "stats-row__value", row, name);
        }

        // Puts a HUD element in the board where `place` is (a row's empty slot, or into a mount).
        static void Move(VisualElement e, VisualElement place)
        {
            if (e == null || place == null) return;
            e.RemoveFromHierarchy();
            if (place is Label && place.parent != null) { place.parent.Insert(place.parent.IndexOf(place), e); e.AddToClassList("stats-moved-value"); }
            else place.Add(e);
        }

        /// <summary>Opens or closes the board (its button, I, Esc and the x).</summary>
        public void SetOpen(bool on)
        {
            open = on;
            remembered = on;
            if (on)
            {
                // The board and the Town plan share the world box: one at a time.
                var plan = TownPlanPanel.Current;
                if (plan != null && plan.Open) plan.SetOpen(false);
                planWasOpen = false;
            }
            shownTick = int.MinValue;
            Apply();
        }

        void Apply()
        {
            if (board == null) return;
            board.EnableInClassList("hidden", !open);
            if (hud != null) HudState.Mark(hud, "hud--stats", open, "event-feed", "announce", "fight-card");
            if (toggle != null) toggle.EnableInClassList("stats-toggle__button--open", open);
            if (open) Fill();
        }

        void OnEvent(MatchEvent e)
        {
            if (e.Kind == MatchEventKind.HighNoon || e.Kind == MatchEventKind.Sundown) return;
            var m = runner != null ? runner.Match : null;
            string clock = m != null ? HudArt.Clock(m.State.Tick / 10) : "";
            string text = e.Kind == MatchEventKind.TowerFell && !string.IsNullOrEmpty(e.Sub) ? e.Sub : e.Text;
            if (string.IsNullOrEmpty(text)) return;
            recent.Insert(0, clock + "  " + text);
            while (recent.Count > RecentLines) recent.RemoveAt(recent.Count - 1);
            recentDirty = true;
        }

        public void Refresh()
        {
            if (board == null || runner == null || runner.Match == null) return;
            if (events != MatchEvents.Current)
            {
                if (events != null) events.Raised -= OnEvent;
                events = MatchEvents.Current;
                if (events != null) events.Raised += OnEvent;
            }
            ReadKeys();
            var plan = TownPlanPanel.Current;
            bool planOpen = plan != null && plan.Open;
            // The Town plan opened (P or its button) while the board was open: the plan wins the world box.
            if (open && planOpen && !planWasOpen) SetOpen(false);
            planWasOpen = planOpen;
            if (!open) return;
            var s = runner.Match.State;
            if (s.Tick < shownTick + 5 && s.Tick >= shownTick && !recentDirty) return;
            Fill();
        }

        void ReadKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || keyFrame == Time.frameCount) return;
            keyFrame = Time.frameCount;
            bool typing = board.panel != null && board.panel.focusController.focusedElement is TextField;
            bool blocked = placement != null && placement.InputBlocked;
            if (!typing && !blocked && GameKeys.Stats.Pressed) SetOpen(!open);
            if (kb.escapeKey.wasPressedThisFrame) CloseOnEscape(Time.frameCount);
        }

        /// <summary>Esc on this frame: closes the board when it is open (once a frame) and says whether it did.</summary>
        public static bool CloseOnEscape(int frame)
        {
            if (EscapeUsedFrame == frame) return true;
            var b = Current;
            if (b == null || !b.open) return false;
            if (b.placement != null && (b.placement.EscapeUsedFrame == frame || b.placement.InputBlocked)) return false;
            b.SetOpen(false);
            EscapeUsedFrame = frame;
            return true;
        }

        void Fill()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State; var d = m.Defs;
            shownTick = s.Tick;
            int me = runner.HumanPlayer, them = Sides.Rival(s, me);
            bool team = s.Players.Length > 1 && s.Heroes.Length > 0;

            // Teams
            var a = TeamTally.Of(s, d, me);
            var b = team ? TeamTally.Of(s, d, them) : new TeamTally();
            Versus(tally[0], TeamTally.Level(a.LevelTenths), TeamTally.Level(b.LevelTenths), a.LevelTenths - b.LevelTenths, 5);
            Versus(tally[1], a.Items.ToString(), b.Items.ToString(), a.Items - b.Items, 1);
            Versus(tally[2], a.Gold.ToString(), b.Gold.ToString(), a.Gold - b.Gold, 150);
            Versus(tally[3], a.Towers.ToString(), b.Towers.ToString(), a.Towers - b.Towers, 1);
            var ev = MatchEvents.Current;
            int ka = ev != null ? ev.Kills(me) : 0, kb = ev != null ? ev.Kills(them) : 0;
            Versus(tally[4], ka.ToString(), kb.ToString(), ka - kb, 1);
            for (int i = 0; i < enemies.Length; i++)
            {
                var h = i < s.TeamSize ? Teams.At(s, them, i) : null;
                enemies[i].EnableInClassList("hidden", h == null);
                if (h == null) continue;
                var u = HeroSystem.HeroUnit(s, h);
                if (FogOfWar.HidesHero(s, h)) { Set(enemies[i], Name(d, h) + "  ·  Out of sight"); continue; }
                string hp = u != null ? "  ·  " + (u.Hp * 100 / Mathf.Max(1, u.MaxHp)) + "% health" : "";
                Set(enemies[i], Name(d, h) + "  Lv " + h.Level + hp + "  ·  " + Doing(h, u));
            }
            if (recentDirty)
            {
                recentDirty = false;
                while (recentBox.childCount < Mathf.Max(1, recent.Count)) HudArt.Text("Nothing yet", "stats-line", recentBox);
                for (int i = 0; i < recent.Count; i++) Set((Label)recentBox[i], recent[i]); // the list only grows, up to its limit
                recentBox[0].EnableInClassList("stats-line--dim", recent.Count == 0);
            }

            // Heroes
            for (int i = 0; i < heroHead.Length; i++)
            {
                var h = i < s.TeamSize ? Teams.At(s, me, i) : null;
                heroHead[i].parent.EnableInClassList("hidden", h == null);
                if (h == null || d.heroes == null || h.Def < 0 || h.Def >= d.heroes.Count) continue;
                var def = d.heroes[h.Def];
                var u = HeroSystem.HeroUnit(s, h);
                int max = u != null ? u.MaxHp : def.unit.hp;
                Set(heroHead[i], def.name + "  Lv " + h.Level + "  ·  " + (u != null ? u.Hp : 0) + " / " + max);
                int damage = u != null ? u.Damage : def.unit.damage + ShopSystem.DamageBonus(d, h);
                int deaths = ev != null ? ev.Deaths(h.Index) : 0;
                string numbers = damage + " damage  ·  range " + (def.unit.range / 1000) + "  ·  " + deaths + (deaths == 1 ? " death" : " deaths") + (AgeOfVillages.Sim.Stream.On(s) ? "" : "  ·  " + (h.Purse / 1000) + " gold");
                var plan = TeamSystem.Of(s, h);
                // The ability's state, which the hero card's round icon showed before this round.
                string ability = "";
                if (def.ability != null && plan != null)
                {
                    int left = u != null ? plan.AbilityCooldown : Mathf.Max(1, ShopSystem.AbilityCooldown(d, h, def.ability.cooldownTicks));
                    ability = "  ·  " + def.ability.name + (left <= 0 ? " ready" : " in " + ((left + 9) / 10) + " s");
                }
                Set(heroStats[i], numbers + ability);
                Set(heroOrders[i], HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams) + (AgeOfVillages.Sim.Stream.On(s) ? "" : "  ·  " + h.Stance + ", " + FocusWord(s, h.Focus)) + "  ·  " + Doing(h, u));
            }

            // Economy: the storage limit and the helps (Badlands)
            bool econ = EconSystem.Active(s, d), core = AgeOfVillages.Sim.Stream.On(s); // the core game has no hero gold, helps, town plan or orders to show
            storage.parent.EnableInClassList("hidden", !econ || core);
            for (int i = 0; i < helps.Length; i++) helps[i].parent.EnableInClassList("hidden", !econ || core);
            tally[2].parent.EnableInClassList("hidden", core);
            plan.parent.EnableInClassList("hidden", core);
            enlisted.parent.EnableInClassList("hidden", core); // nobody enlists there
            compMount.EnableInClassList("hidden", core);
            if (econ && !core)
            {
                int cap = EconSystem.StorageCap(s, d, me);
                string full = EconSystem.AnyFull(s, d, me) ? ", full: " + FullList(s, d, me) : "";
                Set(storage, cap + " of each" + full);
                for (int i = 0; i < helps.Length; i++) Set(helps[i], HelpChips.StatsLine(s, d, me, i));
            }

            // Town and Defence
            Set(hall, TownTech.TierName(d, TownTech.HallTier(s, me)));
            if (!core) Set(plan, TownPlan.Counts(s, d) ? TownPlanLines.Summary(TownPlanLines.Lines(s, d, me)) : "none on this map");
            var f = d.fort != null && FortSystem.Active(s, d) ? FortSystem.Side(s, me) : null;
            wall.parent.EnableInClassList("hidden", f == null);
            sections.parent.EnableInClassList("hidden", f == null);
            escorts.parent.EnableInClassList("hidden", f == null || AgeOfVillages.Sim.Stream.On(s));
            fortified.parent.EnableInClassList("hidden", f == null || AgeOfVillages.Sim.Stream.On(s));
            if (f != null)
            {
                int max = FortSystem.MaxLevel(d);
                string level = f.Level == 0 ? "not bought" : d.fort.wallLevels[Mathf.Min(f.Level, max) - 1].name + " (" + f.Level + " of " + max + ")";
                if (f.Pending != 0) level += ", building " + d.fort.wallLevels[f.Pending - 1].name;
                Set(wall, level);
                Set(sections, f.Level == 0 ? "-" : f.Sections + " standing, " + f.Lost + " lost, " + f.Raise + " of " + f.Ring.Count + " raised");
                Set(escorts, (f.Escorts ? "on" : "off") + "  ·  " + f.EscortHits + " hits taken");
                Set(fortified, f.Fortifies.ToString());
            }
        }

        static string FullList(MatchState s, GameDefs d, int me)
        {
            var list = new List<string>();
            if (EconSystem.Full(s, d, me, Resource.Food)) list.Add("food");
            if (EconSystem.Full(s, d, me, Resource.Wood)) list.Add("wood");
            if (EconSystem.Full(s, d, me, Resource.Gold)) list.Add("gold");
            return string.Join(", ", list);
        }

        static string Name(GameDefs d, HeroState h)
        {
            return d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "Hero";
        }

        static string Doing(HeroState h, Unit u)
        {
            return u != null ? HeroPanel.Intent(h) : "Respawning in " + ((h.RespawnTicks + 9) / 10) + " s";
        }

        static string FocusWord(MatchState s, HeroFocus f)
        {
            switch (f)
            {
                case HeroFocus.Push: return s.Map.Lanes != null && s.Map.Lanes.Length > 0 ? "Lane" : "Push";
                case HeroFocus.Points: return "Take points";
                default: return f.ToString();
            }
        }

        static void Versus(Label l, string ours, string theirs, int diff, int even)
        {
            int better = diff >= even ? 1 : diff <= -even ? -1 : 0;
            Set(l, HudArt.Sign(better) + ours + " v " + theirs);
            l.EnableInClassList("stats-row__value--ahead", better > 0);
            l.EnableInClassList("stats-row__value--behind", better < 0);
        }

        static void Set(Label l, string text) { if (l.text != text) l.text = text; }
    }
}
