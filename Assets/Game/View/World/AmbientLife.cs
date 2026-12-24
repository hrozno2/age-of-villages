using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Cheap ambient life around wherever the camera looks, view only: dust motes drifting in the light, a few
    /// tumbleweeds bowling along on the breeze, and buzzards circling high overhead. Fixed counts per graphics level
    /// (terrain.json), reused forever. It also brings in the desert's dressing (<see cref="DesertScape"/>) and its
    /// smaller life (<see cref="DesertLife"/>).
    /// </summary>
    public sealed class AmbientLife : MonoBehaviour
    {
        const int MaxTumbleweeds = 8, MaxBirds = 8;
        int Tumbleweeds = 4, Birds = 5;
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
        ParticleSystem motes;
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
                weeds[i].Born = ViewClock.Time + i * 3.5f;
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
                    Radius = 5f + Noise.Hash(i, 1, 5101) * 5f, Angle = Noise.Hash(i, 2, 5101) * 6.28f,
                    Speed = (0.18f + Noise.Hash(i, 3, 5101) * 0.12f) * (i % 2 == 0 ? 1f : -1f),
                    Height = 8f + Noise.Hash(i, 4, 5101) * 4f, Flap = Noise.Hash(i, 5, 5101) * 6f,
                };
                birds[i].Center = new Vector3(40f + i * 12f, 0f, 70f - i * 9f);
            }
            motes = Motes(transform, art.SoftGlow);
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

            if (motes != null) motes.transform.position = focus + Vector3.up * 1.5f;

            for (int i = 0; i < Tumbleweeds; i++)
            {
                ref var w = ref weeds[i];
                if (now < w.Born) continue;
                if (w.Life < 0f || now - w.Born > w.Life)
                {
                    // A new one, upwind of the view, on open ground.
                    var start = focus - Wind * (10f + Noise.Hash(i, Time.frameCount, 5201) * 6f)
                                + new Vector3(-Wind.z, 0, Wind.x) * ((Noise.Hash(i, Time.frameCount, 5202) - 0.5f) * 22f);
                    int tx = Mathf.FloorToInt(start.x), tz = Mathf.FloorToInt(start.z);
                    if (!map.InBounds(tx, tz) || map.At(tx, tz) == Terrain.Forest)
                    {
                        w.T.gameObject.SetActive(false);
                        w.Born = now + 2f;
                        w.Life = -1f;
                        continue;
                    }
                    w.Pos = start;
                    w.Born = now;
                    w.Life = 9f + Noise.Hash(i, tx, 5203) * 5f;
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
                int cx = Mathf.FloorToInt(w.Pos.x), cz = Mathf.FloorToInt(w.Pos.z);
                if (!map.InBounds(cx, cz) || map.At(cx, cz) == Terrain.Forest) w.Life = Mathf.Min(w.Life, age + 0.8f);
            }

            for (int i = 0; i < Birds; i++)
            {
                ref var b = ref birds[i];
                // Each flock keeps loosely near the view, drifting its circle centre after the camera.
                var want = focus + new Vector3((i - 2) * 6f, 0f, (i % 3 - 1) * 7f);
                b.Center = Vector3.Lerp(b.Center, want, 1f - Mathf.Exp(-dt * 0.08f));
                b.Angle += b.Speed * dt;
                var p = b.Center + new Vector3(Mathf.Cos(b.Angle), 0f, Mathf.Sin(b.Angle)) * b.Radius;
                p.y = b.Height + Mathf.Sin(now * 0.4f + i) * 0.6f;
                var tangent = new Vector3(-Mathf.Sin(b.Angle), 0f, Mathf.Cos(b.Angle)) * Mathf.Sign(b.Speed);
                b.T.localPosition = p;
                b.T.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0f, 0f, -14f * Mathf.Sign(b.Speed));
                // Long glides with a few slow beats now and then.
                float beat = Mathf.Repeat(now * 0.25f + b.Flap, 1f) < 0.25f ? Mathf.Sin(now * 9f + b.Flap) * 28f : 6f;
                b.LeftWing.localRotation = Quaternion.Euler(0f, 0f, -beat);
                b.RightWing.localRotation = Quaternion.Euler(0f, 0f, beat);
            }
        }

        // Specks of sunlit dust hanging in the air around the view.
        static ParticleSystem Motes(Transform parent, Material glow)
        {
            var go = new GameObject("Dust motes");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new Color(1f, 0.86f, 0.6f, 0.5f);
            var emission = ps.emission;
            emission.rateOverTime = 11f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 3f, 26f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.06f);
            vel.z = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = glow;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }
}
