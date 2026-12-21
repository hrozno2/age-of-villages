using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The setting "Ground markings": When needed (default) shows the marks painted on the ground (the build zone, the
    /// claim circles, tower reach, the way to the target) only while the player has a use for them; Always shows them
    /// all the time. Kept in PlayerPrefs. Warnings of danger do not ask: they always show.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GroundMarks
    {
        public const string Key = "video.groundMarks";
        public const string Title = "Ground markings";
        static int always = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { always = -1; }

        public static bool Always
        {
            get
            {
                if (always < 0) always = PlayerPrefs.GetInt(Key, 0) != 0 ? 1 : 0;
                return always == 1;
            }
        }

        public static void SetAlways(bool on)
        {
            always = on ? 1 : 0;
            PlayerPrefs.SetInt(Key, always);
        }
    }

    /// <summary>
    /// Which marks on the ground the player needs now, asked once a frame and faded, so the views that draw them agree:
    /// the build zone while a building is placed, while the pointer is on the build bar or the player's town hall, and
    /// in a lesson's building step; the way to the target while the pointer is on the board or on the
    /// target buttons, and for a few seconds after the board opens (it may then stay open all match) or another target is picked; else it is worn chalk on the road, a touch
    /// clearer as a wave sets out. Also what the pointer
    /// is on. Reads only; nothing allocates. Added to the match runner by <see cref="OverlayView"/>.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public sealed class MarkNeeds : MonoBehaviour
    {
        /// <summary>How long the way to the target stays after a target is picked, and its chalk is clearer after a wave sets out, in seconds.</summary>
        public const float WayShownFor = 5f;
        const float FadeIn = 6f, FadeOut = 3f;

        MatchRunner runner;
        PlacementController placement;
        BoardPanel board;
        UnitMarks picked;
        VisualElement hudRoot, buildBar, targetBar, boardPanel;
        bool boardWasOpen;
        float lookAgain, wayUntil = -1f, waveUntil = -1f;
        object match;
        int lastTarget, lastCountdown;

        /// <summary>How much of the build zone and of the way to the target shows, 0 to 1.</summary>
        public float Zone { get; private set; }
        public float Way { get; private set; }

        /// <summary>How strong the worn chalk of the way is while the way itself does not show.</summary>
        public float Chalk { get; private set; } = ChalkAtRest;
        public const float ChalkAtRest = 0.12f, ChalkOfWave = 0.2f;

        /// <summary>The building, the resource point (index, or -1) and the ground under the pointer.</summary>
        public int HoveredBuilding { get; private set; }
        public int HoveredPoint { get; private set; } = -1;
        public bool OnGround { get; private set; }
        public Vector3 Ground { get; private set; }

        /// <summary>The figure under the pointer (0: none), told by <see cref="UnitViews"/>.</summary>
        public int HoveredUnit;

        /// <summary>The building being placed, or -1, and the one selected, or 0.</summary>
        public int Placing { get { return placement != null ? placement.Def : -1; } }
        public int Selected { get { return placement != null ? placement.SelectedBuildingId : 0; } }

        /// <summary>The enemy the hero the player picked is fighting (0: none).</summary>
        public int HeroTarget { get { return picked != null ? picked.MarkedTarget : 0; } }

        /// <summary>The runner's one, made when it is missing.</summary>
        public static MarkNeeds On(GameObject go)
        {
            var n = go.GetComponent<MarkNeeds>();
            return n != null ? n : go.AddComponent<MarkNeeds>();
        }

        /// <summary>One step of a mark's fade towards shown or hidden: quick in, softer out, also while the match is paused.</summary>
        public static float Fade(float now, bool shown)
        {
            return Mathf.MoveTowards(now, shown ? 1f : 0f, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * (shown ? FadeIn : FadeOut));
        }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            placement = GetComponent<PlacementController>();
        }

        void Update()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            var s = m.State;
            int me = runner.HumanPlayer;
            if (me < 0 || me >= s.Players.Length) return;
            Look();
            Point(m);

            var p = s.Players[me];
            if (!ReferenceEquals(match, m)) { match = m; lastTarget = p.TargetId; lastCountdown = p.WaveCountdown; wayUntil = waveUntil = -1f; Zone = Way = 0f; }
            if (p.TargetId != lastTarget) wayUntil = Time.unscaledTime + WayShownFor;
            if (p.WaveCountdown > lastCountdown) waveUntil = Time.unscaledTime + WayShownFor;
            lastTarget = p.TargetId;
            lastCountdown = p.WaveCountdown;
            bool boardOpen = board != null && board.Open;
            if (boardOpen && !boardWasOpen) wayUntil = Time.unscaledTime + WayShownFor;
            boardWasOpen = boardOpen;

            // A lesson's step that shows where to build ("ghost ..."), and one that waits for soldiers to march.
            var step = TrainingSystem.StepOf(s, m.Defs);
            bool building = step != null && step.world != null && step.world.Contains("ghost "), marching = step != null && step.until != null && step.until.Contains("marched");
            Zone = Fade(Zone, GroundMarks.Always || Placing >= 0 || Over(buildBar) || building || OwnHall(m, me, HoveredBuilding));
            Way = Fade(Way, GroundMarks.Always || (boardOpen && Over(boardPanel)) || Over(targetBar) || marching || Time.unscaledTime < wayUntil);
            Chalk = Mathf.MoveTowards(Chalk, Time.unscaledTime < waveUntil ? ChalkOfWave : ChalkAtRest, Time.unscaledDeltaTime * 0.2f);
        }

        // The HUD's parts come and go with their screens: looked up once a second, not every frame.
        void Look()
        {
            if (Time.unscaledTime < lookAgain) return;
            lookAgain = Time.unscaledTime + 1f;
            if (placement == null) placement = GetComponent<PlacementController>();
            if (picked == null) picked = GetComponent<UnitMarks>();
            if (board == null) board = FindAnyObjectByType<BoardPanel>();
            hudRoot = placement != null && placement.Ui != null ? placement.Ui.rootVisualElement : null;
            buildBar = hudRoot != null ? hudRoot.Q("build-bar") : null;
            targetBar = hudRoot != null ? hudRoot.Q("target-bar") : null;
            boardPanel = hudRoot != null ? hudRoot.Q("board-panel") : null;
        }

        void Point(Match m)
        {
            HoveredBuilding = 0;
            HoveredPoint = -1;
            OnGround = false;
            if (placement == null || Mouse.current == null || placement.PointerOverUi) return;
            if (!placement.PointerGround(out var at)) return;
            OnGround = true;
            Ground = at;
            if (placement.Active) return;
            HoveredBuilding = placement.BuildingUnderPointer();
            HoveredPoint = HandGather.PointAt(m.State, m.Defs, new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z)));
        }

        bool Over(VisualElement e)
        {
            if (e == null || e.panel == null || Mouse.current == null || !placement.PointerOverUi) return false;
            for (var up = e; up != null; up = up.hierarchy.parent) if (up.resolvedStyle.display == DisplayStyle.None) return false;
            var at = placement.Pointer;
            return e.worldBound.Contains(RuntimePanelUtils.ScreenToPanel(e.panel, new Vector2(at.x, Screen.height - at.y)));
        }

        static bool OwnHall(Match m, int me, int id)
        {
            if (id == 0) return false;
            var list = m.State.Buildings;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == id) return list[i].Owner == me && m.Defs.buildings[list[i].Def].id == Placement.TownHallId;
            return false;
        }
    }
}
