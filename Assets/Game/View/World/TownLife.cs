using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Buildings lane: the life of every town, in one pass a frame over all building views, without allocating. It
    /// turns tower guns toward their targets with a recoil kick; swings hanging signs and lanterns, rocks pump rods and
    /// nods horse heads; glows forge mouths, sparks Tesla gaps, lights lamps at dusk; pulses a building when it makes
    /// something; and draws a hurt building's smoke and a badly hurt one's fire. Glows and flames are one
    /// <see cref="QuadBatch"/>, smoke one pooled particle system. Graphics Low keeps only the guns, pulses and fire;
    /// Medium thins the smoke and sparks. Added by <see cref="BuildingViews"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class TownLife : MonoBehaviour
    {
        const string QualityKey = "video.graphics";
        static GraphicsQuality.Level? recommended;

        /// <summary>Forces a graphics level for the town's life (tests, measurements); null follows the setting.</summary>
        public static GraphicsQuality.Level? Forced;

        /// <summary>The graphics level the town's life is drawn at now.</summary>
        public static GraphicsQuality.Level Detail { get; private set; } = GraphicsQuality.Level.High;

        /// <summary>Last frame's counts, for tests: glow quads drawn, flames among them, guns turning, swinging parts.</summary>
        public int Glows { get; private set; }
        public int Flames { get; private set; }
        public int Guns { get; private set; }
        public int Swinging { get; private set; }

        BuildingViews views;
        QuadBatch glow;
        ParticleSystem smoke;
        Camera cam;
        float nextDetail;

        static readonly Color32 ForgeOuter = new Color32(255, 120, 30, 150), ForgeInner = new Color32(255, 200, 90, 200);
        static readonly Color32 SparkBlue = new Color32(120, 210, 255, 230), SparkCore = new Color32(230, 250, 255, 255);
        static readonly Color32 FlameOuter = new Color32(255, 90, 20, 190), FlameInner = new Color32(255, 210, 80, 230);
        static readonly Color32 PulseGold = new Color32(255, 220, 120, 255);

        void Awake() { views = GetComponent<BuildingViews>(); }

        void Start()
        {
            var art = ViewArt.Require();
            glow = new QuadBatch("Town life glow", transform, art.SoftGlow);
            smoke = MakeSmoke(transform, art.Soft);
            RefreshDetail();
        }

        void OnDestroy() { if (Forced == null) Detail = GraphicsQuality.Level.High; }

        static void RefreshDetail()
        {
            if (Forced.HasValue) { Detail = Forced.Value; return; }
            if (PlayerPrefs.HasKey(QualityKey)) { Detail = (GraphicsQuality.Level)Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 2); return; }
            if (!recommended.HasValue) recommended = GraphicsQuality.Recommended();
            Detail = recommended.Value;
        }

        void LateUpdate()
        {
            if (views == null || glow == null) return;
            if (Time.unscaledTime >= nextDetail || Forced.HasValue) { RefreshDetail(); nextDetail = Time.unscaledTime + 1f; }
            if (cam == null) cam = Camera.main;
            var right = cam != null ? cam.transform.right : Vector3.right;
            var up = cam != null ? cam.transform.up : Vector3.up;
            bool low = Detail == GraphicsQuality.Level.Low, high = Detail == GraphicsQuality.Level.High;
            float t = ViewClock.Time, dt = ViewClock.Delta;
            float dusk = WindowGlow.Level;
            int glows = 0, flames = 0, guns = 0, swinging = 0;
            glow.Begin();
            var list = views.Shown;
            for (int n = 0; n < list.Count; n++)
            {
                var v = list[n];
                if (v == null || v.Fallen || !v.InSight) continue; // fog of war: what is out of sight stands still
                var L = v.Life;
                var body = v.Parts.Body;
                if (L != null)
                {
                    if (L.Turret != null)
                    {
                        if (!L.TurretReady) { L.TurretReady = true; L.TurretRest = L.Turret.localPosition; L.TurretYaw = 180f; }
                        // Guns turn even on Low: it says where the tower is shooting.
                        if (L.Aiming) L.TurretYaw = Mathf.MoveTowardsAngle(L.TurretYaw, L.AimYaw, 260f * dt);
                        var rot = Quaternion.Euler(0f, L.TurretYaw, 0f);
                        L.Turret.localRotation = rot;
                        L.Turret.localPosition = L.TurretRest - rot * Vector3.forward * (0.1f * L.Recoil);
                        L.Recoil = Mathf.Max(0f, L.Recoil - dt * 5f);
                        guns++;
                    }
                    if (!low && v.Complete)
                    {
                        float gust = Mathf.Sin(t * 0.37f + L.Phase) * 0.5f + 0.5f;
                        for (int i = 0; i < L.Swings.Length; i++)
                        {
                            float a = Mathf.Sin(t * 1.9f + L.Phase + i * 1.3f) * (4f + 9f * gust);
                            L.Swings[i].localRotation = Quaternion.Euler(a, 0f, 0f);
                            swinging++;
                        }
                        for (int i = 0; i < L.Rockers.Length; i++)
                            L.Rockers[i].localRotation = Quaternion.Euler(v.Working ? Mathf.Sin(t * 3.4f + L.Phase) * 16f : 0f, 0f, 0f);
                        for (int i = 0; i < L.Heads.Length; i++)
                        {
                            float graze = Mathf.Max(0f, Mathf.Sin(t * 0.6f + L.Phase + i * 2.3f));
                            float toss = Mathf.Sin(t * 5f + i) * 3f * (1f - graze);
                            L.Heads[i].localRotation = Quaternion.Euler(graze * graze * 32f + toss, Mathf.Sin(t * 0.4f + i) * 8f, 0f);
                        }
                        if (v.Working)
                            for (int i = 0; i < L.Forges.Length; i++)
                            {
                                var p = body.TransformPoint(L.Forges[i]);
                                float f = 0.75f + 0.25f * Mathf.PerlinNoise(t * 6f, L.Phase + i);
                                glow.Billboard(p, right * (0.32f * f), up * (0.26f * f), ForgeOuter);
                                glow.Billboard(p, right * (0.14f * f), up * (0.12f * f), ForgeInner);
                                glows += 2 + TownClutter.ForgeSparks(glow, p + Vector3.up * 0.1f, t, v.EntityId, high ? 12 : 6, right, up);
                            }
                        if (v.Working || v.Powered)
                            for (int i = 0; i < L.Sparks.Length; i++)
                            {
                                // A crackle now and then: a jagged arc off the coil top and a bright core.
                                float slot = Mathf.Floor(t * 14f);
                                float roll = Noise.Hash((int)slot, i, v.EntityId);
                                if (roll < (high ? 0.45f : 0.75f)) continue;
                                var p = body.TransformPoint(L.Sparks[i]);
                                var prev = p;
                                float yaw = Noise.Hash((int)slot, i + 7, v.EntityId) * Mathf.PI * 2f;
                                var dir = new Vector3(Mathf.Cos(yaw), 0.3f, Mathf.Sin(yaw));
                                int segs = high ? 4 : 2;
                                for (int k = 1; k <= segs; k++)
                                {
                                    var next = p + dir * (0.13f * k) + new Vector3(0f, (Noise.Hash((int)slot, k, i) - 0.5f) * 0.14f, 0f);
                                    glow.Line(prev, next, 0.035f, SparkBlue, cam != null ? cam.transform.position : p + Vector3.back);
                                    prev = next;
                                    glows++;
                                }
                                glow.Billboard(p, right * 0.12f, up * 0.12f, SparkCore);
                                glows++;
                            }
                        if (dusk > 0.05f)
                        {
                            byte a = (byte)Mathf.Clamp(dusk * 220f, 0f, 220f);
                            var lamp = new Color32(255, 196, 110, a);
                            for (int i = 0; i < L.Lamps.Length; i++)
                            {
                                var p = body.TransformPoint(L.Lamps[i]);
                                float f = 0.9f + 0.1f * Mathf.Sin(t * 9f + i + L.Phase);
                                glow.Billboard(p, right * (0.17f * f), up * (0.17f * f), lamp);
                                glows++;
                            }
                        }
                    }
                }
                // Production: a warm flash over the roof that rises and fades.
                float since = t - v.PulseAt;
                if (since < 0.8f && v.Complete)
                {
                    float k = since / 0.8f;
                    var p = v.transform.position + Vector3.up * (v.Parts.Height + 0.2f + k * 0.6f);
                    float size = 0.25f + 0.35f * k;
                    var c = PulseGold;
                    c.a = (byte)(200f * (1f - k));
                    glow.Billboard(p, right * size, up * size, c);
                    glows++;
                }
                if (v.Damage > 0 && v.Complete && L != null && L.Frame != null) Burn(v, right, up, t, dt, low, ref glows, ref flames);
            }
            glow.End();
            Glows = glows; Flames = flames; Guns = guns; Swinging = swinging;
        }

        // Smoke from a hurt building's roof; fire too when it is badly hurt.
        void Burn(BuildingView v, Vector3 right, Vector3 up, float t, float dt, bool low, ref int glows, ref int flames)
        {
            var c = v.transform.position;
            float hx = v.Parts.Footprint.x * 0.32f, hz = v.Parts.Footprint.y * 0.32f, h = v.Parts.Height;
            float rate = v.Damage >= 2 ? (low ? 2f : 7f) : (low ? 0f : 2.5f);
            if (rate > 0f && Random.value < rate * dt)
            {
                var ep = new ParticleSystem.EmitParams
                {
                    position = c + new Vector3((Random.value - 0.5f) * hx * 2f, h * 0.75f, (Random.value - 0.5f) * hz * 2f),
                    startColor = v.Damage >= 2 ? new Color(0.22f, 0.2f, 0.19f, 0.85f) : new Color(0.42f, 0.4f, 0.38f, 0.7f),
                    startSize = 0.45f + Random.value * 0.35f,
                    applyShapeToPosition = false,
                };
                smoke.Emit(ep, 1);
            }
            if (v.Damage < 2) return;
            int count = low ? 1 : Mathf.Clamp(Mathf.RoundToInt(v.Parts.Footprint.x * v.Parts.Footprint.y * 0.75f), 2, 5);
            for (int i = 0; i < count; i++)
            {
                float u = Noise.Hash(v.EntityId, i, 3) * 2f - 1f, w = Noise.Hash(v.EntityId, i, 5) * 2f - 1f;
                var p = c + new Vector3(u * hx, h * (0.45f + Noise.Hash(v.EntityId, i, 9) * 0.35f), w * hz - hz * 0.4f);
                float f = 0.7f + 0.45f * Mathf.PerlinNoise(t * 7f + i * 3.1f, v.EntityId * 0.37f);
                float lick = Mathf.PerlinNoise(t * 4f, i + v.EntityId) * 0.15f;
                glow.Billboard(p + up * (0.2f * f + lick), right * (0.26f * f), up * (0.4f * f), FlameOuter);
                glow.Billboard(p + up * (0.12f * f), right * (0.13f * f), up * (0.22f * f), FlameInner);
                glows += 2;
                flames++;
            }
        }

        static ParticleSystem MakeSmoke(Transform parent, Material soft)
        {
            var go = new GameObject("Damage smoke");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 260;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 3.6f);
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            var emission = ps.emission;
            emission.enabled = false;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.12f), new GradientAlphaKey(0.35f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }
    }
}
