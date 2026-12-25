using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Content wave: one row under the resource strip for the map's own machine. Ironhorse Cut: the next Night Freight,
    /// its bed and the time to it, and a button a bed while the town's Switch House can throw. The Wheelhouse: the event
    /// the Wheel stands at and its time, and, with a Croupier's Post that has not chosen, a button an event to strike
    /// out. On a map of fire: the Bucket Brigade. Hidden everywhere else. Text is made only when what it says changes.
    /// It also posts the whistle and the Wheel's draw to the announcer.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class FrontierHud : IHudPart
    {
        public const string RowName = "frontier-row";

        /// <summary>The announcer's kind for these (a part's own kind, like the weather's).</summary>
        public const MatchEventKind FrontierEvent = (MatchEventKind)103;

        /// <summary>What the row says now, for tests: "" when hidden; and the last announcement's title.</summary>
        public static string LastLine { get; private set; } = "";
        public static string LastAnnounced { get; private set; } = "";

        static readonly Color Wood = new Color(0.16f, 0.11f, 0.07f, 0.9f), Hot = new Color(0.98f, 0.5f, 0.3f, 1f), Good = new Color(0.56f, 0.88f, 0.42f, 1f);

        MatchRunner runner;
        VisualElement row;
        Label title, state, ask;
        readonly Button[] buttons = new Button[WheelSystem.Events];
        readonly Label[] words = new Label[WheelSystem.Events];
        readonly bool[] shown = new bool[WheelSystem.Events];
        enum Use : byte { None, Freight, Wheel, Brigade }
        Use use;
        Match boundTo;
        int shownTick = int.MinValue, seen;
        int sigA = int.MinValue, sigB, sigC, sigD;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            LastLine = ""; LastAnnounced = "";
            boundTo = null; shownTick = int.MinValue;
            var hud = root.Q("hud") ?? root;
            row = new VisualElement { name = RowName, pickingMode = PickingMode.Position };
            var s = row.style;
            s.position = Position.Absolute; s.left = 264; s.top = 154; s.maxWidth = 470; s.minHeight = 26;
            s.flexDirection = FlexDirection.Row; s.flexWrap = Wrap.Wrap; s.alignItems = Align.Center;
            s.paddingLeft = 8; s.paddingRight = 6; s.paddingTop = s.paddingBottom = 2;
            s.backgroundColor = Wood;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = new Color(HudArt.Brass.r, HudArt.Brass.g, HudArt.Brass.b, 0.7f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.display = DisplayStyle.None;
            hud.Add(row);
            title = Text(HudArt.Brass, true); title.style.marginRight = 7;
            state = Text(HudArt.Cream, false); state.style.marginRight = 7;
            ask = Text(HudArt.Cream, false);
            for (int i = 0; i < buttons.Length; i++)
            {
                int n = i;
                var b = new Button(() => Press(n)) { name = "frontier-button-" + i, focusable = false };
                b.ClearClassList();
                b.AddToClassList("bar-trade__button");
                b.style.height = 20; b.style.marginLeft = 0; b.style.marginRight = 4; b.style.marginTop = 1; b.style.marginBottom = 1; b.style.flexShrink = 0;
                words[i] = HudArt.Text("", "bar-trade__text", b);
                words[i].style.fontSize = 13;
                row.Add(b);
                buttons[i] = b;
                shown[i] = true;
                HoverCard.Attach(b, () => ButtonCard(n));
            }
            HoverCard.Attach(row, Card);
        }

        Label Text(Color color, bool bold)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = 13; s.color = color; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.unityTextAlign = TextAnchor.MiddleLeft; s.flexShrink = 0;
            if (bold) s.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(l);
            return l;
        }

        void Show(int i, bool on)
        {
            if (shown[i] == on) return;
            shown[i] = on;
            buttons[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        bool Same(int a, int b, int c, int d)
        {
            if (a == sigA && b == sigB && c == sigC && d == sigD) return true;
            sigA = a; sigB = b; sigC = c; sigD = d;
            return false;
        }

        void Bind(Match m)
        {
            boundTo = m;
            var s = m.State; var d = m.Defs;
            use = d.frontier == null ? Use.None : s.Frontier.Freight.On ? Use.Freight : s.Frontier.Wheel.On ? Use.Wheel
                : StormAnswers.BrigadeUseful(s, d) ? Use.Brigade : Use.None;
            row.style.display = use == Use.None ? DisplayStyle.None : DisplayStyle.Flex;
            // The weather's line and its compass stand to the right of the row: with a weather the row folds left of them.
            row.style.maxWidth = s.Weather != null ? 192 : 470;
            sigA = int.MinValue; LastLine = ""; seen = s.Frontier.Total;
            for (int i = 0; i < buttons.Length; i++) Show(i, false);
            if (use == Use.None) return;
            title.text = (use == Use.Freight ? d.frontier.freight.name : use == Use.Wheel ? d.frontier.wheel.name : d.frontier.storm.brigade.name).ToUpperInvariant();
            if (use == Use.Freight) for (int i = 0; i < buttons.Length && i < s.Map.Lanes.Length; i++) words[i].text = PeoplesHud.LaneWord(i, s.Map.Lanes.Length);
            else if (use == Use.Wheel) for (int i = 0; i < buttons.Length; i++) words[i].text = WheelSystem.Words(d, i + 1).name;
            else words[0].text = "Hire: " + d.frontier.storm.brigade.costWood + " wood, " + d.frontier.storm.brigade.costGold + " gold";
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || row == null) return;
            if (!ReferenceEquals(m, boundTo)) Bind(m);
            if (use == Use.None || m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            Announce(m.State, m.Defs);
            if (use == Use.Freight) Freight(m.State, m.Defs);
            else if (use == Use.Wheel) Wheel(m.State, m.Defs);
            else Brigade(m.State, m.Defs);
        }

        static string Lane(MatchState s, int lane)
        {
            return s.Map.Lanes.Length == HeroNames.LaneNames.Length ? HeroNames.LaneNames[lane] : "trail " + (lane + 1);
        }

        static string Clock(int ticks) { return HudArt.Clock(HudArt.Seconds(ticks)); }

        // ---- The rows ----

        void Freight(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Freight; int me = runner.HumanPlayer;
            bool house = FrontierSystem.Count(s, me, FrontierSystem.SwitchDef(s, d), true) > 0;
            int wait = st.Cooldown[me];
            bool canPay = s.Players[me].Gold >= d.frontier.freight.switchHouse.costGold * 1000L;
            if (Same(HudArt.Seconds(NightFreight.TicksToRun(s)), (int)st.Phase * 16 + NightFreight.LaneAhead(s) + (st.NextLane + 1) * 64, house ? HudArt.Seconds(wait) : -1, canPay ? 1 : 0)) return;
            string t = st.Phase == TrainPhase.Running ? "running the " + Lane(s, st.Lane) : st.Phase == TrainPhase.Warning ? "off the " + Lane(s, st.Lane) + "! " + Clock(NightFreight.TicksToRun(s))
                : Lane(s, st.NextLane) + " in " + Clock(NightFreight.TicksToRun(s));
            state.text = t;
            state.style.color = st.Phase == TrainPhase.Idle ? HudArt.Cream : Hot;
            bool can = house && wait <= 0;
            string a = !house ? "" : wait > 0 ? "switch in " + Clock(wait) : st.Phase == TrainPhase.Idle ? "send it:" : "send the next:";
            ask.text = a;
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = can && i < s.Map.Lanes.Length && i != st.NextLane;
                Show(i, on);
                if (on) buttons[i].EnableInClassList("greyed", !canPay);
            }
            LastLine = title.text + " " + t + (a.Length > 0 ? " | " + a : "");
        }

        // The player's first Post without a choice yet, or -1.
        static int OpenSlot(MatchState s, GameDefs d, int player)
        {
            int posts = WheelSystem.Posts(s, d, player);
            for (int k = 0; k < posts; k++) if (WheelSystem.Ban(s, player, k) == 0) return k;
            return -1;
        }

        void Wheel(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Wheel; int me = runner.HumanPlayer;
            int slot = OpenSlot(s, d, me), struck = 0;
            for (int e = 1; e <= WheelSystem.Events; e++) if (WheelSystem.Struck(s, d, e)) struck |= 1 << e;
            if (Same(st.Event, st.Event > 0 ? HudArt.Seconds(st.EndTick - s.Tick) : -1, slot, struck)) return;
            string t = st.Event > 0 ? WheelSystem.Words(d, st.Event).name + " " + Clock(st.EndTick - s.Tick) : "waits on the great monster";
            state.text = t;
            state.style.color = st.Event > 0 ? HudArt.Noon : HudArt.Cream;
            ask.text = slot >= 0 ? "strike one out:" : "";
            for (int i = 0; i < buttons.Length; i++) Show(i, slot >= 0 && (struck & (1 << (i + 1))) == 0);
            LastLine = title.text + " " + t + (slot >= 0 ? " | strike one out" : "");
        }

        void Brigade(MatchState s, GameDefs d)
        {
            int me = runner.HumanPlayer;
            var can = StormAnswers.CheckHire(s, d, me);
            if (Same((int)can, 0, 0, 0)) return;
            bool hired = can == BrigadeResult.Hired;
            state.text = hired ? "standing by" : "";
            state.style.color = Good;
            Show(0, !hired);
            buttons[0].EnableInClassList("greyed", can == BrigadeResult.CannotAfford);
            LastLine = title.text + (hired ? " standing by" : " | " + words[0].text);
        }

        // ---- Orders ----

        void Press(int n)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || runner.Paused || m.State.Winner != Winner.None) return;
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            if (use == Use.Freight)
            {
                var r = NightFreight.CheckThrow(s, d, me, n);
                if (r == SwitchResult.CannotAfford) ResourceWarning.Report("the switch", 0, 0, d.frontier.freight.switchHouse.costGold);
                else if (r == SwitchResult.Ok) runner.Enqueue(new ThrowSwitch { Player = me, Lane = n });
            }
            else if (use == Use.Wheel)
            {
                int slot = OpenSlot(s, d, me);
                if (slot >= 0 && WheelSystem.CheckStrike(s, d, me, slot, n + 1) == CroupierResult.Ok) runner.Enqueue(new StrikeWheelEvent { Player = me, Slot = slot, Event = n + 1 });
            }
            else if (use == Use.Brigade)
            {
                var b = d.frontier.storm.brigade;
                var r = StormAnswers.CheckHire(s, d, me);
                if (r == BrigadeResult.CannotAfford) ResourceWarning.Report("the " + b.name, 0, b.costWood, b.costGold);
                else if (r == BrigadeResult.Ok) runner.Enqueue(new HireBrigade { Player = me });
            }
        }

        // ---- The announcer ----

        void Announce(MatchState s, GameDefs d)
        {
            var f = s.Frontier;
            if (seen < f.Dropped) seen = f.Dropped;
            for (; seen < f.Total; seen++)
            {
                var e = f.Events[seen - f.Dropped];
                if (s.Tick - e.Tick > 30) continue;
                if (e.Kind == FrontierEventKind.FreightWarning)
                    Post(d.frontier.freight.name + ": " + Lane(s, e.Lane), e.Player < 0 ? "Clear the rails!" : (e.Player == runner.HumanPlayer ? "Your Switch House sent it. " : HudArt.Friend(e.Player, runner.HumanPlayer) ? "An ally threw the switch. " : "The enemy threw the switch. ") + "Clear the rails!", e.Player);
                else if (e.Kind == FrontierEventKind.WheelDrawn)
                {
                    var w = WheelSystem.Words(d, e.A);
                    if (w != null) Post(w.name, w.text, -1);
                }
            }
        }

        static void Post(string text, string sub, int side)
        {
            LastAnnounced = text;
            var events = MatchEvents.Current;
            if (events != null) events.Post(new MatchEvent { Kind = FrontierEvent, Side = side, HeroDef = -1, Text = text, Sub = sub, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
        }

        // ---- Cards ----

        CardInfo Card()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || use == Use.None) return null;
            var s = m.State; var d = m.Defs; var f = d.frontier;
            var c = new CardInfo { Icon = "boon" };
            if (use == Use.Freight)
            {
                var r = f.freight;
                c.Title = r.name;
                c.Effects.Add("Every " + Clock(r.intervalTicks) + " a freight runs one trail from hall to hall, " + HudArt.Seconds(r.warningTicks) + " s after the whistle");
                c.Effects.Add("Whoever stands on the rails outside the towns takes " + d.train.damageFlat + " + " + d.train.damagePercent + "% of its health, once; heroes step aside if nothing holds them");
                string takes = "It takes the " + Lane(s, Mathf.Min(r.lane, s.Map.Lanes.Length - 1));
                if (Stream.On(s)) { c.Effects.Add(takes); return c; } // the core game has no Switch House
                c.Effects.Add(takes + " unless a " + r.switchHouse.building.name + " sends it elsewhere. The last throw before the whistle counts");
                c.Effects.Add("Throw: " + r.switchHouse.costGold + " gold, once every " + Clock(r.switchHouse.cooldownTicks) + ". Your own fighters, warned, take " + r.throwerPercent + "% of it");
                if (FrontierSystem.Count(s, runner.HumanPlayer, FrontierSystem.SwitchDef(s, d), true) == 0) c.Needs.Add("Build a " + r.switchHouse.building.name + " by the rails in town (Support tab)");
            }
            else if (use == Use.Wheel)
            {
                var r = f.wheel;
                c.Title = r.name;
                c.Effects.Add("Each time the great monster falls the Wheel lands on one of these, for both towns alike:");
                for (int e = 1; e <= WheelSystem.Events; e++)
                {
                    var w = WheelSystem.Words(d, e);
                    c.Effects.Add(w.name + (WheelSystem.Struck(s, d, e) ? " (struck out)" : "") + ": " + w.text);
                }
                if (!Stream.On(s)) c.Hint = "A " + r.croupier.building.name + " (Support tab, " + r.croupier.cap + " at most) strikes one event out while it stands"; // the core game has none
            }
            else
            {
                var b = f.storm.brigade;
                c.Title = b.name; c.Wood = b.costWood; c.Gold = b.costGold;
                c.Effects.Add(b.text);
                c.Effects.Add("Without it, embers take " + f.storm.emberDamage + " health from each timber building every " + HudArt.Seconds(f.storm.emberEveryTicks) + " s while ash falls or lava is near, down to " + f.storm.emberFloorPercent + "%");
            }
            return c;
        }

        CardInfo ButtonCard(int n)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || use == Use.None) return null;
            var s = m.State; var d = m.Defs;
            if (use == Use.Brigade) return Card();
            if (use == Use.Wheel)
            {
                var w = WheelSystem.Words(d, n + 1);
                var k = new CardInfo { Title = "Strike out " + w.name, Icon = "boon" };
                k.Effects.Add(w.text);
                k.Hint = "The Wheel will not land on it while your Post stands";
                return k;
            }
            if (n >= s.Map.Lanes.Length) return null;
            var h = d.frontier.freight.switchHouse;
            var c = new CardInfo { Title = "Send it down the " + Lane(s, n), Icon = "boon", Gold = h.costGold };
            c.Effects.Add("The next freight takes the " + Lane(s, n) + ", unless the enemy throws its own switch after you");
            if (NightFreight.CheckThrow(s, d, runner.HumanPlayer, n) == SwitchResult.CannotAfford) c.Blocked = "Not enough gold";
            return c;
        }
    }
}
