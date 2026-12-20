using System;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Objectives lane: the minimal on-screen readout of the map objective. Under the announcement strip, top centre:
    /// the objective's name and round, its timer (to the start, time left, or to the next round), one bar for each side
    /// (yours orange, theirs blue) and a line on how it stands; under it, the random event under way. On the minimap a
    /// marker on each place being fought over (a ring that fills with the holder's colour) and on a merchant or a strike.
    /// Announcements, starts, wins and events go to the feed and the poster banner (as MatchEvents). Every sim event is
    /// also raised on <see cref="Raised"/> for the cinematics lane. Hidden in a match without objectives.
    /// The HUD lane restyles it through its classes (objective-readout, objective-readout__*); the inline style here
    /// is only a plain starting look. Text is rebuilt only when what it shows changes.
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

        MatchRunner runner;
        VisualElement panel, barAlly, barEnemy, minimapMap;
        Label title, timer, status, eventLine, commit;
        readonly VisualElement[] marks = new VisualElement[Markers];
        Match boundTo;
        HudController hud;
        int seen, shownTick = -1, shownRound = -1, shownObjective = -2;
        string shownTitle, shownStatus, shownEvent;
        int shownSeconds = -1, shownAlly = -1, shownEnemy = -1;
        bool shownVisible = true;
        int shownSent = -2;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q("objective-readout");
            if (old != null) old.RemoveFromHierarchy();
            if (panel != null) panel.RemoveFromHierarchy();
            foreach (var m in marks) if (m != null) m.RemoveFromHierarchy();
            minimapMap = null;
            hud = UnityEngine.Object.FindAnyObjectByType<HudController>();

            panel = new VisualElement { name = "objective-readout", pickingMode = PickingMode.Ignore };
            panel.AddToClassList("objective-readout");
            panel.AddToClassList("panel-wood");
            var s = panel.style;
            s.position = Position.Absolute; s.left = new Length(50, LengthUnit.Percent); s.marginLeft = -160; s.top = 196; s.width = 320;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 4;
            s.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.86f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4;

            var head = Row(panel);
            title = Text(head, "objective-readout__title", 15, HudArt.Cream);
            title.style.flexGrow = 1;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            timer = Text(head, "objective-readout__timer", 14, HudArt.Noon);

            barAlly = Bar(panel, "objective-readout__bar--ally", HudArt.Ally);
            barEnemy = Bar(panel, "objective-readout__bar--enemy", HudArt.Enemy);
            status = Text(panel, "objective-readout__status", 12, HudArt.Neutral);
            status.style.whiteSpace = WhiteSpace.Normal;
            var foot = Row(panel);
            eventLine = Text(foot, "objective-readout__event", 12, HudArt.Brass);
            eventLine.style.flexGrow = 1;
            eventLine.style.whiteSpace = WhiteSpace.Normal;
            commit = Text(foot, "objective-readout__commit", 12, HudArt.Cream);
            commit.pickingMode = PickingMode.Position;
            commit.tooltip = "Heroes sent to each round: click to change";
            commit.RegisterCallback<ClickEvent>(e => CycleCommit());
            (root.Q("hud") ?? root).Add(panel);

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
            shownTitle = shownStatus = shownEvent = null;
            shownSeconds = shownAlly = shownEnemy = shownTick = shownRound = -1;
            shownObjective = -2; shownSent = -2;
            shownVisible = true;
            LastStatus = LastBanner = "";
            Refresh();
        }

        static VisualElement Row(VisualElement parent)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            parent.Add(r);
            return r;
        }

        static Label Text(VisualElement parent, string cls, int size, Color color)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.AddToClassList("caption");
            l.AddToClassList(cls);
            l.style.fontSize = size;
            l.style.color = color;
            l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingTop = l.style.paddingBottom = 0;
            parent.Add(l);
            return l;
        }

        static VisualElement Bar(VisualElement parent, string cls, Color color)
        {
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("objective-readout__track");
            track.style.height = 7;
            track.style.marginTop = 3;
            track.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f);
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("objective-readout__bar");
            fill.AddToClassList(cls);
            fill.style.height = new Length(100, LengthUnit.Percent);
            fill.style.width = new Length(0, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            track.Add(fill);
            parent.Add(track);
            return fill;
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
            }
            if (boundTo != m || seen > st.Dropped + st.Events.Count) { boundTo = m; seen = st.Dropped + st.Events.Count; shownTick = shownRound = -1; shownObjective = -2; }
            if (!on) { HideMarks(); return; }
            for (int n = Math.Max(seen, st.Dropped); n < st.Dropped + st.Events.Count; n++) Tell(m, st.Events[n - st.Dropped]);
            seen = st.Dropped + st.Events.Count;
            // Everything below follows the sim, which moves ten times a second: nothing to redo between ticks.
            if (s.Tick == shownTick) return;
            shownTick = s.Tick;

            int me = runner.HumanPlayer, them = Sides.Rival(s, me);
            var o = ObjectiveSystem.Current(s);
            int seconds = o == null ? 0 : Seconds(st.Phase == ObjectivePhase.Active ? ObjectiveSystem.TicksLeft(s) : ObjectiveSystem.TicksToNext(s));
            if (st.Round != shownRound || st.Objective != shownObjective)
            {
                shownRound = st.Round; shownObjective = st.Objective;
                shownTitle = o == null ? "Frontier events" : o.name + (st.Round > 0 ? "  ·  round " + st.Round : "");
                title.text = shownTitle;
            }
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                string clock = (seconds / 60) + ":" + (seconds % 60).ToString("00");
                timer.text = o == null ? "" : st.Phase == ObjectivePhase.Active ? clock + " left" : st.Phase == ObjectivePhase.Warning ? "starts " + clock : "next " + clock;
            }
            int ally = st.Phase == ObjectivePhase.Active ? st.Bar[me] : 0, enemy = st.Phase == ObjectivePhase.Active ? st.Bar[them] : 0;
            if (ally != shownAlly) { shownAlly = ally; barAlly.style.width = new Length(ally / 10f, LengthUnit.Percent); }
            if (enemy != shownEnemy) { shownEnemy = enemy; barEnemy.style.width = new Length(enemy / 10f, LengthUnit.Percent); }
            string line = o == null ? "" : Status(m, o, me);
            if (line != shownStatus) { shownStatus = line; status.text = line; LastStatus = line; }
            string ev = EventLine(m);
            if (ev != shownEvent) { shownEvent = ev; eventLine.text = ev; }
            int sent = o == null ? -1 : ObjectiveSystem.HeroesSent(s, me);
            if (sent != shownSent) { shownSent = sent; commit.text = sent < 0 ? "" : "Send " + sent; }
            Marks(m, me);
        }

        static int Seconds(int ticks) { return Mathf.CeilToInt(ticks * MatchRunner.TickSeconds); }

        // How the round stands, from the human's side.
        static string Status(Match m, ObjectiveDef o, int me)
        {
            var s = m.State;
            var st = s.Objective;
            if (st.Phase == ObjectivePhase.Idle)
            {
                if (st.LastWinner < 0) return st.Round == 0 ? Short(o.announce) : "Nobody took the last round.";
                return (st.LastWinner == me ? "You" : "The enemy") + " took the last round  ·  rounds " + st.Wins[me] + " - " + st.Wins[Sides.Rival(s, me)];
            }
            if (st.Phase == ObjectivePhase.Warning) return Short(o.warn) + "  ·  " + SentText(s, me);
            if (st.Zones.Count == 0) return "";
            var z = st.Zones[0];
            int mine = me == 0 ? z.Present0 : z.Present1, theirs = me == 0 ? z.Present1 : z.Present0;
            string here = "Here: you " + mine + ", them " + theirs;
            switch (ObjectiveSystem.KindOf(o.kind))
            {
                case ObjectiveKind.Wells:
                {
                    int held = 0, lost = 0;
                    foreach (var w in st.Zones) { if (w.Owner == me) held++; else if (w.Owner >= 0 && Sides.Hostile(s, w.Owner, me)) lost++; }
                    return "Wells held: you " + held + ", them " + lost;
                }
                case ObjectiveKind.Wagon:
                    return (st.Escort == me ? "You escort the wagon" : "Rob the wagon") + "  ·  " + here;
                case ObjectiveKind.Storm:
                    return "Beacon" + (z.Capturer >= 0 ? (z.Capturer == me ? ": you are lighting it" : ": the enemy is lighting it") : "") + "  ·  " + here;
                case ObjectiveKind.Outlaw:
                {
                    string name = st.Name >= 0 && st.Name < o.names.Count ? o.names[st.Name] : "The outlaw";
                    return name + "  " + Math.Max(0, z.Hp) + " hp  ·  " + here;
                }
                case ObjectiveKind.Relic:
                    return "Channelling  ·  " + here;
                case ObjectiveKind.Herd:
                    return "Herd " + (st.Bar[me] > 0 ? "heading your way" : st.Bar[Sides.Rival(s, me)] > 0 ? "heading their way" : "in the middle") + "  ·  " + here;
            }
            return here;
        }

        static string SentText(MatchState s, int me)
        {
            int n = 0;
            for (int i = 0; i < s.TeamSize; i++) if ((s.Objective.Sent[me] & (1 << i)) != 0) n++;
            return n + (n == 1 ? " hero rides out" : " heroes ride out");
        }

        static string Short(string text) { return text ?? ""; }

        static string EventLine(Match m)
        {
            var e = RandomEvents.Live(m.State);
            var defs = ObjectiveDefs.Shipped;
            if (e == null || defs == null) return "";
            var k = defs.events.kinds[e.Kind];
            int sec = Seconds(e.Ticks);
            return k.name + (sec > 0 ? "  " + (sec / 60) + ":" + (sec % 60).ToString("00") : "");
        }

        void CycleCommit()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || ObjectiveSystem.Current(m.State) == null) return;
            int me = runner.HumanPlayer;
            int now = ObjectiveSystem.HeroesSent(m.State, me);
            int next = now >= m.State.TeamSize ? 0 : now + 1;
            runner.Enqueue(new SetObjectiveCommit { Player = me, Heroes = next });
        }

        // ---------------- minimap markers ----------------

        void Marks(Match m, int me)
        {
            var mini = hud != null ? hud.Minimap : null;
            if (mini == null) return;
            if (minimapMap != mini.Map)
            {
                minimapMap = mini.Map;
                foreach (var mk in marks) minimapMap.Add(mk);
            }
            var st = m.State.Objective;
            int k = 0;
            bool round = st.Phase == ObjectivePhase.Warning || st.Phase == ObjectivePhase.Active;
            if (round)
                for (int i = 0; i < st.Zones.Count && k < Markers; i++)
                    Place(mini, marks[k++], st.Zones[i].Pos, st.Zones[i].Owner >= 0 ? HudArt.Side(st.Zones[i].Owner, me) : new Color(0, 0, 0, 0));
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
            if (bus != null) bus.Post(new MatchEvent { Kind = kind, Side = side, HeroDef = -1, Text = text, Sub = sub, At = at });
            if (e.Kind == ObjectiveEventKind.Announce || e.Kind == ObjectiveEventKind.EventStart)
            {
                if (hud != null && hud.Minimap != null) hud.Minimap.Ping(at);
            }
        }
    }
}
