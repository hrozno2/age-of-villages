using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Angled top-down RTS camera: WASD / arrow keys and screen-edge pan that eases in and out, scroll-wheel zoom
    /// between MinHeight and MaxHeight with easing, clamped to the map, starting over the human's town hall. F toggles
    /// watch mode, which follows the hero selected in the hero panel until the player pans. Input comes through Input
    /// System actions.
    /// </summary>
    public sealed class RtsCamera : MonoBehaviour
    {
        [Range(30f, 80f)] public float Pitch = 55f;
        public float MinHeight = 12f;
        public float MaxHeight = 45f;
        public float Height = 24f;
        [Tooltip("Ground units per second at a height of 24; scales with height.")]
        public float PanSpeed = 24f;
        public bool EdgePan = true;
        public float EdgePixels = 10f;
        /// <summary>Tests: the edges scroll although the window is not in front (in a batch run it never is).</summary>
        [System.NonSerialized] public bool EdgePanUnfocused;
        [Tooltip("The point on the ground the camera looks at.")]
        public Vector3 Focus = new Vector3(14f, 0f, 14f);

        [Tooltip("How quickly panning speeds up and slows down (higher is snappier).")]
        public float PanEase = 9f;
        [Tooltip("How quickly watch mode catches up with the hero it follows.")]
        public float FollowEase = 3.5f;

        /// <summary>True while the camera follows the selected hero (F toggles; panning ends it).</summary>
        public bool Watching { get; private set; }

        MatchRunner runner;
        HeroPanel heroPanel;
        PlacementController placement;
        InputAction pan, letters, zoom, point;
        Vector2 panVelocity;
        float targetHeight;
        Vector2 firstPointer;
        bool pointerSeen, pointerRead;
        Rect area = new Rect(0f, 0f, 96f, 96f);

        void Awake()
        {
            targetHeight = Height;
            EdgePan = GameSettings.EdgePan;
            pan =new InputAction("Pan", InputActionType.Value);
            // The arrows always. WASD when the settings say so, or without the Sheriff's Hand, whose powers are Q, W, E and R.
            letters = new InputAction("Pan by letters", InputActionType.Value);
            letters.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            pan.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow").With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            zoom = new InputAction("Zoom", InputActionType.PassThrough, "<Mouse>/scroll/y");
            point = new InputAction("Point", InputActionType.PassThrough, "<Pointer>/position");
        }

        void OnEnable()
        {
            pan.Enable(); letters.Enable(); zoom.Enable(); point.Enable();
            // The keys were off (a scene had the camera): a mouse at rest reports (0,0) until it moves, which is a corner.
            // Without this the view ran off to that corner after every scene.
            pointerRead = pointerSeen = false;
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            if (runner != null) runner.MatchStarted += FocusOnHome;
        }

        void OnDisable()
        {
            pan.Disable(); letters.Disable(); zoom.Disable(); point.Disable();
            if (runner != null) runner.MatchStarted -= FocusOnHome;
            Cursor.lockState = CursorLockMode.None; // a film or a menu takes over: the pointer is free there
        }

        void OnDestroy()
        {
            pan.Dispose(); letters.Dispose(); zoom.Dispose(); point.Dispose();
        }

        void Start()
        {
            FocusOnHome();
            Apply();
        }

        /// <summary>The height of the home view (a new match, and where the opening scene hands the camera back).</summary>
        public const float HomeHeight = 24f;

        /// <summary>Centres the view just in front of the viewer's town hall, at the default height.</summary>
        public void FocusOnHome()
        {
            if (!HomeFocus(out var focus)) return;
            var map = runner.Match.State.Map;
            area = new Rect(0f, 0f, map.Width, map.Height);
            LookAt(focus, HomeHeight);
        }

        /// <summary>The ground point of the home view: just in front of the viewer's own town hall (the side
        /// <see cref="MatchRunner.HumanPlayer"/> says now, on the map the match has now). False without a match.</summary>
        public bool HomeFocus(out Vector3 focus)
        {
            focus = Focus;
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            if (runner == null || runner.Match == null) return false;
            var map = runner.Match.State.Map;
            int side = Mathf.Clamp(runner.HumanPlayer, 0, map.TownHalls.Length - 1);
            var hall = map.TownHalls[side];
            var center = new Vector3(hall.X + 1.5f, 0f, hall.Y + 1.5f);
            var toMiddle = (new Vector3(map.Width * 0.5f, 0f, map.Height * 0.5f) - center).normalized;
            focus = center + toMiddle * 3f;
            focus.x = Mathf.Clamp(focus.x, 0f, map.Width);
            focus.z = Mathf.Clamp(focus.z, 0f, map.Height);
            return true;
        }

        /// <summary>Where the camera stands and looks for a focus and height (what <see cref="LookAt"/> would set).</summary>
        public void PoseFor(Vector3 focus, float height, out Vector3 position, out Quaternion rotation)
        {
            rotation = Quaternion.Euler(Pitch, 0f, 0f);
            float dist = Mathf.Clamp(height, MinHeight, MaxHeight) / Mathf.Sin(Pitch * Mathf.Deg2Rad);
            position = new Vector3(focus.x, 0f, focus.z) - rotation * Vector3.forward * dist;
        }

        public void LookAt(Vector3 ground, float height)
        {
            Focus = new Vector3(ground.x, 0f, ground.z);
            Height = targetHeight = Mathf.Clamp(height, MinHeight, MaxHeight);
            panVelocity = Vector2.zero;
            Apply();
        }

        /// <summary>Starts or stops following the hero selected in the hero panel.</summary>
        public void SetWatching(bool on) { Watching = on; }

        void LateUpdate()
        {
            GameWindow.Pointer(runner);
            // Capped: the frame after a scene load can be seconds long, and one such frame of panning (a key still
            // held from the menu, the pointer resting on a screen edge) threw the view tens of tiles from the town.
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            var move = pan.ReadValue<Vector2>();
            if (GameSettings.Wasd || !HandView.TakesLetters(runner)) move += letters.ReadValue<Vector2>();
            // Under an open window the pointer is on its way to a button: the view stays where it was.
            bool window = MatchScreen.AnyOpen || (runner != null && runner.MenuUp);
            if (EdgePan && !window && (Application.isFocused || EdgePanUnfocused))
            {
                // A pointer that never moved reports (0,0), a corner: only pan once a real pointer has been seen.
                var p = point.ReadValue<Vector2>();
                if (!pointerRead) { firstPointer = p; pointerRead = true; }
                else if (p != firstPointer) pointerSeen = true;
                if (pointerSeen && p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height)
                {
                    if (p.x < EdgePixels) move.x -= 1f; else if (p.x > Screen.width - EdgePixels) move.x += 1f;
                    if (p.y < EdgePixels) move.y -= 1f; else if (p.y > Screen.height - EdgePixels) move.y += 1f;
                }
            }
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (GameKeys.Follow.Pressed) Watching = !Watching;
            if (move.sqrMagnitude > 0.01f) Watching = false;
            float speed = PanSpeed * (Height / 24f);
            // Eased: the view gathers speed and glides to a stop instead of starting and stopping dead.
            panVelocity = Vector2.Lerp(panVelocity, move * speed, 1f - Mathf.Exp(-dt * PanEase));
            if (move.sqrMagnitude < 0.01f && panVelocity.sqrMagnitude < 0.0004f) panVelocity = Vector2.zero;
            Focus += new Vector3(panVelocity.x, 0f, panVelocity.y) * dt;
            if (Watching && TryWatched(out var hero))
                Focus = Vector3.Lerp(Focus, hero, 1f - Mathf.Exp(-dt * FollowEase));

            float scroll = zoom.ReadValue<float>();
            if (placement == null) placement = FindAnyObjectByType<PlacementController>();
            if (Mathf.Abs(scroll) > 0.01f && (placement == null || !placement.PointerOverUi)) targetHeight *= scroll > 0f ? 0.88f : 1.14f;
            targetHeight = Mathf.Clamp(targetHeight, MinHeight, MaxHeight);
            Height = Mathf.Lerp(Height, targetHeight, 1f - Mathf.Exp(-dt * 10f));
            Apply();
        }

        // The selected hero's position, while it lives.
        bool TryWatched(out Vector3 at)
        {
            at = Focus;
            if (runner == null || runner.Match == null) return false;
            if (heroPanel == null) heroPanel = FindAnyObjectByType<HeroPanel>();
            var s = runner.Match.State;
            int slot = heroPanel != null ? heroPanel.Slot : 0;
            var hero = AgeOfVillages.Sim.HeroSystem.HeroUnit(s, AgeOfVillages.Sim.Teams.At(s, runner.HumanPlayer, slot));
            if (hero == null) return false;
            at = WorldSpace.FromMilli(hero.Pos);
            return true;
        }

        void Apply()
        {
            Focus.x = Mathf.Clamp(Focus.x, area.xMin, area.xMax);
            Focus.z = Mathf.Clamp(Focus.z, area.yMin, area.yMax);
            var rot = Quaternion.Euler(Pitch, 0f, 0f);
            float dist = Height / Mathf.Sin(Pitch * Mathf.Deg2Rad);
            transform.SetPositionAndRotation(Focus - rot * Vector3.forward * dist, rot);
        }
    }
}
