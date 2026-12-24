using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Peoples round, Elves and Glacians, in the world: the forest a grove town regrew (trees the baked map does not
    /// have), a support building rolling to its new site, the lines joining the viewer's Gallery Mouths, the sites its
    /// heroes surveyed, craters, and the tile pick for Regrow, Strike camp, Dig mouth and Sinkhole with its answer
    /// (the rules' own check, asked again only when the pointer changes tile or a second passes). Nothing is built or
    /// drawn in a match without the two peoples. No allocation per frame: one quad batch, one tree mesh rebuilt only
    /// when forest is regrown.
    /// </summary>
    public sealed class GrovesGalleriesView : MonoBehaviour
    {
        public enum Pick { None, Regrow, Strike, Mouth, Sinkhole }

        public static GrovesGalleriesView Instance { get; private set; }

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

        /// <summary>Trees standing for regrown forest, and buildings shown on the road now (tests).</summary>
        public int TreeTiles { get; private set; }
        public int Rolling { get; private set; }
        public int LinksDrawn { get; private set; }

        MatchRunner runner;
        PlacementController placement;
        BuildingViews buildingViews;
        Camera cam;
        QuadBatch batch;
        MarkNeeds needs;
        MeshFilter trees;
        readonly MeshKit kit = new MeshKit();
        Match treesFor;
        int treesCount = -1, pickBuilding, askedTick = -1000;
        bool leftWasDown, rightWasDown, asked;
        readonly List<int> rolled = new List<int>();
        readonly List<Transform> rolledViews = new List<Transform>();

        static readonly Color32 Good = new Color32(110, 220, 120, 110), Bad = new Color32(230, 80, 60, 120);
        static readonly Color32 Link = new Color32(150, 215, 245, 150), Site = new Color32(150, 215, 245, 70);
        static readonly Color32 CraterDark = new Color32(30, 20, 14, 150), Reach = new Color32(240, 225, 190, 40);

        public static GrovesGalleriesView Ensure(MatchRunner runner)
        {
            if (Instance != null) { Instance.runner = runner; return Instance; }
            var go = new GameObject("Peoples view");
            Instance = go.AddComponent<GrovesGalleriesView>();
            Instance.runner = runner;
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Starts picking a tile. Strike camp names the building that will move.</summary>
        public void Begin(Pick mode, int buildingId = 0)
        {
            if (placement != null && placement.Active) placement.Cancel();
            Mode = mode; pickBuilding = buildingId; asked = false; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        public void Cancel()
        {
            if (Mode == Pick.None) return;
            Mode = Pick.None; HasSpot = false; Reason = ""; Note = "";
            Version++;
        }

        static bool Plays(Match m) { return m != null && (Groves.Any(m.State) || Galleries.Any(m.State)); }

        void Update()
        {
            var m = runner != null ? runner.Match : null;
            if (!Plays(m)) { if (Mode != Pick.None) Cancel(); return; }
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

            bool overUi = placement != null && placement.IsOverUi(Pointer);
            bool spot = false;
            var tile = Tile;
            if (!overUi)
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
            if (leftPressed && Reason.Length == 0) Send(m);
        }

        /// <summary>Asks the rules about the tile (tests call it without a pointer).</summary>
        public void Ask(Match m, TilePos tile)
        {
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            string reason = "", note = "";
            switch (Mode)
            {
                case Pick.Regrow: reason = GrovesGalleriesText.Reason(d, Groves.CheckRegrow(s, d, me, tile)); note = GrovesGalleriesText.RegrowNote(d); break;
                case Pick.Strike:
                    var origin = StrikeOrigin(m, tile);
                    var r = Groves.CheckStrike(s, d, me, pickBuilding, origin, out var site);
                    reason = GrovesGalleriesText.Reason(d, r, site);
                    if (r == StrikeResult.Ok) note = GrovesGalleriesText.StrikeNote(s, d, pickBuilding, origin);
                    break;
                case Pick.Mouth: reason = GrovesGalleriesText.Reason(s, d, me, Galleries.CheckMouth(s, d, me, tile), true); note = GrovesGalleriesText.MouthNote(s, d, me); break;
                case Pick.Sinkhole: reason = GrovesGalleriesText.Reason(s, d, me, Galleries.CheckSinkhole(s, d, me, tile), false); note = GrovesGalleriesText.SinkholeNote(d); break;
            }
            asked = true; askedTick = s.Tick; Tile = tile; HasSpot = true;
            if (reason != Reason || note != Note) { Reason = reason; Note = note; }
            Version++;
        }

        // The footprint's centre follows the pointer, as when placing a building.
        TilePos StrikeOrigin(Match m, TilePos tile)
        {
            var b = Find(m.State, pickBuilding);
            if (b == null) return tile;
            var def = m.Defs.buildings[b.Def];
            return new TilePos(tile.X - (def.width - 1) / 2, tile.Y - (def.height - 1) / 2);
        }

        /// <summary>Gives the order for the tile last asked about (tests call it without a click).</summary>
        public void Send(Match m)
        {
            int me = runner.HumanPlayer;
            switch (Mode)
            {
                case Pick.Regrow: runner.Enqueue(new Regrow { Player = me, At = Tile }); break;
                case Pick.Strike: runner.Enqueue(new StrikeCamp { Player = me, BuildingId = pickBuilding, Origin = StrikeOrigin(m, Tile) }); break;
                case Pick.Mouth: runner.Enqueue(new DigMouth { Player = me, At = Tile }); break;
                case Pick.Sinkhole: runner.Enqueue(new Sinkhole { Player = me, At = Tile }); break;
            }
            bool keep = Mode == Pick.Mouth && Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            if (!keep) Cancel(); else asked = false;
        }

        static Building Find(MatchState s, int id)
        {
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (!Plays(m))
            {
                if (batch != null) { batch.Begin(); batch.End(); }
                if (trees != null && treesCount != 0) { trees.sharedMesh = null; treesCount = 0; TreeTiles = 0; }
                treesFor = null;
                return;
            }
            var s = m.State; var d = m.Defs;
            if (batch == null) batch = new QuadBatch("Peoples overlay", transform, ViewArt.Require().Overlay);
            Trees(m);
            Roll(m);

            int me = runner.HumanPlayer;
            batch.Begin();
            // Craters: everybody's, dark on the ground.
            var craters = s.Galleries.Craters;
            int cr = d.galleries != null ? d.galleries.sinkholeRadius : 0;
            for (int i = 0; i < craters.Count; i++) if (FogOfWar.Remembers(craters[i].At)) Disc(craters[i].At, cr, CraterDark, 0.05f);
            int links = 0;
            if (Galleries.Plays(s, me))
            {
                // The viewer's mouths, joined one to the next; while a mouth is picked, the surveyed ground too.
                var mouths = Galleries.Mouths(s, d, me);
                if (needs == null) needs = MarkNeeds.On(runner.gameObject);
                var link = Link; // faint until the player builds or picks a tile
                link.a = (byte)(Link.a * Mathf.Lerp(0.4f, 1f, Mode != Pick.None ? 1f : needs.Zone));
                for (int i = 1; i < mouths.Count; i++)
                {
                    batch.GroundLine(Top(mouths[i - 1].Origin, 0.09f), Top(mouths[i].Origin, 0.09f), 0.12f, link);
                    links++;
                }
                if (Mode == Pick.Mouth)
                {
                    var surveys = s.Galleries.Surveys;
                    for (int i = 0; i < surveys.Count; i++)
                        if (surveys[i].Owner == me) Square(surveys[i].At, d.galleries.surveyRadius, Site, 0.04f);
                }
                if (Mode == Pick.Sinkhole)
                    for (int i = 0; i < mouths.Count; i++) Square(mouths[i].Origin, d.galleries.sinkholeReachTiles, Reach, 0.04f);
            }
            LinksDrawn = links;
            if (Mode != Pick.None && HasSpot)
            {
                var col = Reason.Length == 0 ? Good : Bad;
                switch (Mode)
                {
                    case Pick.Regrow: Square(Tile, d.groves.regrowRadius, col, 0.07f); break;
                    case Pick.Sinkhole: Disc(Tile, d.galleries.sinkholeRadius, col, 0.07f); break;
                    case Pick.Mouth:
                        Square(Tile, 0, col, 0.07f);
                        if (Reason.Length == 0)
                        {
                            var mouths = Galleries.Mouths(s, d, me);
                            if (mouths.Count > 0) batch.GroundLine(Top(mouths[mouths.Count - 1].Origin, 0.09f), Top(Tile, 0.09f), 0.12f, Link);
                        }
                        break;
                    case Pick.Strike:
                        var b = Find(s, pickBuilding);
                        if (b != null)
                        {
                            var def = d.buildings[b.Def];
                            var o = StrikeOrigin(m, Tile);
                            Rect(o.X, o.Y, def.width, def.height, col, 0.07f);
                            if (Reason.Length == 0)
                                batch.GroundLine(On(WorldSpace.FootprintCenter(b.Origin, def.width, def.height), 0.09f), On(WorldSpace.FootprintCenter(o, def.width, def.height), 0.09f), 0.1f, Good);
                        }
                        break;
                }
            }
            batch.End();
        }

        static Vector3 On(Vector3 p, float lift) { p.y = WorldGround.Height(p.x, p.z) + lift; return p; }
        static Vector3 Top(TilePos t, float lift) { return On(WorldSpace.TileCenter(t), lift); }

        void Rect(int x, int y, int w, int h, Color32 col, float lift)
        {
            batch.Quad(On(new Vector3(x, 0, y), lift), On(new Vector3(x, 0, y + h), lift), On(new Vector3(x + w, 0, y + h), lift), On(new Vector3(x + w, 0, y), lift), col);
        }

        void Square(TilePos c, int r, Color32 col, float lift) { Rect(c.X - r, c.Y - r, 2 * r + 1, 2 * r + 1, col, lift); }

        void Disc(TilePos c, int r, Color32 col, float lift)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                // One strip a row: the disc's leftmost and rightmost tile in it.
                int x0 = 1, x1 = -1;
                for (int dx = -r; dx <= r; dx++)
                    if (Galleries.InDisc(dx, dy, r)) { if (x0 > x1) x0 = dx; x1 = dx; }
                if (x0 <= x1) Rect(c.X + x0, c.Y + dy, x1 - x0 + 1, 1, col, lift);
            }
        }

        // The regrown forest as trees: one mesh, rebuilt when the count changes (or another match begins).
        void Trees(Match m)
        {
            var g = m.State.Groves;
            // Fog of war: a tree that came up out of sight shows once somebody has looked there.
            int wide = m.State.Map.Width, known = 0;
            for (int i = 0; i < g.Regrown.Count; i++) if (FogOfWar.Remembers(new TilePos(g.Regrown[i].Index % wide, g.Regrown[i].Index / wide))) known++;
            if (ReferenceEquals(treesFor, m) && treesCount == known) return;
            treesFor = m; treesCount = known; TreeTiles = treesCount;
            if (trees == null)
            {
                var go = new GameObject("Regrown forest");
                go.transform.SetParent(transform, false);
                trees = go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>().sharedMaterial = ViewArt.Require().ModelMaterial;
            }
            if (trees.sharedMesh != null) Destroy(trees.sharedMesh);
            trees.sharedMesh = null;
            if (treesCount == 0) return;
            kit.Clear();
            int w = m.State.Map.Width;
            for (int i = 0; i < g.Regrown.Count; i++)
            {
                int index = g.Regrown[i].Index, x = index % w, y = index / w;
                if (!FogOfWar.Remembers(new TilePos(x, y))) continue;
                for (int k = 0; k < 2; k++)
                {
                    float ox = 0.25f + 0.5f * Noise.Hash(index, k, 21), oz = 0.25f + 0.5f * Noise.Hash(index, k, 22);
                    var at = On(new Vector3(x + (k == 0 ? ox * 0.6f : 0.4f + ox * 0.6f), 0, y + oz), 0f);
                    PlaceholderModels.Pine(kit, at, Noise.Hash(index, k, 23) * 360f, 0.85f + 0.4f * Noise.Hash(index, k, 24), index * 7 + k);
                }
            }
            trees.sharedMesh = kit.ToMesh("Regrown forest");
            trees.GetComponent<MeshRenderer>().sharedMaterial = Flora.For(trees.sharedMesh, ViewArt.Require().ModelMaterial);
        }

        // A building that struck camp: its model rolls from the old site to the new one, then stands where the rules have it.
        void Roll(Match m)
        {
            var s = m.State; var d = m.Defs;
            var moves = s.Groves.Moves;
            if (moves.Count == 0 && rolled.Count == 0) { Rolling = 0; return; }
            if (buildingViews == null) buildingViews = runner.GetComponent<BuildingViews>();
            if (buildingViews == null) return;
            for (int i = 0; i < moves.Count; i++)
            {
                if (rolled.Contains(moves[i].BuildingId)) continue;
                var b = Find(s, moves[i].BuildingId);
                var view = b != null ? buildingViews.transform.Find(d.buildings[b.Def].id + " #" + b.Id) : null;
                if (view == null) continue;
                rolled.Add(b.Id); rolledViews.Add(view);
            }
            for (int i = rolled.Count - 1; i >= 0; i--)
            {
                var b = Find(s, rolled[i]);
                var view = rolledViews[i];
                var move = Groves.MoveOf(s, rolled[i]);
                if (b == null || view == null) { rolled.RemoveAt(i); rolledViews.RemoveAt(i); continue; }
                var def = d.buildings[b.Def];
                var to = WorldSpace.FootprintCenter(b.Origin, def.width, def.height);
                if (!FogOfWar.SeesBuilding(b, def)) continue; // fog of war: it stands where it was last seen
                if (move == null) { view.localPosition = to; rolled.RemoveAt(i); rolledViews.RemoveAt(i); continue; }
                var from = WorldSpace.FootprintCenter(move.From, def.width, def.height);
                float k = move.Total > 0 ? 1f - Mathf.Clamp01((move.TicksLeft - runner.TickAlpha) / move.Total) : 1f;
                view.localPosition = Vector3.Lerp(from, to, k);
            }
            Rolling = rolled.Count;
        }
    }
}
