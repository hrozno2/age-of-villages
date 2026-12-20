using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Terrain = AgeOfVillages.Sim.Terrain;
using WheelEvent = AgeOfVillages.Sim.WheelEvent;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Content wave, on the map (it only reads the match). Ironhorse Cut: an unbroken railway down every lane from hall
    /// to hall, on ballast, over the wash on trussed trestles, with signal posts, and the Night Freight that runs it;
    /// the bed it is whistled for flashes. The Wheelhouse: the gambling hall's boarded floor with the wheel of chance
    /// laid into it, two great paddle wheels in the pond that spin to the event drawn, playing cards by the suit
    /// groves, and what each event shows. Any map: fires in the Braziers, sparks on a struck Lightning Rod and over
    /// fords that a storm has made live. The scenery is a few merged meshes built once per map; the rest is two quad
    /// batches and a fixed set of cars, so nothing is allocated per frame.
    /// </summary>
    public sealed class FrontierView : MonoBehaviour
    {
        /// <summary>Half the width between the rails, the ballast's top and foot, and the rails' height, in tiles.</summary>
        const float HalfGauge = 0.42f, BedTop = 0.9f, BedFoot = 1.45f, BedHigh = 0.07f, RailHigh = 0.2f, OnDeck = 0.09f;
        const float CarStep = 2.45f, WheelRadius = 2.7f, HubHeight = 3.35f, SpinSeconds = 4.5f;

        MatchRunner runner;
        Camera cam;
        MapDef builtMap;
        object builtMatch;
        readonly List<GameObject> built = new List<GameObject>();
        readonly List<Object> owned = new List<Object>();
        QuadBatch glow, ground;
        bool glowDrawn, groundDrawn;

        // Ironhorse Cut: each lane's rail line as points a tile apart from player 0's hall, and its lamps.
        Vector3[][] line;
        readonly List<Vector4> lamps = new List<Vector4>(); // xyz, lane
        Transform[] cars;
        ParticleSystem smoke;

        // The Wheelhouse: the turning wheels, what they show and the lanterns on the rail.
        readonly List<Transform> wheels = new List<Transform>();
        readonly List<Vector3> lanterns = new List<Vector3>();
        int seenSpins; float spinFrom, spinTo, spinStart = -99f;

        // Any map: the fords' tiles and the last blasts and sparks.
        readonly List<Vector3> fords = new List<Vector3>();
        struct Burst { public Vector3 At; public float Start; public bool Spark; }
        readonly Burst[] bursts = new Burst[24];
        int nextBurst, seenEvents;

        /// <summary>For tests: rail line length laid (tiles), freight cars on the map and the great wheels.</summary>
        public float RailLength { get; private set; }
        public int CarsShown { get; private set; }
        public int Wheels { get { return wheels.Count; } }

        /// <summary>True on a map whose lanes are rail beds.</summary>
        public static bool Railed(MapDef map) { return map != null && map.Features != null && map.Features.Shape == MapLayout.IronhorseCut; }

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
            var r = FindAnyObjectByType<MatchRunner>();
            if (r != null && r.GetComponent<FrontierView>() == null) r.gameObject.AddComponent<FrontierView>();
        }

        void Awake() { runner = GetComponent<MatchRunner>(); }

        void OnDestroy() { Clear(); }

        void Clear()
        {
            for (int i = 0; i < built.Count; i++) if (built[i] != null) Destroy(built[i]);
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            built.Clear(); owned.Clear(); lamps.Clear(); wheels.Clear(); lanterns.Clear(); fords.Clear();
            line = null; cars = null; smoke = null; RailLength = 0f; CarsShown = 0;
        }

        void Rebuild(Match m)
        {
            var s = m.State; var map = s.Map;
            builtMatch = m;
            seenEvents = s.Frontier.Total;
            for (int i = 0; i < bursts.Length; i++) bursts[i].Start = -99f;
            seenSpins = s.Frontier.Wheel.Spins;
            spinTo = spinFrom = WedgeAngle(s.Frontier.Wheel.Event);
            spinStart = -99f;
            if (ReferenceEquals(builtMap, map) && builtMap != null) return;
            Clear();
            builtMap = map;
            var art = ViewArt.Require();
            if (glow == null)
            {
                glow = new QuadBatch("Frontier lights", transform, art.SoftGlow);
                ground = new QuadBatch("Frontier ground", transform, art.Overlay);
            }
            if (map.Features == null) return;
            for (int i = 0; i < map.Tiles.Length; i++)
                if (map.Tiles[i] == Terrain.Ford) fords.Add(new Vector3(i % map.Width + 0.5f, 0.12f, i / map.Width + 0.5f));
            if (Railed(map)) { BuildRailway(s, art); BuildTrain(art); }
            else if (map.Features.Shape == MapLayout.Wheelhouse) BuildWheelhouse(map, art);
        }

        GameObject Put(string name, Mesh mesh, ViewArt art, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = art.ModelMaterial;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            built.Add(go);
            return go;
        }

        // ---------------- Ironhorse Cut ----------------

        static bool Deck(MapDef map, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.z);
            return map.InBounds(x, y) && map.At(x, y) == Terrain.Bridge;
        }

        static Vector3 Side(Vector3[] w, int i)
        {
            var d = w[Mathf.Min(w.Length - 1, i + 1)] - w[Mathf.Max(0, i - 1)];
            d.y = 0f; d.Normalize();
            return new Vector3(d.z, 0f, -d.x); // to the right of the way along
        }

        void BuildRailway(MatchState s, ViewArt art)
        {
            var map = s.Map;
            line = new Vector3[map.Lanes.Length][];
            for (int l = 0; l < line.Length; l++)
            {
                float len = SupplyLine.LaneLength(s, l) / (float)Geo.Tile;
                int n = Mathf.Max(2, Mathf.CeilToInt(len) + 1);
                var w = line[l] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    // The corners of the lane drawn as curves: each point is the mean of the lane's points round it.
                    float a = len * i / (n - 1), reach = Mathf.Min(4f, Mathf.Min(a, len - a));
                    var sum = Vector3.zero;
                    for (int k = -2; k <= 2; k++) sum += WorldSpace.FromMilli(SupplyLine.PointAlong(s, 0, l, (long)((a + reach * k * 0.5f) * Geo.Tile), out _));
                    w[i] = sum / 5f;
                }
                for (int i = 0; i < n; i++) w[i].y = Deck(map, w[i]) ? OnDeck : Deck(map, w[Mathf.Max(0, i - 1)]) || Deck(map, w[Mathf.Min(n - 1, i + 1)]) ? OnDeck * 0.5f : 0f;
                RailLength += len;
                var k2 = new MeshKit();
                Track(k2, map, w, l);
                var mesh = k2.ToMesh("Railway " + l);
                owned.Add(mesh);
                Put("Railway " + l, mesh, art, GameSettings.Quality > 0);
            }
            // The wrecked work train: three cars off the rails by the tie yard.
            if (map.Features.Points != null)
                for (int i = 0; i < map.Features.Points.Length; i++)
                {
                    if (map.Features.Points[i].Id != "workTrain") continue;
                    var at = WorldSpace.TileCenter(map.Features.Points[i].Pos);
                    for (int c = 0; c < 2; c++)
                    {
                        var mesh = PlaceholderModels.NightCar(c);
                        owned.Add(mesh);
                        var go = Put("Wrecked car", mesh, art, true);
                        go.transform.localPosition = at + new Vector3(c * 2.6f - 1.2f, c == 0 ? -0.1f : 0.45f, c * 1.1f - 0.4f);
                        go.transform.localRotation = Quaternion.Euler(0f, c * 70f + 20f, c == 0 ? 11f : 78f);
                    }
                }
        }

        void Track(MeshKit k, MapDef map, Vector3[] w, int lane)
        {
            int n = w.Length;
            // Ballast: one sheet a piece, each piece's edge the next one's, so the bed has no seam. (The swatch's shade runs across the bed, not along it, or every piece would show.)
            for (int i = 0; i + 1 < n; i++)
            {
                if (w[i].y >= OnDeck && w[i + 1].y >= OnDeck) continue;
                var a = w[i]; var b = w[i + 1]; a.y = b.y = 0f;
                var sa = Side(w, i); var sb = Side(w, i + 1);
                var up = Vector3.up * BedHigh; var lo = Vector3.up * 0.012f;
                k.Quad(a + sa * BedTop + up, a - sa * BedTop + up, b - sb * BedTop + up, b + sb * BedTop + up, Swatch.Rock);
                k.Quad(b - sb * BedFoot + lo, b - sb * BedTop + up, a - sa * BedTop + up, a - sa * BedFoot + lo, Swatch.RockDark);
                k.Quad(a + sa * BedFoot + lo, a + sa * BedTop + up, b + sb * BedTop + up, b + sb * BedFoot + lo, Swatch.RockDark);
            }
            // Ties, then the rails: a ribbon with a top and two sides, joined end to end.
            float len = 0f;
            for (int i = 0; i + 1 < n; i++) len += (w[i + 1] - w[i]).magnitude;
            float step = len / Mathf.Max(1, Mathf.RoundToInt(len / 0.78f)), next = step * 0.5f, run = 0f;
            for (int i = 0; i + 1 < n; i++)
            {
                var d = w[i + 1] - w[i];
                float m = d.magnitude;
                for (; next <= run + m; next += step)
                {
                    float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    k.Push(Vector3.Lerp(w[i], w[i + 1], (next - run) / Mathf.Max(1e-4f, m)), yaw + (Noise.Hash((int)(next * 10f), lane, 8301) - 0.5f) * 5f);
                    k.Block(new Vector3(0f, BedHigh - 0.01f, 0f), new Vector3(1.5f, 0.07f, 0.26f), Swatch.TimberDark, Swatch.Timber);
                    k.Pop();
                }
                run += m;
            }
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i + 1 < n; i++)
                {
                    var sa = Side(w, i); var sb = Side(w, i + 1);
                    var a = w[i] + sa * (side * HalfGauge); var b = w[i + 1] + sb * (side * HalfGauge);
                    var hi = Vector3.up * RailHigh; var lo = Vector3.up * BedHigh;
                    const float t = 0.05f;
                    k.Quad(a - sa * t + hi, b - sb * t + hi, b + sb * t + hi, a + sa * t + hi, Swatch.IceStone);
                    k.Quad(a - sa * t + lo, b - sb * t + lo, b - sb * t + hi, a - sa * t + hi, Swatch.Iron);
                    k.Quad(a + sa * t + hi, b + sb * t + hi, b + sb * t + lo, a + sa * t + lo, Swatch.Iron);
                }
            // A buffer stop at each end, by the halls.
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : n - 1;
                var s = Side(w, i);
                var p = w[i];
                for (int side = -1; side <= 1; side += 2) k.Beam(p + s * (side * HalfGauge), p + s * (side * HalfGauge) + Vector3.up * 0.62f, 0.14f, Swatch.TimberDark);
                k.Beam(p - s * 0.75f + Vector3.up * 0.55f, p + s * 0.75f + Vector3.up * 0.55f, 0.2f, Swatch.Brick);
            }
            // Trestles: a trussed timber railing down both outer edges of the deck, standing in the wash.
            for (int i = 1; i < n; i++)
            {
                if (w[i].y < OnDeck || w[i - 1].y >= OnDeck) continue;
                int j = i;
                while (j + 1 < n && w[j + 1].y >= OnDeck) j++;
                for (int side = -1; side <= 1; side += 2)
                {
                    var s = Side(w, i) * (side * 3.95f);
                    for (int q = i - 1; q <= j; q += 2)
                    {
                        var a = w[q] + s; var b = w[Mathf.Min(n - 1, Mathf.Min(j + 1, q + 2))] + s;
                        a.y = b.y = 0f;
                        var up = Vector3.up * 0.85f;
                        k.Beam(a, a + up * 1.15f, 0.16f, Swatch.TimberDark);
                        k.Beam(a + up, b + up, 0.12f, Swatch.Timber);
                        k.Beam(a, b + up, 0.08f, Swatch.Timber);
                        k.Beam(b, a + up, 0.08f, Swatch.Timber);
                        if (q + 2 > j) k.Beam(b, b + up * 1.15f, 0.16f, Swatch.TimberDark);
                    }
                }
                i = j;
            }
            // Signal posts every so often, and what a railway leaves beside its line: tie stacks, coal, mile stones.
            for (int i = 14; i < n - 13; i += 13)
            {
                var s = Side(w, i);
                int side = (i / 13) % 2 == 0 ? 1 : -1;
                var foot = w[i] + s * (side * 2.1f);
                foot.y = 0f;
                if (Clear(map, foot))
                {
                    k.Beam(foot, foot + Vector3.up * 1.9f, 0.1f, Swatch.TimberDark);
                    k.Push(foot + Vector3.up * 1.72f, Mathf.Atan2(s.x, s.z) * Mathf.Rad2Deg);
                    k.Block(new Vector3(0f, -0.06f, -side * 0.3f), new Vector3(0.05f, 0.15f, 0.6f), Swatch.Brick, Swatch.Canvas);
                    k.Pop();
                    k.Cylinder(foot + Vector3.up * 1.3f, 0.09f, 0.09f, 0.2f, 6, Swatch.Iron, Swatch.Iron);
                    lamps.Add(new Vector4(foot.x, 1.42f, foot.z, lane));
                }
                var p = w[i] - s * (side * (2.7f + Noise.Hash(i, lane, 8302)));
                p.y = 0f;
                if (!Clear(map, p) || !Clear(map, p + Vector3.right * 0.8f)) continue;
                float yaw = Mathf.Atan2(s.x, s.z) * Mathf.Rad2Deg + 90f;
                float pick = Noise.Hash(i, lane, 8303);
                k.Push(p, yaw);
                if (pick < 0.45f)
                    for (int row = 0; row < 3; row++)
                        for (int c = 0; c < 3 - row / 2; c++)
                            k.Block(new Vector3((row % 2 == 0 ? c - 1f : 0f) * 0.26f, row * 0.13f, row % 2 == 0 ? 0f : (c - 1f) * 0.3f), row % 2 == 0 ? new Vector3(0.22f, 0.13f, 1.2f) : new Vector3(1.0f, 0.13f, 0.22f), Swatch.TimberDark, Swatch.Timber);
                else if (pick < 0.8f)
                    for (int c = 0; c < 6; c++) k.Blob(new Vector3(Noise.Hash(i, c, 8304) - 0.5f, 0.08f, Noise.Hash(i, c, 8305) - 0.5f), new Vector3(0.36f, c < 2 ? 0.42f : 0.24f, 0.34f), 6, 3, Swatch.FeltBlack, 0.3f, i + c);
                else
                    k.Taper(Vector3.zero, new Vector2(0.34f, 0.2f), new Vector2(0.26f, 0.16f), 0.6f, Swatch.Canvas, Swatch.Canvas);
                k.Pop();
            }
        }

        // Open ground a small prop may stand on, off every tower.
        static bool Clear(MapDef map, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.z);
            if (!map.InBounds(x, y)) return false;
            var t = map.At(x, y);
            if (t != Terrain.Grass && t != Terrain.Dirt) return false;
            for (int i = 0; i < map.LaneTowers.Length; i++)
                if (Mathf.Abs(map.LaneTowers[i].Origin.X + 1f - p.x) < 2.2f && Mathf.Abs(map.LaneTowers[i].Origin.Y + 1f - p.z) < 2.2f) return false;
            for (int i = 0; i < map.TownHalls.Length; i++)
                if (Mathf.Abs(map.TownHalls[i].X + 1.5f - p.x) < 15f && Mathf.Abs(map.TownHalls[i].Y + 1.5f - p.z) < 15f) return false;
            return true;
        }

        void BuildTrain(ViewArt art)
        {
            var m = runner.Match;
            int count = 1 + Mathf.Max(1, Mathf.RoundToInt(m.Defs.frontier.freight.length / (float)Geo.Tile / CarStep) - 1);
            var engine = PlaceholderModels.NightEngine();
            owned.Add(engine);
            var kinds = new Mesh[3];
            for (int i = 0; i < 3; i++) owned.Add(kinds[i] = PlaceholderModels.NightCar(i));
            cars = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                var go = Put(i == 0 ? "Night Freight" : "Freight car " + i, i == 0 ? engine : kinds[(i - 1) % 3], art, true);
                go.SetActive(false);
                cars[i] = go.transform;
            }
            smoke = Smoke(cars[0], art.Soft);
        }

        static ParticleSystem Smoke(Transform loco, Material soft)
        {
            var go = new GameObject("Smoke");
            go.transform.SetParent(loco, false);
            go.transform.localPosition = new Vector3(0f, 2.2f, 1f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startLifetime = 2.4f; main.startSpeed = 0.9f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startColor = new Color(0.16f, 0.15f, 0.16f, 0.8f);
            main.gravityModifier = -0.05f;
            var emission = ps.emission; emission.rateOverTime = 26f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 10f; shape.radius = 0.1f;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        // A point this far along a lane's line from player 0's hall.
        Vector3 On(int lane, float share)
        {
            var w = line[lane];
            float f = Mathf.Clamp01(share) * (w.Length - 1);
            int i = Mathf.Min(w.Length - 2, (int)f);
            return Vector3.Lerp(w[i], w[i + 1], f - i);
        }

        void DrawFreight(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Freight;
            bool running = st.Phase == TrainPhase.Running, warned = st.Phase == TrainPhase.Warning;
            int shown = 0;
            if (running)
            {
                float len = SupplyLine.LaneLength(s, st.Lane) / (float)Geo.Tile;
                float front = (st.Front + (s.Winner == Winner.None ? d.frontier.freight.speed * runner.TickAlpha : 0f)) / Geo.Tile;
                for (int i = 0; i < cars.Length; i++)
                {
                    float at = front - 1.7f - i * CarStep - (i > 0 ? 0.45f : 0f);
                    bool show = at > 0f && at < len;
                    if (cars[i].gameObject.activeSelf != show) cars[i].gameObject.SetActive(show);
                    if (!show) continue;
                    shown++;
                    float f = at / len, e = 0.9f / len;
                    var a = On(st.Lane, st.From == 0 ? f + e : 1f - f - e); var b = On(st.Lane, st.From == 0 ? f - e : 1f - f + e);
                    var dir = a - b;
                    cars[i].localPosition = (a + b) * 0.5f + Vector3.up * RailHigh;
                    if (dir.sqrMagnitude > 1e-4f) cars[i].localRotation = Quaternion.LookRotation(dir, Vector3.up);
                }
                if (cars[0].gameObject.activeSelf)
                {
                    var fwd = cars[0].forward;
                    Light(cars[0].localPosition + Vector3.up * 1.6f + fwd * 1.6f, 1.5f, new Color32(255, 214, 130, 255));
                    Light(cars[0].localPosition + Vector3.up * 0.25f + fwd * 4f, 3.2f, new Color32(255, 190, 110, 110));
                }
            }
            else if (CarsShown > 0) for (int i = 0; i < cars.Length; i++) cars[i].gameObject.SetActive(false);
            CarsShown = shown;
            bool puff = running && shown > 0 && cars[0].gameObject.activeSelf;
            if (puff != smoke.isEmitting) { if (puff) smoke.Play(); else smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
            if (!running && !warned) return;
            // The bed it runs: lamps flash and a pulsing edge lies along both sides of the ballast, outside the towns.
            bool flash = (Mathf.FloorToInt(ViewClock.Time * 4f) & 1) == 0;
            var red = new Color32(255, 62, 34, 255);
            for (int i = 0; i < lamps.Count; i++)
                if ((int)lamps[i].w == st.Lane && flash) Light(new Vector3(lamps[i].x, lamps[i].y, lamps[i].z), 1.1f, red);
            var w = line[st.Lane];
            var edge = new Color32(236, 92, 44, (byte)(120f + 90f * Mathf.Abs(Mathf.Sin(ViewClock.Time * 5f))));
            for (int i = 12; i < w.Length - 13; i++)
            {
                var sa = Side(w, i) * 1.62f; var sb = Side(w, i + 1) * 1.62f;
                var up = Vector3.up * 0.06f;
                ground.GroundLine(w[i] + sa + up, w[i + 1] + sb + up, 0.14f, edge);
                ground.GroundLine(w[i] - sa + up, w[i + 1] - sb + up, 0.14f, edge);
            }
            groundDrawn = true;
        }

        /// <summary>The Night Freight on the minimap: the bed it is whistled for in ember, and the train over it.</summary>
        public static void DrawOnMinimap(Painter2D p, MatchState s, GameDefs d, Minimap map)
        {
            var st = s.Frontier.Freight;
            if (!st.On || st.Phase == TrainPhase.Idle) return;
            var w = s.Map.Lanes[st.Lane].Waypoints;
            p.lineCap = LineCap.Round;
            p.strokeColor = new Color(0.93f, 0.36f, 0.17f, 0.9f); p.lineWidth = 2.2f;
            p.BeginPath(); p.MoveTo(map.ToMinimap(WorldSpace.TileCenter(w[0])));
            for (int i = 1; i < w.Length; i++) p.LineTo(map.ToMinimap(WorldSpace.TileCenter(w[i])));
            p.Stroke();
            if (st.Phase != TrainPhase.Running) return;
            long len = SupplyLine.LaneLength(s, st.Lane);
            long hi = System.Math.Min(len, st.Front), lo = System.Math.Max(0, System.Math.Min(len, st.Front - (long)d.frontier.freight.length));
            var a = map.ToMinimap(WorldSpace.FromMilli(SupplyLine.PointAlong(s, st.From, st.Lane, lo, out _)));
            var b = map.ToMinimap(WorldSpace.FromMilli(SupplyLine.PointAlong(s, st.From, st.Lane, hi, out _)));
            p.strokeColor = new Color(0.08f, 0.05f, 0.03f, 0.95f); p.lineWidth = 6f;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            p.strokeColor = new Color(1f, 0.78f, 0.3f); p.lineWidth = 3f;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        // ---------------- The Wheelhouse ----------------

        // How far a great wheel is turned when this event's wedge is at the top.
        static float WedgeAngle(int e) { return e <= 0 ? 0f : (e - 1) * 360f / PlaceholderModels.WheelColors.Length; }

        static bool OnFloor(MapDef map, int x, int y) { return map.InBounds(x, y) && map.At(x, y) == Terrain.Salt; }

        void BuildWheelhouse(MapDef map, ViewArt art)
        {
            var k = new MeshKit();
            float cx = map.Width * 0.5f, cz = map.Height * 0.5f;
            int x0 = 0, x1 = map.Width;
            // The floor: boards laid a row a tile, broken into lengths, two tones of timber.
            for (int y = 0; y < map.Height; y++)
            {
                int a = -1;
                for (int x = x0; x <= x1; x++)
                {
                    bool on = OnFloor(map, x, y);
                    if (on && a < 0) a = x;
                    bool cut = a >= 0 && on && (x - a) >= 4 + (int)(Noise.Hash(x, y, 8311) * 5f);
                    if (a < 0 || (on && !cut)) continue;
                    float len = x - a;
                    k.Block(new Vector3(a + len * 0.5f, 0.0f, y + 0.5f), new Vector3(len - 0.05f, 0.05f, 0.95f), Swatch.TimberDark, Noise.Hash(a, y, 8312) < 0.5f ? Swatch.Plank : Swatch.Timber);
                    a = on ? x : -1;
                }
            }
            // The wheel of chance laid into it: twelve wedges between two brass rings.
            for (int i = 0; i < 12; i++)
            {
                for (int j = 0; j < 4; j++)
                {
                    float a0 = Wedge(i) + j * Mathf.PI / 24f, a1 = a0 + Mathf.PI / 24f;
                    Sector(k, cx, cz, a0, a1, 2.6f, 7.4f, 0.062f, PlaceholderModels.WheelColors[i % 6]);
                    Sector(k, cx, cz, a0, a1, 7.4f, 7.8f, 0.07f, Swatch.Brass);
                    Sector(k, cx, cz, a0, a1, 2.2f, 2.6f, 0.07f, Swatch.Brass);
                }
                float e = Wedge(i);
                var d = new Vector3(Mathf.Cos(e), 0f, Mathf.Sin(e));
                var s = new Vector3(-d.z, 0f, d.x) * 0.07f;
                var c = new Vector3(cx, 0.07f, cz);
                k.Quad(c + d * 2.6f + s, c + d * 7.4f + s, c + d * 7.4f - s, c + d * 2.6f - s, Swatch.Canvas, 0f, 1f, true);
            }
            // A white railing where the floor meets the pond, a lantern on every third post.
            int post = 0;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (!OnFloor(map, x, y)) continue;
                    if (Pond(map, x, y - 1)) Railing(k, new Vector3(x, 0, y), new Vector3(x + 1, 0, y), post++);
                    if (Pond(map, x, y + 1)) Railing(k, new Vector3(x + 1, 0, y + 1), new Vector3(x, 0, y + 1), post++);
                    if (Pond(map, x - 1, y)) Railing(k, new Vector3(x, 0, y + 1), new Vector3(x, 0, y), post++);
                    if (Pond(map, x + 1, y)) Railing(k, new Vector3(x + 1, 0, y), new Vector3(x + 1, 0, y + 1), post++);
                }
            // A lantern arch over both ends of each footbridge.
            for (int i = 0; i < 4; i++)
            {
                var d = i == 0 ? Vector3.forward : i == 1 ? Vector3.right : i == 2 ? Vector3.back : Vector3.left;
                var s = new Vector3(d.z, 0f, -d.x);
                for (int e = 0; e < 2; e++)
                {
                    var c = new Vector3(cx, 0f, cz) + d * (e == 0 ? 11.9f : 17.7f);
                    var top = c + Vector3.up * 2.9f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        k.Beam(c + s * (side * 2.25f), c + s * (side * 2.25f) + Vector3.up * 2.35f, 0.16f, Swatch.Paint);
                        k.Beam(c + s * (side * 2.25f) + Vector3.up * 2.3f, top, 0.13f, e == 0 ? Swatch.Brick : Swatch.Pine);
                        var lamp = c + s * (side * 2.25f) + Vector3.up * 2.45f;
                        k.Blob(lamp, Vector3.one * 0.14f, 6, 3, Swatch.Hay);
                        lanterns.Add(lamp);
                    }
                    k.Blob(top, Vector3.one * 0.17f, 6, 3, Swatch.Brass);
                }
            }
            // The two great wheels on their frames, standing in the pond.
            var mesh = PlaceholderModels.GreatWheel(WheelRadius);
            owned.Add(mesh);
            for (int i = 0; i < 2; i++)
            {
                var at = new Vector3(cx, 0f, cz) + (i == 0 ? new Vector3(-11f, 0f, 11f) : new Vector3(11f, 0f, -11f));
                for (int side = -1; side <= 1; side += 2)
                {
                    var z = Vector3.forward * (side < 0 ? -0.75f : 1.15f);
                    k.Beam(at + z + Vector3.left * 1.5f, at + z + Vector3.up * (HubHeight + 0.1f), 0.2f, Swatch.TimberDark);
                    k.Beam(at + z + Vector3.right * 1.5f, at + z + Vector3.up * (HubHeight + 0.1f), 0.2f, Swatch.TimberDark);
                    k.Beam(at + z + new Vector3(-0.85f, 1.45f, 0f), at + z + new Vector3(0.85f, 1.45f, 0f), 0.12f, Swatch.Timber);
                }
                k.Beam(at + new Vector3(0f, HubHeight, -0.95f), at + new Vector3(0f, HubHeight, 1.35f), 0.22f, Swatch.Iron);
                // The pointer, on a post behind the wheel and bent over its top.
                k.Beam(at + new Vector3(0f, HubHeight, 1.2f), at + new Vector3(0f, HubHeight + WheelRadius + 0.95f, 1.2f), 0.16f, Swatch.TimberDark);
                k.Beam(at + new Vector3(0f, HubHeight + WheelRadius + 0.9f, 1.2f), at + new Vector3(0f, HubHeight + WheelRadius + 0.9f, -0.35f), 0.14f, Swatch.TimberDark);
                var tip = at + new Vector3(0f, HubHeight + WheelRadius * 0.98f, -0.4f);
                k.Tri(tip, tip + new Vector3(-0.36f, 0.85f, 0f), tip + new Vector3(0.36f, 0.85f, 0f), Swatch.Brass);
                k.Tri(tip, tip + new Vector3(0.36f, 0.85f, 0f), tip + new Vector3(-0.36f, 0.85f, 0f), Swatch.Brass);
                var go = Put("Great wheel", mesh, art, true);
                go.transform.localPosition = at + Vector3.up * HubHeight;
                wheels.Add(go.transform);
            }
            // A playing card as tall as a house stands before each suit's grove.
            Card(k, map, new Vector3(34.5f, 0f, 57f), 0); Card(k, map, new Vector3(66.5f, 0f, 27f), 1); Card(k, map, new Vector3(8.5f, 0f, 88f), 2);
            Card(k, map, new Vector3(93.5f, 0f, 55.5f), 0); Card(k, map, new Vector3(61.5f, 0f, 86.5f), 1); Card(k, map, new Vector3(119.5f, 0f, 27f), 2);
            var built0 = k.ToMesh("Gambling hall");
            owned.Add(built0);
            Put("Gambling hall", built0, art, GameSettings.Quality > 0);
        }

        static float Wedge(int i) { return Mathf.PI * 0.5f - (i + 0.5f) * Mathf.PI / 6f; }

        static bool Pond(MapDef map, int x, int y) { return map.InBounds(x, y) && map.At(x, y) == Terrain.Water; }

        static void Sector(MeshKit k, float cx, float cz, float a0, float a1, float inner, float outer, float y, Swatch s)
        {
            var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            var c = new Vector3(cx, y, cz);
            k.Quad(c + d1 * inner, c + d1 * outer, c + d0 * outer, c + d0 * inner, s, 0.4f, 0.6f);
        }

        void Railing(MeshKit k, Vector3 a, Vector3 b, int i)
        {
            k.Beam(a, a + Vector3.up * 0.62f, 0.09f, Swatch.Paint);
            k.Beam(a + Vector3.up * 0.56f, b + Vector3.up * 0.56f, 0.07f, Swatch.Paint);
            k.Beam(a + Vector3.up * 0.3f, b + Vector3.up * 0.3f, 0.05f, Swatch.Paint);
            if (i % 3 != 0) return;
            k.Beam(a, a + Vector3.up * 1.15f, 0.08f, Swatch.TimberDark);
            k.Blob(a + Vector3.up * 1.22f, Vector3.one * 0.11f, 6, 3, Swatch.Hay);
            if (i % 6 == 0) lanterns.Add(a + Vector3.up * 1.22f);
        }

        static void Card(MeshKit k, MapDef map, Vector3 at, int suit)
        {
            // Beside the spot if something stands on it: the nearest open tile within five.
            for (int r = 0; r <= 5; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        var p = at + new Vector3(dx, 0f, dy);
                        if (!Clear(map, p) || !Clear(map, p + Vector3.left) || !Clear(map, p + Vector3.right)) continue;
                        Draw(k, p, suit);
                        return;
                    }
        }

        static void Draw(MeshKit k, Vector3 at, int suit)
        {
            k.Push(Matrix4x4.TRS(at, Quaternion.Euler(14f, suit * 9f - 9f, 0f), Vector3.one));
            k.Block(Vector3.zero, new Vector3(1.9f, 2.7f, 0.08f), Swatch.Canvas, Swatch.Canvas);
            k.Beam(new Vector3(0f, 0f, 0.9f), new Vector3(0f, 1.9f, 0.08f), 0.1f, Swatch.TimberDark);
            const float z = -0.055f;
            var ink = suit == 0 ? Swatch.FeltBlack : Swatch.Brick;
            var c = new Vector3(0f, 1.4f, z);
            if (suit == 1) k.Quad(c + Vector3.left * 0.5f, c + Vector3.up * 0.75f, c + Vector3.right * 0.5f, c + Vector3.down * 0.75f, ink);
            else
            {
                // A heart, or the same upside down on a stem.
                float up = suit == 2 ? 1f : -1f;
                for (int side = -1; side <= 1; side += 2)
                    k.Blob(c + new Vector3(side * 0.29f, up * 0.24f, 0f), new Vector3(0.34f, 0.34f, 0.03f), 10, 3, ink);
                if (suit == 2) k.Tri(c + new Vector3(-0.6f, 0.1f, -0.01f), c + new Vector3(0.6f, 0.1f, -0.01f), c + new Vector3(0f, -0.75f, -0.01f), ink);
                else
                {
                    k.Tri(c + new Vector3(-0.6f, -0.1f, -0.01f), c + new Vector3(0f, 0.75f, -0.01f), c + new Vector3(0.6f, -0.1f, -0.01f), ink);
                    k.Tri(c + new Vector3(-0.22f, -0.85f, -0.01f), c + new Vector3(0f, -0.2f, -0.01f), c + new Vector3(0.22f, -0.85f, -0.01f), ink);
                }
            }
            for (int e = -1; e <= 1; e += 2) k.Block(new Vector3(e * 0.72f, 1.35f + e * 1.05f, z), new Vector3(0.16f, 0.22f, 0.01f), ink, ink);
            k.Pop();
        }

        void DrawWheel(MatchState s, GameDefs d)
        {
            var st = s.Frontier.Wheel;
            float now = ViewClock.Time;
            if (st.Spins != seenSpins)
            {
                seenSpins = st.Spins;
                spinFrom = Mathf.Repeat(Angle(now), 360f);
                spinTo = WedgeAngle(st.Event) + 360f * 4f;
                spinStart = now;
            }
            var turn = Quaternion.Euler(0f, 0f, Angle(now));
            for (int i = 0; i < wheels.Count; i++) wheels[i].localRotation = turn;
            bool low = TownLife.Detail == GraphicsQuality.Level.Low;
            float flicker = 0.9f + 0.1f * Mathf.Sin(now * 7f);
            for (int i = 0; i < lanterns.Count; i += low ? 2 : 1) Light(lanterns[i], 0.85f, new Color32(255, 196, 104, (byte)(150f * flicker)));
            var e = WheelSystem.Now(s);
            if (e == WheelEvent.None) return;
            // The drawn event's two wedges of the floor glow.
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 3f);
            var tint = (Color32)Color.Lerp(Swatches.ColorOf(PlaceholderModels.WheelColors[(int)e - 1]), Color.white, 0.55f);
            tint.a = (byte)(70f + 110f * pulse);
            var c = new Vector3(s.Map.Width * 0.5f, 0.09f, s.Map.Height * 0.5f);
            for (int w = (int)e - 1; w < 12; w += 6)
                for (int j = 0; j < 4; j++)
                {
                    float a0 = Wedge(w) + j * Mathf.PI / 24f, a1 = a0 + Mathf.PI / 24f;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    ground.Quad(c + d1 * 2.6f, c + d1 * 7.4f, c + d0 * 7.4f, c + d0 * 2.6f, tint);
                }
            groundDrawn = true;
            switch (e)
            {
                case WheelEvent.SnakeEyes: // a pair of red dots over every tower that holds its fire
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i]; var bd = d.buildings[b.Def];
                        if (b.Hp <= 0 || bd.towerDamage <= 0 || !FogOfWar.SeesBuilding(b, bd)) continue;
                        var at = new Vector3(b.Origin.X + bd.width * 0.5f, 4.6f, b.Origin.Y + bd.height * 0.5f);
                        Light(at + Vector3.left * 0.35f, 0.5f, new Color32(255, 50, 40, 255)); Light(at + Vector3.right * 0.35f, 0.5f, new Color32(255, 50, 40, 255));
                    }
                    break;
                case WheelEvent.Gravecall: // a cold light about the risen
                    for (int i = 0; i < s.Units.Count; i++)
                        if (st.Risen.Contains(s.Units[i].Id) && !FogOfWar.Hides(s.Units[i].Owner, s.Units[i].Pos)) Light(WorldSpace.FromMilli(s.Units[i].Pos) + Vector3.up * 0.5f, 1.5f, new Color32(120, 235, 190, 120));
                    break;
                case WheelEvent.GoldRain: // flecks of gold falling through the view
                    if (low || cam == null) break;
                    var eye = cam.transform.position; var ahead = cam.transform.forward;
                    var mid = ahead.y < -0.1f ? eye - ahead * (eye.y / ahead.y) : eye;
                    for (int i = 0; i < 48; i++)
                    {
                        float fall = Mathf.Repeat(Noise.Hash(i, 1, 8321) * 9f - now * 2.4f, 9f);
                        Light(new Vector3(mid.x + (Noise.Hash(i, 2, 8321) - 0.5f) * 30f, fall, mid.z + (Noise.Hash(i, 3, 8321) - 0.5f) * 22f), 0.16f, new Color32(255, 205, 80, 230));
                    }
                    break;
            }
        }

        float Angle(float now)
        {
            float t = Mathf.Clamp01((now - spinStart) / SpinSeconds);
            t = 1f - (1f - t) * (1f - t) * (1f - t);
            return Mathf.Lerp(spinFrom, spinTo, t);
        }

        // ---------------- The storm answers ----------------

        void DrawStorm(MatchState s, GameDefs d)
        {
            int brazier = FrontierSystem.BrazierDef(s, d);
            float now = ViewClock.Time;
            if (brazier >= 0)
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b.Def != brazier || !b.Complete || b.Hp <= 0 || !FogOfWar.SeesBuilding(b, d.buildings[b.Def])) continue;
                    var at = new Vector3(b.Origin.X + 0.5f, 0.95f, b.Origin.Y + 0.5f);
                    float f = 0.85f + 0.15f * Mathf.Sin(now * 11f + b.Id) + 0.08f * Mathf.Sin(now * 23f + b.Id * 3);
                    Light(at, 0.8f * f, new Color32(255, 96, 22, 70));
                    Light(at, 0.36f * f, new Color32(255, 120, 34, 255));
                    // Three tongues that climb, shrink and redden.
                    for (int k = 0; k < 3; k++)
                    {
                        float up = Mathf.Repeat(now * 1.5f + k / 3f + b.Id * 0.37f, 1f);
                        var t = at + new Vector3(Mathf.Sin(now * 7f + k * 2.1f + b.Id) * 0.1f, 0.1f + up * 0.6f, Mathf.Cos(now * 6f + k * 2.7f) * 0.1f);
                        Light(t, 0.27f * (1f - up * 0.75f), new Color32(255, (byte)(190f - 110f * up), (byte)(70f - 50f * up), (byte)(255f - 120f * up)));
                    }
                    // Its warmth on the snow.
                    if (StormAnswers.BrazierUseful(s) && WeatherSystem.Active(s))
                        Pool(new Vector3(at.x, 0.05f, at.z), d.frontier.storm.brazier.radius / (float)Geo.Tile, new Color32(255, 150, 60, 34));
                }
            if (fords.Count == 0 || s.Weather == null || s.Weather.fordDamagePerSecond <= 0 || !WeatherSystem.Active(s)) return;
            // A few sparks at a time, hopping over the fords' water.
            int beat = Mathf.FloorToInt(now * 9f), count = Mathf.Min(40, 4 + fords.Count / 4);
            if (TownLife.Detail == GraphicsQuality.Level.Low) count /= 2;
            for (int i = 0; i < count; i++)
            {
                var p = fords[(int)(Noise.Hash(beat, i, 8331) * (fords.Count - 1))];
                p.x += Noise.Hash(beat, i, 8332) - 0.5f; p.z += Noise.Hash(beat, i, 8333) - 0.5f;
                Light(p, 0.3f + Noise.Hash(beat, i, 8334) * 0.5f, new Color32(150, 215, 255, 230));
            }
        }

        // A flat disc of light on the ground.
        void Pool(Vector3 c, float r, Color32 col)
        {
            for (int i = 0; i < 12; i++)
            {
                float a0 = i * Mathf.PI / 6f, a1 = a0 + Mathf.PI / 6f;
                var p0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r; var p1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
                ground.Quad(c, p1, p0, c, col);
            }
            groundDrawn = true;
        }

        // ---------------- Every frame ----------------

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.Defs.frontier == null) return;
            if (!ReferenceEquals(builtMatch, m) || !ReferenceEquals(builtMap, m.State.Map)) Rebuild(m);
            if (cam == null) cam = Camera.main;
            var s = m.State; var d = m.Defs;
            glow.Begin(); ground.Begin();
            bool glowWas = glowDrawn, groundWas = groundDrawn;
            glowDrawn = groundDrawn = false;
            if (line != null && cars != null) DrawFreight(s, d);
            if (wheels.Count > 0) DrawWheel(s, d);
            DrawStorm(s, d);
            DrawWells(s, d);
            DrawEvents(s);
            if (glowDrawn || glowWas) glow.End();
            if (groundDrawn || groundWas) ground.End();
        }

        // A ready well shines softly in its colour with sparks rising off it; one that is recharging is dark. A hero that
        // just used one, or drank a bottle, gets a burst in the same colour.
        void DrawWells(MatchState s, GameDefs d)
        {
            if (!s.Frontier.Wells.Live) return;
            float now = ViewClock.Time;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                var w = WellSystem.Of(s, d, b.Def);
                if (w == null || !WellSystem.Ready(d, b)) continue;
                var def = d.buildings[b.Def];
                if (!FogOfWar.SeesBuilding(b, def)) continue;
                var col = WellColor(w);
                var at = new Vector3(b.Origin.X + def.width * 0.5f, 0.06f, b.Origin.Y + def.height * 0.5f);
                Pool(at, def.width * 0.8f, new Color32(col.r, col.g, col.b, 46));
                for (int k = 0; k < 3; k++)
                {
                    float up = Mathf.Repeat(now * 0.45f + k / 3f + b.Id * 0.29f, 1f), a = k * 2.1f + b.Id;
                    Light(at + new Vector3(Mathf.Cos(a) * def.width * 0.45f, 0.2f + up * 1.5f, Mathf.Sin(a) * def.width * 0.45f), 0.16f * (1f - up * 0.6f), new Color32(col.r, col.g, col.b, (byte)(220f * (1f - up))));
                }
            }
            var f = s.Frontier;
            for (int n = Mathf.Max(f.Dropped, f.Total - 24); n < f.Total; n++)
            {
                var e = f.Events[n - f.Dropped];
                if ((e.Kind != FrontierEventKind.WellUsed && e.Kind != FrontierEventKind.BottleDrunk) || e.Lane >= s.Heroes.Length) continue;
                float t = (s.Tick - e.Tick) / 12f;
                var hero = HeroSystem.HeroUnit(s, s.Heroes[e.Lane]);
                if (t > 1f || hero == null || FogOfWar.Hides(hero.Owner, hero.Pos)) continue;
                var w = e.Kind == FrontierEventKind.WellUsed ? WellSystem.Of(s, d, e.B) : null;
                var col = w != null ? WellColor(w) : new Color32(255, 90, 80, 255);
                var at = new Vector3(hero.Pos.X / 1000f, 0.3f, hero.Pos.Y / 1000f);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f + t * 2.5f;
                    Light(at + new Vector3(Mathf.Cos(a) * 0.45f, t * 1.5f, Mathf.Sin(a) * 0.45f), 0.26f * (1f - t * 0.7f), new Color32(col.r, col.g, col.b, (byte)(255f * (1f - t))));
                }
            }
        }

        // Healing blue-green, bottles red, time gold, horses warm white, powder orange.
        static Color32 WellColor(WellDef w)
        {
            if (w.hpPercent != null && w.hpPercent.Count > 0) return new Color32(90, 225, 190, 255);
            if (w.bottleHpPercent != null && w.bottleHpPercent.Count > 0) return new Color32(255, 90, 80, 255);
            if (w.readyPercent != null && w.readyPercent.Count > 0) return new Color32(255, 214, 90, 255);
            if (w.speedPercent != null && w.speedPercent.Count > 0) return new Color32(235, 225, 205, 255);
            return new Color32(255, 150, 60, 255);
        }

        // Kegs going off in a Powder Night, and the lightning a Rod took.
        void DrawEvents(MatchState s)
        {
            var f = s.Frontier;
            if (seenEvents < f.Dropped) seenEvents = f.Dropped;
            float now = ViewClock.Time;
            for (; seenEvents < f.Total; seenEvents++)
            {
                var e = f.Events[seenEvents - f.Dropped];
                bool rod = e.Kind == FrontierEventKind.RodStruck;
                if ((!rod && e.Kind != FrontierEventKind.PowderBlast) || s.Tick - e.Tick > 10) continue;
                bursts[nextBurst] = new Burst { At = rod ? new Vector3(e.A + 0.5f, 2.9f, e.B + 0.5f) : new Vector3(e.A / 1000f, 0.4f, e.B / 1000f), Start = now, Spark = rod };
                nextBurst = (nextBurst + 1) % bursts.Length;
            }
            for (int i = 0; i < bursts.Length; i++)
            {
                float life = bursts[i].Spark ? 1.4f : 0.55f, t = (now - bursts[i].Start) / life;
                if (t < 0f || t >= 1f || !FogOfWar.Sees(bursts[i].At)) continue;
                if (bursts[i].Spark)
                {
                    int beat = Mathf.FloorToInt(now * 16f);
                    for (int k = 0; k < 5; k++)
                        Light(bursts[i].At + new Vector3(Noise.Hash(beat, k, 8341) - 0.5f, -2.4f * Noise.Hash(beat, k, 8342), Noise.Hash(beat, k, 8343) - 0.5f) * (1f - t * 0.5f), 0.7f * (1f - t) + 0.2f, new Color32(170, 225, 255, 255));
                    continue;
                }
                Light(bursts[i].At, Mathf.Lerp(0.9f, 2.3f, t), new Color32(255, 160, 60, (byte)(240f * (1f - t))));
                Light(bursts[i].At + Vector3.up * 0.2f, Mathf.Lerp(0.7f, 0.2f, t), new Color32(255, 240, 190, (byte)(255f * (1f - t))));
            }
        }

        void Light(Vector3 at, float size, Color32 col)
        {
            if (cam == null) return;
            glow.Billboard(at, cam.transform.right * size, cam.transform.up * size, col);
            glowDrawn = true;
        }
    }
}
