using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The scenes' look: a warm grade (colour filter, white balance, a little more contrast, a little less colour)
    /// and a vignette, as one global post volume above the time-of-day volume, faded in by weight. The volume is
    /// switched off while no scene plays, so it costs nothing then. On the Low graphics preset the vignette follows
    /// cine.json's lowVignette.
    /// </summary>
    public sealed class CineGrade
    {
        readonly GameObject go;
        readonly Volume volume;
        readonly VolumeProfile profile;
        readonly Vignette vignette;

        public float Weight { get { return volume.enabled ? volume.weight : 0f; } }

        /// <summary>The look's colours, without the vignette: the one grade that scenes and play (<see cref="Atmosphere"/>) share.</summary>
        public static ColorAdjustments AddColours(VolumeProfile profile, CineLook look)
        {
            var grade = profile.Add<ColorAdjustments>(false);
            grade.colorFilter.Override(look.filter);
            grade.saturation.Override(look.saturation);
            grade.contrast.Override(look.contrast);
            var balance = profile.Add<WhiteBalance>(false);
            balance.temperature.Override(look.temperature);
            balance.tint.Override(look.tint);
            return grade;
        }

        public CineGrade(Transform parent, CineLook look)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Cine grade (runtime)";
            AddColours(profile, look);
            vignette = profile.Add<Vignette>(false);
            vignette.color.Override(new Color(0.09f, 0.04f, 0.02f));
            bool low = GraphicsQuality.Current == GraphicsQuality.Level.Low && !look.lowVignette;
            vignette.intensity.Override(low ? 0f : look.vignette);
            vignette.smoothness.Override(look.vignetteSmooth);
            go = new GameObject("Cine grade");
            go.transform.SetParent(parent, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            volume.enabled = false;
        }

        public void Set(float weight)
        {
            weight = Mathf.Clamp01(weight);
            bool on = weight > 0.001f;
            if (volume.enabled != on) volume.enabled = on;
            if (on) volume.weight = weight;
        }

        public void Destroy()
        {
            if (go != null) Object.Destroy(go);
            if (profile != null) Object.Destroy(profile);
        }
    }

    /// <summary>The clock's strike: a bell made in code once (a few inharmonic partials with a long decay), played
    /// on the director's own audio source.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CineBell
    {
        static AudioClip clip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { clip = null; }

        public static AudioClip Clip
        {
            get
            {
                if (clip != null) return clip;
                const int rate = 22050;
                int n = rate * 3;
                var x = new float[n];
                // Partials of a bell (hum, prime, tierce, quint, nominal) over a 220 Hz strike tone.
                float[] ratio = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.74f, 3.76f };
                float[] gain = { 0.35f, 0.5f, 0.28f, 0.18f, 0.32f, 0.12f, 0.08f };
                float[] decay = { 0.9f, 1.4f, 1.9f, 2.4f, 2.2f, 3.6f, 5f };
                const float f0 = 220f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)rate;
                    float v = 0f;
                    for (int k = 0; k < ratio.Length; k++)
                        v += gain[k] * Mathf.Exp(-t * decay[k]) * Mathf.Sin(2f * Mathf.PI * f0 * ratio[k] * t + k);
                    float attack = Mathf.Clamp01(t / 0.004f);
                    x[i] = v * attack * 0.45f;
                }
                clip = AudioClip.Create("Cine bell", n, 1, rate, false);
                clip.SetData(x, 0);
                return clip;
            }
        }
    }
}
