using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The desert's small motions around wherever the camera looks (view only, fixed pools, nothing allocated per
    /// frame): lizards darting between rests (instanced, one draw), dust devils wandering with the wind, dust drifting
    /// along the lanes, smoke and embers over the camps' fires, cloud shadows sliding over the ground (a global the
    /// ground shader reads), and heat shimmer over the far ground. Counts follow the graphics level. Added by AmbientLife
    /// alongside its tumbleweeds and buzzards.
    /// </summary>
    public sealed class DesertLife : MonoBehaviour
    {
        const int MaxLizards = 12, MaxDevils = 4;
        static readonly int CloudsId = Shader.PropertyToID("_AovClouds");

        struct Lizard
        {
            public Vector3 Pos;
            public float Heading, Timer, Speed, Size;
            public bool Darting, Live;
        }

        struct Devil
        {
            public ParticleSystem Ps;
            public Vector3 Pos, Drift;
            public float Born, Life;
        }

        MatchRunner runner;
        RtsCamera rts;
        DesertScape scape;
        TerrainLevelTuning tune;
        TerrainTuning tuning;
        Vector3 wind;
        readonly Lizard[] lizards = new Lizard[MaxLizards];
        readonly Matrix4x4[] lizardMatrices = new Matrix4x4[MaxLizards];
        readonly Devil[] devils = new Devil[MaxDevils];
        int lizardCount, devilCount;
        Mesh lizardMesh, hazeMesh;
        Material lizardMaterial, hazeMaterial;
        RenderParams lizardParams;
        ParticleSystem laneDust, smoke, embers, motes;
        GameObject haze;
        Vector2[] roads = new Vector2[0];
        float dustDebt, smokeDebt;
        Vector2 cloudOffset;
        bool built;

        /// <summary>For tests: live lizards and dust devils right now.</summary>
        public int LiveLizards { get; private set; }
        public int LiveDevils { get; private set; }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            scape = GetComponent<DesertScape>();
        }

        void Start() { Build(); }

        void OnEnable() { if (scape != null) scape.Built += OnScapeBuilt; }

        void OnDisable()
        {
            if (scape != null) scape.Built -= OnScapeBuilt;
            Shader.SetGlobalVector(CloudsId, Vector4.zero);
        }

        void OnDestroy()
        {
            if (lizardMesh != null) Destroy(lizardMesh);
            if (lizardMaterial != null) Destroy(lizardMaterial);
            if (hazeMesh != null) Destroy(hazeMesh);
            if (hazeMaterial != null) Destroy(hazeMaterial);
        }

        void OnScapeBuilt()
        {
            var v = FindAnyObjectByType<MapView>();
            roads = v != null && v.Roads != null ? v.Roads : new Vector2[0];
        }

        /// <summary>Sets up the pools for the current graphics level (tests call it again after forcing a level).</summary>
        public void Build()
        {
            tuning = TerrainTuning.Current;
            tune = TerrainDetail.Tuning;
            wind = tuning.Wind;
            var art = ViewArt.Require();
            if (!built)
            {
                built = true;
                var k = new MeshKit();
                // A desert lizard: a flat body, a long tapering tail, a wedge head and four splayed legs. Faces +z.
                k.Blob(new Vector3(0, 0.035f, 0), new Vector3(0.05f, 0.03f, 0.11f), 6, 3, Swatch.Duster);
                k.Taper(new Vector3(0, 0.02f, -0.1f), new Vector2(0.05f, 0.02f), new Vector2(0.01f, 0.01f), 0.02f, Swatch.Duster, Swatch.Duster);
                k.Beam(new Vector3(0, 0.03f, -0.1f), new Vector3(0.02f, 0.015f, -0.3f), 0.025f, Swatch.Duster);
                k.Blob(new Vector3(0, 0.04f, 0.13f), new Vector3(0.035f, 0.025f, 0.05f), 5, 2, Swatch.Leather);
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? -1f : 1f, sz = i < 2 ? 0.06f : -0.06f;
                    k.Beam(new Vector3(sx * 0.03f, 0.03f, sz), new Vector3(sx * 0.08f, 0.005f, sz + 0.02f), 0.015f, Swatch.Leather);
                }
                lizardMesh = k.ToMesh("Lizard");
                lizardMaterial = new Material(art.TravelMaterial) { name = "Lizards (runtime)", enableInstancing = true };
                lizardParams = new RenderParams(lizardMaterial)
                {
                    shadowCastingMode = ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(new Vector3(64, 0, 64), Vector3.one * 600f),
                    layer = gameObject.layer,
                };
                laneDust = Puffs("Lane dust", art.Soft, 220, false);
                motes = Puffs("Dust motes", art.Soft, 90, false);
                smoke = Puffs("Camp smoke", art.Soft, 160, true);
                embers = Embers(art.SoftGlow);
                for (int i = 0; i < MaxDevils; i++) devils[i].Ps = DevilSystem(art.Soft, i);
                hazeMaterial = HazeMaterial();
                if (hazeMaterial != null)
                {
                    hazeMesh = ScreenTriangle();
                    haze = new GameObject("Heat shimmer");
                    haze.transform.SetParent(transform, false);
                    haze.AddComponent<MeshFilter>().sharedMesh = hazeMesh;
                    var r = haze.AddComponent<MeshRenderer>();
                    r.sharedMaterial = hazeMaterial;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }
            lizardCount = Mathf.Clamp(tune.lizards, 0, MaxLizards);
            devilCount = Mathf.Clamp(tune.dustDevils, 0, MaxDevils);
            for (int i = 0; i < MaxLizards; i++) lizards[i].Live = false;
            for (int i = 0; i < MaxDevils; i++)
            {
                devils[i].Life = -1f;
                devils[i].Born = ViewClock.Time + 2f + i * 6f;
                SetEmitting(devils[i].Ps, false);
                if (i >= devilCount) devils[i].Ps.Clear(true);
            }
            if (haze != null) haze.SetActive(tune.heatShimmer);
            OnScapeBuilt();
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

            // Cloud shadows drift with the wind (opposite in texture space, so the ground pattern moves downwind).
            cloudOffset -= new Vector2(wind.x, wind.z) * (tuning.cloudSpeed * dt);
            if (cloudOffset.sqrMagnitude > 1e8f) cloudOffset = Vector2.zero;
            float strength = tune.groundShader ? tuning.cloudShadow : 0f;
            Shader.SetGlobalVector(CloudsId, new Vector4(cloudOffset.x, cloudOffset.y, strength, 1f / Mathf.Max(1f, tuning.cloudScale)));

            Lizards(map, focus, now, dt);
            Devils(map, focus, now, dt);
            LaneDust(focus, dt);
            WalkerDust(m.State, focus, now);
            Motes(focus, dt);
            Smoke(focus, dt);
        }

        // ---- Lizards ----

        void Lizards(MapDef map, Vector3 focus, float now, float dt)
        {
            int live = 0;
            for (int i = 0; i < lizardCount; i++)
            {
                ref var l = ref lizards[i];
                if (!l.Live || (l.Pos - focus).sqrMagnitude > 26f * 26f)
                {
                    // A new one on open ground somewhere in the view.
                    float a = Noise.Hash(i, Time.frameCount, 9101) * Mathf.PI * 2f;
                    float d = 3f + Noise.Hash(i, Time.frameCount, 9102) * 16f;
                    var p = focus + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d * 0.8f);
                    if (!Open(map, p)) { l.Live = false; continue; }
                    l.Pos = p;
                    l.Heading = Noise.Hash(i, Time.frameCount, 9103) * 360f;
                    l.Timer = 0.5f + Noise.Hash(i, Time.frameCount, 9104) * 3f;
                    l.Size = 0.9f + Noise.Hash(i, Time.frameCount, 9105) * 0.5f;
                    l.Darting = false;
                    l.Live = true;
                }
                l.Timer -= dt;
                if (l.Timer <= 0f)
                {
                    l.Darting = !l.Darting;
                    float r = Noise.Hash(i, Mathf.FloorToInt(now * 10f), 9106);
                    if (l.Darting)
                    {
                        l.Heading += (r - 0.5f) * 160f;
                        l.Speed = 2.2f + r * 1.8f;
                        l.Timer = 0.2f + r * 0.45f;
                    }
                    else l.Timer = 0.8f + r * 3.5f;
                }
                if (l.Darting)
                {
                    var fwd = Quaternion.Euler(0f, l.Heading, 0f) * Vector3.forward;
                    var next = l.Pos + fwd * (l.Speed * dt);
                    if (Open(map, next)) l.Pos = next;
                    else { l.Heading += 150f; l.Darting = false; l.Timer = 0.4f; }
                }
                // A little side-to-side wiggle while running.
                float wiggle = l.Darting ? Mathf.Sin(now * 38f + i) * 18f : 0f;
                var at = l.Pos;
                at.y = WorldGround.Height(at.x, at.z);
                lizardMatrices[live++] = Matrix4x4.TRS(at, Quaternion.Euler(0f, l.Heading + wiggle, 0f), Vector3.one * l.Size);
            }
            LiveLizards = live;
            if (live > 0) Graphics.RenderMeshInstanced(lizardParams, lizardMesh, 0, lizardMatrices, live);
        }

        static bool Open(MapDef map, Vector3 p)
        {
            int tx = Mathf.FloorToInt(p.x), tz = Mathf.FloorToInt(p.z);
            if (tx < -MapView.Border || tz < -MapView.Border || tx >= map.Width + MapView.Border || tz >= map.Height + MapView.Border) return false;
            if (!map.InBounds(tx, tz)) return true;
            var t = map.At(tx, tz);
            return t == Terrain.Dirt || t == Terrain.Grass;
        }

        // ---- Dust devils ----

        void Devils(MapDef map, Vector3 focus, float now, float dt)
        {
            int live = 0;
            for (int i = 0; i < devilCount; i++)
            {
                ref var d = ref devils[i];
                if (now < d.Born) continue;
                if (d.Life < 0f)
                {
                    float a = Noise.Hash(i, Time.frameCount, 9201) * Mathf.PI * 2f;
                    var p = focus - wind * 8f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (6f + Noise.Hash(i, Time.frameCount, 9202) * 10f);
                    if (!Open(map, p) || (scape != null && scape.Zones != null && scape.Zones.Calm(new Vector2(p.x, p.z)) > 0.5f))
                    {
                        d.Born = now + 1.5f;
                        continue;
                    }
                    d.Pos = p;
                    d.Born = now;
                    d.Life = 10f + Noise.Hash(i, Time.frameCount, 9203) * 8f;
                    d.Drift = (wind + new Vector3(Noise.Hash(i, 1, Time.frameCount) - 0.5f, 0f, Noise.Hash(i, 2, Time.frameCount) - 0.5f) * 0.6f) * (1.1f + Noise.Hash(i, 3, 9204) * 0.8f);
                    d.Ps.transform.position = p;
                    SetEmitting(d.Ps, true);
                }
                float age = now - d.Born;
                if (age > d.Life)
                {
                    SetEmitting(d.Ps, false);
                    d.Life = -1f;
                    d.Born = now + 6f + Noise.Hash(i, Time.frameCount, 9205) * 10f;
                    continue;
                }
                d.Pos += (d.Drift + new Vector3(Mathf.Sin(age * 0.9f + i), 0f, Mathf.Cos(age * 0.7f + i)) * 0.4f) * dt;
                d.Pos.y = WorldGround.Height(d.Pos.x, d.Pos.z);
                d.Ps.transform.position = d.Pos;
                if (age > d.Life - 2f) SetRate(d.Ps, 26f * Mathf.Clamp01((d.Life - age) / 2f));
                live++;
            }
            LiveDevils = live;
        }

        static void SetEmitting(ParticleSystem ps, bool on)
        {
            var e = ps.emission;
            e.rateOverTime = on ? 26f : 0f;
        }

        static void SetRate(ParticleSystem ps, float rate)
        {
            var e = ps.emission;
            e.rateOverTime = rate;
        }

        ParticleSystem DevilSystem(Material soft, int i)
        {
            var go = new GameObject("Dust devil " + i);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 70;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
            main.startColor = new Color(Palette.Dust.r, Palette.Dust.g, Palette.Dust.b, 0.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(4.5f, 6f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.radial = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(1.2f, 1.8f);
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(0.15f, 0.6f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // ---- Lane dust and camp smoke: one world-space system each, fed by Emit ----

        ParticleSystem Puffs(string name, Material soft, int max, bool rising)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, rising ? AnimationCurve.Linear(0f, 0.35f, 1f, 1.6f) : AnimationCurve.Linear(0f, 0.7f, 1f, 1.4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = Fade(rising ? 0.1f : 0.3f, rising ? 0.55f : 0.7f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        ParticleSystem Embers(Material glow)
        {
            var ps = Puffs("Camp embers", glow, 60, true);
            var size = ps.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            return ps;
        }

        static Gradient Fade(float inEnd, float outStart)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inEnd), new GradientAlphaKey(1f, outStart), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        void LaneDust(Vector3 focus, float dt)
        {
            if (tune.laneDust <= 0f || roads.Length < 2) return;
            dustDebt += tune.laneDust * dt;
            int guard = 0;
            while (dustDebt >= 1f && guard++ < 8)
            {
                dustDebt -= 1f;
                int f = Time.frameCount + guard * 7919;
                int seg = Mathf.FloorToInt(Noise.Hash(f, 1, 9301) * (roads.Length / 2)) * 2;
                var a = roads[seg]; var b = roads[seg + 1];
                var p2 = Vector2.Lerp(a, b, Noise.Hash(f, 2, 9302));
                var dir = (b - a).normalized;
                p2 += new Vector2(-dir.y, dir.x) * ((Noise.Hash(f, 3, 9303) - 0.5f) * 2.4f);
                var p = new Vector3(p2.x, 0.25f, p2.y);
                if ((p - focus).sqrMagnitude > 30f * 30f) continue;
                p.y += WorldGround.Height(p.x, p.z);
                var e = new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = wind * (0.5f + Noise.Hash(f, 4, 9304) * 0.5f) + Vector3.up * 0.04f,
                    startSize = 1.6f + Noise.Hash(f, 5, 9305) * 1.6f,
                    startLifetime = 3.5f + Noise.Hash(f, 6, 9306) * 2.5f,
                    startColor = new Color(Palette.Dust.r, Palette.Dust.g * 0.97f, Palette.Dust.b * 0.92f, 0.16f),
                    rotation = Noise.Hash(f, 7, 9307) * 360f,
                };
                laneDust.Emit(e, 1);
            }
            if (dustDebt > 8f) dustDebt = 0f;
        }

        // Specks of dust hanging between the camera and the ground, catching the sun as they drift by.
        float moteDebt;

        void Motes(Vector3 focus, float dt)
        {
            if (tune.laneDust <= 0f) return;
            moteDebt = Mathf.Min(4f, moteDebt + tune.laneDust * 1.3f * dt);
            while (moteDebt >= 1f)
            {
                moteDebt -= 1f;
                int f = Time.frameCount * 5 + (int)(moteDebt * 3f);
                var sun = RenderSettings.sun != null ? RenderSettings.sun.color : Color.white;
                motes.Emit(new ParticleSystem.EmitParams
                {
                    position = focus + new Vector3((Noise.Hash(f, 1, 9331) - 0.5f) * 40f, 0.8f + Noise.Hash(f, 2, 9331) * 5f, (Noise.Hash(f, 3, 9331) - 0.4f) * 28f),
                    velocity = wind * (0.25f + Noise.Hash(f, 4, 9331) * 0.4f) + Vector3.up * ((Noise.Hash(f, 5, 9331) - 0.4f) * 0.25f),
                    startSize = 0.07f + Noise.Hash(f, 6, 9331) * 0.08f,
                    startLifetime = 4f + Noise.Hash(f, 7, 9331) * 4f,
                    startColor = new Color(sun.r, sun.g, sun.b, 0.5f),
                }, 1);
            }
        }

        // Boots, hooves and wheels raise dust: a few people near the view are looked at each frame, and whoever has moved
        // since the last look leaves a small puff behind. The pool and the looks are fixed, however many walk.
        const int Looks = 6;
        struct Step { public int Id; public Vector3 At; public float When; }
        readonly Step[] steps = new Step[256];
        UnitViews walkers;
        int nextWalker;

        void WalkerDust(MatchState s, Vector3 focus, float now)
        {
            if (tune.laneDust <= 0f || s.Units.Count == 0) return;
            if (walkers == null) { walkers = FindAnyObjectByType<UnitViews>(); if (walkers == null) return; }
            if (walkers.Hidden) return;
            int looks = Mathf.Min(Looks, s.Units.Count);
            for (int i = 0; i < looks; i++)
            {
                nextWalker = (nextWalker + 1) % s.Units.Count;
                int id = s.Units[nextWalker].Id;
                if (!walkers.TryGet(id, out var view) || view == null || !view.IsVisible) continue;
                var at = view.Current;
                if ((at - focus).sqrMagnitude > 26f * 26f) continue;
                ref var step = ref steps[id & 255];
                var moved = at - step.At;
                float far = moved.sqrMagnitude;
                if (step.Id == id && far < 0.3f) continue;
                bool walking = step.Id == id && far < 9f && now - step.When < 2.5f;
                step.Id = id; step.At = at; step.When = now;
                if (!walking) continue;
                int f = Time.frameCount + i * 7919;
                laneDust.Emit(new ParticleSystem.EmitParams
                {
                    position = at - moved.normalized * 0.35f + Vector3.up * 0.16f,
                    velocity = wind * 0.35f + Vector3.up * 0.16f - moved.normalized * 0.15f,
                    startSize = 0.55f + Noise.Hash(f, 1, 9321) * 0.65f,
                    startLifetime = 1.2f + Noise.Hash(f, 2, 9322) * 1.1f,
                    startColor = new Color(Palette.Dust.r, Palette.Dust.g * 0.97f, Palette.Dust.b * 0.92f, 0.3f),
                    rotation = Noise.Hash(f, 3, 9323) * 360f,
                }, 1);
            }
        }

        void Smoke(Vector3 focus, float dt)
        {
            if (scape == null || tune.campSmoke <= 0f) return;
            var fires = scape.Fires;
            if (fires.Count == 0) return;
            smokeDebt += tune.campSmoke * dt;
            int guard = 0;
            while (smokeDebt >= 1f && guard++ < 16)
            {
                smokeDebt -= 1f;
                int f = Time.frameCount + guard * 104729;
                // Every fire near the view gets its share.
                for (int i = 0; i < fires.Count; i++)
                {
                    var at = fires[i];
                    if ((at - focus).sqrMagnitude > 40f * 40f) continue;
                    var e = new ParticleSystem.EmitParams
                    {
                        position = at + new Vector3((Noise.Hash(f, i, 9401) - 0.5f) * 0.15f, 0.18f, (Noise.Hash(f, i, 9402) - 0.5f) * 0.15f),
                        velocity = Vector3.up * (0.5f + Noise.Hash(f, i, 9403) * 0.3f) + wind * 0.22f,
                        startSize = 0.4f + Noise.Hash(f, i, 9404) * 0.3f,
                        startLifetime = 4f + Noise.Hash(f, i, 9405) * 2f,
                        startColor = new Color(Palette.Smoke.r, Palette.Smoke.g, Palette.Smoke.b, 0.42f),
                        rotation = Noise.Hash(f, i, 9406) * 360f,
                    };
                    smoke.Emit(e, 1);
                    if (Noise.Hash(f, i, 9407) < 0.5f)
                    {
                        var em = new ParticleSystem.EmitParams
                        {
                            position = at + new Vector3((Noise.Hash(f, i, 9408) - 0.5f) * 0.2f, 0.08f, (Noise.Hash(f, i, 9409) - 0.5f) * 0.2f),
                            velocity = Vector3.up * (0.25f + Noise.Hash(f, i, 9410) * 0.35f),
                            startSize = 0.12f + Noise.Hash(f, i, 9411) * 0.12f,
                            startLifetime = 0.5f + Noise.Hash(f, i, 9412) * 0.6f,
                            startColor = new Color(1f, 0.45f, 0.12f, 0.9f),
                        };
                        embers.Emit(em, 1);
                    }
                }
            }
            if (smokeDebt > 8f) smokeDebt = 0f;
        }

        // ---- Heat shimmer ----

        Material HazeMaterial()
        {
            var shader = Resources.Load<Shader>("DesertHaze");
            if (shader == null || !shader.isSupported) return null;
            var mat = new Material(shader) { name = "Heat shimmer (runtime)" };
            mat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            return mat;
        }

        // One triangle covering the screen, its vertices already in clip space; huge bounds so it is never culled.
        static Mesh ScreenTriangle()
        {
            var mesh = new Mesh { name = "Screen triangle" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-1f, -1f, 0f), new Vector3(-1f, 3f, 0f), new Vector3(3f, -1f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }
    }
}
