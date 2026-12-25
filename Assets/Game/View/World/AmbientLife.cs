using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Cheap ambient life, view only, and little of it: now and then a tumbleweed bowls through a desert's picture, and a few
    /// buzzards each circle wide over a wild place of their own, so they come into the picture and leave it by themselves.
    /// Counts per graphics level and pauses are in terrain.json. It also brings in the desert's dressing
    /// (<see cref="DesertScape"/>) and its smaller life (<see cref="DesertLife"/>).
    /// </summary>
    public sealed class AmbientLife : MonoBehaviour
    {
        const int MaxTumbleweeds = 2, MaxBirds = 3;
        const float Apart = 40f; // tiles from a buzzard's place to either town and to the next buzzard's
        int Tumbleweeds, Birds;
        Vector3 Wind = new Vector3(0.85f, 0f, 0.35f).normalized;

        struct Weed
        {
            public Transform T;
            public Vector3 Pos;
            public float Born, Life, Speed, Spin, Size;
        }

        struct Bird
        {
            public Transform T, LeftWing, RightWing;
            public Vector3 Center;
            public float Radius, Angle, Speed, Height, Flap;
        }

        MatchRunner runner;
        RtsCamera rts;
        readonly Weed[] weeds = new Weed[MaxTumbleweeds];
        readonly Bird[] birds = new Bird[MaxBirds];
        MapDef flownOver;
        Mesh weedMesh, birdBody, birdWing;
        bool built;

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            if (GetComponent<DesertScape>() == null) gameObject.AddComponent<DesertScape>();
            if (GetComponent<DesertLife>() == null) gameObject.AddComponent<DesertLife>();
        }

        void Start() { Build(); }

        void OnDestroy()
        {
            if (weedMesh != null) Destroy(weedMesh);
            if (birdBody != null) Destroy(birdBody);
            if (birdWing != null) Destroy(birdWing);
        }

        void Build()
        {
            if (built) return;
            built = true;
            var tune = TerrainDetail.Tuning;
            Tumbleweeds = Mathf.Clamp(tune.tumbleweeds, 0, MaxTumbleweeds);
            Birds = Mathf.Clamp(tune.buzzards, 0, MaxBirds);
            Wind = TerrainTuning.Current.Wind;
            var art = ViewArt.Require();
            var k = new MeshKit();
            // A tumbleweed: a ball of dry twigs, each a chord from one spot on it to another not far off.
            for (int i = 0; i < 70; i++)
            {
                Vector3 a = Spot(i, 5211), b = (a + Spot(i, 5212) * 1.2f).normalized;
                k.Beam(a * 0.31f, b * 0.31f, 0.02f, i % 3 == 0 ? Swatch.Bark : Swatch.Hay);
            }
            weedMesh = k.ToMesh("Tumbleweed");
            k.Clear();
            BuzzardBody(k);
            birdBody = k.ToMesh("Buzzard");
            k.Clear();
            BuzzardWing(k);
            birdWing = k.ToMesh("Buzzard wing");

            for (int i = 0; i < Tumbleweeds; i++)
            {
                var go = MeshObject("Tumbleweed", weedMesh, art.TravelMaterial, true);
                weeds[i].T = go.transform;
                weeds[i].Life = -1f;
                weeds[i].Born = ViewClock.Time + i * TerrainTuning.Current.tumbleweedRest;
                go.SetActive(false);
            }
            for (int i = 0; i < Birds; i++)
            {
                var go = MeshObject("Buzzard", birdBody, art.TravelMaterial, true);
                var lw = MeshObject("Wing", birdWing, art.TravelMaterial, true).transform;
                var rw = MeshObject("Wing", birdWing, art.TravelMaterial, true).transform;
                lw.SetParent(go.transform, false); rw.SetParent(go.transform, false);
                go.transform.localScale = Vector3.one * 0.8f; // they pass between the camera and the town
                lw.localPosition = new Vector3(-0.05f, 0.02f, 0f); lw.localScale = new Vector3(-1f, 1f, 1f);
                rw.localPosition = new Vector3(0.05f, 0.02f, 0f);
                birds[i] = new Bird
                {
                    T = go.transform, LeftWing = lw, RightWing = rw,
                    Radius = 16f + Noise.Hash(i, 1, 5101) * 4f, Angle = Noise.Hash(i, 2, 5101) * 6.28f,
                    Speed = (0.12f + Noise.Hash(i, 3, 5101) * 0.03f) * (i % 2 == 0 ? 1f : -1f),
                    Height = 7f + Noise.Hash(i, 4, 5101) * 2f, Flap = Noise.Hash(i, 5, 5101) * 6f,
                };
            }
        }

        // Every buzzard gets a camp of the wild's creatures to circle over, well away from the towns and the other buzzards.
        void Settle(MapDef map)
        {
            flownOver = map;
            int n = 0;
            for (int c = 0; map.Camps != null && c < map.Camps.Length && n < Birds; c++)
            {
                var at = WorldSpace.TileCenter(map.Camps[c].Pos);
                bool wild = true;
                foreach (var hall in map.TownHalls) wild &= Vector3.Distance(at, WorldSpace.TileCenter(hall)) > Apart;
                for (int i = 0; i < n; i++) wild &= Vector3.Distance(at, birds[i].Center) > Apart;
                if (wild) birds[n++].Center = at;
            }
            for (int i = 0; i < Birds; i++) birds[i].T.gameObject.SetActive(i < n);
        }

        // A spot on a ball one wide, the same every time.
        static Vector3 Spot(int i, int salt)
        {
            float y = Noise.Hash(i, 1, salt) * 2f - 1f, a = Noise.Hash(i, 2, salt) * Mathf.PI * 2f, r = Mathf.Sqrt(1f - y * y);
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }

        /// <summary>A buzzard's dark body and fanned tail, for the match and the title scene.</summary>
        internal static void BuzzardBody(MeshKit k)
        {
            k.Blob(Vector3.zero, new Vector3(0.075f, 0.06f, 0.2f), 6, 3, Swatch.FeltBlack);
            k.Quad(new Vector3(-0.03f, 0f, -0.14f), new Vector3(0.03f, 0f, -0.14f), new Vector3(0.09f, 0.01f, -0.34f), new Vector3(-0.09f, 0.01f, -0.34f), Swatch.FeltBlack, 0f, 1f, true); // a fanned tail
        }

        /// <summary>Its right wing, from the shoulder; mirrored for the left.</summary>
        internal static void BuzzardWing(MeshKit k)
        {
            // Raised to the wrist, then swept back to three finger feathers: the shallow V a buzzard soars on, not a plane's straight wing.
            k.Quad(new Vector3(0f, 0f, -0.12f), new Vector3(0f, 0f, 0.1f), new Vector3(0.4f, 0.13f, 0.17f), new Vector3(0.42f, 0.12f, -0.13f), Swatch.FeltBlack, 0f, 1f, true);
            k.Quad(new Vector3(0.42f, 0.12f, -0.13f), new Vector3(0.4f, 0.13f, 0.17f), new Vector3(0.74f, 0.1f, 0.05f), new Vector3(0.72f, 0.1f, -0.16f), Swatch.FeltBlack, 0f, 1f, true);
            for (int i = 0; i < 3; i++)
            {
                float z = 0.02f - i * 0.075f;
                k.Quad(new Vector3(0.72f, 0.1f, z - 0.03f), new Vector3(0.72f, 0.1f, z + 0.03f), new Vector3(1f - i * 0.06f, 0.15f, z - 0.1f - i * 0.05f), new Vector3(0.99f - i * 0.06f, 0.15f, z - 0.13f - i * 0.05f), Swatch.FeltBlack, 0f, 1f, true);
            }
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        void LateUpdate()
        {
            if (!built) return;
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (rts == null) rts = FindAnyObjectByType<RtsCamera>();
            var focus = rts != null ? rts.Focus : new Vector3(64f, 0f, 64f);
            float now = ViewClock.Time, dt = ViewClock.Delta;
            var map = m.State.Map;
            if (map != flownOver) Settle(map);
            // To the side the picture reaches a little less far than this: a weed rolls in from beyond it and out again.
            float camera = rts != null ? rts.Height : RtsCamera.HomeHeight, reach = camera * 1.15f;

            for (int i = 0; i < Tumbleweeds; i++)
            {
                ref var w = ref weeds[i];
                if (w.Life >= 0f && now - w.Born > w.Life)
                {
                    // Gone: nothing for a good while before the next one.
                    w.T.gameObject.SetActive(false);
                    w.Life = -1f;
                    w.Born = now + TerrainTuning.Current.tumbleweedRest * (0.5f + Noise.Hash(i, Time.frameCount, 5201));
                }
                if (now < w.Born) continue;
                if (w.Life < 0f)
                {
                    // A new one, upwind and out of the picture.
                    var start = focus - Wind * reach + new Vector3(-Wind.z, 0, Wind.x) * ((Noise.Hash(i, Time.frameCount, 5202) - 0.5f) * 22f);
                    if (!MapLook.Of(map).Desert || Wooded(map, start)) { w.Born = now + 2f; continue; }
                    int tx = Mathf.FloorToInt(start.x), tz = Mathf.FloorToInt(start.z);
                    w.Pos = start;
                    w.Born = now;
                    w.Life = float.MaxValue;
                    w.Speed = 1.6f + Noise.Hash(i, tz, 5204) * 1.2f;
                    w.Size = 0.8f + Noise.Hash(tx, tz, 5205) * 0.5f;
                    w.Spin = 0f;
                    w.T.gameObject.SetActive(true);
                }
                float age = now - w.Born;
                float gust = 0.75f + 0.5f * Mathf.Sin(age * 1.3f + i);
                w.Pos += Wind * (w.Speed * gust * dt);
                w.Spin += w.Speed * gust * dt / (0.32f * w.Size) * Mathf.Rad2Deg;
                float bounce = Mathf.Abs(Mathf.Sin(age * 3.1f + i)) * 0.35f * gust;
                float grow = Mathf.Clamp01(age / 0.6f) * Mathf.Clamp01((w.Life - age) / 0.8f);
                var p = w.Pos;
                p.y = WorldGround.Height(p.x, p.z) + 0.3f * w.Size + bounce;
                w.T.localPosition = p;
                w.T.localRotation = Quaternion.AngleAxis(w.Spin, new Vector3(Wind.z, 0f, -Wind.x));
                w.T.localScale = Vector3.one * (w.Size * grow);
                // Caught in the trees, or out of the picture.
                if (Wooded(map, w.Pos) || (w.Pos - focus).sqrMagnitude > 1.7f * reach * reach) w.Life = Mathf.Min(w.Life, age + 0.8f);
            }

            for (int i = 0; i < Birds; i++)
            {
                ref var b = ref birds[i];
                b.Angle += b.Speed * dt;
                var p = b.Center + new Vector3(Mathf.Cos(b.Angle), 0f, Mathf.Sin(b.Angle)) * b.Radius;
                // High up, but never nearer the lens than half the camera's height.
                p.y = Mathf.Min(b.Height + Mathf.Sin(now * 0.4f + i) * 0.6f, camera * 0.45f);
                var tangent = new Vector3(-Mathf.Sin(b.Angle), 0f, Mathf.Cos(b.Angle)) * Mathf.Sign(b.Speed);
                b.T.localPosition = p;
                b.T.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, -14f * Mathf.Sign(b.Speed));
                // Long glides with a few slow beats now and then.
                float beat = Mathf.Repeat(now * 0.25f + b.Flap, 1f) < 0.25f ? Mathf.Sin(now * 9f + b.Flap) * 28f : 6f;
                b.LeftWing.localRotation = Quaternion.Euler(0f, 0f, -beat);
                b.RightWing.localRotation = Quaternion.Euler(0f, 0f, beat);
            }
        }

        static bool Wooded(MapDef map, Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            return map.InBounds(x, z) && map.At(x, z) == Terrain.Forest;
        }
    }
}
