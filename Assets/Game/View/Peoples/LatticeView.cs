using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Ancient Elves, in the world: the ground inside every closed triangle tinted and gold lines between linked Spires
    /// (the rival's in its own colour, so the player sees which Spire to break), the shield round a fighter, the ring
    /// under a turned one, the Sweep's path and beam, the shimmer of an echo, and the tile pick for Raise Spire, Recall
    /// and the Sweep with the rules' own answer (asked again only when the pointer changes tile or a second passes).
    /// Nothing is made or drawn in a match without the race. The tinted ground is one mesh, made again only when a Spire
    /// rises or falls; the rest is one quad batch a frame, without allocating.
    /// </summary>
    public sealed class LatticeView : MonoBehaviour
    {
        public enum Pick { None, Spire, Recall, Sweep }

        public static LatticeView Instance { get; private set; }

        /// <summary>Tests: the real pointer and keys are left alone, so a pick stays where <see cref="Ask"/> put it.</summary>
        public static bool IgnorePointer;

        /// <summary>What the pointer is picking a tile for, the tile under it, and the rules' answer in words ("" when it can be done).</summary>
        public Pick Mode { get; private set; }
        public bool HasSpot { get; private set; }
        public TilePos Tile { get; private set; }
        public string Reason { get; private set; } = "";
        public string Note { get; private set; } = "";
        public int Version { get; private set; }
        public Vector2 Pointer { get; private set; }

        /// <summary>Tinted tiles and linked pairs in the ground mesh, and shields, turned fighters and beams drawn now (tests).</summary>
        public int TilesDrawn { get; private set; }
        public int LinksDrawn { get; private set; }
        public int ShieldsDrawn { get; private set; }
        public int TurnedDrawn { get; private set; }
        public int BeamsDrawn { get; private set; }

        MatchRunner runner;
        PlacementController placement;
        UnitViews units;
        Camera cam;
        QuadBatch ground, batch;
        Match groundFor;
        int groundVersion = -1, askedTick = -1000;
        bool leftWasDown, rightWasDown, asked;

        static readonly Color32 Good = new Color32(110, 220, 120, 120), Bad = new Color32(230, 80, 60, 130);
        static readonly Color32 Inside = new Color32(120, 150, 235, 44), Wire = new Color32(250, 208, 96, 210);
        static readonly Color32 TheirInside = new Color32(230, 90, 70, 30), TheirWire = new Color32(235, 110, 80, 170);
        static readonly Color32 NewWire = new Color32(255, 240, 190, 230), Shield = new Color32(150, 205, 255, 190), Turned = new Color32(255, 225, 120, 230);
        static readonly Color32 Path = new Color32(255, 225, 130, 70), Beam = new Color32(255, 246, 205, 235), BeamWall = new Color32(150, 200, 255, 95);
        static readonly Color32 Fallen = new Color32(150, 205, 255, 150), EchoRing = new Color32(150, 205, 255, 120);

        MarkNeeds needs;

        public static LatticeView Ensure(MatchRunner runner)
        {
            if (Instance != null) { Instance.runner = runner; return Instance; }
            var go = new GameObject("Lattice view");
            Instance = go.AddComponent<LatticeView>();
            Instance.runner = runner;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Begin(Pick mode)
        {
            if (placement != null && placement.Active) placement.Cancel();
            Mode = mode; asked = false; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        public void Cancel()
        {
            if (Mode == Pick.None) return;
            Mode = Pick.None; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        void Update()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Lattice.Plays(m.State, runner.HumanPlayer)) { if (Mode != Pick.None) Cancel(); return; }
            if (Mode == Pick.None || IgnorePointer) return;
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
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            string reason = "", note = "";
            switch (Mode)
            {
                case Pick.Spire:
                    reason = LatticeText.SpireReason(s, d, me, Lattice.CheckSpire(s, d, me, tile));
                    if (reason.Length == 0)
                    {
                        var list = Lattice.Spires(s, d, me);
                        int links = 0, closes = 0;
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (!Lattice.Linked(d.lattice, list[i].Origin, tile)) continue;
                            links++;
                            for (int k = i + 1; k < list.Count; k++) if (Lattice.Closes(d.lattice, list[i].Origin, list[k].Origin, tile)) closes++;
                        }
                        note = LatticeText.SpireNote(d, links, closes);
                    }
                    break;
                case Pick.Recall:
                    reason = LatticeText.RecallReason(d, Lattice.CheckRecall(s, d, me, tile));
                    if (reason.Length == 0) note = LatticeText.RecallNote(d, d.buildings[Lattice.FallenAt(s, d, me, tile).Def].name);
                    break;
                case Pick.Sweep:
                    reason = LatticeText.SweepReason(d, Lattice.CheckSweep(s, d, me, tile));
                    note = LatticeText.SweepNote(d);
                    break;
            }
            asked = true; askedTick = s.Tick; Tile = tile; HasSpot = true;
            Reason = reason; Note = note;
            Version++;
        }

        /// <summary>Gives the order for the tile last asked about (tests call it without a click).</summary>
        public void Send()
        {
            int me = runner.HumanPlayer;
            switch (Mode)
            {
                case Pick.Spire: runner.Enqueue(new RaiseSpire { Player = me, At = Tile }); break;
                case Pick.Recall: runner.Enqueue(new RecallTower { Player = me, At = Tile }); break;
                case Pick.Sweep: runner.Enqueue(new SweepLane { Player = me, At = Tile }); break;
            }
            bool keep = Mode == Pick.Spire && Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (!keep) Cancel(); else asked = false;
        }

        // ---------------- Drawing ----------------

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || !Lattice.Any(m.State))
            {
                if (groundFor == null) return;
                groundFor = null; TilesDrawn = LinksDrawn = 0;
                ground.Begin(); ground.End(); batch.Begin(); batch.End();
                return;
            }
            if (batch == null)
            {
                var art = ViewArt.Require();
                ground = new QuadBatch("Lattice ground", transform, art.Overlay);
                batch = new QuadBatch("Lattice overlay", transform, art.Overlay);
            }
            var s = m.State; var d = m.Defs;
            int version = Lattice.DrawVersion(s, d);
            if (!ReferenceEquals(groundFor, m) || version != groundVersion || FogOfWar.Slow != groundFog) { groundFog = FogOfWar.Slow; groundFor = m; groundVersion = version; Ground(s, d); }
            // Half as strong until the player builds or picks a tile.
            if (needs == null) needs = MarkNeeds.On(runner.gameObject);
            ground.Fade(Mathf.Lerp(0.5f, 1f, Mode != Pick.None ? 1f : needs.Zone));

            if (units == null) units = runner.GetComponent<UnitViews>();
            if (cam == null) cam = Camera.main;
            int me = runner.HumanPlayer;
            var g = s.Lattice;
            float now = ViewClock.Time;
            batch.Begin();
            ShieldsDrawn = TurnedDrawn = BeamsDrawn = 0;
            for (int i = 0; i < g.Shields.Count; i++)
                if (Where(g.Shields[i].UnitId, out var at)) { Diamond(at, 0.42f, 0.05f, Shield); ShieldsDrawn++; }
            for (int i = 0; i < g.Turned.Count; i++)
                if (Where(g.Turned[i].UnitId, out var at)) { Diamond(at, 0.5f + 0.06f * Mathf.Sin(now * 6f), 0.09f, Turned); TurnedDrawn++; }
            for (int i = 0; i < g.Echoes.Count; i++)
                for (int k = 0; k < s.Buildings.Count; k++)
                {
                    var b = s.Buildings[k];
                    if (b.Id != g.Echoes[i].Id) continue;
                    var bd = d.buildings[b.Def];
                    if (!FogOfWar.SeesBuilding(b, bd)) break;
                    float left = Mathf.Clamp01((g.Echoes[i].EndTick - s.Tick) / (float)d.lattice.recallTicks);
                    Diamond(WorldSpace.FootprintCenter(b.Origin, bd.width, bd.height), bd.width * (0.6f + 0.35f * left), 0.09f, EchoRing);
                }
            for (int i = 0; i < g.Beams.Count; i++) DrawBeam(s, d.lattice, g.Beams[i]);
            if (Mode != Pick.None) DrawPick(s, d, me);
            batch.End();
        }

        // The tint and the wires, for both towns.
        int groundFog; // fog of war: theirs shows where it is in sight

        void Ground(MatchState s, GameDefs d)
        {
            ground.Begin();
            TilesDrawn = LinksDrawn = 0;
            for (int p = 0; p < s.Players.Length; p++)
            {
                if (!Lattice.Plays(s, p)) continue;
                bool mine = HudArt.Friend(p, runner.HumanPlayer);
                if (Lattice.Triangles(s, d, p) > 0)
                    for (int y = 0; y < s.Map.Height; y++)
                        for (int x = 0; x < s.Map.Width; x++)
                        {
                            if (!mine && FogOfWar.On && !FogOfWar.Sees(new Vector3(x + 0.5f, 0f, y + 0.5f))) continue;
                            if (!Lattice.Covers(s, d, p, x, y)) continue;
                            ground.Quad(On(x, y, 0.03f), On(x, y + 1, 0.03f), On(x + 1, y + 1, 0.03f), On(x + 1, y, 0.03f), mine ? Inside : TheirInside);
                            TilesDrawn++;
                        }
                var list = Lattice.Spires(s, d, p);
                for (int i = 0; i < list.Count; i++)
                    for (int k = i + 1; k < list.Count; k++)
                    {
                        if (!Lattice.Linked(d.lattice, list[i].Origin, list[k].Origin)) continue;
                        if (FogOfWar.Hides(p, WorldSpace.TileCenter(list[i].Origin)) || FogOfWar.Hides(p, WorldSpace.TileCenter(list[k].Origin))) continue;
                        Line(ground, WorldSpace.TileCenter(list[i].Origin), WorldSpace.TileCenter(list[k].Origin), 0.09f, mine ? Wire : TheirWire);
                        LinksDrawn++;
                    }
            }
            ground.End();
        }

        void DrawPick(MatchState s, GameDefs d, int me)
        {
            var col = Reason.Length == 0 ? Good : Bad;
            switch (Mode)
            {
                case Pick.Spire:
                    if (!HasSpot) return;
                    Rect(Tile.X, Tile.Y, 1, 1, col);
                    if (Reason.Length > 0) return;
                    var list = Lattice.Spires(s, d, me);
                    for (int i = 0; i < list.Count; i++)
                        if (Lattice.Linked(d.lattice, list[i].Origin, Tile)) Line(batch, WorldSpace.TileCenter(Tile), WorldSpace.TileCenter(list[i].Origin), 0.12f, NewWire);
                    return;
                case Pick.Recall:
                    // Every fallen tower of the player's that has an echo; the one under the pointer in the answer's colour.
                    var over = HasSpot ? Lattice.FallenAt(s, d, me, Tile) : null;
                    for (int i = 0; i < s.Lattice.Fallen.Count; i++)
                    {
                        var f = s.Lattice.Fallen[i];
                        if (f.Owner != me || Lattice.EchoDef(d, f.Def) < 0) continue;
                        var bd = d.buildings[f.Def];
                        Rect(f.At.X, f.At.Y, bd.width, bd.height, ReferenceEquals(f, over) ? col : Fallen);
                    }
                    if (HasSpot && over == null) Rect(Tile.X, Tile.Y, 1, 1, Bad);
                    return;
                case Pick.Sweep:
                    if (!HasSpot) return;
                    Diamond(WorldSpace.TileCenter(Tile), d.lattice.sweepHalfWidth / 1000f, 0.12f, col);
                    return;
            }
        }

        // The path the beam will take, and the beam across it: a bright bar on the ground under a wall of pale light.
        void DrawBeam(MatchState s, LatticeRules r, SweepBeam b)
        {
            long half = (long)r.sweepLengthTiles * Geo.Tile / 2;
            float wide = r.sweepHalfWidth / 1000f;
            var last = Point(s, b, -half);
            for (int i = 1; i <= 8; i++) { var next = Point(s, b, -half + half * 2 * i / 8); Line(batch, last, next, wide * 0.5f, Path); last = next; }
            BeamsDrawn++;
            if (s.Tick < b.StartTick) return;
            float t = Mathf.Clamp01((s.Tick - b.StartTick + runner.TickAlpha) / r.sweepTicks);
            long run = -half + (long)(t * half * 2);
            var at = Point(s, b, run);
            var way = Point(s, b, run + 600) - Point(s, b, run - 600);
            way.y = 0f;
            if (way.sqrMagnitude < 1e-4f) way = Vector3.forward;
            var side = new Vector3(-way.z, 0f, way.x).normalized * wide;
            Vector3 p0 = On(at - side, 0.1f), p1 = On(at + side, 0.1f);
            batch.GroundLine(p0, p1, 0.3f, Beam);
            var up = Vector3.up * 2.4f;
            batch.Quad(p0, p0 + up, p1 + up, p1, BeamWall);
            batch.Quad(p1, p1 + up, p0 + up, p0, BeamWall);
        }

        static Vector3 Point(MatchState s, SweepBeam b, long run) { return WorldSpace.FromMilli(Lattice.BeamPoint(s, b, run)); }

        // Where the unit is drawn, if its figure is there.
        bool Where(int id, out Vector3 at)
        {
            at = default;
            if (units == null || !units.TryGet(id, out var v) || v == null || !v.isActiveAndEnabled) return false;
            at = v.transform.position;
            return true;
        }

        static Vector3 On(Vector3 p, float lift) { p.y = WorldGround.Height(p.x, p.z) + lift; return p; }
        static Vector3 On(int x, int y, float lift) { return new Vector3(x, WorldGround.Height(x, y) + lift, y); }

        // A line over the ground, cut into pieces about two tiles long so it follows the rises.
        static void Line(QuadBatch into, Vector3 a, Vector3 b, float width, Color32 col)
        {
            a.y = b.y = 0f;
            int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude * 0.5f));
            for (int i = 0; i < n; i++) into.GroundLine(On(Vector3.Lerp(a, b, i / (float)n), 0.08f), On(Vector3.Lerp(a, b, (i + 1f) / n), 0.08f), width, col);
        }

        void Diamond(Vector3 c, float r, float width, Color32 col)
        {
            var e = On(c + Vector3.right * r, 0.07f); var n = On(c + Vector3.forward * r, 0.07f);
            var w = On(c + Vector3.left * r, 0.07f); var s = On(c + Vector3.back * r, 0.07f);
            batch.GroundLine(e, n, width, col); batch.GroundLine(n, w, width, col);
            batch.GroundLine(w, s, width, col); batch.GroundLine(s, e, width, col);
        }

        void Rect(int x, int y, int w, int h, Color32 col)
        {
            batch.Quad(On(x, y, 0.07f), On(x, y + h, 0.07f), On(x + w, y + h, 0.07f), On(x + w, y, 0.07f), col);
        }
    }
}
