using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The player's per-bus volumes (music, effects, ambience, interface, voices), 0..1 in PlayerPrefs, on top of the master
    /// volume and mute that <see cref="GameSettings"/> keeps. The settings (<see cref="SettingsPanel"/>) set them; what plays
    /// follows on its next frame.
    /// </summary>
    public static class SoundSettings
    {
        public const string MusicKey = "audio.music", FxKey = "audio.sfx", AmbienceKey = "audio.ambience", UiKey = "audio.ui", VoiceKey = "audio.voice";
        public const float Default = 0.8f;

        static readonly float[] cache = { -1f, -1f, -1f, -1f, -1f };

        public static string KeyOf(Bus b)
        {
            switch (b) { case Bus.Music: return MusicKey; case Bus.Ambience: return AmbienceKey; case Bus.Ui: return UiKey; case Bus.Voice: return VoiceKey; default: return FxKey; }
        }

        /// <summary>The bus's volume 0..1 (cached after the first read, so it costs nothing per frame).</summary>
        public static float Get(Bus b)
        {
            int i = (int)b;
            if (cache[i] < 0f) cache[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyOf(b), Default));
            return cache[i];
        }

        public static void Set(Bus b, float v)
        {
            v = Mathf.Clamp01(Mathf.Round(v * 20f) / 20f);
            cache[(int)b] = v;
            PlayerPrefs.SetFloat(KeyOf(b), v);
        }

        /// <summary>Forget the cached values (tests that rewrite PlayerPrefs).</summary>
        public static void Reload() { for (int i = 0; i < cache.Length; i++) cache[i] = -1f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Reload(); }
    }
}
