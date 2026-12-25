using System.Globalization;
using System.Text;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The testing map's debug log (owner, 25 Dec): adds to the match's own log file, which already has every order, event and
    /// error, what else is needed to see afterwards what happened: every click and key and what it hit, every building spot
    /// that was refused and why, every message, every second the frame rate and the camera, and every ten seconds the whole town.
    /// The file stays on this computer (<see cref="MatchLogFile.Folder"/>).
    /// </summary>
    public sealed class TestLog : MonoBehaviour
    {
        MatchRunner runner;
        PlacementController placement;
        RtsCamera cam;
        VisualElement root;
        int frames, seconds, selected;
        float since, worst, refused;

        public void Watch(VisualElement hudRoot, MatchRunner matchRunner)
        {
            Unhook();
            root = hudRoot; runner = matchRunner;
            placement = GetComponent<PlacementController>();
            cam = FindAnyObjectByType<RtsCamera>();
            root.RegisterCallback<PointerDownEvent>(OnPointer, TrickleDown.TrickleDown);
            runner.Notice += OnNotice;
            refused = placement != null ? placement.RefusedAt : 0f;
            since = Time.unscaledTime;
            Note("test", TestMatch.Race + ", " + TestMatch.Faction + ", " + TestMatch.Map + (TestMatch.Helpers ? ", helpers" : ", skirmish rules") + ", screen " + Screen.width + "x" + Screen.height + ", graphics " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", version " + Application.version);
        }

        void OnDestroy() { Unhook(); }

        void Unhook()
        {
            if (root != null) root.UnregisterCallback<PointerDownEvent>(OnPointer, TrickleDown.TrickleDown);
            if (runner != null) runner.Notice -= OnNotice;
        }

        void Note(string kind, string text) { if (runner != null && runner.Log != null && runner.Match != null) runner.Log.Note(kind, "text", text); }

        void OnNotice(string text) { Note("message", text); }

        // A click on the interface: the element, the named ones it is in, and its words.
        void OnPointer(PointerDownEvent e)
        {
            var hit = e.target as VisualElement;
            if (hit == null) return;
            var path = new StringBuilder();
            for (var v = hit; v != null && v != root; v = v.parent) if (!string.IsNullOrEmpty(v.name)) path.Append(path.Length > 0 ? " < " : "").Append(v.name);
            var words = hit as TextElement ?? hit.Q<TextElement>();
            Note("click_ui", (e.button == 1 ? "right " : "") + path + (words != null ? " \"" + words.text + "\"" : "") + (hit.enabledInHierarchy ? "" : " (off)"));
        }

        void Update()
        {
            if (runner == null || runner.Match == null) return;
            frames++;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            Keys();
            Mouse();
            if (placement != null)
            {
                if (placement.RefusedAt != refused)
                {
                    refused = placement.RefusedAt;
                    Note("refused", placement.Result + " at " + placement.Origin.X + "," + placement.Origin.Y);
                }
                if (placement.SelectedBuildingId != selected)
                {
                    selected = placement.SelectedBuildingId;
                    var b = runner.Match.State.Buildings.Find(x => x.Id == selected);
                    Note("selected", b == null ? "nothing" : Name(b));
                }
            }
            if (Time.unscaledTime < since + 1f) return;
            Second();
            if (seconds++ % 10 == 0) Town();
            frames = 0; worst = 0f; since = Time.unscaledTime;
        }

        void Keys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame) return;
            if (root.panel != null && root.panel.focusController.focusedElement is TextElement) return; // typing into a field
            foreach (var k in keyboard.allKeys) if (k != null && k.wasPressedThisFrame) Note("key", k.name);
        }

        void Mouse()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || placement == null || placement.PointerOverUi) return;
            bool left = mouse.leftButton.wasPressedThisFrame;
            if (!left && !mouse.rightButton.wasPressedThisFrame) return;
            var eye = Camera.main;
            if (eye == null) return;
            var ray = eye.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float far)) return;
            var at = ray.GetPoint(far);
            var t = new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
            var s = runner.Match.State;
            var b = s.Map.InBounds(t.X, t.Y) ? s.Buildings.Find(x => x.Id == s.Occupancy.BuildingAt(t)) : null;
            Note("click_world", (left ? "" : "right ") + t.X + "," + t.Y + (b != null ? " " + Name(b) : ""));
        }

        string Name(Building b) { return runner.Match.Defs.buildings[b.Def].id + "#" + b.Id + "@" + b.Origin.X + "," + b.Origin.Y; }

        void Second()
        {
            var s = runner.Match.State;
            var c = CultureInfo.InvariantCulture;
            int mine = 0, theirs = 0;
            foreach (var u in s.Units) if (u.Hp > 0) { if (u.Owner == runner.HumanPlayer) mine++; else theirs++; }
            Note("second", "fps " + (frames / (Time.unscaledTime - since)).ToString("0", c) + ", worst " + (worst * 1000f).ToString("0.0", c) + " ms, camera "
                + (cam != null ? cam.Focus.x.ToString("0", c) + "," + cam.Focus.z.ToString("0", c) + " height " + cam.Height.ToString("0", c) : "-")
                + ", units " + mine + " and " + theirs + (runner.Paused ? ", paused" : ""));
        }

        void Town()
        {
            var sb = new StringBuilder();
            foreach (var b in runner.Match.State.Buildings)
                if (b.Owner == runner.HumanPlayer) sb.Append(sb.Length > 0 ? "; " : "").Append(Name(b)).Append(b.Complete ? "" : " building").Append(" hp ").Append(b.Hp);
            Note("town", sb.ToString());
        }
    }
}
