using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What used to be said in six places, said in the one list (<see cref="EventFeed"/>): the short-of-something line and
    /// its fix, the hero prompt, the hint line, people without work, a building under attack, a hero waiting for its path,
    /// a trail without soldiers, a wave the stock cannot pay, a moment to watch and the save notes. Those parts still
    /// decide what is worth saying; their own lines stay hidden. Looks once a tick, and the list drops what it said lately.
    /// </summary>
    public sealed class MatchNews : IHudPart
    {
        const float Nag = 120f; // a thing you could do is not asked again for this long

        MatchRunner runner;
        VisualElement root;
        Label saveNote, waveUnits;
        BoardPanel board;
        PlacementController placement;
        Match boundTo;
        int shownTick = -1, pushed = -1, pushedAt, helpAt;
        int asked; // the building "Put to work" was pressed for, until the line has said who works there now
        string watched = "", saved = "";
        /// <summary>Whether a trail tower or the town was hit in the last 10 seconds (a building is flagged again every 8).</summary>
        public static bool Attacked(MatchState s) { return s.Tick >= attackedAt && s.Tick - attackedAt < 100; }
        static int attackedAt = -100;

        readonly AttackAlerts attacks = new AttackAlerts(), theirs = new AttackAlerts();
        bool hallSaid, helpSaid;
        static RtsCamera rig;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            saveNote = waveUnits = null;
            boundTo = null;
            watched = saved = "";
            asked = 0;
        }

        /// <summary>Moves the camera over a place.</summary>
        public static void Look(Vector3 at)
        {
            if (rig == null) rig = Object.FindAnyObjectByType<RtsCamera>();
            if (rig == null) return;
            rig.SetWatching(false); // a followed hero would pull the view straight back
            rig.LookAt(at, rig.Height);
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            Saves();
            Watch();
            var s = m.State;
            if (s.Tick == shownTick && boundTo == m) return;
            shownTick = s.Tick;
            if (boundTo != m) { boundTo = m; attacks.Scan(s, runner.HumanPlayer); hallSaid = false; pushed = -1; helpAt = 0; attackedAt = -100; }
            if (s.Winner != Winner.None) return;
            Attacks(m);
            if (Stream.On(s) && s.Tick >= helpAt) Help(m);
            if (!hallSaid) TheirHall(m);
            if (s.Tick % 5 != 0) return;
            Wants(m);
        }

        // ---- Losing something now ----

        void Attacks(Match m)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            int n = attacks.Scan(s, me);
            for (int i = 0; i < n; i++)
            {
                var a = attacks[i];
                if (a.Def < 0 || a.Def >= d.buildings.Count) continue;
                var bd = d.buildings[a.Def];
                var at = WorldSpace.FootprintCenter(a.Origin, bd.width, bd.height);
                if (bd.laneTier > 0 || Sim.Placement.InZone(s, d, me, a.Origin)) attackedAt = s.Tick;
                if (bd.laneTier > 0)
                {
                    if (a.Fell || Stream.On(s)) continue; // that comes up large; the core game's towers are MatchEvents'
                    Building tower = null;
                    foreach (var b in s.Buildings) if (b.Id == a.BuildingId) tower = b;
                    string which = tower != null && bd.id != Sim.Placement.TownHallId && s.Map.Lanes.Length > 1 ? LaneColours.Name(s.Map, tower.Lane).ToLowerInvariant() + " tower" : bd.id == Sim.Placement.TownHallId ? "town hall" : "tower";
                    EventFeed.Post(NewsKind.Red, "hit:" + which, "Your " + which + " is under attack", "Look", () => Look(at), "icon-i-tower", 30f);
                }
                else if (a.Fell && Stream.On(s) && Gathering.IsCamp(d, a.Def))
                {
                    int until = s.Tick + 600, def = a.Def, id = a.BuildingId;
                    MatchEvents.Current.Post(new MatchEvent
                    {
                        Kind = MatchEventKind.CampLost, Side = me, HeroDef = -1, Text = bd.name, Sub = Gathering.CampResource(d, def).ToString().ToLowerInvariant(), AskBuilding = def, At = at,
                        Still = () => s.Tick < until && !s.Buildings.Exists(b => b.Owner == me && b.Def == def && b.Id > id),
                    });
                }
                else if (a.Fell) EventFeed.Post(NewsKind.Red, "fell:" + a.BuildingId, "Your " + bd.name + " is gone", "Look", () => Look(at), "icon-i-alert");
                else if (Sim.Placement.InZone(s, d, me, a.Origin)) EventFeed.Post(NewsKind.Red, "hit:town", "Your town is under attack", "Look", () => Look(at), "icon-i-alert", 30f);
                else EventFeed.Post(NewsKind.Red, "hit:" + bd.id, "Your " + bd.name + " is under attack", "Look", () => Look(at), "icon-i-alert");
            }
        }

        // The core game: a trail of ours where theirs are far more than ours for three seconds on end.
        void Help(Match m)
        {
            var s = m.State;
            int now = Stream.Pushed(s, m.Defs, runner.HumanPlayer);
            helpAt = s.Tick + 10;
            if (now != pushed) { pushed = now; pushedAt = s.Tick; helpSaid = false; }
            if (now < 0 || helpSaid || s.Tick - pushedAt < 30) return;
            helpSaid = true;
            MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.HelpNeeded, Side = runner.HumanPlayer, HeroDef = -1, Lane = now, Text = LaneColours.Name(s.Map, now), Still = () => pushed == now });
        }

        // The goal of the match, said once: the first hit on their Town Hall.
        void TheirHall(Match m)
        {
            int n = theirs.Scan(m.State, Sides.Rival(m.State, runner.HumanPlayer));
            for (int i = 0; i < n; i++)
            {
                if (m.Defs.buildings[theirs[i].Def].id != Sim.Placement.TownHallId) continue;
                var at = WorldSpace.FootprintCenter(theirs[i].Origin, 3, 3);
                // The key starts with the event's number: this happened in the match, it is no advice that has to wait.
                hallSaid = EventFeed.Post(NewsKind.Brass, (int)MatchEventKind.TownAttack + ":their hall", "Their Town Hall is under attack", "Look", () => Look(at), "icon-i-tower");
            }
        }

        // ---- You can do something ----

        void Wants(Match m)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            var p = s.Players[me];

            bool core = Stream.On(s); // it says what is short in its one row (StreamHud)
            string t = core ? "" : ResourceWarning.Text;
            if (t.Length > 0)
            {
                bool hungry = p.Food < 1000;
                string fix = ResourceWarning.FixText;
                // The key is the sentence without its numbers: "412 gold sits idle" and "430 gold sits idle" are one fact.
                EventFeed.Post(hungry ? NewsKind.Red : NewsKind.Brass, "stock:" + Wordless(t), t, fix.Length > 0 ? fix : null, fix.Length > 0 ? ResourceWarning.Fix : (System.Action)null, "icon-i-gold", hungry ? 45f : Nag);
            }
            if (HeroPrompt.Showing)
            {
                string label = HeroPrompt.FixText;
                EventFeed.Post(NewsKind.Brass, "prompt:" + HeroPrompt.Kind, HeroPrompt.Text, label.Length > 0 ? label : null, label.Length > 0 ? () => { if (HeroPrompt.Current != null) HeroPrompt.Current.OnFix(); } : (System.Action)null, "icon-i-alert", Nag);
            }
            string hint = core ? "" : CompareStrip.Hint; // the core game gives its advice in one place, the next step
            if (!string.IsNullOrEmpty(hint))
            {
                bool feast = hint == EconSystem.FeastHint;
                EventFeed.Post(feast ? NewsKind.Brass : NewsKind.Grey, "hint:" + Wordless(hint), hint, feast ? "Feast" : null, feast ? FeastButton.Press : (System.Action)null, "icon-i-lead", Nag);
            }
            AtWork(m);
            Idle(m, p, me);
            Paths(m, me);
            Trails(m, p, me);
        }

        // People with nothing to do while a building the player set by hand has room: one press puts them to work.
        void Idle(Match m, PlayerState p, int me)
        {
            int free = EconomySystem.FreeWorkers(m.State, m.Defs, me);
            if (free <= 0) return;
            Building room = null;
            foreach (var b in m.State.Buildings)
            {
                int max = m.Defs.buildings[b.Def].workers;
                if (b.Owner == me && b.Complete && b.HandSet && max > 0 && b.Workers < max) { room = b; break; }
            }
            if (room == null) return;
            int id = room.Id;
            EventFeed.Post(NewsKind.Brass, "free:" + id, free == 1 ? "1 worker has nothing to do" : free + " workers have nothing to do", "Put to work",
                () => { if (Blocked()) return; runner.Enqueue(new AutoWorkers { Player = me, BuildingId = id }); asked = id; }, "icon-i-people", Nag);
        }

        // The answer to "Put to work", in the same line, once the order has landed.
        void AtWork(Match m)
        {
            if (asked == 0) return;
            var b = m.State.Buildings.Find(x => x.Id == asked);
            if (b == null || b.HandSet) return;
            asked = 0;
            string where = m.Defs.buildings[b.Def].name;
            EventFeed.Post(NewsKind.Grey, "free:" + b.Id, b.Workers == 0 ? "The " + where + " gets the next free people" : b.Workers == 1 ? "1 person now works in the " + where
                : b.Workers + " people now work in the " + where, null, null, "icon-i-people", float.MaxValue);
        }

        // A hero asks which path to ride: the pick opens from here or from its face, never by itself.
        void Paths(Match m, int me)
        {
            var s = m.State; var d = m.Defs;
            if (!Signatures.Active(d) || s.Shop == null || me >= s.Shop.Players.Length) return;
            var sp = s.Shop.Players[me];
            if (StreamSquadPath.Active(s, d)) // the core game: the squad asks once
            {
                if (BuildBoard.On(s, d)) return; // the build board's build sets the card: nobody asks
                var first = Teams.At(s, me, 0);
                if (StreamSquadPath.CardOf(s, me) < 0 && StreamSquadPath.AskedAt(s, me) >= 0 && first != null)
                    EventFeed.Post(NewsKind.Brass, "path:squad", "Your posse asks how to fight", "Choose", () => { if (PathPicker.Current != null) PathPicker.Current.Open(0); }, HudArt.Portrait(d, first.Def), Nag);
                return;
            }
            for (int slot = 0; slot < s.TeamSize && slot < sp.Path.Length && slot < sp.AskedAt.Length; slot++)
            {
                if (sp.Path[slot] >= 0 || sp.AskedAt[slot] < 0) continue;
                var h = Teams.At(s, me, slot);
                if (h == null || h.Def < 0 || h.Def >= d.heroes.Count) continue;
                int k = slot;
                if (EventFeed.Post(NewsKind.Brass, "path:" + slot, d.heroes[h.Def].name + " asks how to fight", "Choose", () => { if (PathPicker.Current != null) PathPicker.Current.Open(k); }, HudArt.Portrait(d, h.Def), Nag)) return; // one at a time
            }
        }

        // Shortly before a wave: a trail nobody marches on while others have two or more, or recruits the stock cannot pay.
        void Trails(Match m, PlayerState p, int me)
        {
            var s = m.State; var d = m.Defs;
            if (Stream.On(s)) return; // no waves
            if (p.WaveCountdown > 150 || p.WaveCountdown < 20) return;
            int lanes = Lanes.Count(s.Map);
            int total = 0, empty = -1, most = 0;
            if (lanes > 1)
            {
                for (int l = 0; l < lanes; l++)
                {
                    int n = 0;
                    for (int i = 0; i < p.BoardSlots.Length; i++) if (p.BoardSlots[i] >= 0 && Lanes.OfSlot(d, s.Map, i) == l) n++;
                    total += n;
                    most = Mathf.Max(most, n);
                    if (n == 0 && empty < 0) empty = l;
                }
                if (empty >= 0 && total >= 2 && most >= 2)
                    EventFeed.Post(NewsKind.Brass, "trail:" + empty, LaneColours.Name(s.Map, empty) + " has no soldiers for the next wave", "Board", OpenBoard, "icon-i-enlisted", Nag);
            }
            var f = WaveForecast.For(s, d, me);
            if (f.Wanted > 0 && f.Spawning < f.Wanted)
                EventFeed.Post(NewsKind.Brass, "wave", "Only " + f.Spawning + " of " + f.Wanted + " soldiers ride next: not enough " + (f.ShortOfFood && f.ShortOfGold ? "food and gold" : f.ShortOfFood ? "food" : "gold"), null, null, "icon-i-enlisted", Nag);
        }

        void OpenBoard()
        {
            if (board == null) board = Object.FindAnyObjectByType<BoardPanel>();
            if (board != null) board.SetOpen(true);
        }

        bool Blocked()
        {
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            return placement != null && placement.InputBlocked;
        }

        // ---- Good to know ----

        // A moment worth seeing again: its button goes on the line that told it, or it gets a line of its own.
        void Watch()
        {
            var chips = Cine.CineAlertChips.Current;
            string now = chips != null ? chips.NewestText : "";
            if (now == watched) return;
            watched = now;
            string Button = "Watch (" + Cine.CineAlertChips.KeyName + ")";
            if (now.Length == 0) { EventFeed.Detach(Button); return; } // it is over: no dead button stays in the list
            System.Action play = () => { if (Cine.CineAlertChips.Current != null) Cine.CineAlertChips.Current.ClickNewest(); };
            if (!EventFeed.Attach(Button, play)) EventFeed.Post(NewsKind.Grey, "watch:" + now, EventFeed.Sentence(now), Button, play, "icon-i-lead");
        }

        void Saves()
        {
            if (saveNote == null || saveNote.panel == null) saveNote = root != null ? root.Q<Label>("save-note") : null;
            string now = saveNote != null && !saveNote.ClassListContains("hidden") ? saveNote.text : "";
            if (now == saved) return;
            saved = now;
            bool lost = now == SaveSlots.FailedNote;
            if (now.Length > 0) EventFeed.Post(lost ? NewsKind.Red : NewsKind.Grey, "save:" + now, now, null, null, lost ? "icon-i-alert" : "icon-i-check", 1f);
        }

        /// <summary>The sentence without its digits.</summary>
        static string Wordless(string t)
        {
            var sb = new System.Text.StringBuilder(t.Length);
            foreach (char c in t) if (!char.IsDigit(c)) sb.Append(c);
            return sb.ToString();
        }
    }
}
