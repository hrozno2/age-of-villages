using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The target bar in the HUD's top row: Defend (hotkey H: hold round the town hall), then one button per capture
    /// point, coloured by who owns it, and one for the enemy town (Push, when the map has no points); the human's current target is highlighted. A click
    /// sends <see cref="SetTarget"/>; the map marks the target (<see cref="OverlayView"/>). It also runs the
    /// <see cref="TownAlert"/>, and the Defend button pulses while that is up.
    /// </summary>
    [DefaultExecutionOrder(105)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class TargetBar : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        UIDocument document;
        VisualElement root;
        HudController hud;
        readonly List<Button> buttons = new List<Button>();
        readonly List<int> buttonTargets = new List<int>();
        int[] shownOwner = new int[0];
        int shownTarget = -1;
        TownAlert alert;

        /// <summary>The bar's buttons: Defend, the capture points in id order, then the enemy town.</summary>
        public IReadOnlyList<Button> Buttons { get { return buttons; } }

        /// <summary>The target each of <see cref="Buttons"/> sends the waves to.</summary>
        public IReadOnlyList<int> ButtonTargets { get { return buttonTargets; } }

        /// <summary>The town-under-attack alert.</summary>
        public TownAlert Alert { get { return alert; } }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
            hud = GetComponent<HudController>();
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
            buttonTargets.Clear();
            AddButton(row, Targets.Home(s), "Defend", "target-button--defend", "H");
            for (int i = 0; i < s.Points.Length; i++) AddButton(row, i, PointName(s, i, runner.HumanPlayer), null, null);
            // With no capture points (the one-lane map) the bar is just Defend and Push.
            AddButton(row, Targets.EnemyTown(s), s.Points.Length == 0 ? "Push" : "Enemy town", "target-button--town", null);
            shownOwner = new int[s.Points.Length];
            for (int i = 0; i < shownOwner.Length; i++) shownOwner[i] = int.MinValue;
            shownTarget = -1;
            alert = new TownAlert(doc.Q<Label>("town-alert"));
        }

        void AddButton(VisualElement row, int target, string name, string modifier, string hotkey)
        {
            var b = new Button(() => Choose(target)) { focusable = false, name = "target-" + target };
            b.ClearClassList();
            b.AddToClassList("target-button");
            if (modifier != null) b.AddToClassList(modifier);
            var flag = new VisualElement { pickingMode = PickingMode.Ignore };
            flag.AddToClassList("target-button__flag");
            var text = new Label(name) { pickingMode = PickingMode.Ignore };
            text.AddToClassList("target-button__name");
            b.Add(flag); b.Add(text);
            if (hotkey != null)
            {
                var key = new Label(hotkey) { pickingMode = PickingMode.Ignore };
                key.AddToClassList("target-button__key");
                b.Add(key);
            }
            row.Add(b);
            buttons.Add(b);
            buttonTargets.Add(target);
        }

        /// <summary>Sends the human's waves at this target (see <see cref="Targets"/>).</summary>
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
            ReadHotkey(s);
            for (int i = 0; i < shownOwner.Length && i < s.Points.Length; i++)
            {
                int owner = s.Points[i].Owner;
                if (owner == shownOwner[i]) continue;
                var b = ButtonFor(i);
                b.EnableInClassList("owner-you", owner == runner.HumanPlayer);
                b.EnableInClassList("owner-enemy", owner >= 0 && owner != runner.HumanPlayer);
                b.EnableInClassList("owner-none", owner < 0);
                shownOwner[i] = owner;
            }

            alert.Update(runner.Match, runner.HumanPlayer, hud != null ? hud.Minimap : null);
            var defend = ButtonFor(Targets.Home(s));
            defend.EnableInClassList("alert", alert.Active);
            defend.EnableInClassList("alert-on", alert.Active && Mathf.Repeat(ViewClock.Time, 0.8f) < 0.4f);

            int target = s.Players[runner.HumanPlayer].TargetId;
            if (target == shownTarget) return;
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("current", buttonTargets[i] == target);
            shownTarget = target;
        }

        Button ButtonFor(int target)
        {
            int i = buttonTargets.IndexOf(target);
            return i >= 0 ? buttons[i] : null;
        }

        // H: Defend town. Not while typing into a text field.
        void ReadHotkey(MatchState s)
        {
            var keyboard = Keyboard.current;
            if (Stream.On(s) || keyboard == null || !keyboard.hKey.wasPressedThisFrame) return;
            var focused = root.panel != null ? root.panel.focusController.focusedElement : null;
            if (focused is TextField) return;
            Choose(Targets.Home(s));
        }
    }
}
