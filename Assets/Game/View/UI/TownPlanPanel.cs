using System.Collections.Generic;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Loop-town round: the one Town plan checklist. A button at the end of the build bar's tabs ("Town plan 5 of
    /// 24", hotkey P) opens it over the world above the build dock: the comp's town focus, each hero's likes and sidequest, the sets and the
    /// neighbour pairs, each line ticked when the town has it. Balance3: each group is one summary line ("Heroes 3 of
    /// 10") until clicked open; inside, the lines still to do come first, cheapest first. A line's hover card gives the
    /// numbers; a click selects the own building or opens its build-menu entry. Closed by default; hidden off the plan (Badlands only). It also
    /// raises the banner when one of the player's sidequests is done.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class TownPlanPanel : IHudPart
    {
        public const string ToggleName = "town-plan-toggle", PanelName = "town-plan";

        static readonly string[] GroupIcons = { "plan", "like", "set", "pair" };
        static readonly Color Ticked = new Color(0.56f, 0.88f, 0.42f);

        MatchRunner runner;
        PlacementController placement;
        Button toggle;
        Label toggleText;
        VisualElement panel;
        ScrollView body;
        bool open;
        string shown;
        int keyFrame = -1;
        Match boundTo;
        bool[] doneSeen = new bool[0];
        List<PlanLine> lines = new List<PlanLine>();
        // Balance3: each group shows as one summary line until clicked open.
        readonly bool[] expanded = new bool[TownPlanLines.GroupNames.Length];

        /// <summary>Whether a group shows its lines (all collapsed by default).</summary>
        public bool Expanded(int group) { return group >= 0 && group < expanded.Length && expanded[group]; }

        /// <summary>Opens or folds one group (its summary line's click).</summary>
        public void Expand(int group, bool on)
        {
            if (group < 0 || group >= expanded.Length) return;
            expanded[group] = on;
            shown = null;
            Refresh();
        }

        /// <summary>Whether the checklist is open.</summary>
        public bool Open { get { return open; } }

        /// <summary>The lines shown now (for tests).</summary>
        public IReadOnlyList<PlanLine> Lines { get { return lines; } }

        /// <summary>The part built last (the Advanced stats board closes it, as it shares the world box).</summary>
        public static TownPlanPanel Current { get; private set; }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            Current = this;
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { ToggleName, PanelName })
            {
                var old = root.Q(n);
                if (old != null) old.RemoveFromHierarchy();
            }
            var strip = root.Q("resource-strip");
            var dock = root.Q("build-dock");
            toggle = new Button(() => SetOpen(!open)) { name = ToggleName, focusable = false };
            toggle.ClearClassList();
            toggle.AddToClassList("town-plan-toggle");
            var icon = new DrawnIcon("plan");
            icon.AddToClassList("town-plan-toggle__icon");
            toggle.Add(icon);
            toggleText = HudArt.Text("Town plan", "town-plan-toggle__text", toggle, "town-plan-summary");
            HudArt.Text("P", "key-badge town-plan-toggle__key", toggle);
            HoverCard.Attach(toggle, () => new CardInfo { Title = "Town plan", Icon = "plan", Hint = "Press P. Ticks what the town has: the town focus, the heroes' likes and sidequests, sets and neighbours." });
            // On the build bar, level with the right end of its tab row (the resource strip has no room at 1366); not in
            // the tab row itself, which holds only the tabs.
            var bar = root.Q("build-bar");
            if (bar != null) bar.Add(toggle); else if (strip != null) strip.Add(toggle);
            // A region of its own over the world box, between the banner and the warning line above the build dock.
            panel = HudArt.Box("region town-plan panel-wood hidden", dock != null ? dock.parent : root, PanelName);
            panel.pickingMode = PickingMode.Position;
            var head = HudArt.Box("town-plan__head", panel);
            HudArt.Text("Town plan", "caption town-plan__caption", head);
            head.Add(PanelKit.Close("town-plan-close", () => SetOpen(false)));
            body = new ScrollView(ScrollViewMode.Vertical) { name = "town-plan-body", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            body.AddToClassList("town-plan__body");
            panel.Add(body);
            PanelKit.Frame(panel);
            open = false;
            for (int g = 0; g < expanded.Length; g++) expanded[g] = false;
            shown = null;
            boundTo = null;
            Refresh();
        }

        static int escapeFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { escapeFrame = -1; Current = null; }

        /// <summary>Esc on this frame: closes the checklist when it is showing (once a frame) and says whether it did,
        /// so Esc folds it away before it pauses the match, as it does the stats board.</summary>
        public static bool CloseOnEscape(int frame)
        {
            if (escapeFrame == frame) return true;
            var p = Current;
            if (p == null || !p.open || p.panel == null || p.panel.ClassListContains("hidden")) return false;
            if (p.placement != null && (p.placement.EscapeUsedFrame == frame || p.placement.InputBlocked)) return false;
            p.SetOpen(false);
            escapeFrame = frame;
            return true;
        }

        /// <summary>Opens or closes the checklist (the button and P).</summary>
        public void SetOpen(bool on)
        {
            open = on;
            shown = null;
            Refresh();
        }

        int linesTick = -1;

        public void Refresh()
        {
            if (toggle == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State; var d = m.Defs;
            bool active = TownPlan.Active(s, d);
            toggle.EnableInClassList("hidden", !active);
            if (!active) { panel.EnableInClassList("hidden", true); return; }
            ReadKey();
            if (boundTo != m) { boundTo = m; doneSeen = Done(s); shown = null; }
            Banner(m);
            // Twice a second of sim time: once on every fifth tick, not on every frame that tick is shown.
            if (shown != null && (s.Tick % 5 != 0 || s.Tick == linesTick)) return;
            linesTick = s.Tick;
            lines = TownPlanLines.Lines(s, d, runner.HumanPlayer);
            var key = new StringBuilder(open ? "o" : "c");
            foreach (bool e in expanded) key.Append(e ? '+' : '-');
            foreach (var l in lines) key.Append(l.Done ? '1' : '0').Append(l.Text);
            string k = key.ToString();
            if (k == shown) return;
            shown = k;
            toggleText.text = TownPlanLines.Summary(lines);
            toggle.EnableInClassList("town-plan-toggle--open", open);
            panel.EnableInClassList("hidden", !open);
            if (open) Fill(m);
        }

        void ReadKey()
        {
            var kb = Keyboard.current;
            if (kb == null || keyFrame == Time.frameCount) return;
            keyFrame = Time.frameCount;
            bool typing = toggle.panel != null && toggle.panel.focusController.focusedElement is TextField;
            if (!typing && (placement == null || !placement.InputBlocked) && kb.pKey.wasPressedThisFrame) { open = !open; shown = null; }
        }

        void Fill(Match m)
        {
            body.Clear();
            int group = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                if (l.Group != group)
                {
                    group = l.Group;
                    int g = group;
                    string summary = TownPlanLines.GroupSummary(lines, g, out int done, out int total);
                    var head = new Button(() => Expand(g, !expanded[g])) { name = "town-plan-group-" + g, focusable = false };
                    head.ClearClassList();
                    head.AddToClassList("town-plan__line");
                    head.AddToClassList("town-plan__group-line");
                    head.EnableInClassList("town-plan__line--done", done == total);
                    var mark = new DrawnIcon(done == total ? "check" : GroupIcons[g], done == total ? Ticked : HudArt.Brass);
                    mark.AddToClassList("town-plan__tick");
                    head.Add(mark);
                    HudArt.Text(summary, "town-plan__text town-plan__group-text", head);
                    HudArt.Text(expanded[g] ? "-" : "+", "town-plan__fold", head);
                    HoverCard.Attach(head, () => GroupCard(g));
                    body.Add(head);
                }
                if (!expanded[l.Group]) continue;
                var line = l;
                var row = new Button(() => Click(line)) { name = "town-plan-line-" + i, focusable = false };
                row.ClearClassList();
                row.AddToClassList("town-plan__line");
                row.EnableInClassList("town-plan__line--done", l.Done);
                var tick = new DrawnIcon("check", l.Done ? Ticked : Color.clear);
                tick.AddToClassList("town-plan__tick");
                tick.AddToClassList("town-plan__box");
                row.Add(tick);
                HudArt.Text(l.Text, "town-plan__text", row);
                HoverCard.Attach(row, () => line.Card);
                body.Add(row);
            }
        }

        // A group's card: what is still to do in it, the first few (cheapest first).
        CardInfo GroupCard(int g)
        {
            var c = new CardInfo { Title = TownPlanLines.GroupNames[g], Icon = "plan", Hint = expanded[g] ? "Click to fold." : "Click to see every line." };
            int shownLines = 0, left = 0;
            foreach (var l in lines)
            {
                if (l.Group != g || l.Done) continue;
                left++;
                if (shownLines < 4) { c.Needs.Add("[ ] " + l.Text); shownLines++; }
            }
            if (left > shownLines) c.Needs.Add("and " + (left - shownLines) + " more");
            if (left == 0) c.Effects.Add("All done");
            return c;
        }

        /// <summary>A line's click: select the own building, else open its build-menu entry.</summary>
        public void Click(PlanLine l)
        {
            if (l == null) return;
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            if (l.Select != 0 && placement != null) { placement.Select(l.Select); return; }
            if (l.Reveal < 0) return;
            var hud = Object.FindAnyObjectByType<HudController>();
            if (hud == null || hud.BuildBar == null) return;
            if (hud.State != null && hud.State.BuilderCollapsed) hud.State.SetCollapsed(false);
            hud.BuildBar.Reveal(l.Reveal);
        }

        bool[] Done(MatchState s)
        {
            var done = new bool[s.Plan.Heroes.Length];
            for (int i = 0; i < done.Length; i++) done[i] = s.Plan.Heroes[i].Done;
            return done;
        }

        // The banner when one of the player's sidequests is done.
        void Banner(Match m)
        {
            var s = m.State;
            if (doneSeen.Length != s.Plan.Heroes.Length) doneSeen = Done(s);
            for (int i = 0; i < doneSeen.Length; i++)
            {
                var ph = s.Plan.Heroes[i];
                if (!ph.Done || doneSeen[i]) continue;
                doneSeen[i] = true;
                var h = s.Heroes[i];
                if (h.Owner != runner.HumanPlayer) continue;
                var e = TownPlan.Entry(m.Defs, h.Def);
                if (e == null || e.quest == null || MatchEvents.Current == null) continue;
                MatchEvents.Current.Post(new MatchEvent
                {
                    Kind = TownPlanLines.QuestEvent, Side = h.Owner, HeroDef = h.Def,
                    Text = "Sidequest done: " + e.quest.name,
                    Sub = m.Defs.heroes[h.Def].name + " " + TownPlan.Text(e.quest.reward) + " for good",
                });
            }
        }
    }
}
