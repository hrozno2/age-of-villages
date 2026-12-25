using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's one row over the minimap: what matters most now, with one button in a fixed place. First the answer
    /// to a press that could not be paid, then what goes wrong (the events <see cref="Voice"/> gives to the row, as long as
    /// each is true), then the next useful step (<see cref="StreamStep"/>), else "All is well." Beside the button the one
    /// that opens the log. Also the goal, said first. Hidden in every other match.
    /// </summary>
    public sealed class StreamHud : IHudPart
    {
        public const string RowName = "next-step";
        MatchRunner runner;
        VisualElement row;
        Label text;
        Button button, log;
        System.Action act;
        NextStep step;
        MatchEvents events;
        sealed class Trouble { public MatchEvent Event; public Saying How; public string Words, Press, Call; public System.Action Go, Defend; public bool Said; }
        readonly List<Trouble> troubles = new List<Trouble>(); // oldest first
        Match boundTo;
        int shownTick;
        // Who does nothing is shown the button once: it glows after so many ticks, until it is pressed or no longer needed.
        const int GlowTicks = 250;
        readonly HashSet<string> glowed = new HashSet<string>();
        string offered;
        int offeredAt;
        // Said in the first normal match only.
        const string OwnWillKey = "aov.said.ownwill";
        const int OwnWillTick = 1200, OwnWillFor = 150;
        /// <summary>Whether a test run counts as somebody's first match; it never reads or writes what the player has on this machine.</summary>
        public static bool FirstMatch;
        bool ownWillDue;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            row = HudArt.Box("next-step hidden", root.Q("event-feed"), RowName);
            text = HudArt.Text("", "next-step__text", row, "next-step-text");
            var foot = HudArt.Box("next-step__foot", row);
            log = Small(foot, "log-open", () => { EventFeed.Current.SetOpen(!EventFeed.Current.Open); ShowLog(); });
            button = Small(foot, "next-step-do", () => { button.RemoveFromClassList("next-step__do--glow"); if (act != null) act(); });
            boundTo = null;
            if (events != null) events.Raised -= OnEvent;
            events = MatchEvents.Current;
            if (events != null) events.Raised += OnEvent;
        }

        /// <summary>One of the core game's small buttons.</summary>
        public static Button Small(VisualElement parent, string name, System.Action go)
        {
            var b = new Button(go) { name = name, focusable = false, text = "" };
            b.ClearClassList();
            b.AddToClassList("news__do");
            parent.Add(b);
            return b;
        }

        void OnEvent(MatchEvent e)
        {
            if (!Stream.On(runner.Match.State)) return;
            var how = Voice.Of(e, runner.HumanPlayer);
            if (how.Place == View.Place.Row || how.Defend && e.Side == runner.HumanPlayer) troubles.Add(new Trouble { Event = e, How = how, Words = Voice.Words(how, e), Press = Voice.Button(how, e, runner), Go = Voice.Do(how.Act, e, runner), Call = Voice.Defence(how, e, runner), Defend = () => StreamControls.AllTo(runner, e.Lane) });
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (row == null || m == null || !Stream.On(m.State)) return;
            if (boundTo == m && m.State.Tick == shownTick) return; // the step changes with the match, not with the frame
            shownTick = m.State.Tick;
            if (boundTo != m)
            {
                boundTo = m; troubles.Clear(); Voice.Reset();
                glowed.Clear(); offered = null;
                bool normal = runner.Mission == null && CampaignBattle.Fighting == null;
                ownWillDue = normal && !MatchLaunch.Guided && (Application.isBatchMode ? FirstMatch : PlayerPrefs.GetInt(OwnWillKey, 0) == 0);
                if (normal) MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.Goal, Side = runner.HumanPlayer, HeroDef = -1, Text = Goal(m.State, runner.HumanPlayer) }); // a lesson and a battle say their own
            }
            row.EnableInClassList("hidden", m.State.Winner != Winner.None);
            if (ownWillDue && m.State.Tick >= OwnWillTick && troubles.Count == 0) OwnWill(m.State);
            Say(m);
            ShowLog();
        }

        void OwnWill(MatchState s)
        {
            ownWillDue = false;
            if (!Application.isBatchMode) PlayerPrefs.SetInt(OwnWillKey, 1);
            int until = s.Tick + OwnWillFor;
            events.Post(new MatchEvent { Kind = MatchEventKind.OwnWill, Side = runner.HumanPlayer, HeroDef = -1, Still = () => s.Tick < until });
        }

        void ShowLog()
        {
            int n = EventFeed.Current.Unread;
            string words = EventFeed.Current.Open ? "Close" : n > 0 ? "Log " + n : "Log";
            if (log.text != words) log.text = words;
        }

        // What the row says now: the first of these that is true.
        void Say(Match m)
        {
            var s = m.State; var d = m.Defs; int me = runner.HumanPlayer;
            troubles.RemoveAll(t => !t.Event.Still());
            bool hungry = s.Players[me].Food < 1000;
            var trouble = Worst(s.Tick);
            bool town = trouble != null && trouble.How.Defend; // then nothing but the defence
            if (ResourceWarning.Urgent && !hungry && !town) Short();
            else if (trouble != null)
            {
                bool there = (town || trouble.How.Act == Act.AllTo) && StreamOrders.SharedLane(s, StreamOrders.SoldierBuildings(s, me)) == trouble.Event.Lane;
                if (trouble.Call != null && !there) Fill(trouble.Words, trouble.Call, trouble.Defend, trouble.How.Kind);
                else Fill(trouble.Words, there && !town ? null : trouble.Press, trouble.Go, trouble.How.Kind);
            }
            else if (ResourceWarning.Urgent) Short();
            else
            {
                step = StreamStep.For(s, d, me);
                bool open = step.Kind != StepKind.Build || (Stream.Offered(s, d, step.Subject, me) && BuildBoard.HallTierFor(s, d, me, step.Subject) <= TownTech.HallTier(s, me));
                if (step.Kind == StepKind.None || !open)
                {
                    if (BuildBoard.Open(s, d, me) != BoardChoice.None) Fill("A choice is waiting for you.", "Play Style", ShowBoard, NewsKind.Brass);
                    else Fill("All is well.", null, null, NewsKind.Grey);
                }
                else Fill(step.Text, step.Saving && step.Kind != StepKind.Hall ? null : step.Button, Do, NewsKind.Brass); // nothing to press before it can be paid; the hall is put in line
            }
        }

        static readonly System.Action ShowBoard = () => BuildBoardHud.SetOpen(true);

        // The town first, then a trail tower, else the newest. What is neither waits until something may be said again.
        Trouble Worst(int tick)
        {
            for (int i = troubles.Count - 1; i >= 0; i--) if (troubles[i].How.Defend) return troubles[i];
            for (int i = troubles.Count - 1; i >= 0; i--)
                if (troubles[i].Event.Kind == MatchEventKind.TowerHit || troubles[i].Event.Kind == MatchEventKind.TowerHeld) return troubles[i];
            for (int i = troubles.Count - 1; i >= 0; i--)
                if (troubles[i].Said || (troubles[i].Said = Voice.MaySpeak(tick))) return troubles[i];
            return null;
        }

        void Short() { Fill(ResourceWarning.Text, ResourceWarning.FixText, ResourceWarning.Fix, NewsKind.Red); }

        void Fill(string words, string press, System.Action go, NewsKind kind)
        {
            act = go;
            if (text.text != words) text.text = words;
            bool on = !string.IsNullOrEmpty(press);
            if (on && button.text != press) button.text = press;
            button.EnableInClassList("hidden", !on);
            Glow(on ? press : null);
            row.EnableInClassList("next-step--red", kind == NewsKind.Red);
            row.EnableInClassList("next-step--calm", kind == NewsKind.Grey);
        }

        void Glow(string press)
        {
            if (press != offered) { offered = press; offeredAt = shownTick; button.RemoveFromClassList("next-step__do--glow"); }
            else if (press != null && shownTick - offeredAt >= GlowTicks && glowed.Add(press)) button.AddToClassList("next-step__do--glow");
        }

        /// <summary>Takes a building up to place.</summary>
        public static void Place(int def)
        {
            var p = Object.FindAnyObjectByType<PlacementController>();
            if (p != null && !p.InputBlocked) p.Begin(def);
        }

        void Do()
        {
            int me = runner.HumanPlayer;
            if (step.Kind == StepKind.Build) Place(step.Subject);
            else if (step.Kind == StepKind.Level) runner.Enqueue(new BuyLevel { Player = me, BuildingId = step.Subject });
            else if (step.Kind == StepKind.Hall) runner.Enqueue(new BuyHallTier { Player = me, Wait = true });
            else if (step.Kind == StepKind.All) runner.Enqueue(new SendAll { Player = me, Lane = step.Subject });
        }

        // A lesson and a campaign battle say their own goal.

        /// <summary>How to win, and where on the small map their Town Hall stands.</summary>
        public static string Goal(MatchState s, int me)
        {
            var hall = s.Map.TownHalls[Sides.Rival(s, me)];
            return "Destroy their Town Hall to win. It is at the " + (hall.Y * 2 > s.Map.Height ? "top " : "bottom ") + (hall.X * 2 > s.Map.Width ? "right" : "left") + " of your map.";
        }
    }
}
