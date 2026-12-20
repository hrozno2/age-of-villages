using System;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The map objective in one line at the top centre, under the resource strip, all match long: the next fight, where
    /// and in how long; while it is fought, who holds it (and a thin bar for each side along the line's foot); for a
    /// while after it, who won and what they got. A click moves the camera there. The rows that stood in its place move
    /// down by one row. On the minimap a marker on each place being fought over (a ring that fills with the holder's
    /// colour), a faint one where the next fight will be, and one on a merchant or a strike.
    /// Starts, wins and events go to the feed and the poster banner (as MatchEvents); a big fight's announcement is the
    /// <see cref="FightCard"/>'s instead. Every sim event is also raised on <see cref="Raised"/> for the cinematics lane.
    /// Hidden in a match without objectives. Text is rebuilt only when what it shows changes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class ObjectiveHud : IHudPart
    {
        /// <summary>Every objective event of the shown match, once, in order (cinematics lane).</summary>
        public static event Action<ObjectiveEvent> Raised;

        /// <summary>The last line the readout showed and the last banner posted (tests).</summary>
        public static string LastStatus { get; private set; }
        public static string LastBanner { get; private set; }

        const int Markers = 3;
        /// <summary>How long the line tells who won before it turns to the next fight, and how far the rows below step down.</summary>
        const int WonTicks = 150;
        const float RowDown = 28f;
        // The parts that place their own rows under the resource strip (their tops are inline).
        static readonly string[] RowsBelow = { PeoplesHud.RowName, FrontierHud.RowName, HouseRulesHud.RowName, "weather-readout", "weather-wind" };

        MatchRunner runner;
        VisualElement rootElement, hudElement, panel, barAlly, barEnemy, minimapMap;
        Label title, timer, status;
        readonly VisualElement[] marks = new VisualElement[Markers];
        Match boundTo;
        HudController hud;
        RtsCamera rig;
        int seen, shownTick = -1;
        string shownTitle, shownStatus, shownTimer;
        int shownAlly = -1, shownEnemy = -1;
        bool shownVisible, rowsDown;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            rootElement = root;
            hudElement = root.Q("hud") ?? root;
            var old = root.Q("objective-readout");
            if (old != null) old.RemoveFromHierarchy();
            foreach (var m in marks) if (m != null) m.RemoveFromHierarchy();
            minimapMap = null;
            hud = UnityEngine.Object.FindAnyObjectByType<HudController>();

            panel = new VisualElement { name = "objective-readout", pickingMode = PickingMode.Position };
            panel.AddToClassList("region");
            panel.AddToClassList("objective-readout");
            title = Text(panel, "objective-readout__title");
            status = Text(panel, "objective-readout__status");
            timer = Text(panel, "objective-readout__timer");
            barAlly = Bar(panel, "objective-readout__bar--ally");
            barEnemy = Bar(panel, "objective-readout__bar--enemy");
            panel.RegisterCallback<ClickEvent>(e => LookThere());
            HoverCard.Attach(panel, Card);
            panel.style.display = DisplayStyle.None;
            hudElement.Add(panel);

            for (int i = 0; i < Markers; i++)
            {
                var mk = new VisualElement { name = "objective-mark-" + i, pickingMode = PickingMode.Ignore };
                mk.AddToClassList("objective-mark");
                var ms = mk.style;
                ms.position = Position.Absolute; ms.width = ms.height = 14;
                ms.borderTopLeftRadius = ms.borderTopRightRadius = ms.borderBottomLeftRadius = ms.borderBottomRightRadius = 7;
                ms.borderTopWidth = ms.borderBottomWidth = ms.borderLeftWidth = ms.borderRightWidth = 2;
                ms.borderTopColor = ms.borderBottomColor = ms.borderLeftColor = ms.borderRightColor = HudArt.Brass;
                ms.display = DisplayStyle.None;
                marks[i] = mk;
            }
            boundTo = null;
            shownTitle = shownStatus = shownTimer = null;
            shownAlly = shownEnemy = shownTick = -1;
            shownVisible = rowsDown = false;
            hudElement.RemoveFromClassList("hud--fights");
            LastStatus = LastBanner = ""; // the first Refresh comes once every part is built: it moves their rows
        }

        static Label Text(VisualElement parent, string cls)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList("caption");
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        static VisualElement Bar(VisualElement parent, string cls)
        {
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("objective-readout__bar");
            fill.AddToClassList(cls);
            parent.Add(fill);
            return fill;
        }

        void LookThere()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || ObjectiveSystem.Current(m.State) == null) return;
            if (rig == null) rig = UnityEngine.Object.FindAnyObjectByType<RtsCamera>();
            if (rig != null) rig.LookAt(WorldSpace.FromMilli(ObjectiveSystem.Place(m.State)), rig.Height);
        }

        CardInfo Card()
        {
            var info = new CardInfo { Title = "Big fights", Icon = "boon", Hint = "Click to look there" };
            var m = runner != null ? runner.Match : null;
            var o = m != null ? ObjectiveSystem.Current(m.State) : null;
            if (o == null) return info;
            var st = m.State.Objective;
            info.Title = o.name;
            info.Effects.Add(o.announce);
            int round = st.Phase == ObjectivePhase.Idle ? st.Round + 1 : st.Round;
            info.Effects.Add("The winner gets " + o.prize + " (" + ObjectiveSystem.RewardPercent(m.State, round) + "% of its full worth; each fight pays more)");
            return info;
        }

        // The rows that stood where the line is step down by one row, once, when the line first shows.
        void MoveRows(bool down)
        {
            if (down == rowsDown) return;
            rowsDown = down;
            hudElement.EnableInClassList("hud--fights", down);
            foreach (var name in RowsBelow)
            {
                var e = rootElement.Q(name);
                if (e != null) e.style.top = e.style.top.value.value + (down ? RowDown : -RowDown);
            }
        }

        public void Refresh()
        {
            if (panel == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            var st = s.Objective;
            bool on = ObjectiveSystem.On(s);
            if (on != shownVisible)
            {
                shownVisible = on;
                panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                MoveRows(on);
            }
            if (boundTo != m || seen > st.Dropped + st.Events.Count) { boundTo = m; seen = st.Dropped + st.Events.Count; shownTick = -1; }
            if (!on) { HideMarks(); return; }
            for (int n = Math.Max(seen, st.Dropped); n < st.Dropped + st.Events.Count; n++) Tell(m, st.Events[n - st.Dropped]);
            seen = st.Dropped + st.Events.Count;
            // Everything below follows the sim, which moves ten times a second: nothing to redo between ticks.
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;

            int me = runner.HumanPlayer, them = Sides.Rival(s, me);
            var o = ObjectiveSystem.Current(s);
            Line(m, o, me, out string head, out string body, out string clock);
            if (head != shownTitle) { shownTitle = head; title.text = head; }
            if (body != shownStatus) { shownStatus = body; status.text = body; LastStatus = body; }
            if (clock != shownTimer) { shownTimer = clock; timer.text = clock; }
            int ally = st.Phase == ObjectivePhase.Active ? st.Bar[me] : 0, enemy = st.Phase == ObjectivePhase.Active ? st.Bar[them] : 0;
            // Each bar runs from its own end to the middle.
            if (ally != shownAlly) { shownAlly = ally; barAlly.style.width = new Length(ally / 20f, LengthUnit.Percent); }
            if (enemy != shownEnemy) { shownEnemy = enemy; barEnemy.style.width = new Length(enemy / 20f, LengthUnit.Percent); }
            Marks(m, me);
        }

        static void Line(Match m, ObjectiveDef o, int me, out string head, out string body, out string clock)
        {
            var s = m.State;
            var st = s.Objective;
            string small = EventLine(m);
            if (o == null) { head = "Frontier events"; body = small; clock = ""; return; }
            string time = Clock(Seconds(st.Phase == ObjectivePhase.Active ? ObjectiveSystem.TicksLeft(s) : ObjectiveSystem.TicksToNext(s)));
            head = o.name;
            string at = "at " + ObjectiveSystem.PlaceName(s);
            switch (st.Phase)
            {
                case ObjectivePhase.Active:
                    body = Status(m, o, me); clock = time + " left";
                    return;
                case ObjectivePhase.Warning:
                    body = at + "  ·  " + SentText(s, me); clock = "starts in " + time;
                    return;
            }
            bool more = ObjectiveSystem.MoreToCome(s);
            clock = more ? "next in " + time : "";
            if (st.SettledAt >= 0 && s.Tick < st.SettledAt + WonTicks && st.Last >= 0)
            {
                var won = ObjectiveDefs.Shipped.objectives[st.Last];
                head = st.LastWinner < 0 ? "Nobody won " + won.name : (st.LastWinner == me ? "You won " : "They won ") + won.name;
                body = st.LastWinner < 0 ? "" : won.prize;
                return;
            }
            if (!more) { head = "No more big fights"; body = small; return; }
            body = at + (small.Length > 0 ? "  ·  " + small : "");
        }

        static string Clock(int seconds) { return (seconds / 60) + ":" + (seconds % 60).ToString("00"); }

        static int Seconds(int ticks) { return Mathf.CeilToInt(ticks * MatchRunner.TickSeconds); }

        // How the fight stands, from the human's side.
        static string Status(Match m, ObjectiveDef o, int me)
        {
            var s = m.State;
            var st = s.Objective;
            if (st.Zones.Count == 0) return "";
            var z = st.Zones[0];
            int mine = me == 0 ? z.Present0 : z.Present1, theirs = me == 0 ? z.Present1 : z.Present0;
            string here = "there: you " + mine + ", them " + theirs;
            switch (ObjectiveSystem.KindOf(o.kind))
            {
                case ObjectiveKind.Wells:
                {
                    int held = 0, lost = 0;
                    foreach (var w in st.Zones) { if (w.Owner == me) held++; else if (w.Owner >= 0 && Sides.Hostile(s, w.Owner, me)) lost++; }
                    return "wells held: you " + held + ", them " + lost;
                }
                case ObjectiveKind.Wagon:
                    return (st.Escort == me ? "escort the wagon" : "rob the wagon") + "  ·  " + here;
                case ObjectiveKind.Storm:
                    return (z.Capturer < 0 ? "nobody lights it" : z.Capturer == me ? "you are lighting it" : "they are lighting it") + "  ·  " + here;
                case ObjectiveKind.Outlaw:
                {
                    string name = st.Name >= 0 && st.Name < o.names.Count ? o.names[st.Name] : "The outlaw";
                    return name + "  " + Math.Max(0, z.Hp) + " hp  ·  " + here;
                }
                case ObjectiveKind.Relic:
                    return (st.Bar[me] == st.Bar[1 - me] ? "even" : st.Bar[me] > st.Bar[1 - me] ? "you lead" : "they lead") + "  ·  " + here;
                case ObjectiveKind.Herd:
                    return "the herd is " + (st.Bar[me] > 0 ? "heading your way" : st.Bar[Sides.Rival(s, me)] > 0 ? "heading their way" : "in the middle") + "  ·  " + here;
            }
            return here;
        }

        static string SentText(MatchState s, int me)
        {
            int n = 0;
            for (int i = 0; i < s.TeamSize; i++) if ((s.Objective.Sent[me] & (1 << i)) != 0) n++;
            return n == 0 ? "you hold the lanes" : n + (n == 1 ? " of yours rides" : " of yours ride");
        }

        static string EventLine(Match m)
        {
            var e = RandomEvents.Live(m.State);
            var defs = ObjectiveDefs.Shipped;
            if (e == null || defs == null) return "";
            var k = defs.events.kinds[e.Kind];
            int sec = Seconds(e.Ticks);
            return k.name + (sec > 0 ? "  " + (sec / 60) + ":" + (sec % 60).ToString("00") : "");
        }

        // ---------------- minimap markers ----------------

        void Marks(Match m, int me)
        {
            var mini = hud != null ? hud.Minimap : null;
            if (mini == null) return;
            if (minimapMap != mini.Map)
            {
                minimapMap = mini.Map;
                foreach (var mk in marks) mini.AddMark(mk); // under the heads: last in the map they covered the player's own heroes
            }
            var st = m.State.Objective;
            int k = 0;
            bool round = st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active;
            if (round)
                for (int i = 0; i < st.Zones.Count && k < Markers; i++)
                    Place(mini, marks[k++], st.Zones[i].Pos, st.Zones[i].Owner >= 0 ? HudArt.Side(st.Zones[i].Owner, me) : new Color(0, 0, 0, 0));
            else if (ObjectiveSystem.MoreToCome(m.State)) { Place(mini, marks[k], ObjectiveSystem.Place(m.State), new Color(0, 0, 0, 0)); marks[k++].style.opacity = 0.55f; }
            var e = RandomEvents.Live(m.State);
            if (e != null && k < Markers)
            {
                var kind = RandomEvents.KindOf(m.State, e);
                if (kind == RandomEventKind.Merchant || kind == RandomEventKind.GoldStrike) Place(mini, marks[k++], e.Pos, HudArt.Brass);
            }
            for (; k < Markers; k++) marks[k].style.display = DisplayStyle.None;
        }

        static void Place(Minimap mini, VisualElement mk, Vec2i at, Color fill)
        {
            var p = mini.ToMinimap(WorldSpace.FromMilli(at));
            if (float.IsNaN(p.x)) return;
            mk.style.display = DisplayStyle.Flex;
            mk.style.opacity = 1f;
            mk.style.left = p.x - 7f;
            mk.style.top = p.y - 7f;
            mk.style.backgroundColor = fill;
        }

        void HideMarks() { foreach (var mk in marks) if (mk != null) mk.style.display = DisplayStyle.None; }

        // ---------------- events to the feed, the banner and the cinematics ----------------

        void Tell(Match m, ObjectiveEvent e)
        {
            Raised?.Invoke(e);
            var defs = ObjectiveDefs.Shipped;
            var bus = MatchEvents.Current;
            if (defs == null) return;
            int me = runner.HumanPlayer;
            var at = WorldSpace.FromMilli(e.Pos);
            string text = null, sub = null;
            var kind = MatchEventKind.BossRisen;
            int side = -1;
            var o = e.Objective >= 0 && e.Objective < defs.objectives.Count ? defs.objectives[e.Objective] : null;
            switch (e.Kind)
            {
                case ObjectiveEventKind.Announce:
                    if (o == null) return;
                    text = o.name; sub = o.announce;
                    break;
                case ObjectiveEventKind.Start:
                    if (o == null) return;
                    text = o.name + ": it's on"; sub = o.warn;
                    break;
                case ObjectiveEventKind.Won:
                    if (o == null) return;
                    kind = MatchEventKind.BossTaken; side = e.Player;
                    text = e.Player < 0 ? o.name + ": nobody" : (e.Player == me ? "You" : HudArt.Friend(e.Player, me) ? "Your allies" : "The enemy") + " won " + o.name;
                    sub = e.Player < 0 ? "No one takes the reward this time." : (e.Player == me ? "Your side " : "Their side ") + o.won;
                    break;
                case ObjectiveEventKind.EventStart:
                {
                    var k = e.Value >= 0 && e.Value < defs.events.kinds.Count ? defs.events.kinds[e.Value] : null;
                    if (k == null) return;
                    text = k.name; sub = k.line;
                    break;
                }
                default:
                    return;
            }
            LastBanner = text;
            // A big fight is announced by its card, so the same words do not come twice.
            bool card = e.Kind == ObjectiveEventKind.Announce && FightCard.Asks(runner);
            if (bus != null && !card) bus.Post(new MatchEvent { Kind = kind, Side = side, HeroDef = -1, Text = text, Sub = sub, At = at });
            if (e.Kind == ObjectiveEventKind.Announce || e.Kind == ObjectiveEventKind.EventStart)
            {
                if (hud != null && hud.Minimap != null) hud.Minimap.Ping(at);
            }
        }
    }
}
