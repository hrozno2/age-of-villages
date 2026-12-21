using System.Collections.Generic;
using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Draws what people left standing about: the towns' clutter and trodden ground (<see cref="ClutterPlan"/>), planned
    /// again when a building appears, is finished or goes (on another thread: with five towns a plan takes some 30 ms), and the finds in the wild (<see cref="WildFinds"/>), once per
    /// map. Merged into one mesh to a square of the map, with the models' shared material; only squares whose contents
    /// changed are built again, one a frame. The models come from
    /// <see cref="ClutterLibrary"/>. Nothing here has a collider or reaches the match. Medium graphics draws
    /// fewer pieces, Low few and without shadows. Added by <see cref="BuildingViews"/>.
    /// </summary>
    public sealed class TownClutter : MonoBehaviour
    {
        const int Chunk = 8;

        sealed class Square
        {
            public readonly List<ClutterPiece> Pieces = new List<ClutterPiece>();
            public int Drawn;
            public MeshFilter Big, Small;
        }

        MatchRunner runner;
        BuildingViews views;
        MapView mapView;
        DesertScape scape;
        Match match;
        Vector2[] roads;
        MapLook look;
        DesertZones zones;
        ClutterPlan plan;
        TownPaths paths;
        Material worn;
        Square[] squares;
        int across, stamp, tick = -1, next;
        Task work;     // the plan being made, or null
        bool replan;   // the town has changed since the last plan was begun
        bool wildDue;
        GraphicsQuality.Level level;
        readonly List<ClutterSite> sites = new List<ClutterSite>();
        readonly List<TilePos> gates = new List<TilePos>();
        readonly List<ClutterPiece> wild = new List<ClutterPiece>();
        readonly List<Vector4> wildTrails = new List<Vector4>();
        readonly MeshKit big = new MeshKit(), small = new MeshKit();

        /// <summary>The plan in force (null before the first), the wild finds, and the meshes' size, for tests.</summary>
        public ClutterPlan Plan { get { Finish(); return plan; } }
        public List<ClutterPiece> Wild { get { return wild; } }
        public List<ClutterSite> Sites { get { Finish(); return sites; } }
        public int Vertices
        {
            get
            {
                int n = 0;
                if (squares != null) foreach (var q in squares) if (q != null && q.Big != null) n += q.Big.sharedMesh.vertexCount + q.Small.sharedMesh.vertexCount;
                return n;
            }
        }
        /// <summary>Whether this building keeps its fire in: the working ones always, of the rest about one in five, so
        /// three or four chimneys smoke in view and not every roof.</summary>
        public static bool Hearth(Building b, BuildingDef def)
        {
            return def.id == "smithy" || def.id == "generator" || Noise.Hash(b.Origin.X, b.Origin.Y, 8930) < 0.2f;
        }

        /// <summary>Sparks off the anvil: a few blows, a pause; each blow throws a handful that arc, fall and go out.
        /// Worked out from the clock, so nothing is kept or allocated.</summary>
        internal static int ForgeSparks(QuadBatch glow, Vector3 from, float time, int id, int count, Vector3 right, Vector3 up)
        {
            float beat = time * 1.5f + id * 0.37f;
            int blow = Mathf.FloorToInt(beat), drawn = 0;
            if (blow % 9 > 5) return 0;
            float t = (beat - blow) / 1.5f;
            for (int i = 0; i < count; i++)
            {
                float life = 0.22f + 0.4f * Noise.Hash(blow, i, id + 8931);
                if (t > life) continue;
                float yaw = Noise.Hash(blow, i, id + 8932) * 6.283f, out_ = 0.35f + 0.6f * Noise.Hash(blow, i, id + 8933), rise = 0.9f + 1.1f * Noise.Hash(blow, i, id + 8934);
                var p = from + new Vector3(Mathf.Cos(yaw) * out_ * t, rise * t - 2.6f * t * t, Mathf.Sin(yaw) * out_ * t);
                float left = 1f - t / life, size = 0.03f + 0.03f * left;
                glow.Billboard(p, right * size, up * size, new Color32(255, (byte)(120 + 110 * left), (byte)(40 + 90 * left), (byte)(255 * left)));
                drawn++;
            }
            return drawn;
        }

        /// <summary>How long the last plan took, in milliseconds.</summary>
        public float PlanMs { get; private set; }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            views = GetComponent<BuildingViews>();
        }

        void OnDestroy()
        {
            Clear();
            if (scape != null) scape.Built -= WildAgain;
        }

        void WildAgain() { wildDue = true; }

        void Clear()
        {
            if (work != null) { try { work.Wait(); } catch (System.AggregateException e) { Debug.LogException(e); } work = null; }
            replan = false;
            if (squares != null) foreach (var q in squares) if (q != null) Drop(q);
            squares = null;
            if (paths != null) paths.Release();
            paths = null;
            plan = null;
        }

        static void Drop(Square q)
        {
            if (q.Big == null) return;
            Destroy(q.Big.sharedMesh); Destroy(q.Small.sharedMesh);
            Destroy(q.Big.gameObject); Destroy(q.Small.gameObject);
            q.Big = q.Small = null;
        }

        void LateUpdate() { Follow(false); }

        /// <summary>Brings everything up to date now (tests; in play it spreads over some frames).</summary>
        public void Now() { tick = -1; Follow(true); }

        void Follow(bool all)
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (mapView == null) { mapView = GetComponent<MapView>(); if (mapView == null) return; }
            if (mapView.Roads == null) return;
            if (scape == null && (scape = GetComponent<DesertScape>()) != null) { scape.Built += WildAgain; wildDue = true; }
            if (m != match || mapView.Roads != roads) { Begin(m); all = true; }
            bool changed = false;
            if (wildDue)
            {
                wildDue = false;
                worn = null; // the desert dressing made a new ground material
                Finish(); // the plan under way reads the finds' trails
                WildFinds.Plan(zones, runner.Seed, scape != null ? scape.Placed : null, wild, wildTrails);
                changed = true;
            }
            if (m.State.Tick != tick)
            {
                tick = m.State.Tick;
                int now = Stamp(m);
                if (now != stamp || level != TownLife.Detail) { stamp = now; level = TownLife.Detail; changed = true; }
            }
            if (changed) replan = true;
            if (work != null && (all || work.IsCompleted)) Finish();
            if (replan && work == null) { replan = false; Replan(m); if (all) Finish(); }
            if (worn == null)
            {
                var ground = mapView.transform.Find("Ground");
                if (ground != null) { worn = ground.GetComponent<MeshRenderer>().sharedMaterial; paths.Wear(worn, look.Trail); }
            }
            // One square a frame, once round after each plan.
            while (next < squares.Length)
            {
                var q = squares[next++];
                if (q != null && Build(q) && !all) break;
            }
        }

        void Begin(Match m)
        {
            Clear();
            match = m;
            roads = mapView.Roads;
            look = MapLook.Of(m.State.Map);
            var wall = DesertScape.WallLine(m);
            zones = new DesertZones(m, MapView.Border, runner.Seed, roads, wall);
            plan = new ClutterPlan(zones, wall, runner.Seed);
            paths = new TownPaths(zones.MinX, zones.Span);
            across = (m.State.Map.Width + Chunk - 1) / Chunk;
            squares = new Square[across * ((m.State.Map.Height + Chunk - 1) / Chunk)];
            tick = -1; stamp = 0; worn = null; next = 0;
            wildDue = true;
        }

        // Only buildings that are drawn count, so the clutter never tells of one the player cannot see.
        bool Counts(MatchState s, Building b, out BuildingView view)
        {
            view = null;
            return b.Hp > 0 && !Walls.IsPieceDef(s, b.Def) && views.TryGet(b.Id, out view) && view != null && (!FogOfWar.On || view.Known);
        }

        int Stamp(Match m)
        {
            var s = m.State;
            int now = s.Occupancy.Version;
            unchecked
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (Counts(s, s.Buildings[i], out _)) now = now * 31 + s.Buildings[i].Id * 2 + (s.Buildings[i].Complete ? 1 : 0);
            }
            return now;
        }

        // Notes the towns as they stand and plans them on another thread; Finish takes the plan over.
        void Replan(Match m)
        {
            var s = m.State;
            sites.Clear();
            gates.Clear();
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Hp > 0 && b.Complete && Walls.IsGateDef(s, b.Def) && views.TryGet(b.Id, out _)) gates.Add(b.Origin);
                if (!Counts(s, b, out var view)) continue;
                var def = m.Defs.buildings[b.Def];
                float door = view.Parts.Door;
                sites.Add(new ClutterSite
                {
                    Id = b.Id, Owner = b.Owner, Def = def.id, Complete = b.Complete,
                    Plot = new RectInt(b.Origin.X, b.Origin.Y, def.width, def.height),
                    Door = float.IsNaN(door) || Mathf.Abs(door) > def.width ? float.NaN : Mathf.Clamp(b.Origin.X + def.width * 0.5f + door, b.Origin.X + 0.1f, b.Origin.X + def.width - 0.1f),
                });
            }
            bool low = level == GraphicsQuality.Level.Low, high = level == GraphicsQuality.Level.High;
            float share = high ? 1f : low ? 0.4f : 0.75f, smallShare = high ? 1f : low ? 0.15f : 0.6f;
            plan.Look(s.Occupancy);
            work = Task.Run(() =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                plan.Work(sites, share, smallShare, gates);
                paths.Paint(sites, plan, wildTrails);
                PlanMs = (float)watch.Elapsed.TotalMilliseconds;
            });
        }

        // The plan under way, if any, comes into force: its ground at once, its squares one a frame.
        void Finish()
        {
            if (work == null) return;
            var done = work;
            work = null;
            try { done.Wait(); } catch (System.AggregateException e) { Debug.LogException(e); return; }
            paths.Show();
            for (int i = 0; i < squares.Length; i++) if (squares[i] != null) squares[i].Pieces.Clear();
            for (int i = 0; i < plan.Pieces.Count; i++) Sort(plan.Pieces[i]);
            for (int i = 0; i < wild.Count; i++) Sort(wild[i]);
            next = 0;
        }

        void Sort(in ClutterPiece p)
        {
            int i = (int)p.At.y / Chunk * across + (int)p.At.x / Chunk;
            if (squares[i] == null) squares[i] = new Square();
            squares[i].Pieces.Add(p);
        }

        // Builds one square's meshes if what stands on it changed. Returns whether it did.
        bool Build(Square q)
        {
            int now = 17 + (int)level;
            unchecked
            {
                for (int i = 0; i < q.Pieces.Count; i++) { var p = q.Pieces[i]; now = now * 31 + p.Seed * 64 + (int)p.Kind; now = now * 31 + p.At.GetHashCode(); }
            }
            if (now == q.Drawn) return false;
            q.Drawn = now;
            Drop(q);
            if (q.Pieces.Count == 0) return true;
            big.Clear(); small.Clear();
            for (int i = 0; i < q.Pieces.Count; i++) ClutterLibrary.Add(q.Pieces[i].Small ? small : big, q.Pieces[i], look, level);
            q.Big = Draw("Clutter", big.ToMesh("Clutter"), level != GraphicsQuality.Level.Low);
            q.Small = Draw("Small clutter", small.ToMesh("Small clutter"), false);
            return true;
        }

        MeshFilter Draw(string name, Mesh mesh, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var f = go.AddComponent<MeshFilter>();
            f.sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = ViewArt.Require().ModelMaterial;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (mesh.vertexCount == 0) go.SetActive(false);
            return f;
        }
    }
}
