using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The target bar in the HUD's top row: one button per capture point and one for the enemy town, each coloured by
    /// who owns the point, the human's current target highlighted. A click sends <see cref="SetTarget"/>; the map
    /// marks the target (<see cref="OverlayView"/>).
    /// </summary>
    [DefaultExecutionOrder(105)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TargetBar : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        UIDocument document;
        VisualElement root;
        readonly List<Button> buttons = new List<Button>();
        int[] shownOwner = new int[0];
        int shownTarget = -1;

        /// <summary>The bar's buttons: capture points in id order, then the enemy town.</summary>
        public IReadOnlyList<Button> Buttons { get { return buttons; } }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; root = null; }

        void Bind()
        {
            var doc = document != null ? document.rootVisualElement : null;
            if (doc == null || runner == null || runner.Match == null) return;
            root = doc.Q("target-bar");
            root.Clear();
            root.pickingMode = PickingMode.Position;
            root.AddToClassList("panel-wood");
            buttons.Clear();

            var caption = new Label("MARCH ON") { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("caption");
            caption.AddToClassList("target-bar__caption");
            root.Add(caption);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("target-bar__row");
            root.Add(row);

            var s = runner.Match.State;
            for (int i = 0; i <= s.Points.Length; i++)
            {
                int target = i;
                var b = new Button(() => Choose(target)) { focusable = false, name = "target-" + i };
                b.ClearClassList();
                b.AddToClassList("target-button");
                var flag = new VisualElement { pickingMode = PickingMode.Ignore };
                flag.AddToClassList("target-button__flag");
                var text = new Label(i < s.Points.Length ? PointName(s, i, runner.HumanPlayer) : "Enemy town") { pickingMode = PickingMode.Ignore };
                text.AddToClassList("target-button__name");
                b.Add(flag); b.Add(text);
                if (i == s.Points.Length) b.AddToClassList("target-button--town");
                row.Add(b);
                buttons.Add(b);
            }
            shownOwner = new int[s.Points.Length];
            for (int i = 0; i < shownOwner.Length; i++) shownOwner[i] = int.MinValue;
            shownTarget = -1;
        }

        /// <summary>Sends the human's waves at this target: a capture point id, or Points.Length for the enemy town.</summary>
        public void Choose(int target)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return;
            runner.Enqueue(new SetTarget { Player = runner.HumanPlayer, TargetId = target });
        }

        /// <summary>
        /// A capture point's name. On the one-lane map, by its distance from the viewer's own hall (Near, Centre,
        /// Far); otherwise by where it lies on the map as the camera faces it (west is left).
        /// </summary>
        public static string PointName(MatchState s, int point, int viewer)
        {
            if (s.Map.Layout == MapLayout.OneLane && viewer >= 0 && viewer < s.Map.TownHalls.Length)
            {
                var hall = s.Map.TownHalls[viewer];
                long mine = HallDistSq(hall, s.Points[point].Pos);
                int nearer = 0, farther = 0;
                for (int i = 0; i < s.Points.Length; i++)
                {
                    long d = HallDistSq(hall, s.Points[i].Pos);
                    if (d < mine) nearer++;
                    else if (d > mine) farther++;
                }
                if (nearer == 0) return "Near point";
                if (farther == 0) return "Far point";
                return "Centre point";
            }
            int x = s.Points[point].Pos.X, west = 0, east = 0;
            for (int i = 0; i < s.Points.Length; i++)
            {
                if (s.Points[i].Pos.X < x) west++;
                else if (s.Points[i].Pos.X > x) east++;
            }
            if (west == 0) return "West point";
            if (east == 0) return "East point";
            return "Centre point";
        }

        static long HallDistSq(TilePos hall, TilePos p)
        {
            long dx = p.X - hall.X, dy = p.Y - hall.Y;
            return dx * dx + dy * dy;
        }

        void LateUpdate()
        {
            if (root == null) Bind();
            if (root == null) return;
            var s = runner.Match.State;
            for (int i = 0; i < shownOwner.Length && i < s.Points.Length; i++)
            {
                int owner = s.Points[i].Owner;
                if (owner == shownOwner[i]) continue;
                buttons[i].EnableInClassList("owner-you", owner == runner.HumanPlayer);
                buttons[i].EnableInClassList("owner-enemy", owner >= 0 && owner != runner.HumanPlayer);
                buttons[i].EnableInClassList("owner-none", owner < 0);
                shownOwner[i] = owner;
            }
            int target = s.Players[runner.HumanPlayer].TargetId;
            if (target == shownTarget) return;
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("current", i == target);
            shownTarget = target;
        }
    }
}
