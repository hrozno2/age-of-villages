using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>How much of the desert dressing one graphics level draws.</summary>
    [Serializable]
    public class TerrainLevelTuning
    {
        /// <summary>The ground shader with zones, relief, ripples and cloud shadows (false: the plain lit ground).</summary>
        public bool groundShader = true;
        /// <summary>Scales every prop roll: 1 is the authored density.</summary>
        public float propDensity = 1f;
        /// <summary>Small props (pebbles, tufts, bones) that cast no shadow.</summary>
        public bool smallProps = true;
        /// <summary>Set pieces: wagons, fences, camps, First Landing wreckage.</summary>
        public bool setPieces = true;
        public bool sky = true, mountains = true, water = true, heatShimmer = true;
        public int lizards = 3, dustDevils = 1, tumbleweeds = 2, buzzards = 3;
        /// <summary>Lane dust puffs and campfire smoke puffs a second near the view (0 = none).</summary>
        public float laneDust = 3f, campSmoke = 4f;
    }

    /// <summary>
    /// The terrain look's numbers, read from Resources/terrain.json (view only). Per graphics level, plus the light,
    /// grade, wind and cloud settings. Missing fields keep the defaults written here.
    /// </summary>
    [Serializable]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TerrainTuning
    {
        public const string ResourceName = "terrain";

        public TerrainLevelTuning low = new TerrainLevelTuning
        {
            groundShader = false, propDensity = 0.45f, smallProps = false, setPieces = true, sky = false, mountains = true,
            water = false, heatShimmer = false, lizards = 0, dustDevils = 0, tumbleweeds = 1, buzzards = 2, laneDust = 0f, campSmoke = 1.5f,
        };
        public TerrainLevelTuning medium = new TerrainLevelTuning
        {
            propDensity = 0.75f, heatShimmer = false, tumbleweeds = 1, buzzards = 2, laneDust = 2f, campSmoke = 3f,
        };
        public TerrainLevelTuning high = new TerrainLevelTuning();

        /// <summary>The wind's heading in degrees (0 = +z, 90 = +x): ripples lie across it, dust and weeds go with it.</summary>
        public float windHeading = 68f;
        /// <summary>Seconds, more or less, with none between two tumbleweeds and between two dust devils.</summary>
        public float tumbleweedRest = 30f, dustDevilRest = 60f;
        /// <summary>Cloud shadows: how dark (0..1), how big (world units per noise tile), and how fast they drift (units/s).</summary>
        public float cloudShadow = 0.22f, cloudScale = 70f, cloudSpeed = 1.6f;
        /// <summary>The dusty air over the far ground: how much of the haze lies over the picture's far edge (0..1).</summary>
        public float veil = 0.34f;
        /// <summary>The sun: pitch above the horizon and heading, degrees; colour multiplier and intensity.</summary>
        public float sunPitch = 31f, sunYaw = 58f, sunIntensity = 1.62f, shadowStrength = 0.8f;
        public float[] sunColor = { 1f, 0.8f, 0.6f };
        /// <summary>The desert's part of the grade: exposure, highlights pushed warm, shadows a touch cool. The other colours
        /// are cine.json's look, shared with the scenes.</summary>
        public float exposure = 0.26f;
        public float[] gradeHighlights = { 1.04f, 1.0f, 0.93f, 0.02f };
        public float[] gradeShadows = { 0.96f, 0.98f, 1.05f, -0.02f };

        public TerrainLevelTuning For(GraphicsQuality.Level level)
        {
            return level == GraphicsQuality.Level.Low ? low : level == GraphicsQuality.Level.Medium ? medium : high;
        }

        public Vector3 Wind
        {
            get { float a = windHeading * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)); }
        }

        static TerrainTuning cached;

        public static TerrainTuning Current
        {
            get
            {
                if (cached == null)
                {
                    var asset = Resources.Load<TextAsset>(ResourceName);
                    cached = asset != null ? JsonUtility.FromJson<TerrainTuning>(asset.text) : new TerrainTuning();
                }
                return cached;
            }
        }

        public static Color Col(float[] c, Color fallback)
        {
            if (c == null || c.Length < 3) return fallback;
            return new Color(c[0], c[1], c[2], c.Length > 3 ? c[3] : 1f);
        }
    }

    /// <summary>The graphics level the terrain dressing builds for: the player's setting, High under test (as the
    /// rest of the game), or what a test forces.</summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class TerrainDetail
    {
        /// <summary>For tests and measurements: build for this level instead.</summary>
        public static GraphicsQuality.Level? Force;

        public static GraphicsQuality.Level Level
        {
            get
            {
                if (Force.HasValue) return Force.Value;
                if (Application.isBatchMode) return GraphicsQuality.Level.High;
                return GraphicsQuality.Current;
            }
        }

        public static TerrainLevelTuning Tuning { get { return TerrainTuning.Current.For(Level); } }
    }
}
