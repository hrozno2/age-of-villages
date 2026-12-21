using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Ancient Elves: one small panel under the wave timer. It reads the Spires (raised of the most, and whether a
    /// triangle is closed) and the gold the ground pays, and has Raise Spire, Recall and the Sweep, each with its price
    /// or the time until it is ready and a hover card with the rules' numbers. While a tile is picked a line by the
    /// pointer says what the click will do, or why it cannot. Hidden for any other people. Texts are rebuilt only when
    /// what they say changes; the buttons hold only their text.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LatticeHud : IHudPart
    {
        public const string PanelName = "lattice-panel", ReasonName = "lattice-reason";

        /// <summary>What the panel says now: its two lines joined, "" when hidden (tests).</summary>
        public static string LastText { get; private set; } = "";
        /// <summary>The line by the pointer now, "" when none (tests).</summary>
        public static string LastReason { get; private set; } = "";

        static readonly Color Plain = new Color(0.17f, 0.20f, 0.36f, 1f), Over = new Color(0.25f, 0.30f, 0.50f, 1f);

        MatchRunner runner;
        VisualElement root, panel;
        Label title, line1, line2, reason;
        Button raise, recall, sweep;
        LatticeView view;
        bool shown = true;
        int shownVersion = -1, k0 = int.MinValue, k1, k2, k3, k4, b0 = int.MinValue, b1, b2;
        Vector2 shownPointer;

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            runner = matchRunner;
            root = hudRoot;
            var hud = root.Q("hud") ?? root;
            Drop(PanelName); Drop(ReasonName);

            panel = new VisualElement { name = PanelName };
            panel.AddToClassList("panel-wood");
            var ps = panel.style;
            ps.paddingLeft = ps.paddingRight = 10; ps.paddingTop = 6; ps.paddingBottom = 8;
            // In the right column's flow, between the wave timer and the board, as the other peoples' panels.
            var header = hud.Q("army-header");
            if (header != null && header.parent != null)
            {
                ps.marginTop = 8; ps.flexShrink = 0;
                header.parent.Insert(header.parent.IndexOf(header) + 1, panel);
            }
            else
            {
                ps.position = Position.Absolute; ps.right = 8; ps.top = 124; ps.width = 384;
                hud.Add(panel);
            }

            title = Line("lattice-title", HudArt.Brass, true);
            line1 = Line("lattice-line1", HudArt.Cream, false);
            line2 = Line("lattice-line2", HudArt.Neutral, false);
            var row = new VisualElement { name = "lattice-buttons", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = Wrap.Wrap; row.style.marginTop = 4;
            panel.Add(row);
            raise = Button(row, "lattice-raise", () => Toggle(LatticeView.Pick.Spire));
            recall = Button(row, "lattice-recall", () => Toggle(LatticeView.Pick.Recall));
            sweep = Button(row, "lattice-sweep", () => Toggle(LatticeView.Pick.Sweep));
            HoverCard.Attach(title, () => runner.Match == null || !Lattice.Plays(runner.Match.State, runner.HumanPlayer) ? new CardInfo() : LatticeText.LatticeCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            title.pickingMode = PickingMode.Position;
            HoverCard.Attach(raise, () => LatticeText.SpireCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(recall, () => LatticeText.RecallCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(sweep, () => LatticeText.SweepCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HudSkin.Trim(panel, FrameTrim.Kind.Wood);

            // The line by the pointer while a tile is picked: on top of the HUD, never taking the pointer.
            reason = new Label { name = ReasonName, pickingMode = PickingMode.Ignore };
            var rs = reason.style;
            rs.position = Position.Absolute; rs.fontSize = 14; rs.color = HudArt.Cream; rs.maxWidth = 420; rs.whiteSpace = WhiteSpace.Normal;
            rs.paddingLeft = rs.paddingRight = 8; rs.paddingTop = rs.paddingBottom = 3;
            rs.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.92f);
            rs.borderTopLeftRadius = rs.borderTopRightRadius = rs.borderBottomLeftRadius = rs.borderBottomRightRadius = 4;
            rs.display = DisplayStyle.None;
            hud.Add(reason);

            view = LatticeView.Ensure(runner);
            shown = true; shownVersion = -1; k0 = int.MinValue; b0 = int.MinValue;
            LastText = ""; LastReason = "";
            Refresh();
        }

        void Drop(string name)
        {
            var old = root.Q(name);
            if (old != null) old.RemoveFromHierarchy();
        }

        Label Line(string name, Color color, bool caption)
        {
            var l = new Label { name = name, pickingMode = PickingMode.Ignore };
            if (caption) l.AddToClassList("caption");
            var s = l.style;
            s.fontSize = caption ? 13 : 14; s.color = color; s.whiteSpace = WhiteSpace.Normal;
            s.marginLeft = s.marginRight = 0; s.marginTop = 0; s.marginBottom = 2; s.paddingLeft = s.paddingRight = 0; s.paddingTop = s.paddingBottom = 0;
            panel.Add(l);
            return l;
        }

        static Button Button(VisualElement row, string name, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.AddToClassList("peoples-button");
            var s = b.style;
            s.fontSize = 13; s.color = HudArt.Cream; s.unityFontStyleAndWeight = FontStyle.Bold;
            s.backgroundColor = Plain;
            s.borderLeftColor = s.borderRightColor = s.borderTopColor = s.borderBottomColor = HudArt.Brass;
            s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 1;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 4;
            s.marginLeft = 0; s.marginRight = 6; s.marginTop = 2; s.marginBottom = 0;
            b.RegisterCallback<PointerEnterEvent>(e => b.style.backgroundColor = Over);
            b.RegisterCallback<PointerLeaveEvent>(e => b.style.backgroundColor = Plain);
            row.Add(b);
            return b;
        }

        void Toggle(LatticeView.Pick mode)
        {
            if (view == null) return;
            if (view.Mode == mode) view.Cancel(); else view.Begin(mode);
        }

        public void Refresh()
        {
            if (panel == null) return;
            var m = runner != null ? runner.Match : null;
            int me = runner != null ? runner.HumanPlayer : 0;
            bool visible = m != null && Lattice.Plays(m.State, me) && m.State.Winner == Winner.None;
            if (visible != shown)
            {
                shown = visible;
                panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) { LastText = ""; k0 = int.MinValue; b0 = int.MinValue; }
            }
            RefreshReason();
            if (!visible) return;
            var s = m.State; var d = m.Defs; var g = d.lattice;

            int up = Lattice.Spires(s, d, me).Count, all = Lattice.SpireCount(s, d, me), closed = Lattice.Triangles(s, d, me), gold = Lattice.GoldPerMinute(s, d, me), fallen = LatticeText.FallenInside(s, d, me);
            if (k0 != up || k1 != all || k2 != closed || k3 != gold || k4 != fallen)
            {
                k0 = up; k1 = all; k2 = closed; k3 = gold; k4 = fallen;
                title.text = g.name.ToUpperInvariant();
                string going = all > up ? " (" + (all - up) + " going up)" : "";
                line1.text = all == 0 ? "No Spires yet: raise three round your town to close a triangle"
                    : closed == 0 ? up + (up == 1 ? " Spire" : " Spires") + " of " + g.maxSpires + going + ". Open: three in reach of each other close it"
                    : up + " Spires of " + g.maxSpires + going + ". Closed: +" + gold + " gold a minute";
                line2.text = fallen == 1 ? "1 tower has fallen inside: " + g.recallName + " can stand it up" : fallen + " towers have fallen inside: " + g.recallName + " can stand one up";
                line2.style.display = fallen > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                LastText = fallen > 0 ? line1.text + "\n" + line2.text : line1.text;
            }
            var mode = view != null ? view.Mode : LatticeView.Pick.None;
            int back = HudArt.Seconds(Lattice.RecallTicksLeft(s, me)), beam = HudArt.Seconds(Lattice.SweepTicksLeft(s, me));
            if (b0 != (int)mode || b1 != back || b2 != beam)
            {
                b0 = (int)mode; b1 = back; b2 = beam;
                raise.text = mode == LatticeView.Pick.Spire ? "Spire: pick the ground" : "Raise " + g.spire.name + " " + g.spire.costWood + "w " + g.spire.costGold + "g";
                recall.text = mode == LatticeView.Pick.Recall ? g.recallName + ": pick a tower" : back > 0 ? g.recallName + " " + HudArt.Clock(back) : g.recallName + " " + g.recallCostGold + "g";
                sweep.text = mode == LatticeView.Pick.Sweep ? g.sweepName + ": pick a lane" : beam > 0 ? g.sweepName + " " + HudArt.Clock(beam) : g.sweepName + " " + g.sweepCostGold + "g";
                recall.style.opacity = back > 0 ? 0.6f : 1f;
                sweep.style.opacity = beam > 0 ? 0.6f : 1f;
            }
        }

        // The line by the pointer: what the click will do, or why it cannot.
        void RefreshReason()
        {
            bool on = view != null && view.Mode != LatticeView.Pick.None && view.HasSpot;
            if (!on)
            {
                if (LastReason.Length > 0 || shownVersion != -1) { reason.style.display = DisplayStyle.None; LastReason = ""; shownVersion = -1; }
                return;
            }
            if (view.Version != shownVersion)
            {
                shownVersion = view.Version;
                bool ok = view.Reason.Length == 0;
                string text = ok ? view.Note : view.Reason;
                if (text != LastReason) { LastReason = text; reason.text = text; }
                reason.style.color = ok ? HudArt.Cream : new Color(1f, 0.62f, 0.5f, 1f);
                reason.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (view.Pointer != shownPointer && root.panel != null)
            {
                shownPointer = view.Pointer;
                var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(shownPointer.x, Screen.height - shownPointer.y));
                reason.style.left = p.x + 18; reason.style.top = p.y + 18;
            }
        }
    }
}
