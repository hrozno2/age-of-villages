using System.Collections.Generic;
using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Map events on screen (see <see cref="MapEventSystem"/>): the marks on the ground while an event warns, the
    /// thing itself (flood water, snow, the tide, the herd, lava bombs, marsh lights, the rock heap, open water in
    /// the creek, the payroll stage), a poster and a minimap ping when the warning starts, and the short scene: the
    /// first warning of a match takes the camera to the place under a title card (unless cinematics are off or
    /// another scene plays); every later one is a Watch card instead. The railway gets the same scene and card.
    /// Everything is drawn from code; it only reads the match. Adds itself to the scene's MatchRunner.
    /// </summary>
    public sealed class MapEventView : MonoBehaviour
    {
        /// <summary>The announcer's kind for a map event's poster (a part's own kind, like the weather's).</summary>
        public const MatchEventKind EventKind = (MatchEventKind)102;

        const int Herd = 12;

        MatchRunner runner;
        readonly List<Object> owned = new List<Object>();
        readonly List<GameObject> built = new List<GameObject>();
        QuadBatch flat, soft, glow, still;
        Camera cam;
        int builtSeed = int.MinValue;
        MapDef builtMap;
        Match boundMatch;
        HudController hud;

        // The match's one site (a layout names at most one), its rules and how it is drawn.
        MapEventSite site;
        MapEventDef def;
        string kind = "", id = "";
        int seenLog;
        bool shownScene, trainShown;
        TrainPhase trainSeen;
        MapEventPhase stillFor = (MapEventPhase)255;

        // A masked sweep (the flood): where the event's terrain lies along each line, every other tile.
        struct Reach { public Vector3 At; public float Along, Half; }
        readonly List<Reach>[] reaches = { new List<Reach>(), new List<Reach>() };
        // A closure: the centres of its tiles.
        readonly List<Vector3> zone = new List<Vector3>();
        Transform heap, coach;
        Transform[] herd, blocks;
        float[] herdBack, herdSide;
        // Strikes: last frame's spots, to see one land; and the bursts that follow.
        readonly List<Vector3> markPos = new List<Vector3>();
        readonly List<int> markAt = new List<int>();
        struct Burst { public Vector3 At; public float Born; }
        readonly List<Burst> bursts = new List<Burst>();
        float recedeFrom = -100f, recedeFront;

        /// <summary>Tests: the marks on the ground show (an event is warning).</summary>
        public bool TelegraphOn { get; private set; }
        /// <summary>Tests: the event itself shows (it is acting).</summary>
        public bool HazardOn { get; private set; }
        /// <summary>Tests: the last poster's title, how many scenes this view started and how many Watch cards it offered.</summary>
        public string LastAnnounced { get; private set; } = "";
        public int ScenesStarted { get; private set; }
        public int CardsOffered { get; private set; }
        /// <summary>Tests: quads drawn last frame.</summary>
        public int QuadsDrawn { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { Attach(); }

        static void Attach()
        {
            var runner = FindAnyObjectByType<MatchRunner>();
            if (runner != null && runner.GetComponent<MapEventView>() == null) runner.gameObject.AddComponent<MapEventView>();
        }

        void Awake() { runner = GetComponent<MatchRunner>(); }
        void OnEnable() { if (runner != null) runner.MatchStarted += Rebuild; }
        void OnDisable() { if (runner != null) runner.MatchStarted -= Rebuild; }
        void Start() { Rebuild(); }
        void OnDestroy() { Clear(); }

        void Clear()
        {
            foreach (var g in built) if (g != null) Destroy(g);
            foreach (var o in owned) if (o != null) Destroy(o);
            built.Clear(); owned.Clear();
            flat = soft = glow = still = null;
            heap = coach = null; herd = blocks = null;
            reaches[0].Clear(); reaches[1].Clear(); zone.Clear();
            markPos.Clear(); markAt.Clear(); bursts.Clear();
            site = null; def = null; kind = ""; id = "";
            TelegraphOn = HazardOn = false;
            stillFor = (MapEventPhase)255;
            recedeFrom = -100f;
        }

        static bool Low { get { return TownLife.Detail == GraphicsQuality.Level.Low; } }

        void Rebuild()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (builtSeed == runner.Seed && builtMap == m.State.Map && boundMatch == m) return;
            Clear();
            builtSeed = runner.Seed;
            builtMap = m.State.Map;
            boundMatch = m;
            var s = m.State; var d = m.Defs;
            // A loaded match: what happened before it was opened is not news.
            seenLog = s.Lane.Events.Total;
            trainSeen = s.Lane.Train.Phase;
            trainShown = s.Lane.Train.Runs > 0 || trainSeen != TrainPhase.Idle;
            shownScene = false;
            if (!MapEventSystem.Active(s, d)) return;
            site = s.Map.Features.Events[0];
            def = MapEventSystem.Def(d, site);
            if (def == null) { site = null; return; }
            kind = def.kind; id = def.id;
            var st = s.Lane.Events.Sites[0];
            shownScene = st.Runs > 0 || st.Phase != MapEventPhase.Idle;
            var art = ViewArt.Require();
            var root = new GameObject("Map event");
            root.transform.SetParent(transform, false);
            built.Add(root);
            flat = new QuadBatch("Map event marks", root.transform, art.Overlay);
            soft = new QuadBatch("Map event soft", root.transform, art.Soft);
            glow = new QuadBatch("Map event glow", root.transform, art.SoftGlow);
            if (kind == MapEventSystem.Sweep && def.onTerrain != null && def.onTerrain.Count > 0) FindReaches(s);
            if (kind == MapEventSystem.Closure)
            {
                int w = s.Map.Width;
                foreach (int t in MapEventSystem.Zone(s, d, 0)) zone.Add(Ground(new Vector3(t % w + 0.5f, 0f, t / w + 0.5f)));
                still = new QuadBatch("Map event ground", root.transform, art.Overlay);
                if (id == "rockslide") heap = BuildHeap(art, root.transform);
            }
            if (id == "stampede") BuildHerd(art, root.transform);
            if (id == "avalanche") BuildBlocks(art, root.transform);
            if (kind == MapEventSystem.Prize) coach = BuildCoach(art, root.transform);
        }

        // ---- Geometry ----

        static Vector3 Ground(Vector3 p) { p.y = WorldGround.Height(p.x, p.z) + 0.06f; return p; }

        // The ground, or the top of the rock where the map's rock stands on it.
        static Vector3 OnTop(Vector3 p) { p = Ground(p); p.y += MapRelief.TopAt(p.x, p.z); return p; }

        void Line(int l, out Vector3 a, out Vector3 dir, out Vector3 perp, out float len)
        {
            MapEventSystem.Ends(site, l, out var ma, out var mb);
            a = WorldSpace.FromMilli(ma);
            var b = WorldSpace.FromMilli(mb);
            len = (b - a).magnitude;
            dir = len > 0.001f ? (b - a) / len : Vector3.forward;
            perp = new Vector3(-dir.z, 0f, dir.x); // the sim's positive "across"
        }

        void FindReaches(MatchState s)
        {
            int mask = 0;
            foreach (var name in def.onTerrain) if (System.Enum.TryParse(name, out AgeOfVillages.Sim.Terrain t)) mask |= 1 << (int)t;
            float hw = def.halfWidth / (float)Geo.Tile;
            for (int l = 0; l < site.Lines.Length && l < reaches.Length; l++)
            {
                Line(l, out var a, out var dir, out var perp, out float len);
                for (float along = 1f; along < len; along += 2f)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (float x = -hw; x <= hw; x += 1f)
                    {
                        var p = a + dir * along + perp * x;
                        int tx = Mathf.FloorToInt(p.x), ty = Mathf.FloorToInt(p.z);
                        if (!s.Map.InBounds(tx, ty) || (mask & (1 << (int)s.Map.At(tx, ty))) == 0) continue;
                        lo = Mathf.Min(lo, x); hi = Mathf.Max(hi, x);
                    }
                    if (lo > hi) continue;
                    reaches[l].Add(new Reach { At = Ground(a + dir * along + perp * ((lo + hi) * 0.5f)), Along = along, Half = (hi - lo) * 0.5f + 0.6f });
                }
            }
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = Low ? ShadowCastingMode.Off : ShadowCastingMode.On;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.SetActive(false);
            return go;
        }

        // The rockslide: a heap of boulders over the strip, one on most of its tiles.
        Transform BuildHeap(ViewArt art, Transform parent)
        {
            var kit = new MeshKit();
            int step = Low ? 2 : 1;
            for (int i = 0; i < zone.Count; i += step)
            {
                var c = zone[i];
                float h = Noise.Hash(i, 7, 911), k = Noise.Hash(i, 3, 917);
                var radii = new Vector3(0.55f + h * 0.45f, 0.5f + k * 0.8f, 0.55f + (1f - h) * 0.45f) * (step == 2 ? 1.35f : 1f);
                kit.Blob(new Vector3(c.x + (h - 0.5f) * 0.5f, c.y + radii.y * 0.35f, c.z + (k - 0.5f) * 0.5f), radii, 6, 3,
                    i % 5 == 0 ? Swatch.Mesa : i % 3 == 0 ? Swatch.RockDark : Swatch.Rock, 0.28f, i);
            }
            var mesh = kit.ToMesh("Rockslide");
            owned.Add(mesh);
            return MeshObject("Rockslide", mesh, art.ModelMaterial, parent).transform;
        }

        // The herd: one buffalo mesh (hump, head down, horns), a dozen of them.
        void BuildHerd(ViewArt art, Transform parent)
        {
            var kit = new MeshKit();
            kit.Blob(new Vector3(0f, 0.95f, 0.25f), new Vector3(0.48f, 0.55f, 0.75f), 7, 4, Swatch.HorseDark, 0.08f, 3); // hump and chest
            kit.Blob(new Vector3(0f, 0.8f, -0.55f), new Vector3(0.38f, 0.4f, 0.6f), 7, 4, Swatch.Horse, 0.06f, 5); // hindquarters
            kit.Blob(new Vector3(0f, 0.72f, 0.98f), new Vector3(0.27f, 0.3f, 0.32f), 6, 3, Swatch.FeltBlack, 0.05f, 9); // head, carried low
            for (int side = -1; side <= 1; side += 2)
            {
                kit.Beam(new Vector3(side * 0.2f, 0.9f, 1.0f), new Vector3(side * 0.42f, 1.02f, 1.08f), 0.07f, Swatch.Canvas); // horn
                kit.Block(new Vector3(side * 0.27f, 0f, 0.45f), new Vector3(0.16f, 0.6f, 0.18f), Swatch.FeltBlack);
                kit.Block(new Vector3(side * 0.24f, 0f, -0.75f), new Vector3(0.15f, 0.55f, 0.17f), Swatch.FeltBlack);
            }
            kit.Beam(new Vector3(0f, 0.95f, -1.1f), new Vector3(0f, 0.5f, -1.25f), 0.05f, Swatch.FeltBlack); // tail
            var mesh = kit.ToMesh("Buffalo");
            owned.Add(mesh);
            int n = Low ? Herd / 2 : Herd;
            herd = new Transform[n];
            herdBack = new float[n]; herdSide = new float[n];
            float length = def.length / (float)Geo.Tile, hw = def.halfWidth / (float)Geo.Tile;
            for (int i = 0; i < n; i++)
            {
                herd[i] = MeshObject("Buffalo " + i, mesh, art.TravelMaterial, parent).transform;
                herd[i].localScale = Vector3.one * (1.25f + Noise.Hash(i, 1, 77) * 0.35f);
                herdBack[i] = 0.8f + (length - 1.6f) * (i + Noise.Hash(i, 2, 77) * 0.8f) / n;
                herdSide[i] = (Noise.Hash(i, 3, 77) * 2f - 1f) * (hw - 0.7f);
            }
        }

        // The avalanche's tumbling blocks: one mesh of packed snow with ice and rock in it, a couple of dozen of them.
        void BuildBlocks(ViewArt art, Transform parent)
        {
            var kit = new MeshKit();
            kit.Blob(Vector3.zero, new Vector3(0.95f, 0.8f, 0.9f), 6, 4, Swatch.Snow, 0.3f, 3);
            kit.Blob(new Vector3(0.55f, 0.25f, -0.3f), new Vector3(0.45f, 0.4f, 0.5f), 5, 3, Swatch.IceStone, 0.3f, 5);
            kit.Blob(new Vector3(-0.5f, -0.3f, 0.4f), new Vector3(0.4f, 0.35f, 0.36f), 5, 3, Swatch.Snow, 0.3f, 9);
            kit.Beam(new Vector3(-0.2f, 0.5f, 0.5f), new Vector3(0.5f, 1.25f, 0.9f), 0.12f, Swatch.Bark); // a snapped tree in it
            var mesh = kit.ToMesh("Avalanche block");
            owned.Add(mesh);
            blocks = new Transform[Low ? 9 : 24];
            for (int i = 0; i < blocks.Length; i++) blocks[i] = MeshObject("Avalanche block " + i, mesh, art.TravelMaterial, parent).transform;
        }

        // The payroll stage: a coach on four wheels behind two horses, a strongbox on the roof.
        Transform BuildCoach(ViewArt art, Transform parent)
        {
            var kit = new MeshKit();
            kit.Block(new Vector3(0f, 0.55f, -0.2f), new Vector3(1.05f, 0.95f, 1.7f), Swatch.TeamRedDark, Swatch.TimberDark);
            kit.Block(new Vector3(0f, 1.5f, -0.2f), new Vector3(1.15f, 0.08f, 1.85f), Swatch.TimberDark);
            kit.Block(new Vector3(0f, 0.85f, -0.2f), new Vector3(1.08f, 0.4f, 0.7f), Swatch.Window);
            kit.Block(new Vector3(0f, 1.58f, -0.35f), new Vector3(0.55f, 0.32f, 0.7f), Swatch.Brass, Swatch.GoldFleck); // the strongbox
            kit.Block(new Vector3(0f, 1.0f, 0.85f), new Vector3(0.95f, 0.12f, 0.45f), Swatch.Leather); // the box seat
            kit.Blob(new Vector3(0.15f, 1.45f, 0.85f), new Vector3(0.2f, 0.34f, 0.18f), 6, 3, Swatch.Duster); // the driver
            kit.Blob(new Vector3(0.15f, 1.86f, 0.85f), new Vector3(0.14f, 0.13f, 0.14f), 6, 3, Swatch.Felt);
            for (int side = -1; side <= 1; side += 2)
                for (int w = 0; w < 2; w++)
                {
                    kit.Push(Matrix4x4.TRS(new Vector3(side * 0.62f, w == 0 ? 0.5f : 0.42f, w == 0 ? -0.75f : 0.55f), Quaternion.Euler(0f, 0f, 90f), Vector3.one));
                    kit.Cylinder(new Vector3(0f, -0.05f, 0f), w == 0 ? 0.5f : 0.42f, w == 0 ? 0.5f : 0.42f, 0.1f, 10, Swatch.Timber, Swatch.Brass);
                    kit.Pop();
                }
            kit.Beam(new Vector3(0f, 0.6f, 0.9f), new Vector3(0f, 0.75f, 2.9f), 0.06f, Swatch.Timber); // the pole
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.42f;
                kit.Blob(new Vector3(x, 1.0f, 2.2f), new Vector3(0.26f, 0.34f, 0.72f), 6, 4, side < 0 ? Swatch.Horse : Swatch.HorseDark, 0.05f, side + 4);
                kit.Beam(new Vector3(x, 1.15f, 2.75f), new Vector3(x, 1.6f, 3.1f), 0.22f, side < 0 ? Swatch.Horse : Swatch.HorseDark);
                kit.Blob(new Vector3(x, 1.62f, 3.25f), new Vector3(0.13f, 0.15f, 0.26f), 6, 3, side < 0 ? Swatch.Horse : Swatch.HorseDark);
                for (int leg = 0; leg < 4; leg++)
                    kit.Block(new Vector3(x + (leg % 2 == 0 ? -0.12f : 0.12f), 0f, leg < 2 ? 1.75f : 2.65f), new Vector3(0.09f, 0.75f, 0.1f), Swatch.FeltBlack);
            }
            var mesh = kit.ToMesh("Payroll stage");
            owned.Add(mesh);
            var t = MeshObject("Payroll stage", mesh, art.TravelMaterial, parent).transform;
            t.localScale = Vector3.one * 1.3f;
            return t;
        }

        // ---- Every frame ----

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (builtSeed != runner.Seed || builtMap != m.State.Map || boundMatch != m) Rebuild();
            var s = m.State; var d = m.Defs;
            WatchTrain(s, d);
            if (site == null || def == null || flat == null) return;
            var st = s.Lane.Events.Sites[0];
            ReadLog(s);
            if (cam == null) cam = Camera.main;
            flat.Begin(); soft.Begin(); glow.Begin();
            quads = 0;
            float alpha = s.Winner == Winner.None ? runner.TickAlpha : 0f;
            TelegraphOn = st.Phase == MapEventPhase.Warning;
            HazardOn = st.Phase == MapEventPhase.Active;
            if (kind == MapEventSystem.Sweep) DrawSweep(s, st, alpha);
            else if (kind == MapEventSystem.Strikes) DrawStrikes(s, st, alpha);
            else if (kind == MapEventSystem.Closure) DrawClosure(s, st, alpha);
            else if (kind == MapEventSystem.Prize) DrawPrize(s, st, alpha);
            flat.End(); soft.End(); glow.End();
            QuadsDrawn = quads;
        }

        int quads;
        static float Pulse { get { return 0.5f + 0.5f * Mathf.Sin(ViewClock.Time * 6f); } }

        static Color32 A(Color32 c, float a) { c.a = (byte)Mathf.Clamp(a, 0f, 255f); return c; }

        void FlatQuad(QuadBatch b, Vector3 c, Vector3 halfAlong, Vector3 halfAcross, Color32 col)
        {
            b.Quad(c - halfAlong + halfAcross, c + halfAlong + halfAcross, c + halfAlong - halfAcross, c - halfAlong - halfAcross, col);
            quads++;
        }

        void Puff(QuadBatch b, Vector3 c, float size, Color32 col)
        {
            var right = cam != null ? cam.transform.right : Vector3.right;
            var up = cam != null ? cam.transform.up : Vector3.up;
            b.Billboard(c, right * size, up * size, col);
            quads++;
        }

        void Ring(Vector3 c, float r, float width, Color32 col, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
                flat.GroundLine(c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r, width, col);
            }
            quads += sides;
        }

        // Arrow heads on the ground pointing along dir, drifting that way.
        void Chevron(Vector3 at, Vector3 dir, Vector3 perp, float size, Color32 col)
        {
            flat.GroundLine(at - dir * size + perp * size, at, 0.34f, col);
            flat.GroundLine(at - dir * size - perp * size, at, 0.34f, col);
            quads += 2;
        }

        Color32 Ink()
        {
            switch (id)
            {
                case "flashFlood": return new Color32(120, 190, 235, 255);
                case "stormTide": return new Color32(110, 215, 215, 255);
                case "avalanche": return new Color32(235, 245, 255, 255);
                case "stampede": return new Color32(240, 190, 110, 255);
                case "lavaBombs": return new Color32(255, 110, 40, 255);
                case "marshLights": return new Color32(150, 255, 190, 255);
                case "iceBreak": return new Color32(140, 215, 255, 255);
                case "payrollCoach": return new Color32(255, 210, 90, 255);
                default: return new Color32(255, 200, 120, 255);
            }
        }

        void DrawSweep(MatchState s, MapEventSiteState st, float alpha)
        {
            bool warning = st.Phase == MapEventPhase.Warning, active = st.Phase == MapEventPhase.Active;
            float hw = def.halfWidth / (float)Geo.Tile, depth = def.length / (float)Geo.Tile;
            float front = (st.Front + (active ? def.speed * alpha : 0f)) / Geo.Tile;
            var ink = Ink();
            bool masked = reaches[0].Count > 0;
            // The tide runs back down the beach for a moment after it has passed.
            if (id == "stormTide" && active) { recedeFrom = ViewClock.Time; recedeFront = front; }
            bool receding = id == "stormTide" && !active && ViewClock.Time - recedeFrom < 2.5f;
            if (herd != null && !active) for (int i = 0; i < herd.Length; i++) if (herd[i].gameObject.activeSelf) herd[i].gameObject.SetActive(false);
            if (blocks != null && !active) for (int i = 0; i < blocks.Length; i++) if (blocks[i].gameObject.activeSelf) blocks[i].gameObject.SetActive(false);
            if (!warning && !active && !receding) return;
            for (int l = 0; l < site.Lines.Length; l++)
            {
                if (!MapEventSystem.LineRuns(def, site, st, l) && !(receding && def.together)) continue;
                Line(l, out var a, out var dir, out var perp, out float len);
                if (warning)
                {
                    float drift = Mathf.Repeat(ViewClock.Time * 3f, 4f);
                    if (masked)
                    {
                        // The flood: arrows down the water, a ring on every ford.
                        var list = reaches[Mathf.Min(l, reaches.Length - 1)];
                        for (int i = 0; i < list.Count; i += Low ? 4 : 2)
                            Chevron(list[i].At + dir * (drift - 2f), dir, perp, 0.9f, A(ink, 150f + 100f * Pulse));
                        foreach (var c in s.Map.Features.Crossings)
                            if (!c.Bridge) Ring(Ground(WorldSpace.TileCenter(c.Centre)), 3.2f + 0.3f * Pulse, 0.3f, A(ink, 150f + 100f * Pulse), 20);
                    }
                    else
                    {
                        var e0 = Ground(a + perp * hw); var e1 = Ground(a + dir * len + perp * hw);
                        var f0 = Ground(a - perp * hw); var f1 = Ground(a + dir * len - perp * hw);
                        var edge = A(ink, 160f + 95f * Pulse);
                        flat.GroundLine(e0, e1, 0.4f, edge); flat.GroundLine(f0, f1, 0.4f, edge);
                        flat.GroundLine(e0, f0, 0.4f, edge); flat.GroundLine(e1, f1, 0.4f, edge);
                        quads += 4;
                        float rowStep = Low ? 8f : 4f, colStep = Mathf.Max(3f, hw * 2f / (Low ? 3f : 6f));
                        for (float along = drift; along < len; along += rowStep)
                            for (float x = -hw + colStep * 0.5f; x < hw; x += colStep)
                                Chevron(Ground(a + dir * along + perp * x), dir, perp, 0.9f, A(ink, 150f + 100f * Pulse));
                    }
                    continue;
                }
                float tail = Mathf.Max(0f, front - depth), head = Mathf.Min(len, front);
                if (id == "flashFlood")
                {
                    // Brown water over the fords and the river the front has reached, white along its leading edge.
                    var list = reaches[Mathf.Min(l, reaches.Length - 1)];
                    for (int i = 0; i < list.Count; i++)
                    {
                        var r = list[i];
                        if (r.Along > front || r.Along < front - depth) continue;
                        float fade = Mathf.Clamp01((r.Along - (front - depth)) / 6f) * 0.85f + 0.15f;
                        FlatQuad(flat, r.At + Vector3.up * 0.05f, dir * 1.05f, perp * r.Half, new Color32(128, 98, 62, (byte)(200f * fade)));
                        if (front - r.Along < 4f)
                            for (float x = -r.Half; x <= r.Half; x += 1.3f)
                                Puff(soft, r.At + perp * x + Vector3.up * (0.5f + 0.25f * Mathf.Sin(ViewClock.Time * 9f + x)), 1.1f, new Color32(240, 232, 215, 200));
                        else if (!Low && (i & 1) == 0)
                            Puff(soft, r.At + perp * (Mathf.Sin(ViewClock.Time * 2f + i) * r.Half * 0.6f) + Vector3.up * 0.25f, 0.7f, new Color32(225, 210, 185, 120));
                    }
                }
                else if (id == "avalanche")
                {
                    if (head <= tail) continue;
                    // Buried ground behind it, the blue shadow of the wall in front, then the wall itself: blocks of
                    // snow rolling along its foot and powder boiling up three times a rider's height.
                    var mid = Ground(a + dir * ((tail + head) * 0.5f));
                    FlatQuad(flat, mid, dir * ((head - tail) * 0.5f), perp * hw, new Color32(236, 242, 250, 225));
                    float shade = Mathf.Min(2.6f, len - head);
                    if (shade > 0.1f) FlatQuad(flat, Ground(a + dir * (head + shade * 0.5f)), dir * (shade * 0.5f), perp * hw, new Color32(52, 74, 118, 120));
                    float per = hw * 2f / blocks.Length;
                    for (int i = 0; i < blocks.Length; i++)
                    {
                        float j = Noise.Hash(i, 3, 37), big = 0.7f + Noise.Hash(i, 4, 37) * 0.9f;
                        float along = head - 0.3f - j * Mathf.Min(3.5f, depth * 0.5f);
                        bool show = along > tail && (l == 0 || !def.together);
                        if (blocks[i].gameObject.activeSelf != show) blocks[i].gameObject.SetActive(show);
                        if (!show) continue;
                        float roll = ViewClock.Time * (5f + j * 3f) + i;
                        var p = Ground(a + dir * along + perp * (-hw + (i + 0.5f) * per));
                        p.y += big * (0.45f + 0.5f * Mathf.Abs(Mathf.Sin(roll * 0.7f)));
                        blocks[i].position = p;
                        blocks[i].localScale = Vector3.one * big;
                        blocks[i].rotation = Quaternion.AngleAxis(roll * Mathf.Rad2Deg, perp) * Quaternion.Euler(0f, i * 77f, 0f);
                    }
                    float stepX = Low ? 3.4f : 1.9f, stepZ = Low ? 3.4f : 2f;
                    int n = 0;
                    for (float z = tail; z <= head; z += stepZ)
                        for (float x = -hw; x <= hw; x += stepX, n++)
                        {
                            float j = Noise.Hash(n, 5, 31), k = Noise.Hash(n, 9, 31);
                            float lead = 1f - Mathf.Clamp01((head - z) / depth);
                            var p = Ground(a + dir * (z + j * 1.2f) + perp * (x + (k - 0.5f) * 1.2f));
                            float lift = 0.5f + lead * lead * 2.6f * (0.6f + j * 0.8f) + 0.4f * Mathf.Sin(ViewClock.Time * 7f + n);
                            // Each billow has its own shaded underside, or white on white would show nothing.
                            if (lead > 0.35f) Puff(soft, p + Vector3.up * (lift - 0.6f) + dir * 0.5f, 1.4f + lead * 1.5f, new Color32(124, 148, 190, 170));
                            Puff(soft, p + Vector3.up * lift, 1.5f + lead * 1.7f, lead > 0.5f ? new Color32(252, 253, 255, 240) : new Color32(222, 232, 246, 170));
                        }
                }
                else if (id == "stormTide")
                {
                    float reach = receding ? recedeFront * (1f - (ViewClock.Time - recedeFrom) / 2.5f) : head;
                    if (reach <= 0.2f) continue;
                    float stepX = Low ? 6f : 2.5f, t = ViewClock.Time;
                    // A breaker: the sheet of water behind it, a back that climbs, a dark hollow face, and a white crest
                    // that spills; foam drags out over the sheet. Going back down the beach it is only the sheet.
                    float high = receding ? 0.12f : Mathf.Min(1.7f, 0.5f + reach * 0.12f);
                    for (float x = -hw; x < hw; x += stepX)
                    {
                        float x1 = Mathf.Min(hw, x + stepX);
                        float to0 = Edge(x), to1 = Edge(x1);
                        float h0 = Crest(x), h1 = Crest(x1);
                        Vector3 P(float along, float across, float up) { return Ground(a + dir * Mathf.Max(0f, along) + perp * across) + Vector3.up * (0.05f + up); }
                        void Face(float s0, float s1, float u0, float u1, Color32 col, float w0 = 0f, float w1 = 0f)
                        {
                            flat.Quad(P(to0 + s0, x, h0 * u0 + w0), P(to0 + s1, x, h0 * u1 + w1), P(to1 + s1, x1, h1 * u1 + w1), P(to1 + s0, x1, h1 * u0 + w0), col);
                            quads++;
                        }
                        Face(-reach, -4.5f, 0f, 0.05f, new Color32(58, 96, 108, 205));
                        Face(-4.5f, -2f, 0.05f, 0.55f, new Color32(46, 88, 102, 225));
                        Face(-2f, -0.7f, 0.55f, 1f, new Color32(86, 134, 140, 235));
                        Face(-0.7f, -0.2f, 1f, 0.9f, new Color32(244, 251, 250, 245)); // the crest
                        Face(-0.2f, 0.15f, 0.9f, 0f, new Color32(26, 74, 92, 240));    // the hollow face
                        Face(0.15f, 0.75f, 0f, 0f, new Color32(240, 249, 249, 190), 0.02f, 0.02f); // the spill at its foot
                        int i = Mathf.RoundToInt((x + hw) / stepX);
                        // Foam lines left on the sheet.
                        for (int f = 0; f < (Low ? 1 : 3); f++)
                        {
                            float back = 2.6f + f * 2.1f + Noise.Hash(i, f, 41) * 1.6f;
                            if (back > reach) break;
                            if (Noise.Hash(i, f, 47) < 0.4f) continue;
                            float from = Noise.Hash(i, f, 49) * 0.5f, till = from + 0.25f + Noise.Hash(i, f, 53) * 0.3f;
                            flat.GroundLine(P(Mathf.Lerp(to0, to1, from) - back, Mathf.Lerp(x, x1, from), 0.2f * high + 0.04f), P(Mathf.Lerp(to0, to1, till) - back - 0.15f, Mathf.Lerp(x, x1, till), 0.2f * high + 0.04f), 0.13f, new Color32(225, 242, 242, (byte)(170 - f * 40)));
                            quads++;
                        }
                        if (receding) continue;
                        Puff(soft, P(to0 - 0.2f, x, h0 + 0.2f), 1.1f + 0.4f * Mathf.Sin(t * 5f + i), new Color32(246, 252, 252, 190));
                        if (!Low) Puff(soft, P(to0 + 0.5f, x + stepX * 0.5f, 0.35f), 1f, new Color32(236, 248, 250, 170));
                    }
                    float Edge(float x) { return Mathf.Max(0.3f, reach + 0.7f * Mathf.Sin(t * 1.9f + x * 0.45f) + 0.3f * Mathf.Sin(t * 3.1f + x * 1.3f)); }
                    float Crest(float x) { return high * (0.8f + 0.28f * Mathf.Sin(t * 2.3f + x * 0.6f)); }
                }
                else
                {
                    // The herd (and any sweep without a look of its own: dust along the front).
                    if (herd != null)
                        for (int i = 0; i < herd.Length; i++)
                        {
                            float along = front - herdBack[i];
                            bool show = along > 0f && along < len;
                            if (herd[i].gameObject.activeSelf != show) herd[i].gameObject.SetActive(show);
                            if (!show) continue;
                            var p = Ground(a + dir * along + perp * herdSide[i]);
                            float gallop = ViewClock.Time * 13f + i * 1.7f;
                            p.y += Mathf.Abs(Mathf.Sin(gallop)) * 0.28f;
                            herd[i].position = p;
                            herd[i].rotation = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(Mathf.Sin(gallop) * 9f, 0f, 0f);
                            if (!Low) Puff(soft, p - dir * 1.4f + Vector3.up * 0.3f, 1.2f + 0.3f * Mathf.Sin(gallop), new Color32(205, 175, 130, 120));
                        }
                    else if (head > tail)
                        for (float x = -hw; x <= hw; x += 1.5f)
                            Puff(soft, Ground(a + dir * head + perp * x) + Vector3.up * 0.5f, 1.3f, new Color32(205, 175, 130, 150));
                }
            }
        }

        void DrawStrikes(MatchState s, MapEventSiteState st, float alpha)
        {
            var ink = Ink();
            bool lava = id == "lavaBombs";
            float r = def.radius / (float)Geo.Tile;
            // What landed since last frame bursts.
            for (int k = 0; k < markPos.Count; k++)
            {
                bool gone = k >= st.Marks.Count || st.MarkAt[k] < 0;
                if (markAt[k] >= 0 && gone) bursts.Add(new Burst { At = markPos[k], Born = ViewClock.Time });
            }
            markPos.Clear(); markAt.Clear();
            for (int k = 0; k < st.Marks.Count; k++) { markPos.Add(Ground(WorldSpace.FromMilli(st.Marks[k]))); markAt.Add(st.MarkAt[k]); }
            for (int k = 0; k < st.Marks.Count; k++)
            {
                if (st.MarkAt[k] < 0) continue;
                var p = markPos[k];
                float left = (st.MarkAt[k] - s.Tick - alpha) / 10f;
                float total = Mathf.Max(0.5f, def.warningTicks / 10f);
                float near = 1f - Mathf.Clamp01(left / total);
                Ring(p, r, 0.22f, A(ink, 150f + 100f * Pulse), Low ? 12 : 20);
                FlatQuad(soft, p + Vector3.up * 0.03f, Vector3.right * (r * near), Vector3.forward * (r * near), A(lava ? new Color32(120, 30, 10, 255) : new Color32(60, 120, 80, 255), 150f));
                if (lava)
                {
                    // The bomb comes down over the last second and a half.
                    if (left < 1.5f)
                    {
                        var b = p + Vector3.up * (left * 16f + 0.4f) + new Vector3(left * 3f, 0f, left * 2f);
                        Puff(glow, b, 0.8f, new Color32(255, 150, 50, 255));
                        if (!Low) for (int i = 1; i <= 3; i++) Puff(soft, b + new Vector3(0.45f, 2.2f, 0.3f) * i * 0.45f, 0.6f + i * 0.15f, new Color32(60, 50, 45, (byte)(150 - i * 35)));
                    }
                }
                else
                {
                    // Lights circling up out of the bog, brighter as the fright comes.
                    int n = Low ? 2 : 4;
                    for (int i = 0; i < n; i++)
                    {
                        float ang = ViewClock.Time * (1.2f + i * 0.25f) + i * Mathf.PI * 2f / n + k;
                        var w = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * (r * (0.35f + 0.2f * Mathf.Sin(ViewClock.Time + i)));
                        w.y += 0.6f + near * 1.2f + 0.3f * Mathf.Sin(ViewClock.Time * 2.3f + i * 2f);
                        Puff(glow, w, 0.35f + 0.25f * near, A(ink, 150f + 105f * near));
                    }
                }
            }
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                float age = ViewClock.Time - bursts[i].Born, life = lava ? 2.2f : 1.2f;
                if (age > life || age < 0f) { bursts.RemoveAt(i); continue; }
                float u = age / life;
                var p = bursts[i].At;
                if (u < 0.35f) Puff(glow, p + Vector3.up * 0.8f, r * (0.45f + u * 1.2f), A(lava ? new Color32(255, 170, 70, 255) : new Color32(210, 255, 225, 255), 255f * (1f - u / 0.35f)));
                Ring(p, r * (0.4f + u * 0.9f), 0.3f, A(ink, 220f * (1f - u)), Low ? 12 : 20);
                if (lava)
                {
                    FlatQuad(soft, p + Vector3.up * 0.04f, Vector3.right * r * 0.9f, Vector3.forward * r * 0.9f, new Color32(30, 20, 16, (byte)(190f * (1f - u))));
                    if (!Low) for (int e = 0; e < 4; e++)
                        Puff(glow, p + new Vector3(Mathf.Cos(e * 1.7f + i), 0f, Mathf.Sin(e * 1.7f + i)) * (r * 0.5f * u + 0.3f) + Vector3.up * (0.3f + u * (1.5f + e * 0.4f)), 0.25f, new Color32(255, 120, 40, (byte)(230f * (1f - u))));
                }
            }
        }

        void DrawClosure(MatchState s, MapEventSiteState st, float alpha)
        {
            var ink = Ink();
            bool rocks = id == "rockslide";
            // The ground that does not move (cracks in the warning, open water or rubble dust while shut) is laid once a phase.
            if (stillFor != st.Phase)
            {
                stillFor = st.Phase;
                still.Begin();
                int step = Low ? 2 : 1;
                if (st.Phase == MapEventPhase.Warning)
                    for (int i = 0; i < zone.Count; i += step)
                    {
                        float h = Noise.Hash(i, 1, 51), k = Noise.Hash(i, 2, 51);
                        var c = zone[i] + Vector3.up * 0.02f;
                        var d0 = new Vector3(h - 0.5f, 0f, k - 0.5f) * 1.1f; var d1 = new Vector3(k - 0.5f, 0f, 0.5f - h) * 0.9f;
                        var crack = rocks ? new Color32(90, 55, 35, 200) : new Color32(25, 55, 85, 220);
                        still.GroundLine(c - d0, c, 0.09f, crack);
                        still.GroundLine(c, c + d1, 0.09f, crack);
                    }
                else if (st.Phase == MapEventPhase.Active && !rocks)
                {
                    // Open water in the shape of the ice as drawn (rounded banks), not in tiles.
                    var broken = new HashSet<Vector2Int>();
                    for (int i = 0; i < zone.Count; i++)
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++) broken.Add(new Vector2Int(Mathf.FloorToInt(zone[i].x) + ox, Mathf.FloorToInt(zone[i].z) + oy));
                    var field = new ReliefField(s.Map, t => t == Sim.Terrain.Ice, Low ? 2 : 3, 1).Soften();
                    field.March(0.52f, null, null, (p, n) =>
                    {
                        if (!broken.Contains(new Vector2Int(Mathf.FloorToInt(p[0].x), Mathf.FloorToInt(p[0].z)))) return;
                        for (int k = 1; k + 1 < n; k += 2)
                        {
                            Vector3 P(int at) { var q = p[Mathf.Min(at, n - 1)]; return Ground(q) + Vector3.up * 0.05f; }
                            still.Quad(P(0), P(k + 2), P(k + 1), P(k), new Color32(16, 38, 62, 235));
                        }
                    }, null);
                    for (int i = 0; i < zone.Count; i++)
                    {
                        var c = zone[i] + Vector3.up * 0.03f;
                        if (i % (Low ? 9 : 4) != 0) continue;
                        // A floe left drifting.
                        float h = Noise.Hash(i, 4, 51), k = Noise.Hash(i, 6, 51);
                        var f = c + new Vector3(h - 0.5f, 0.03f, k - 0.5f) * 0.5f;
                        var ax = Quaternion.Euler(0f, h * 180f, 0f) * Vector3.right * (0.25f + 0.2f * k);
                        var az = Quaternion.Euler(0f, h * 180f, 0f) * Vector3.forward * (0.18f + 0.2f * h);
                        still.Quad(f - ax + az, f + ax + az, f + ax - az, f - ax - az, new Color32(225, 240, 250, 240));
                    }
                }
                still.End();
            }
            if (st.Phase == MapEventPhase.Warning)
            {
                // The strip's edge beats faster as it comes.
                float left = (st.NextStart - s.Tick - alpha) / 10f;
                float beat = 0.5f + 0.5f * Mathf.Sin(ViewClock.Time * (left < 3f ? 14f : 6f));
                if (site.Lines.Length > 0 && rocks)
                {
                    Line(0, out var a, out var dir, out var perp, out float len);
                    float lo = float.MaxValue, hi = float.MinValue;
                    foreach (var z in zone) { float t = Vector3.Dot(z - a, dir); lo = Mathf.Min(lo, t); hi = Mathf.Max(hi, t); }
                    float half = site.Radius + 0.5f;
                    var col = A(ink, 120f + 130f * beat);
                    flat.GroundLine(Ground(a + dir * lo + perp * half), Ground(a + dir * hi + perp * half), 0.3f, col);
                    flat.GroundLine(Ground(a + dir * lo - perp * half), Ground(a + dir * hi - perp * half), 0.3f, col);
                    quads += 2;
                    // Pebbles and dust coming down.
                    for (int i = 0; i < (Low ? 4 : 10); i++)
                    {
                        int pick = (int)(Noise.Hash(i, Mathf.FloorToInt(ViewClock.Time * 3f), 13) * zone.Count) % Mathf.Max(1, zone.Count);
                        Puff(soft, zone[pick] + Vector3.up * (0.4f + Mathf.Repeat(ViewClock.Time * 3f, 1f)), 0.7f, new Color32(190, 160, 120, 130));
                    }
                }
                else
                    for (int i = 0; i < zone.Count; i += Low ? 12 : 6)
                        Ring(zone[i], 0.8f + 0.3f * beat, 0.12f, A(ink, 110f + 120f * beat), 8);
            }
            if (heap != null)
            {
                bool up = st.Phase == MapEventPhase.Active;
                if (heap.gameObject.activeSelf != up) heap.gameObject.SetActive(up);
                if (up)
                {
                    float since = (def.activeTicks - (st.EndsAt - s.Tick) + alpha) / 10f, left = (st.EndsAt - s.Tick - alpha) / 10f;
                    float grow = Mathf.Clamp01(since / 0.5f) * Mathf.Clamp01(left / 1.2f);
                    heap.localScale = new Vector3(1f, Mathf.Max(0.02f, grow), 1f);
                    if (since < 2.5f)
                        for (int i = 0; i < zone.Count; i += Low ? 10 : 4)
                            Puff(soft, zone[i] + Vector3.up * (0.8f + since * 1.2f), 1.4f + since, new Color32(200, 170, 130, (byte)(170f * (1f - since / 2.5f))));
                }
            }
        }

        void DrawPrize(MatchState s, MapEventSiteState st, float alpha)
        {
            var ink = Ink();
            bool active = st.Phase == MapEventPhase.Active;
            if (coach.gameObject.activeSelf != active) coach.gameObject.SetActive(active);
            if (st.Phase == MapEventPhase.Idle || site.Lines.Length == 0) return;
            int l = st.Runs % site.Lines.Length;
            Line(l, out var a, out var dir, out var perp, out float len);
            float front = active ? Mathf.Min(len, (st.Front + def.speed * alpha) / Geo.Tile) : 0f;
            // The road ahead of it, in dashes.
            float drift = Mathf.Repeat(ViewClock.Time * 1.5f, 3f);
            for (float along = front + drift; along < len - 1f; along += Low ? 6f : 3f)
                flat.GroundLine(OnTop(a + dir * along), OnTop(a + dir * (along + 1.1f)), 0.22f, A(ink, 130f + 80f * Pulse));
            // Over the mesa it rides on the rock as drawn: the height under its wheels and under the team, tipped to suit.
            var rear = OnTop(a + dir * (front - 1.3f)); var fore = OnTop(a + dir * (front + 2.2f));
            var at = OnTop(a + dir * front);
            at.y = Mathf.Max(at.y, Mathf.Lerp(rear.y, fore.y, 0.37f));
            float r = def.escortRadius / (float)Geo.Tile;
            if (!active)
            {
                Ring(at, 2f + 0.4f * Pulse, 0.3f, A(ink, 160f + 90f * Pulse), 20);
                return;
            }
            at.y += 0.06f * Mathf.Abs(Mathf.Sin(ViewClock.Time * 11f));
            coach.position = at;
            var way = fore - rear;
            way.y = Mathf.Clamp(way.y, -1.6f, 1.6f);
            coach.rotation = Quaternion.LookRotation(way, Vector3.up);
            // Who rides with it so far: your colour, theirs, or gold while nobody leads.
            int me = runner.HumanPlayer, lead = st.Escort[me] - st.Escort[Sides.Rival(runner.Match.State, me)];
            var ring = lead > 0 ? new Color32(120, 230, 130, 255) : lead < 0 ? new Color32(240, 100, 80, 255) : ink;
            // The escort's ring, draped over the rock too.
            int sides = Low ? 20 : 36;
            var last = OnTop(a + dir * front + Vector3.right * r);
            for (int i = 1; i <= sides; i++)
            {
                float turn = Mathf.PI * 2f * i / sides;
                var next = OnTop(a + dir * front + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * r);
                flat.GroundLine(last, next, 0.2f, A(ring, 150f + 70f * Pulse));
                last = next;
            }
            quads += sides;
            if (!Low) Puff(soft, at - dir * 1.8f + Vector3.up * 0.3f, 1.1f, new Color32(205, 175, 130, 110));
        }

        // ---- News: the poster, the ping, the scene or the Watch card ----

        void ReadLog(MatchState s)
        {
            var log = s.Lane.Events;
            if (seenLog > log.Total) seenLog = log.Total;
            if (seenLog < log.Dropped) seenLog = log.Dropped;
            for (; seenLog < log.Total; seenLog++)
            {
                var e = log.Events[seenLog - log.Dropped];
                if (e.Kind == MapEventLogKind.Warning) Tell(id, def.name, Focus(s), ref shownScene);
                else if (e.Kind == MapEventLogKind.Prize) Paid(e);
            }
        }

        // Where to look: the line that runs this time; of two mirrored places, the one nearer the viewer's town.
        Vector3 Focus(MatchState s)
        {
            var st = s.Lane.Events.Sites[0];
            Vector3 at = WorldSpace.TileCenter(site.Focus);
            if (kind == MapEventSystem.Sweep && !def.together && site.Lines.Length > 0)
            {
                Line(st.Runs % site.Lines.Length, out var a, out var dir, out _, out float len);
                at = reaches[0].Count > 0 ? WorldSpace.TileCenter(site.Focus) : a + dir * (len * 0.5f);
            }
            else if (kind == MapEventSystem.Prize && site.Lines.Length > 0)
            {
                // Where the stage sets out this time.
                Line(st.Runs % site.Lines.Length, out var a, out var dir, out _, out float len);
                at = a + dir * Mathf.Min(6f, len * 0.5f);
            }
            else if (kind == MapEventSystem.Strikes || def.together)
            {
                var twin = new Vector3(s.Map.Width - at.x, 0f, s.Map.Height - at.z);
                var hall = s.Map.TownHalls[Mathf.Clamp(runner.HumanPlayer, 0, s.Map.TownHalls.Length - 1)];
                var home = new Vector3(hall.X + 1.5f, 0f, hall.Y + 1.5f);
                if ((twin - home).sqrMagnitude < (at - home).sqrMagnitude) at = twin;
            }
            return at;
        }

        // The railway is told the same way: a scene the first time it warns, a card after.
        void WatchTrain(MatchState s, GameDefs d)
        {
            var phase = s.Lane.Train.Phase;
            if (phase == trainSeen) return;
            trainSeen = phase;
            if (phase != TrainPhase.Warning || !TrainSystem.Active(s, d)) return;
            var at = WorldSpace.FromMilli(TrainSystem.PointAt(s, TrainSystem.Length(s) / 2, 0));
            Tell("train", "Train coming", at, ref trainShown, false);
        }

        void Tell(string eventId, string fallback, Vector3 at, ref bool shown, bool poster = true)
        {
            var text = CineData.File.MapEvent(eventId);
            string title = text != null && !string.IsNullOrEmpty(text.title) ? text.title : fallback;
            string line = text != null ? text.line : "";
            string kicker = text != null ? text.kicker : "";
            string chip = text != null && !string.IsNullOrEmpty(text.chip) ? text.chip : title;
            if (poster) Post(title, line, at, -1); // the railway keeps its own "Train coming" line
            if (hud == null) hud = FindAnyObjectByType<HudController>();
            if (hud != null && hud.Minimap != null) hud.Minimap.Ping(at);
            var director = CineDirector.Current;
            bool first = !shown;
            shown = true;
            if (director == null) return;
            if (first && CineSettings.Auto && !MatchLaunch.Tutorial && !MatchLaunch.Guided && !director.Playing && director.PlayMapEvent(kicker, title, line, at))
            {
                ScenesStarted++;
                return;
            }
            if (director.Moments != null && director.Moments.MapEvent(at, chip, kicker, title, line) != null) CardsOffered++;
        }

        void Paid(MapEventLog e)
        {
            var text = CineData.File.MapEvent(id);
            int me = runner.HumanPlayer;
            string line = text == null ? "" : e.Owner < 0 ? text.nobodyLine : e.Owner == me ? text.wonLine : text.lostLine;
            Post(e.Owner < 0 ? "The payroll rode on" : e.Owner == me ? "Payroll taken" : "Payroll lost", (line ?? "").Replace("{gold}", e.Damage.ToString()), WorldSpace.FromMilli(e.At), e.Owner);
        }

        void Post(string title, string sub, Vector3 at, int side)
        {
            LastAnnounced = title;
            var events = MatchEvents.Current;
            if (events != null) events.Post(new MatchEvent { Kind = EventKind, Side = side, HeroDef = -1, Text = title, Sub = sub, At = at, AskItem = -1, AskBuilding = -1, AskUnit = -1 });
        }
    }
}
