using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The light of the day, read off the match clock (view only): the warm late-morning sun of the opening turns a
    /// hotter orange as High noon arrives and sinks low and red towards Sundown, with the ambient light, the haze and a
    /// runtime colour-grade volume following it, and windows lighting up as dusk falls. On maps without the ending
    /// clock the opening light stays.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        static readonly Color NoonSun = new Color(1f, 0.78f, 0.5f);
        static readonly Color DuskSun = new Color(1f, 0.6f, 0.4f);
        static readonly Color NoonHaze = new Color(0.9f, 0.72f, 0.5f);
        static readonly Color DuskHaze = new Color(0.8f, 0.58f, 0.46f);
        static readonly Color DuskSky = new Color(0.58f, 0.55f, 0.7f);
        static readonly Color DuskEquator = new Color(0.72f, 0.55f, 0.46f);
        static readonly Color NoonFilter = new Color(1f, 0.93f, 0.83f);
        static readonly Color DuskFilter = new Color(1f, 0.88f, 0.8f);

        MatchRunner runner;
        Light sun;
        Color baseSun, baseHaze, baseSky, baseEquator, baseBackground;
        float baseIntensity;
        Quaternion baseRotation;
        Volume volume;
        VolumeProfile profile, gradeProfile;
        ColorAdjustments grade;
        WhiteBalance balance;
        Camera cam;

        /// <summary>0 in the opening light, 1 at High noon.</summary>
        public float Noon { get; private set; }

        /// <summary>0 until well after High noon, 1 at Sundown.</summary>
        public float Dusk { get; private set; }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            sun = RenderSettings.sun;
            if (sun == null) sun = FindAnyObjectByType<Light>();
            DesertKeyLight();
            if (sun != null) { baseSun = sun.color; baseIntensity = sun.intensity; baseRotation = sun.transform.rotation; }
            baseHaze = RenderSettings.fogColor;
            baseSky = RenderSettings.ambientSkyColor;
            baseEquator = RenderSettings.ambientEquatorColor;

            // A second, higher-priority volume for the time of day only: it overrides the colour filter and white
            // balance of the match's own profile, by weight.
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Time of day (runtime)";
            grade = profile.Add<ColorAdjustments>(false);
            grade.colorFilter.overrideState = true;
            grade.postExposure.overrideState = true;
            balance = profile.Add<WhiteBalance>(false);
            balance.temperature.overrideState = true;
            var go = new GameObject("Time of day volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            DesertGrade();
        }

        // The Long Dry's key light: a warm sun lower in the sky than the scene's, so shadows fall long, soft and a
        // little lighter (terrain.json). The time of day then moves it from there.
        void DesertKeyLight()
        {
            if (sun == null) return;
            var t = TerrainTuning.Current;
            sun.color = TerrainTuning.Col(t.sunColor, sun.color);
            sun.intensity = t.sunIntensity;
            sun.shadowStrength = t.shadowStrength;
            sun.transform.rotation = Quaternion.Euler(t.sunPitch, t.sunYaw, 0f);
        }

        // A low-priority desert grade under the time of day: highlights pushed sun-warm and shadows a touch cool, with a
        // little contrast and hardly any saturation change, so the land reads hot and dry and team colours keep their punch.
        void DesertGrade()
        {
            var t = TerrainTuning.Current;
            if (t.gradeWeight <= 0f) return;
            gradeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            gradeProfile.name = "Desert grade (runtime)";
            var smh = gradeProfile.Add<ShadowsMidtonesHighlights>(false);
            smh.highlights.overrideState = true;
            smh.highlights.value = V4(t.gradeHighlights, new Vector4(1f, 1f, 1f, 0f));
            smh.shadows.overrideState = true;
            smh.shadows.value = V4(t.gradeShadows, new Vector4(1f, 1f, 1f, 0f));
            var adjust = gradeProfile.Add<ColorAdjustments>(false);
            adjust.contrast.overrideState = true;
            adjust.contrast.value = t.gradeContrast;
            adjust.saturation.overrideState = true;
            adjust.saturation.value = t.gradeSaturation;
            var go = new GameObject("Desert grade volume");
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 3f;
            v.weight = t.gradeWeight;
            v.sharedProfile = gradeProfile;
        }

        static Vector4 V4(float[] c, Vector4 fallback)
        {
            return c != null && c.Length >= 4 ? new Vector4(c[0], c[1], c[2], c[3]) : fallback;
        }

        void OnDestroy()
        {
            if (profile != null) Destroy(profile);
            if (gradeProfile != null) Destroy(gradeProfile);
            WindowGlow.Level = 0f;
        }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            if (cam == null) { cam = Camera.main; if (cam != null) baseBackground = cam.backgroundColor; }
            var s = m.State;
            var lane = m.Defs.lane;
            float noon = 0f, dusk = 0f;
            if (lane != null && LaneSystem.EndingRulesApply(s) && lane.highNoonStartTicks > 0 && lane.sundownTicks > lane.highNoonStartTicks)
            {
                float tick = s.Tick + runner.TickAlpha;
                float n0 = lane.highNoonStartTicks;
                noon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(n0 * 0.6f, n0, tick));
                dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(n0 + (lane.sundownTicks - n0) * 0.25f, lane.sundownTicks, tick));
            }
            Apply(noon, dusk);
        }

        /// <summary>Sets the look for these two phases (also used by tests and screenshots).</summary>
        public void Apply(float noon, float dusk)
        {
            Noon = noon;
            Dusk = dusk;
            if (sun != null)
            {
                sun.color = Color.Lerp(Color.Lerp(baseSun, NoonSun, noon), DuskSun, dusk);
                sun.intensity = Mathf.Lerp(Mathf.Lerp(baseIntensity, baseIntensity * 1.12f, noon), baseIntensity * 0.85f, dusk);
                // Higher at noon, low in the west at Sundown, so shadows shorten then stretch.
                var e = baseRotation.eulerAngles;
                float pitch = Mathf.Lerp(Mathf.Lerp(e.x, 52f, noon), 22f, dusk);
                sun.transform.rotation = Quaternion.Euler(pitch, Mathf.Lerp(e.y, e.y + 18f, dusk), e.z);
            }
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(baseHaze, NoonHaze, noon * 0.6f), DuskHaze, dusk);
            RenderSettings.ambientSkyColor = Color.Lerp(baseSky, DuskSky, dusk);
            RenderSettings.ambientEquatorColor = Color.Lerp(baseEquator, DuskEquator, dusk);
            if (cam != null) cam.backgroundColor = Color.Lerp(baseBackground, DuskHaze, dusk);

            volume.weight = Mathf.Clamp01(Mathf.Max(noon, dusk));
            float w = Mathf.Max(0.001f, volume.weight);
            grade.colorFilter.value = Color.Lerp(Color.white, Color.Lerp(NoonFilter, DuskFilter, dusk), Mathf.Max(noon, dusk) / w);
            grade.postExposure.value = Mathf.Lerp(0.42f, 0.2f, dusk);
            balance.temperature.value = Mathf.Lerp(10f, 16f, dusk);
            WindowGlow.Level = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.9f, dusk));
        }
    }

    /// <summary>
    /// The shared material of lit windows: dark panes by day, a warm lamp glow at dusk. One material for every
    /// building, so turning the lamps up is one colour change.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class WindowGlow
    {
        static Material material;
        static float level;
        static readonly Color Lamp = new Color(2.6f, 1.45f, 0.55f);
        static readonly Color Dark = new Color(0.035f, 0.03f, 0.027f);

        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    material = new Material(ViewArt.Require().Glow) { name = "Window light (runtime)" };
                    material.SetColor("_Color", Color.Lerp(Dark, Lamp, level));
                }
                return material;
            }
        }

        /// <summary>0 dark panes, 1 lamps fully lit.</summary>
        public static float Level
        {
            get { return level; }
            set
            {
                if (Mathf.Abs(value - level) < 0.002f) return;
                level = value;
                if (material != null) material.SetColor("_Color", Color.Lerp(Dark, Lamp, value));
            }
        }
    }
}
