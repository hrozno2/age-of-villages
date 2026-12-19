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

        // Weather round: a third volume above the time of day, and the fog, sun and ambient pulled towards the
        // weather's look by its weight. Set by WeatherView; nothing here when the weight is 0.
        // The match scene's own grade (MatchSceneBuilder), which the weather volume's values start from.
        static readonly Color SceneFilter = new Color(1f, 0.975f, 0.94f);
        const float SceneSaturation = 6f, SceneContrast = 10f;
        Volume weatherVolume;
        VolumeProfile weatherProfile;
        ColorAdjustments weatherGrade;
        WeatherGrade weather = WeatherGrade.Neutral;
        float weatherWeight, weatherFlash, underSaturation, underContrast, baseFogStart, baseFogEnd;

        /// <summary>How much of the weather's look is on: 0 none, 1 all of it.</summary>
        public float WeatherWeight { get { return weatherWeight; } }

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

            baseFogStart = RenderSettings.fogStartDistance;
            baseFogEnd = RenderSettings.fogEndDistance;
            var tune = TerrainTuning.Current;
            float gw = Mathf.Clamp01(tune.gradeWeight);
            underSaturation = Mathf.Lerp(SceneSaturation, tune.gradeSaturation, gw);
            underContrast = Mathf.Lerp(SceneContrast, tune.gradeContrast, gw);
            weatherProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            weatherProfile.name = "Weather (runtime)";
            weatherGrade = weatherProfile.Add<ColorAdjustments>(false);
            weatherGrade.colorFilter.overrideState = true;
            weatherGrade.saturation.overrideState = true;
            weatherGrade.contrast.overrideState = true;
            var wgo = new GameObject("Weather volume");
            wgo.transform.SetParent(transform, false);
            weatherVolume = wgo.AddComponent<Volume>();
            weatherVolume.isGlobal = true;
            weatherVolume.priority = 6f;
            weatherVolume.weight = 0f;
            weatherVolume.sharedProfile = weatherProfile;
            weatherVolume.enabled = false;
            // The weather is drawn by its own view, which lives wherever the light does.
            if (GetComponent<WeatherView>() == null) gameObject.AddComponent<WeatherView>();
        }

        /// <summary>
        /// Weather round: the look of the weather over the time of day, by weight (0 none), and a brief brightening
        /// (flash, 0 to 1) for lightning. Takes effect at the next <see cref="Apply"/> (every frame in a match).
        /// </summary>
        public void SetWeather(float weight, in WeatherGrade look, float flash)
        {
            weatherWeight = Mathf.Clamp01(weight);
            weather = look;
            weatherFlash = Mathf.Clamp01(flash);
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
            if (weatherProfile != null) Destroy(weatherProfile);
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
            ApplyWeather();
        }

        // The weather over whatever the time of day just set: every value here was written fresh above, so a weight
        // of 0 leaves the day exactly as it was.
        void ApplyWeather()
        {
            float w = weatherWeight, flash = weatherFlash;
            bool on = w > 0.001f || weatherFlash > 0.001f;
            if (weatherVolume.enabled != on) weatherVolume.enabled = on;
            if (!on)
            {
                if (weatherVolume.weight != 0f)
                {
                    weatherVolume.weight = 0f;
                    RenderSettings.fogStartDistance = baseFogStart;
                    RenderSettings.fogEndDistance = baseFogEnd;
                }
                return;
            }
            float lift = 1f + flash * 0.45f;
            var tint = Color.Lerp(Color.white, weather.Filter, w);
            if (sun != null)
            {
                sun.color = sun.color * tint;
                sun.intensity = sun.intensity * Mathf.Lerp(1f, weather.Sun, w) * lift;
            }
            float haze = weather.HazeAmount * w;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, weather.Haze, haze) * lift;
            RenderSettings.fogStartDistance = baseFogStart * Mathf.Lerp(1f, weather.FogScale, w);
            RenderSettings.fogEndDistance = baseFogEnd * Mathf.Lerp(1f, weather.FogScale, w);
            RenderSettings.ambientSkyColor = RenderSettings.ambientSkyColor * tint * lift;
            RenderSettings.ambientEquatorColor = RenderSettings.ambientEquatorColor * tint * lift;
            if (cam != null) cam.backgroundColor = Color.Lerp(cam.backgroundColor, weather.Haze, haze) * lift;

            // The grade: the filter under this volume (the scene's, then the time of day's by its weight) times the
            // weather's, so the weather tints the day instead of replacing it.
            var under = Color.Lerp(SceneFilter, grade.colorFilter.value, volume.weight);
            weatherVolume.weight = Mathf.Max(w, 0.001f);
            var f = under * weather.Filter * lift;
            f.a = 1f;
            weatherGrade.colorFilter.value = f;
            weatherGrade.saturation.value = underSaturation + weather.Saturation;
            weatherGrade.contrast.value = underContrast + weather.Contrast;
        }
    }

    /// <summary>
    /// Weather round: how one weather colours the day at full strength. Filter multiplies the picture (white: no
    /// change); Saturation and Contrast are added to the grade (-100 to 100); the haze colour replaces the fog's by
    /// HazeAmount; Sun scales the sun's strength; FogScale pulls the fog in (1: where it was).
    /// </summary>
    public struct WeatherGrade
    {
        public Color Filter, Haze;
        public float Saturation, Contrast, HazeAmount, Sun, FogScale;

        public static readonly WeatherGrade Neutral = new WeatherGrade { Filter = Color.white, Haze = Color.white, Sun = 1f, FogScale = 1f };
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
