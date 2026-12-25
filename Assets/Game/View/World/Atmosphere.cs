using AgeOfVillages.Sim;
using AgeOfVillages.View.Cine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The light of the day, read off the match clock (view only): the warm late-morning sun of the opening turns a
    /// hotter orange as High noon arrives and sinks low and red towards Sundown, with the ambient light, the haze and
    /// the exposure following it, and windows lighting up as dusk falls. On maps without the ending
    /// clock the opening light stays.
    /// The picture's colours are the scenes' own (cine.json's look, put in by <see cref="CineGrade.AddColours"/>), so play
    /// looks like the opening scene; the hour shifts the light and the exposure, the weather tints them.
    /// Weather maps round: each weather map also has a sky of its own (<see cref="MapSky"/>) that the day and the
    /// weather are laid over: overcast on Hoarfrost Pass, a black anvil over Thunderhead Strand, yellow haze on
    /// Windscour Prairie, red-lit smoke in Ashfall Caldera, white glare on Bitter Flats. The other maps have none.
    /// </summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        static readonly Color NoonSun = new Color(1f, 0.87f, 0.69f);
        static readonly Color DuskSun = new Color(1f, 0.74f, 0.55f);
        // The sun never climbs high: shadows stay long enough to tell the time and the roof they fall from.
        const float NoonPitch = 45f;
        static readonly Color NoonHaze = new Color(0.88f, 0.75f, 0.58f);
        static readonly Color DuskHaze = new Color(0.8f, 0.58f, 0.46f);
        static readonly Color NightTint = new Color(0.4f, 0.46f, 0.66f);
        static readonly Color DuskSky = new Color(0.72f, 0.7f, 0.88f);
        static readonly Color DuskEquator = new Color(0.8f, 0.68f, 0.62f);

        // Ground and light round: the shade is lit by the sky, not by the sand. The scene's ambient is pulled this way, so
        // the shadow side of everything is cool against the warm sun and the bleached ground.
        static readonly Color ShadeSky = new Color(0.56f, 0.66f, 0.88f), ShadeEquator = new Color(0.61f, 0.62f, 0.71f);
        // And the sunlit ground throws its light back up under eaves, hats and crowns.
        static readonly Color Bounce = new Color(0.62f, 0.49f, 0.4f), DuskBounce = new Color(0.46f, 0.32f, 0.3f);

        MatchRunner runner;
        DustVeil veil;
        Light sun;
        Color baseSun, baseHaze, baseSky, baseEquator, baseBackground;
        float baseIntensity;
        Quaternion baseRotation;
        Volume volume;
        VolumeProfile profile, gradeProfile;
        ColorAdjustments grade;
        Camera cam;

        // Weather round: a third volume above the time of day, and the fog, sun and ambient pulled towards the
        // weather's look by its weight. Set by WeatherView; nothing here when the weight is 0.
        Volume weatherVolume;
        VolumeProfile weatherProfile;
        ColorAdjustments weatherGrade;
        WeatherGrade weather = WeatherGrade.Neutral;
        float weatherWeight, weatherFlash, baseFogStart, baseFogEnd;

        // Weather maps round: the map's own sky, under the time of day and the weather: the light, the haze and
        // the ambient are pulled to it in Apply. It has no grade of its own, or play would leave the scenes' colours.
        CineLook look;
        MapSky sky = MapSky.None;
        Match skyFor;
        float rawFogStart, rawFogEnd, rawShadow;

        /// <summary>The sky of the map being played; <see cref="MapSky.None"/> on a map without one.</summary>
        public MapSky Sky { get { return sky; } }

        /// <summary>How much of the weather's look is on: 0 none, 1 all of it.</summary>
        public float WeatherWeight { get { return weatherWeight; } }

        /// <summary>0 in the opening light, 1 at High noon.</summary>
        public float Noon { get; private set; }

        /// <summary>0 until well after High noon, 1 at Sundown.</summary>
        public float Dusk { get; private set; }

        /// <summary>0 until the last minute before Death March, 1 from then on.</summary>
        public float Night { get; private set; }

        void Awake()
        {
            look = CineData.File.look;
            runner = GetComponent<MatchRunner>();
            if (runner == null) runner = FindAnyObjectByType<MatchRunner>();
            sun = RenderSettings.sun;
            if (sun == null) sun = FindAnyObjectByType<Light>();
            DesertKeyLight();
            if (sun != null) { baseSun = sun.color; baseIntensity = sun.intensity; baseRotation = sun.transform.rotation; }
            baseHaze = RenderSettings.fogColor;
            baseSky = Color.Lerp(RenderSettings.ambientSkyColor, ShadeSky, 0.75f);
            baseEquator = Color.Lerp(RenderSettings.ambientEquatorColor, ShadeEquator, 0.7f);

            // A second, higher-priority volume for the time of day only: it overrides the exposure, by weight.
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Time of day (runtime)";
            grade = profile.Add<ColorAdjustments>(false);
            grade.postExposure.overrideState = true;
            var go = new GameObject("Time of day volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 5f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            DesertGrade();

            rawFogStart = baseFogStart = RenderSettings.fogStartDistance;
            rawFogEnd = baseFogEnd = RenderSettings.fogEndDistance;
            rawShadow = sun != null ? sun.shadowStrength : 1f;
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
            veil = GetComponent<DustVeil>();
            if (veil == null) veil = gameObject.AddComponent<DustVeil>();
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

        // The grade under the time of day: the scenes' own colours, with highlights pushed sun-warm, shadows a touch cool
        // and the exposure (terrain.json), which show through in the scenes too.
        void DesertGrade()
        {
            var t = TerrainTuning.Current;
            gradeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            gradeProfile.name = "Desert grade (runtime)";
            var smh = gradeProfile.Add<ShadowsMidtonesHighlights>(false);
            smh.highlights.overrideState = true;
            smh.highlights.value = V4(t.gradeHighlights, new Vector4(1f, 1f, 1f, 0f));
            smh.shadows.overrideState = true;
            smh.shadows.value = V4(t.gradeShadows, new Vector4(1f, 1f, 1f, 0f));
            CineGrade.AddColours(gradeProfile, look).postExposure.Override(t.exposure);
            var go = new GameObject("Desert grade volume");
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 3f;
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
            if (!ReferenceEquals(m, skyFor)) { skyFor = m; SetSky(MapSky.For(MapTerrainView.LayoutOf(s.Map), HouseRules.On(s, HouseRule.Eclipse))); }
            var lane = m.Defs.lane;
            float noon = 0f, dusk = 0f, night = 0f;
            if (lane != null && LaneSystem.EndingRulesApply(s) && LaneSystem.HighNoonStart(s, m.Defs) > 0 && lane.sundownTicks > LaneSystem.HighNoonStart(s, m.Defs))
            {
                float tick = s.Tick + runner.TickAlpha;
                float n0 = LaneSystem.HighNoonStart(s, m.Defs);
                noon = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(n0 * 0.6f, n0, tick));
                if (Stream.On(s))
                {
                    // The core game: the sun goes down from High noon to Death March; the last minute before it brings the dark.
                    float end = m.Defs.houseRules.stream.deathMarchTicks;
                    dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(n0, end, tick));
                    night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end - 600f, end, tick));
                }
                else dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(n0 + (lane.sundownTicks - n0) * 0.25f, lane.sundownTicks, tick));
            }
            Apply(noon, dusk, night);
        }

        /// <summary>
        /// Weather maps round: the map's own sky from now on (a match sets its map's by itself; tests and
        /// screenshots may set another). The fog's reach and the shadows' strength are set here once; the colours are laid over the day's at every <see cref="Apply"/>.
        /// </summary>
        public void SetSky(MapSky to)
        {
            sky = to ?? MapSky.None;
            baseFogStart = rawFogStart * sky.FogScale;
            baseFogEnd = rawFogEnd * sky.FogScale;
            RenderSettings.fogStartDistance = baseFogStart;
            RenderSettings.fogEndDistance = baseFogEnd;
            if (sun != null) sun.shadowStrength = Mathf.Min(1f, rawShadow * sky.Shadow);
            if (veil != null) veil.Share = sky.Veil;
        }

        // The map's sky over the day just set: the sun takes its colour and strength, the haze, the ambient light
        // and the far background move towards its own by their shares. Nothing on a map without a sky.
        void ApplySky()
        {
            if (ReferenceEquals(sky, MapSky.None)) return;
            if (sun != null)
            {
                sun.color = sun.color * sky.Sun;
                sun.intensity = sun.intensity * sky.SunStrength;
            }
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, sky.Haze, sky.HazeAmount);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, sky.Ambient, sky.AmbientAmount);
            RenderSettings.ambientEquatorColor = Color.Lerp(RenderSettings.ambientEquatorColor, sky.Equator, sky.AmbientAmount);
            // The bounce takes the colour of the map's own low sky, a good deal darker.
            RenderSettings.ambientGroundColor = Color.Lerp(RenderSettings.ambientGroundColor, sky.Equator * 0.72f, sky.AmbientAmount * 0.7f);
            if (cam != null) cam.backgroundColor = Color.Lerp(cam.backgroundColor, sky.Background, sky.HazeAmount);
        }

        float sceneYaw = float.NaN;

        /// <summary>A scene's shot turns the sun to this heading at once; NaN gives the day's own back.</summary>
        public void TurnSun(float yaw)
        {
            if (sceneYaw.Equals(yaw)) return;
            sceneYaw = yaw;
            Apply(Noon, Dusk, Night);
        }

        /// <summary>Sets the look for these phases (also used by tests and screenshots).</summary>
        public void Apply(float noon, float dusk, float night = 0f)
        {
            Night = night;
            Noon = noon;
            Dusk = dusk;
            if (sun != null)
            {
                sun.color = Color.Lerp(Color.Lerp(baseSun, NoonSun, noon), DuskSun, dusk);
                sun.intensity = Mathf.Lerp(Mathf.Lerp(baseIntensity, baseIntensity * 1.12f, noon), baseIntensity * 1.25f, dusk);
                // Higher at noon, low in the west at Sundown, so shadows shorten then stretch.
                var e = baseRotation.eulerAngles;
                float pitch = Mathf.Lerp(Mathf.Lerp(e.x, NoonPitch, noon), 26f, dusk);
                sun.transform.rotation = Quaternion.Euler(pitch, Mathf.Lerp(e.y, e.y + 18f, dusk), e.z);
                if (!float.IsNaN(sceneYaw)) // low and strong, so it reaches the faces under the hats
                {
                    sun.transform.rotation = Quaternion.Euler(18f, sceneYaw, 0f);
                    sun.intensity *= 1.8f;
                }
            }
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(baseHaze, NoonHaze, noon * 0.6f), DuskHaze, dusk);
            RenderSettings.ambientSkyColor = Color.Lerp(baseSky, DuskSky, dusk);
            RenderSettings.ambientEquatorColor = Color.Lerp(baseEquator, DuskEquator, dusk);
            RenderSettings.ambientGroundColor = Color.Lerp(Bounce, DuskBounce, dusk);
            if (cam != null) cam.backgroundColor = Color.Lerp(baseBackground, DuskHaze, dusk);

            volume.weight = Mathf.Clamp01(Mathf.Max(noon, dusk));
            grade.postExposure.value = Mathf.Lerp(Mathf.Lerp(0.28f, 0.45f, dusk), -0.05f, night);
            WindowGlow.Level = Mathf.Max(sky.Lamps, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.9f, dusk)));
            ApplySky();
            ApplyNight();
            ApplyWeather();
        }

        // Death March: a dark blue night over the day's and the map's own colours, still light enough to follow the fight.
        void ApplyNight()
        {
            if (Night <= 0f) return;
            var dim = Color.Lerp(Color.white, NightTint, Night);
            if (sun != null) sun.color = sun.color * dim;
            RenderSettings.fogColor = RenderSettings.fogColor * dim;
            RenderSettings.ambientSkyColor = RenderSettings.ambientSkyColor * dim;
            RenderSettings.ambientEquatorColor = RenderSettings.ambientEquatorColor * dim;
            RenderSettings.ambientGroundColor = RenderSettings.ambientGroundColor * dim;
            if (cam != null) cam.backgroundColor = cam.backgroundColor * dim;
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
            // Under a map's own sky the weather's dimming and tint count for less (the sky has dimmed the day
            // already), so the two together never take the light the figures are read by.
            float lw = w * sky.WeatherShare;
            var tint = Color.Lerp(Color.white, weather.Filter, lw);
            if (sun != null)
            {
                sun.color = sun.color * tint;
                sun.intensity = sun.intensity * Mathf.Lerp(1f, weather.Sun, lw) * lift;
            }
            float haze = weather.HazeAmount * w;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, weather.Haze, haze) * lift;
            RenderSettings.fogStartDistance = baseFogStart * Mathf.Lerp(1f, weather.FogScale, w);
            RenderSettings.fogEndDistance = baseFogEnd * Mathf.Lerp(1f, weather.FogScale, w);
            RenderSettings.ambientSkyColor = RenderSettings.ambientSkyColor * tint * lift;
            RenderSettings.ambientEquatorColor = RenderSettings.ambientEquatorColor * tint * lift;
            if (cam != null) cam.backgroundColor = Color.Lerp(cam.backgroundColor, weather.Haze, haze) * lift;

            // The grade: the look's filter times the weather's, so the weather tints the day instead of replacing it.
            weatherVolume.weight = Mathf.Max(w, 0.001f);
            var f = look.filter * Color.Lerp(Color.white, weather.Filter, sky.WeatherShare) * lift;
            f.a = 1f;
            weatherGrade.colorFilter.value = f;
            weatherGrade.saturation.value = look.saturation + weather.Saturation * sky.WeatherShare;
            weatherGrade.contrast.value = look.contrast + weather.Contrast * sky.WeatherShare;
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
    /// Weather maps round: one map's own sky and light (view only, plain data), laid under the time of day and the
    /// weather. Sun multiplies the sun's colour and SunStrength its strength; Shadow scales how dark shadows fall
    /// (an overcast sky throws soft ones); the haze, the far background and the ambient light move towards Haze,
    /// Background, Ambient and Equator by HazeAmount and AmbientAmount; FogScale pulls the haze in (1: where it was);
    /// Lamps keeps windows lit by day (0 to 1) under a dark sky; WeatherShare is how much of a weather's own dimming and tint is laid on
    /// top (1 all of it; less under a sky that is dark or tinted already). Every sky keeps the ambient light bright enough that figures and their
    /// team colours read as they do on Badlands.
    /// </summary>
    public sealed class MapSky
    {
        public string Name = "";
        public Color Sun = Color.white, Haze = Color.white, Background = Color.white, Ambient = Color.white, Equator = Color.white;
        public float SunStrength = 1f, Shadow = 1f, HazeAmount, AmbientAmount, FogScale = 1f, Lamps, WeatherShare = 1f;
        /// <summary>How much of the dusty air over the far ground this sky has (1: as tuned, 0: none).</summary>
        public float Veil = 1f;

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        /// <summary>Badlands: the plain day.</summary>
        public static readonly MapSky None = new MapSky();

        // A lid of cloud over the pass: cold blue-white light from everywhere, weak sun, soft pale shadows.
        static readonly MapSky Overcast = new MapSky
        {
            Name = "overcast",
            Sun = C(0.84f, 0.91f, 1f), SunStrength = 0.78f, Shadow = 0.55f,
            Haze = C(0.83f, 0.88f, 0.94f), Background = C(0.8f, 0.86f, 0.93f), HazeAmount = 0.85f, FogScale = 0.8f,
            Ambient = C(0.78f, 0.86f, 1f), Equator = C(0.72f, 0.78f, 0.88f), AmbientAmount = 0.85f,
            WeatherShare = 0.7f,
        };

        // The storm's anvil: the sky is black-blue, the light thin and steely, and lamps burn by day.
        static readonly MapSky Anvil = new MapSky
        {
            Name = "anvil",
            Sun = C(0.8f, 0.86f, 0.98f), SunStrength = 1.02f, Shadow = 0.7f,
            Haze = C(0.18f, 0.21f, 0.28f), Background = C(0.07f, 0.08f, 0.12f), HazeAmount = 0.92f, FogScale = 0.9f,
            Ambient = C(0.76f, 0.83f, 0.96f), Equator = C(0.64f, 0.68f, 0.76f), AmbientAmount = 0.9f,
            Lamps = 0.55f, WeatherShare = 0.35f,
        };

        // Dust in the wind from horizon to horizon: a yellow haze that eats the distance.
        static readonly MapSky YellowHaze = new MapSky
        {
            Name = "yellow haze",
            Sun = C(1f, 1f, 1f), SunStrength = 0.95f, Shadow = 0.8f,
            Haze = C(0.85f, 0.79f, 0.58f), Background = C(0.83f, 0.77f, 0.57f), HazeAmount = 0.9f, FogScale = 0.62f,
            Ambient = C(0.74f, 0.79f, 0.82f), Equator = C(0.76f, 0.73f, 0.64f), AmbientAmount = 0.6f,
            WeatherShare = 0.7f,
        };

        // Under the volcano's smoke: dark, and what light there is comes red off the fire.
        static readonly MapSky RedSmoke = new MapSky
        {
            Name = "red smoke",
            Sun = C(1f, 0.86f, 0.77f), SunStrength = 1.3f, Shadow = 0.8f,
            Haze = C(0.3f, 0.15f, 0.11f), Background = C(0.13f, 0.06f, 0.05f), HazeAmount = 0.92f, FogScale = 0.75f,
            Ambient = C(0.86f, 0.84f, 0.95f), Equator = C(0.78f, 0.7f, 0.7f), AmbientAmount = 0.85f,
            Lamps = 0.45f, WeatherShare = 0.4f,
        };

        // Salt under a bare sun: everything washed towards white, hard short shadows.
        static readonly MapSky Glare = new MapSky
        {
            Name = "glare",
            Sun = C(1f, 0.98f, 0.93f), SunStrength = 1.1f, Shadow = 1.1f,
            Haze = C(0.97f, 0.95f, 0.88f), Background = C(0.97f, 0.95f, 0.9f), HazeAmount = 0.85f, FogScale = 0.75f,
            Ambient = C(0.76f, 0.84f, 0.98f), Equator = C(0.8f, 0.82f, 0.86f), AmbientAmount = 0.85f,
            WeatherShare = 0.6f,
        };

        // Night, for the Eclipse house rule: a blue-black sky and far haze, cool
        // moonlight strong enough that every figure still reads, and the lamps lit in every window.
        public static readonly MapSky Night = new MapSky
        {
            Name = "night",
            Sun = C(0.62f, 0.74f, 1f), SunStrength = 0.62f, Shadow = 0.8f,
            Haze = C(0.08f, 0.1f, 0.18f), Background = C(0.03f, 0.04f, 0.09f), HazeAmount = 0.95f, FogScale = 0.85f,
            Ambient = C(0.46f, 0.55f, 0.82f), Equator = C(0.38f, 0.44f, 0.64f), AmbientAmount = 0.95f,
            Lamps = 1f, WeatherShare = 0.35f,
        };

        /// <summary>The sky of a match: night under the Eclipse, else the map's own.</summary>
        public static MapSky For(MapLayout layout, bool eclipse) { return eclipse ? Night : For(layout); }
        // Content wave. A canyon late in the day, the engines' smoke hanging in it: a low copper sun, blue shade.
        static readonly MapSky CoalDusk = new MapSky
        {
            Name = "coal dusk",
            Sun = C(1f, 0.96f, 0.88f), SunStrength = 1.06f, Shadow = 1.05f,
            Haze = C(0.62f, 0.52f, 0.48f), Background = C(0.45f, 0.38f, 0.38f), HazeAmount = 0.8f, FogScale = 0.85f,
            Ambient = C(0.76f, 0.78f, 0.88f), Equator = C(0.7f, 0.64f, 0.62f), AmbientAmount = 0.7f,
            Lamps = 0.35f, WeatherShare = 0.6f,
        };

        // The pleasure ground by the mill at the edge of evening: rose light, lamps lit in every window.
        static readonly MapSky Gaslight = new MapSky
        {
            Name = "gaslight",
            Sun = C(1f, 0.9f, 0.82f), SunStrength = 1.02f, Shadow = 0.9f,
            Haze = C(0.72f, 0.62f, 0.68f), Background = C(0.5f, 0.42f, 0.54f), HazeAmount = 0.8f, FogScale = 0.9f,
            Ambient = C(0.84f, 0.82f, 0.94f), Equator = C(0.78f, 0.72f, 0.74f), AmbientAmount = 0.75f,
            Lamps = 0.55f, WeatherShare = 0.7f,
        };

        // Ground and light round: a mood for every map that had only Badlands' day. All light touches on the same sun.
        // The old road: a pale, dry morning, everything bleached.
        static readonly MapSky DustyMorning = new MapSky
        {
            Name = "dusty morning",
            Sun = C(1f, 1f, 0.97f), SunStrength = 1f, Shadow = 0.92f,
            Haze = C(0.86f, 0.83f, 0.76f), Background = C(0.82f, 0.82f, 0.79f), HazeAmount = 0.8f, FogScale = 0.85f,
            Ambient = C(0.68f, 0.75f, 0.86f), Equator = C(0.7f, 0.69f, 0.7f), AmbientAmount = 0.6f,
        };

        // The mission valley: clear golden air after rain.
        static readonly MapSky MissionGold = new MapSky
        {
            Name = "mission gold", Veil = 0.85f,
            Sun = C(1f, 1f, 0.98f), SunStrength = 1.04f, Shadow = 1f,
            Haze = C(0.8f, 0.8f, 0.7f), Background = C(0.68f, 0.76f, 0.8f), HazeAmount = 0.7f, FogScale = 1.1f,
            Ambient = C(0.58f, 0.7f, 0.82f), Equator = C(0.62f, 0.66f, 0.64f), AmbientAmount = 0.6f,
        };

        // River country: fresh and a little cool, the light off the water.
        static readonly MapSky RiverLight = new MapSky
        {
            Name = "river light", Veil = 0.8f,
            Sun = C(0.97f, 0.99f, 1f), SunStrength = 1f, Shadow = 0.95f,
            Haze = C(0.72f, 0.8f, 0.82f), Background = C(0.62f, 0.74f, 0.8f), HazeAmount = 0.8f,
            Ambient = C(0.6f, 0.74f, 0.88f), Equator = C(0.6f, 0.68f, 0.72f), AmbientAmount = 0.7f,
        };

        // The gorge: rose light bounced from wall to wall, violet shade.
        static readonly MapSky CanyonRose = new MapSky
        {
            Name = "canyon rose",
            Sun = C(1f, 0.99f, 0.98f), SunStrength = 1.03f, Shadow = 1.08f,
            Haze = C(0.8f, 0.64f, 0.6f), Background = C(0.7f, 0.6f, 0.64f), HazeAmount = 0.75f, FogScale = 0.95f,
            Ambient = C(0.66f, 0.64f, 0.86f), Equator = C(0.68f, 0.58f, 0.66f), AmbientAmount = 0.7f,
        };

        // Crown Mesa: late afternoon on the high table, long amber light and blue shade.
        static readonly MapSky HighTable = new MapSky
        {
            Name = "high table",
            Sun = C(1f, 1f, 0.94f), SunStrength = 1.05f, Shadow = 1.06f,
            Haze = C(0.86f, 0.74f, 0.62f), Background = C(0.62f, 0.64f, 0.76f), HazeAmount = 0.75f, FogScale = 1.1f,
            Ambient = C(0.56f, 0.64f, 0.88f), Equator = C(0.6f, 0.58f, 0.7f), AmbientAmount = 0.75f,
        };

        // Longwinter Hollow: the snow has stopped; a clear, bitter day, low bright sun and deep blue shade.
        static readonly MapSky ColdClear = new MapSky
        {
            Name = "cold clear", Veil = 0.7f,
            Sun = C(1f, 0.99f, 0.98f), SunStrength = 0.86f, Shadow = 0.95f,
            Haze = C(0.72f, 0.8f, 0.92f), Background = C(0.54f, 0.68f, 0.88f), HazeAmount = 0.85f, FogScale = 1.05f,
            Ambient = C(0.52f, 0.67f, 0.98f), Equator = C(0.54f, 0.64f, 0.84f), AmbientAmount = 0.9f,
            WeatherShare = 0.7f,
        };

        // The bayou's own night: a green moon through wet air, lighter than the Eclipse's, so the mud roads show.
        static readonly MapSky BogMoon = new MapSky
        {
            Name = "bog moon", Veil = 0.8f,
            Sun = C(0.86f, 1.02f, 1.4f), SunStrength = 0.98f, Shadow = 0.8f,
            Haze = C(0.17f, 0.23f, 0.25f), Background = C(0.04f, 0.07f, 0.08f), HazeAmount = 0.95f, FogScale = 0.8f,
            Ambient = C(0.66f, 0.76f, 0.9f), Equator = C(0.56f, 0.62f, 0.66f), AmbientAmount = 0.95f,
            Lamps = 1f, WeatherShare = 0.35f,
        };

        // The final battle: a low green-black lid over the bog; the lanterns show, the ground still reads.
        static readonly MapSky HagSky = new MapSky
        {
            Name = "hag sky",
            Sun = C(0.84f, 0.95f, 0.8f), SunStrength = 0.85f, Shadow = 0.75f,
            Haze = C(0.2f, 0.27f, 0.2f), Background = C(0.07f, 0.1f, 0.07f), HazeAmount = 0.9f, FogScale = 0.85f,
            Ambient = C(0.64f, 0.74f, 0.64f), Equator = C(0.52f, 0.6f, 0.5f), AmbientAmount = 0.85f,
            Lamps = 0.8f, WeatherShare = 0.4f,
        };

        public static MapSky For(MapLayout layout)
        {
            switch (layout)
            {
                case MapLayout.OneLane: return DustyMorning;
                case MapLayout.ThreeLanes: return MissionGold;
                case MapLayout.Splitwater: return RiverLight;
                case MapLayout.SawtoothGorge: return CanyonRose;
                case MapLayout.CrownMesa: return HighTable;
                case MapLayout.LongwinterHollow: return ColdClear;
                case MapLayout.HangmossBayou: return BogMoon;
                case MapLayout.HoarfrostPass: return Overcast;
                case MapLayout.ThunderheadStrand: return Anvil;
                case MapLayout.WindscourPrairie: return YellowHaze;
                case MapLayout.AshfallCaldera: return RedSmoke;
                case MapLayout.BitterFlats: return Glare;
                case MapLayout.IronhorseCut: return CoalDusk; // content wave
                case MapLayout.Wheelhouse: return Gaslight;
                case MapLayout.BlackSpire: return HagSky;
                default: return None;
            }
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
        static readonly Color Lamp = new Color(2.5f, 1.22f, 0.34f);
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
