using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The ending clock in the score header (HUD v2), under the match clock: the time to High noon, then High noon's damage bonus (and in the old game the time to Sundown).
    /// Hidden on maps without lanes, where neither rule applies. The text is rebuilt only when the second shown changes.
    /// </summary>
    public sealed class EndingClock : IHudPart
    {
        MatchRunner runner;
        Label label;
        int shownSeconds = -1;
        int shownSteps = -1;
        bool shownVisible;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            // Build may run again on the same root: remove the earlier label first.
            var old = root.Q<Label>("ending-clock");
            if (old != null) old.RemoveFromHierarchy();
            if (label != null) label.RemoveFromHierarchy();
            label = new Label { name = "ending-clock", pickingMode = PickingMode.Ignore };
            label.AddToClassList("caption");
            label.AddToClassList("ending-clock");
            // HUD v2: in the score header, under the match clock (ScoreHeader builds "score-timers" first).
            var timers = root.Q("score-timers");
            if (timers != null) timers.Insert(0, label);
            else (root.Q("top") ?? root).Add(label);
            shownSeconds = -1;
            shownSteps = -1;
            shownVisible = true;
            Refresh();
        }

        public void Refresh()
        {
            if (label == null || runner == null || runner.Match == null) return;
            var m = runner.Match; // read fresh: a restart may have changed the layout
            var s = m.State;
            bool apply = LaneSystem.EndingRulesApply(s);
            if (apply != shownVisible)
            {
                shownVisible = apply;
                label.style.display = apply ? DisplayStyle.Flex : DisplayStyle.None;
                shownSeconds = -1;
            }
            if (!apply) return;

            int steps = LaneSystem.HighNoonSteps(s, m.Defs);
            bool limit = LaneSystem.SundownApplies(s); // the core game has no time limit
            int ticks = steps > 0 ? (limit ? LaneSystem.TicksToSundown(s, m.Defs) : 0) : LaneSystem.TicksToHighNoon(s, m.Defs);
            int seconds = Mathf.CeilToInt(ticks * MatchRunner.TickSeconds);
            if (seconds == shownSeconds && steps == shownSteps) return;
            shownSeconds = seconds;
            shownSteps = steps;
            string time = (seconds / 60) + ":" + (seconds % 60).ToString("00");
            if (steps > 0)
            {
                int percent = steps * m.Defs.lane.highNoonCreepDamageStepPercent;
                label.text = "HIGH NOON +" + percent + "%" + (limit ? " · Sundown in " + time : "");
            }
            else label.text = "High noon in " + time;
            label.EnableInClassList("ending-clock--noon", steps > 0);
        }
    }
}
