using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The four calls beside the minimap, a glyph and its name each (Hud.uxml "team-calls"): Push here, Fall back, Take the boss, Guard
    /// here. A click pings the middle of the camera's view; Alt+click on the minimap pings that spot with the last
    /// call chosen. A ping is a pin with the call's glyph and one expanding ring on the minimap for 4 s, and a feed
    /// line ("You: take the boss").
    /// Support round: where the match has team calls, the first three are also the sim's TeamCall commands (Push here
    /// is Group up on the lane nearest the ping, Fall back is Back off, Take the boss is Take the Thunderbird). Those
    /// are greyed, with the reason in the tooltip, while there is no staffed Telegraph Office, the call is cooling down
    /// or the Thunderbird is not up; the one running is marked. Guard here (wiring) puts the two living heroes nearest
    /// the ping on the Guard focus (they hold the town, as a bot's guards do); Push here sends guards back to the lane.
    /// </summary>
    public sealed class TeamCalls : IHudPart
    {
        public static readonly string[] Names = { "Push here", "Fall back", "Take the boss", "Guard here" };
        public static readonly string[] Glyphs = { "icon-g-push", "icon-g-back", "icon-g-boss", "icon-g-guard" };
        static readonly string[] Keys = { "push", "back", "boss", "guard" };
        /// <summary>The sim call each button makes, -1 for a ping only.</summary>
        static readonly int[] NudgeBits = { PlayHints.PushBit, PlayHints.BackBit, PlayHints.BossBit };
        static readonly int[] SimCall = { (int)TeamCallKind.GroupUp, (int)TeamCallKind.BackOff, (int)TeamCallKind.Thunderbird, -1 };

        MatchRunner runner;
        HudController hud;
        VisualElement column;
        readonly Button[] buttons = new Button[4];
        readonly CallResult[] shownResult = new CallResult[4];
        int armed, shownTick = int.MinValue;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            column = root.Q("team-calls");
            for (int i = 0; i < Keys.Length; i++)
            {
                var old = column.Q("call-" + Keys[i]);
                if (old != null) old.RemoveFromHierarchy();
            }
            var slot = column.Q("team-call-slot");
            for (int i = 0; i < Keys.Length; i++)
            {
                int call = i;
                var b = new Button(() => CallAtView(call)) { name = "call-" + Keys[i], focusable = false, text = "", tooltip = Tip(i, CallResult.Ok) };
                b.ClearClassList();
                b.AddToClassList("call-button");
                b.Add(HudArt.Icon(Glyphs[i], "call-button__icon"));
                HudArt.Text(Names[i], "call-button__name", b);
                if (slot != null) column.Insert(column.IndexOf(slot), b); else column.Add(b);
                buttons[i] = b;
                shownResult[i] = CallResult.Ok;
            }
            shownTick = int.MinValue;
            // The hover card for every call button, greyed ones included (a disabled button gets no pointer events and
            // its tooltip shows only in the editor): its name, how to aim it and why it cannot be called now.
            column.UnregisterCallback<PointerMoveEvent>(OnColumnMove, TrickleDown.TrickleDown);
            column.UnregisterCallback<PointerLeaveEvent>(OnColumnLeave);
            column.RegisterCallback<PointerMoveEvent>(OnColumnMove, TrickleDown.TrickleDown);
            column.RegisterCallback<PointerLeaveEvent>(OnColumnLeave);
            hovered = -1;
        }

        int hovered = -1;

        void OnColumnMove(PointerMoveEvent e)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null || b.resolvedStyle.display == DisplayStyle.None || !b.worldBound.Contains(e.position)) continue;
                if (hovered != i || !HoverCard.Open) { hovered = i; int k = i; HoverCard.Show(b, () => Card(k)); }
                return;
            }
            if (hovered >= 0) { hovered = -1; if (HoverCard.IsFor(column)) HoverCard.Hide(); }
        }

        void OnColumnLeave(PointerLeaveEvent e) { if (hovered >= 0) { hovered = -1; if (HoverCard.IsFor(column)) HoverCard.Hide(); } }

        /// <summary>The hover card of call button i: its name, Alt+click, and why it cannot be called now.</summary>
        public CardInfo Card(int i)
        {
            var info = new CardInfo { Title = Names[i], Icon = "boon", Hint = "Click to call it where the view is centred, or Alt+click the map" };
            string tip = Tip(i, shownResult[i]);
            int nl = tip.IndexOf('\n');
            string why = nl >= 0 ? tip.Substring(nl + 1) : "";
            if (shownResult[i] == CallResult.NotHere) info.Effects.Add(why); else info.Blocked = why;
            var m = runner != null ? runner.Match : null;
            if (m != null && SimCall[i] >= 0 && m.State.Support.OpenCalls && !SupportSystem.Has(m.State, m.Defs, runner.HumanPlayer, SupportSystem.Telegraph))
                info.Effects.Add("The Telegraph Desk boon or a Telegraph Office makes calls ready sooner");
            return info;
        }

        Minimap wiredMinimap;
        System.Action<Vector3> onMapAlt;

        public void Refresh()
        {
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            if (hud != null && hud.Minimap != null && !ReferenceEquals(hud.Minimap, wiredMinimap))
            {
                // Once per minimap: a delegate made every frame was garbage.
                onMapAlt ??= OnMapAlt;
                if (wiredMinimap != null) wiredMinimap.AltClicked -= onMapAlt;
                hud.Minimap.AltClicked -= onMapAlt;
                hud.Minimap.AltClicked += onMapAlt;
                wiredMinimap = hud.Minimap;
            }
            var m = runner != null ? runner.Match : null;
            if (m == null || buttons[0] == null || m.State.Tick == shownTick) return;
            shownTick = m.State.Tick;
            column.EnableInClassList("hidden", m.State.TeamSize <= 1 || Stream.On(m.State)); // the core game: no calls, the heroes act on their own
            int player = runner.HumanPlayer;
            bool running = Sim.TeamCalls.Running(m.State, player, out var now);
            for (int i = 0; i < buttons.Length; i++)
            {
                var result = Check(m, i, 0);
                // A map without team calls keeps the ping-only buttons.
                bool usable = result == CallResult.Ok || result == CallResult.NotHere;
                if (buttons[i].enabledSelf != usable) buttons[i].SetEnabled(usable);
                buttons[i].EnableInClassList("running", SimCall[i] >= 0 && running && (int)now == SimCall[i]);
                // Glue round: the buttons the hint line is about glow while it shows.
                buttons[i].EnableInClassList("call-button--nudge", i < NudgeBits.Length && (CompareStrip.Moments.Nudge & NudgeBits[i]) != 0);
                if (result != shownResult[i]) { shownResult[i] = result; buttons[i].tooltip = Tip(i, result); }
            }
        }

        static string Tip(int call, CallResult result)
        {
            string tip = Names[call] + " (Alt+click the map)";
            switch (result)
            {
                case CallResult.NoTelegraph: return tip + "\nNeeds the Telegraph Desk boon at a staffed Meeting House (or a staffed Telegraph Office)";
                case CallResult.Cooldown: return tip + "\nCooling down";
                case CallResult.NoBoss: return tip + "\nThe Thunderbird is not up";
                case CallResult.BadLane: return tip + "\nAim it at a trail";
                case CallResult.NotHere: return call == GuardCall ? tip + "\nThe two heroes nearest the spot guard the town" : tip;
                default: return tip;
            }
        }

        // Whether the button's sim call may be made now; NotHere for ping-only buttons and maps without team calls.
        CallResult Check(Match m, int call, int lane)
        {
            if (SimCall[call] < 0) return CallResult.NotHere;
            return Sim.TeamCalls.Check(m.State, m.Defs, runner.HumanPlayer, (TeamCallKind)SimCall[call], lane);
        }

        void OnMapAlt(Vector3 world) { if (runner != null && runner.Match != null && !Stream.On(runner.Match.State)) Call(armed, world); }

        void CallAtView(int call)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float dist)) return;
            Call(call, ray.GetPoint(dist));
        }

        /// <summary>Pings a call at a ground point: the minimap pin and the feed line, and the sim call where it has one.</summary>
        public void Call(int call, Vector3 world)
        {
            if (call < 0 || call >= Names.Length) return;
            armed = call;
            var m = runner != null ? runner.Match : null;
            if (m != null && SimCall[call] >= 0)
            {
                int lane = NearestLane(m.State.Map, WorldSpace.ToTile(world));
                var result = Check(m, call, lane);
                if (result != CallResult.Ok && result != CallResult.NotHere) return;
                if (result == CallResult.Ok)
                    runner.Enqueue(new TeamCall { Player = runner.HumanPlayer, Call = (TeamCallKind)SimCall[call], Lane = lane });
            }
            if (m != null && call == GuardCall) Guard(m, world);
            else if (m != null && call == 0) Unguard(m);
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            if (hud != null && hud.Minimap != null) hud.Minimap.PingCall(world, Glyphs[call]);
            var ev = MatchEvents.Current;
            if (ev != null && runner != null)
                ev.Post(new MatchEvent { Kind = MatchEventKind.Call, Side = runner.HumanPlayer, HeroDef = -1, Text = "You: " + Names[call].ToLowerInvariant(), Sub = Glyphs[call], At = world });
        }

        const int GuardCall = 3, Guards = 2;

        // The Guards living heroes nearest the spot take the Guard focus (through the same command as the hero panel).
        void Guard(Match m, Vector3 world)
        {
            var s = m.State;
            var picked = new System.Collections.Generic.List<int>();
            for (int k = 0; k < Guards; k++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    if (picked.Contains(slot)) continue;
                    var u = HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, slot));
                    if (u == null) continue;
                    float dd = (WorldSpace.FromMilli(u.Pos) - world).sqrMagnitude;
                    if (dd < bestD) { bestD = dd; best = slot; }
                }
                if (best < 0) break;
                picked.Add(best);
                runner.Enqueue(new SetHeroFocus { Player = runner.HumanPlayer, Hero = best, Focus = HeroFocus.Guard });
            }
        }

        // Push here: heroes left on Guard go back to their lane.
        void Unguard(Match m)
        {
            var s = m.State;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var h = Teams.At(s, runner.HumanPlayer, slot);
                if (h != null && h.Focus == HeroFocus.Guard)
                    runner.Enqueue(new SetHeroFocus { Player = runner.HumanPlayer, Hero = slot, Focus = HeroFocus.Push });
            }
        }

        /// <summary>The lane with a waypoint nearest the tile; 0 when the map has no lanes.</summary>
        public static int NearestLane(MapDef map, TilePos t)
        {
            int best = 0;
            long bestD = long.MaxValue;
            for (int l = 0; l < map.Lanes.Length; l++)
                foreach (var w in map.Lanes[l].Waypoints)
                {
                    long dx = w.X - t.X, dy = w.Y - t.Y, dd = dx * dx + dy * dy;
                    if (dd < bestD) { bestD = dd; best = l; }
                }
            return best;
        }
    }
}
