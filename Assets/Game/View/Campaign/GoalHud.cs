using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A campaign battle's goal and how far it is, always on screen under the score. Hidden in every other match.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class GoalHud : IHudPart
    {
        public const string LineName = "campaign-goal-line";
        const float Top = 51f, Width = 600f;

        /// <summary>How much room the line takes under the score, for what stands below it (the weather's line).</summary>
        public static float Room { get; private set; }

        MatchRunner runner;
        Label line;
        int shownTick = -1;
        Match boundTo;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(LineName);
            if (old != null) old.RemoveFromHierarchy();
            line = new Label { name = LineName, pickingMode = PickingMode.Ignore };
            line.AddToClassList("caption");
            line.AddToClassList("campaign-goal-line");
            var s = line.style;
            s.position = Position.Absolute; s.left = new Length(50, LengthUnit.Percent); s.marginLeft = -Width / 2; s.width = Width; s.top = Top;
            var score = root.Q("score-header"); // over the world, under every window
            if (score != null) score.parent.Insert(score.parent.IndexOf(score) + 1, line);
            else root.Add(line);
            boundTo = null; Room = 0f;
            Refresh();
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (line == null || m == null) return;
            if (!float.IsNaN(line.layout.height)) Room = line.ClassListContains("hidden") ? 0f : line.layout.height + 3f;
            if (boundTo == m && m.State.Tick / 5 == shownTick) return;
            boundTo = m; shownTick = m.State.Tick / 5;
            string text = CampaignGoal.Line(runner);
            line.EnableInClassList("hidden", text.Length == 0);
            if (line.text != text) line.text = text;
        }
    }
}
