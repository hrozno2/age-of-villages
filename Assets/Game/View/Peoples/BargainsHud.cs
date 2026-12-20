using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hag Covens: one small panel under the wave timer. For a hag town: whether the book is open, what is signed, and
    /// the buttons Read the book, Black water and Called In. For a town facing one: what the covens have signed. Its
    /// title's card spells every signed Bargain out. While water is picked a line by the pointer says what the click
    /// does, or why it cannot. Texts are rebuilt only when they change.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BargainsHud : IHudPart
    {
        public const string PanelName = "bargains-panel", ReasonName = "bargains-reason";

        /// <summary>What the panel says now: its two lines joined, "" when hidden (tests).</summary>
        public static string LastText { get; private set; } = "";

        static readonly BuildingActions.Source BookSource = Book;

        MatchRunner runner;
        VisualElement root, panel, row;
        Label title, line1, line2, reason;
        Button read, water, call;
        BargainsView view;
        bool shown = true;
        int signedSeen = -1, stateSeen = int.MinValue, readSeen = int.MinValue, waterSeen = int.MinValue, callSeen = int.MinValue, shownVersion = -1;
        Match boundTo;
        Vector2 shownPointer;

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            runner = matchRunner;
            root = hudRoot;
            var hud = root.Q("hud") ?? root;
            foreach (var name in new[] { PanelName, ReasonName })
            {
                var old = root.Q(name);
                if (old != null) old.RemoveFromHierarchy();
            }
            BuildingActions.Register(BookSource);
            panel = new VisualElement { name = PanelName };
            panel.AddToClassList("panel-wood");
            var ps = panel.style;
            ps.paddingLeft = ps.paddingRight = 10; ps.paddingTop = 6; ps.paddingBottom = 8;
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
            title = Line("bargains-title", HudArt.Brass, true);
            line1 = Line("bargains-line1", HudArt.Cream, false);
            line2 = Line("bargains-line2", HudArt.Neutral, false);
            row = new VisualElement { name = "bargains-buttons", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row; row.style.flexWrap = Wrap.Wrap; row.style.marginTop = 4;
            panel.Add(row);
            read = Button(row, "bargains-read", () => { if (BargainsPicker.Current != null) BargainsPicker.Current.Toggle(); });
            water = Button(row, "bargains-water", () => { if (view.Picking) view.Cancel(); else view.Begin(); });
            call = Button(row, "bargains-call", () => { if (runner.Match != null) runner.Enqueue(new CallIn { Player = runner.HumanPlayer }); });
            title.pickingMode = PickingMode.Position;
            HoverCard.Attach(title, () => BargainsText.BookCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(read, () => BargainsText.ReadCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(water, () => BargainsText.WaterCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HoverCard.Attach(call, () => BargainsText.CallCard(runner.Match.State, runner.Match.Defs, runner.HumanPlayer));
            HudSkin.Trim(panel, FrameTrim.Kind.Wood);

            reason = new Label { name = ReasonName, pickingMode = PickingMode.Ignore };
            var rs = reason.style;
            rs.position = Position.Absolute; rs.fontSize = 14; rs.color = HudArt.Cream; rs.maxWidth = 420; rs.whiteSpace = WhiteSpace.Normal;
            rs.paddingLeft = rs.paddingRight = 8; rs.paddingTop = rs.paddingBottom = 3;
            rs.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.92f);
            rs.borderTopLeftRadius = rs.borderTopRightRadius = rs.borderBottomLeftRadius = rs.borderBottomRightRadius = 4;
            rs.display = DisplayStyle.None;
            hud.Add(reason);

            view = BargainsView.Ensure(runner);
            shown = true; boundTo = null; shownVersion = -1; LastText = "";
            Refresh();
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

        static readonly Color Plain = new Color(0.33f, 0.22f, 0.12f, 1f), Over = new Color(0.45f, 0.31f, 0.16f, 1f), Lit = new Color(0.22f, 0.40f, 0.24f, 1f);

        internal static Button Button(VisualElement row, string name, System.Action click)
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
            b.RegisterCallback<PointerLeaveEvent>(e => b.style.backgroundColor = b.ClassListContains("bargains--lit") ? Lit : Plain);
            row.Add(b);
            return b;
        }

        // Read the book, in the selected Ledger House's action row.
        static void Book(ActionContext c, List<BuildingAction> into)
        {
            if (c.B.Owner != c.Player || !Bargains.Plays(c.S, c.Player) || c.B.Def != Bargains.LedgerDef(c.S, c.D) || !c.B.Complete) return;
            into.Add(new BuildingAction
            {
                Name = "read-book", Icon = "quest", What = "reading the book",
                Title = () => "Read the book: " + c.D.bargains.offers + " Bargains",
                Cost = () => "",
                Blocked = () => BargainsText.ReadBlocked(c.S, c.D, c.Player),
                Progress = () => -1f,
                Run = () => { if (BargainsPicker.Current != null) BargainsPicker.Current.Open(); },
                Card = () => BargainsText.ReadCard(c.S, c.D, c.Player),
            });
        }

        public void Refresh()
        {
            if (panel == null) return;
            var m = runner != null ? runner.Match : null;
            int me = runner != null ? runner.HumanPlayer : 0;
            if (m != boundTo) { boundTo = m; signedSeen = -1; stateSeen = readSeen = waterSeen = callSeen = int.MinValue; }
            bool mine = m != null && Bargains.Plays(m.State, me);
            bool visible = m != null && m.State.Winner == Winner.None && (mine || m.State.Bargains.Signed.Count > 0);
            if (visible != shown)
            {
                shown = visible;
                panel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) { LastText = ""; signedSeen = -1; stateSeen = int.MinValue; }
            }
            RefreshReason();
            if (!visible) return;
            var s = m.State; var d = m.Defs;
            int total = s.Bargains.Signed.Count;
            if (total != signedSeen)
            {
                signedSeen = total;
                title.text = d.bargains.name.ToUpperInvariant();
                line2.text = Signed(s, d, me, mine);
                line2.style.display = line2.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                row.style.display = mine ? DisplayStyle.Flex : DisplayStyle.None;
                if (!mine) line1.text = "The covens across the way have signed:";
                LastText = line1.text + "\n" + line2.text;
            }
            if (!mine) return;

            // The book: 0 no house, 1 building, 2 open, 3 waiting (with its seconds), 4 all signed, 5 about to open.
            bool house = Bargains.HasLedger(s, d, me), up = house && Bargains.Ledger(s, d, me) != null;
            int wait = HudArt.Seconds(Bargains.SignTicksLeft(s, me)), page = HudArt.Seconds(Bargains.PageTicksLeft(s, me)), have = Bargains.SignedCount(s, me);
            int state = have >= d.bargains.maxBargains ? 4 : !house ? 0 : !up ? 1 : wait > 0 ? 3 + wait * 8 : Bargains.Offered(s, d, me, 0) < 0 ? 5 : 2 + page * 8;
            state += have << 20;
            if (state != stateSeen)
            {
                stateSeen = state;
                string count = have + " of " + d.bargains.maxBargains + " signed. ";
                switch (state & 7)
                {
                    case 0: line1.text = count + "Raise a " + d.bargains.ledger.name + " to open the book"; break;
                    case 1: line1.text = count + "The " + d.bargains.ledger.name + " is going up"; break;
                    case 2: line1.text = count + "The book is open. The page turns in " + HudArt.Clock(page); break;
                    case 3: line1.text = count + "The book opens again in " + HudArt.Clock(wait); break;
                    case 4: line1.text = "All " + d.bargains.maxBargains + " Bargains signed. The book is closed"; break;
                    default: line1.text = count + "The book is being opened"; break;
                }
                LastText = line1.text + "\n" + line2.text;
                bool open = (state & 7) == 2;
                int key = open ? 1 : 0;
                if (key != readSeen)
                {
                    readSeen = key;
                    read.text = "The book";
                    read.style.opacity = open ? 1f : 0.6f;
                    read.EnableInClassList("bargains--lit", open);
                    read.style.backgroundColor = open ? Lit : Plain;
                }
            }
            int w = HudArt.Seconds(Bargains.WaterTicksLeft(s, me)) * 2 + (view.Picking ? 1 : 0);
            if (w != waterSeen)
            {
                waterSeen = w;
                water.text = view.Picking ? "Pick the water" : w > 1 ? d.bargains.blackWaterName + " " + HudArt.Clock(w / 2) : d.bargains.blackWaterName + " " + d.bargains.blackWaterCostGold + "g";
                water.style.opacity = w > 1 ? 0.6f : 1f;
            }
            int left = HudArt.Seconds(Bargains.CallTicksLeft(s, me));
            int c = left > 0 ? left + 1 : Bargains.Debtor(s, d, me) != null ? 1 : 0;
            if (c != callSeen)
            {
                callSeen = c;
                call.text = c > 1 ? d.bargains.calledInName + " " + HudArt.Clock(left) : d.bargains.calledInName + " " + d.bargains.calledInCostGold + "g";
                call.style.opacity = c == 1 ? 1f : 0.6f;
                call.EnableInClassList("bargains--lit", c == 1);
                call.style.backgroundColor = c == 1 ? Lit : Plain;
            }
        }

        static string Signed(MatchState s, GameDefs d, int me, bool mine)
        {
            string a = "", b = "";
            foreach (var g in s.Bargains.Signed)
            {
                string name = BargainsText.SignedName(s, d, g);
                if (g.Owner == me) a += (a.Length > 0 ? ", " : "") + name;
                else b += (b.Length > 0 ? ", " : "") + name;
            }
            if (!mine) return b;
            return (a.Length > 0 ? "Yours: " + a : "") + (b.Length > 0 ? (a.Length > 0 ? "\n" : "") + "Theirs: " + b : "");
        }

        void RefreshReason()
        {
            if (view == null || !view.Picking || !view.HasSpot)
            {
                if (shownVersion != -1) { reason.style.display = DisplayStyle.None; shownVersion = -1; }
                return;
            }
            if (view.Version != shownVersion)
            {
                shownVersion = view.Version;
                bool ok = view.Reason.Length == 0;
                string text = ok ? view.Note : view.Reason;
                if (text != reason.text) reason.text = text;
                reason.style.color = ok ? HudArt.Cream : new Color(1f, 0.62f, 0.5f, 1f);
                reason.style.display = DisplayStyle.Flex;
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
