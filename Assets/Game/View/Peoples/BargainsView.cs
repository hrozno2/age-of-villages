using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Hag Covens, in the world: black water lying on the ground (everybody's, a dark pool with a lantern-green rim),
    /// and the tile pick for it with the rules' own answer. Nothing is built or drawn in a match without the race; one
    /// quad batch, no allocation per frame.
    /// </summary>
    public sealed class BargainsView : MonoBehaviour
    {
        public static BargainsView Instance { get; private set; }

        /// <summary>Tests: the real pointer and keys are left alone, so a pick stays where <see cref="Ask"/> put it.</summary>
        public static bool IgnorePointer;

        public bool Picking { get; private set; }
        public bool HasSpot { get; private set; }
        public TilePos Tile { get; private set; }
        public string Reason { get; private set; } = "";
        public string Note { get; private set; } = "";
        public int Version { get; private set; }
        public Vector2 Pointer { get; private set; }
        public int PoolsShown { get; private set; }

        MatchRunner runner;
        PlacementController placement;
        Camera cam;
        QuadBatch batch;
        int askedTick;
        bool leftWasDown, rightWasDown, asked;

        static readonly Color32 Good = new Color32(110, 220, 120, 110), Bad = new Color32(230, 80, 60, 120);
        static readonly Color32 Bog = new Color32(12, 22, 18, 205), Rim = new Color32(140, 230, 160, 120), Sheen = new Color32(150, 240, 175, 60);

        public static BargainsView Ensure(MatchRunner runner)
        {
            if (Instance == null) Instance = new GameObject("Bargains view").AddComponent<BargainsView>();
            Instance.runner = runner;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Begin()
        {
            if (placement != null && placement.Active) placement.Cancel();
            Picking = true; asked = false; HasSpot = false; Reason = ""; Note = "";
            leftWasDown = rightWasDown = true; // the click that chose the button is not the pick
            Version++;
        }

        public void Cancel()
        {
            if (!Picking) return;
            Picking = false; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        void Update()
        {
            if (!Picking || IgnorePointer) return;
            var m = runner != null ? runner.Match : null;
            if (m == null || !Bargains.Plays(m.State, runner.HumanPlayer)) { Cancel(); return; }
            if (placement == null) placement = FindAnyObjectByType<PlacementController>();
            if (cam == null) cam = Camera.main;
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null || cam == null) return;
            if (m.State.Winner != Winner.None || (placement != null && (placement.Active || placement.InputBlocked))) { Cancel(); return; }
            Pointer = mouse.position.ReadValue();
            bool leftDown = mouse.leftButton.isPressed, rightDown = mouse.rightButton.isPressed;
            bool leftPressed = leftDown && !leftWasDown, rightPressed = rightDown && !rightWasDown;
            leftWasDown = leftDown; rightWasDown = rightDown;
            if (rightPressed || (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)) { PlacementController.AimDroppedFrame = Time.frameCount; Cancel(); return; }
            bool spot = false;
            var tile = Tile;
            if (placement == null || !placement.IsOverUi(Pointer))
            {
                var ray = cam.ScreenPointToRay(Pointer);
                if (Mathf.Abs(ray.direction.y) > 1e-5f)
                {
                    float t = -ray.origin.y / ray.direction.y;
                    if (t > 0f) { var p = ray.GetPoint(t); tile = new TilePos(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z)); spot = true; }
                }
            }
            if (spot != HasSpot) { HasSpot = spot; Version++; }
            if (!spot) return;
            var s = m.State;
            if (!asked || tile.X != Tile.X || tile.Y != Tile.Y || s.Tick >= askedTick + 10 || s.Tick < askedTick) Ask(m, tile);
            if (leftPressed && Reason.Length == 0) Send();
        }

        /// <summary>Asks the rules about the tile (tests call it without a pointer).</summary>
        public void Ask(Match m, TilePos tile)
        {
            Reason = BargainsText.Reason(m.Defs, Bargains.CheckWater(m.State, m.Defs, runner.HumanPlayer, tile));
            if (Note.Length == 0) Note = BargainsText.WaterNote(m.Defs);
            asked = true; askedTick = m.State.Tick; Tile = tile; HasSpot = true;
            Version++;
        }

        /// <summary>Gives the order for the tile last asked about.</summary>
        public void Send()
        {
            runner.Enqueue(new BlackWater { Player = runner.HumanPlayer, At = Tile });
            Cancel();
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Bargains.Any(m.State))
            {
                if (batch != null && PoolsShown >= 0) { batch.Begin(); batch.End(); PoolsShown = -1; }
                return;
            }
            var pools = m.State.Bargains.Pools;
            if (pools.Count == 0 && !Picking && PoolsShown == 0) return;
            if (batch == null) batch = new QuadBatch("Bargains overlay", transform, ViewArt.Require().Overlay);
            batch.Begin();
            int r = m.Defs.bargains.blackWaterRadius;
            for (int i = 0; i < pools.Count; i++)
            {
                var c = new Vector3(pools[i].At.X + 0.5f, 0f, pools[i].At.Y + 0.5f);
                float wide = r + 0.6f;
                Blot(c, wide + 0.22f, Rim, 0.045f, i);
                Blot(c, wide, Bog, 0.06f, i);
                // Two slow rings of green light on the still water.
                for (int k = 0; k < 2; k++)
                {
                    float t = Mathf.Repeat(Time.time * 0.16f + k * 0.5f, 1f);
                    var col = Sheen; col.a = (byte)(Sheen.a * (1f - t));
                    Ring(c, wide * (0.15f + 0.8f * t), 0.1f, col, 0.075f, i);
                }
            }
            PoolsShown = pools.Count;
            if (Picking && HasSpot) Blot(new Vector3(Tile.X + 0.5f, 0f, Tile.Y + 0.5f), r + 0.6f, Reason.Length == 0 ? Good : Bad, 0.08f, 0);
            batch.End();
        }

        const int Sides = 20;

        // The shore's wobble, so a pool is no perfect circle.
        static Vector3 Shore(Vector3 c, float radius, int k, int seed, float lift)
        {
            float a = k * Mathf.PI * 2f / Sides;
            float w = radius * (1f + 0.05f * Mathf.Sin(a * 3f + seed) + 0.035f * Mathf.Sin(a * 5f + 1.7f));
            var p = new Vector3(c.x + Mathf.Cos(a) * w, 0f, c.z + Mathf.Sin(a) * w);
            p.y = WorldGround.Height(p.x, p.z) + lift;
            return p;
        }

        void Blot(Vector3 c, float radius, Color32 col, float lift, int seed)
        {
            c.y = WorldGround.Height(c.x, c.z) + lift;
            for (int k = 0; k < Sides; k += 2) batch.Quad(c, Shore(c, radius, k + 2, seed, lift), Shore(c, radius, k + 1, seed, lift), Shore(c, radius, k, seed, lift), col);
        }

        void Ring(Vector3 c, float radius, float width, Color32 col, float lift, int seed)
        {
            for (int k = 0; k < Sides; k++)
                batch.Quad(Shore(c, radius, k + 1, seed, lift), Shore(c, radius + width, k + 1, seed, lift), Shore(c, radius + width, k, seed, lift), Shore(c, radius, k, seed, lift), col);
        }
    }
}
