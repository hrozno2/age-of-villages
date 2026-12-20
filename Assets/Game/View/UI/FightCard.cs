using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Big fights: the question before each one, for as long as it is being warned of. "Ride for it" (Y) sends the
    /// heroes named on the card, "Hold the lanes" (N) keeps everyone where they are. With no answer they ride, and the
    /// card says so. Answered, it closes; the keys still change the answer until the fight begins. The answer is a
    /// <see cref="SetObjectiveCommit"/> like any other order, so saves, replays and LAN carry it. Never in a replay, and
    /// only in a match with big fights.
    /// </summary>
    public sealed class FightCard : IHudPart
    {
        public const Key RideKey = Key.Y, HoldKey = Key.N;

        MatchRunner runner;
        VisualElement hudElement, card, weather;
        Label title, prize, rideSub, countdown;
        Match boundTo;
        int answeredRound, shownTick = -1, shownTop = -1;
        bool shown;

        /// <summary>Whether this match asks the player before a fight.</summary>
        public static bool Asks(MatchRunner runner)
        {
            var m = runner != null ? runner.Match : null;
            return m != null && !runner.IsReplaying && ObjectiveSystem.On(m.State) && m.State.Objective.Rotates;
        }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            hudElement = root.Q("hud") ?? root;
            var old = root.Q("fight-card");
            if (old != null) old.RemoveFromHierarchy();
            hudElement.RemoveFromClassList("hud--fight-card");
            card = HudArt.Box("region fight-card", hudElement, "fight-card");
            title = HudArt.Text("", "fight-card__title", card);
            prize = HudArt.Text("", "fight-card__line", card);
            var row = HudArt.Box("fight-card__row", card);
            rideSub = Choice(row, "fight-ride", "Ride for it", "Y", true);
            Choice(row, "fight-hold", "Hold the lanes", "N", false).text = "Everyone stays; they may take it";
            countdown = HudArt.Text("", "fight-card__line fight-card__count", card);
            card.style.display = DisplayStyle.None;
            weather = null;
            boundTo = null; answeredRound = 0; shownTick = shownTop = -1; shown = false;
        }

        Label Choice(VisualElement row, string name, string words, string key, bool ride)
        {
            var b = new Button(() => Answer(ride)) { name = name, focusable = false, text = "" };
            b.ClearClassList();
            b.AddToClassList("fight-card__choice");
            if (ride) b.AddToClassList("fight-card__choice--default");
            var head = HudArt.Box("fight-card__head", b);
            HudArt.Text(key, "key-badge fight-card__key", head);
            HudArt.Text(words, "fight-card__words", head);
            var sub = HudArt.Text("", "fight-card__sub", b);
            row.Add(b);
            return sub;
        }

        /// <summary>Answers the question of the fight being warned of; nothing at any other time.</summary>
        public void Answer(bool ride)
        {
            if (!Asks(runner) || runner.Match.State.Objective.Phase != ObjectivePhase.Warning) return;
            var s = runner.Match.State;
            answeredRound = s.Objective.Round;
            runner.Enqueue(new SetObjectiveCommit { Player = runner.HumanPlayer, Heroes = ride ? ObjectiveSystem.Riding(s) : 0 });
        }

        public void Refresh()
        {
            if (card == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            var st = s.Objective;
            if (boundTo != m) { boundTo = m; answeredRound = 0; shownTick = -1; }
            bool warned = Asks(runner) && st.Phase == ObjectivePhase.Warning && s.Winner == Winner.None;
            if (warned) ReadKeys();
            bool show = warned && answeredRound != st.Round && st.Commit[runner.HumanPlayer] < 0;
            if (show != shown)
            {
                shown = show;
                card.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
                hudElement.EnableInClassList("hud--fight-card", show);
                shownTick = -1;
            }
            if (!show) return;
            Below();
            if (s.Tick == shownTick) return;
            bool first = shownTick < 0;
            shownTick = s.Tick;
            countdown.text = "No answer in " + Mathf.CeilToInt(ObjectiveSystem.TicksToNext(s) * MatchRunner.TickSeconds) + " s: they ride";
            if (!first) return;
            var o = ObjectiveSystem.Current(s);
            title.text = o.name + " at " + ObjectiveSystem.PlaceName(s);
            prize.text = "The winner gets " + o.prize;
            rideSub.text = Cost(m, st.Sent[runner.HumanPlayer]);
        }

        // Under the weather's line where there is one.
        void Below()
        {
            if (weather == null) weather = hudElement.Q("weather-readout");
            bool lower = weather != null && weather.resolvedStyle.display != DisplayStyle.None && weather.layout.height > 0f;
            int top = lower ? Mathf.CeilToInt(weather.layout.yMax) + 4 : 204;
            if (top == shownTop) return;
            shownTop = top;
            card.style.top = top;
        }

        // Who goes, and the lanes they leave.
        string Cost(Match m, int sent)
        {
            var s = m.State;
            var lanes = new List<string>();
            int n = 0;
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                if ((sent & (1 << slot)) == 0) continue;
                n++;
                string lane = HeroNames.Lane(s.Map, Teams.At(s, runner.HumanPlayer, slot).Lane, false);
                if (!lanes.Contains(lane)) lanes.Add(lane);
            }
            return n + (n == 1 ? " hero goes" : " heroes go") + (lanes.Count == 0 ? "" : "; thin: " + string.Join(", ", lanes));
        }

        void ReadKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || (card.panel != null && card.panel.focusController.focusedElement is TextField)) return;
            if (kb[RideKey].wasPressedThisFrame) Answer(true);
            else if (kb[HoldKey].wasPressedThisFrame) Answer(false);
        }
    }
}
