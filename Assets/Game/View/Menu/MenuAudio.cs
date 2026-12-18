using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The main menu's own sound, synthesised like the match's (<see cref="Synth"/>): a soft tick on hover, the match's
    /// UI click on press, a lower click going back, and the music bed with the wind under it, faded in. Volume and mute
    /// follow the settings (they set AudioListener.volume). Replaced wholesale by <see cref="MenuSounds.Override"/>.
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        public enum Cue { Hover, Press, Back, Open }

        AudioSource ui, music, wind;
        AudioClip click;
        float fade;
        float lastHover = -1f;
        const float MusicVolume = 0.32f, WindVolume = 0.16f, FadeSeconds = 2.5f;

        void Awake()
        {
            MenuSounds.Local = this;
            int rate = 44100;
            try { rate = AudioTuning.Load().sampleRate; } catch (Exception) { }
            try
            {
                click = Clip(Sound.UiClick, rate);
                ui = Source(false);
                if (!Application.isBatchMode)
                {
                    music = Source(true); music.clip = Clip(Sound.Music, rate); music.volume = 0f; music.Play();
                    wind = Source(true); wind.clip = Clip(Sound.Wind, rate); wind.volume = 0f; wind.Play();
                }
            }
            catch (Exception e) { Debug.Log("Menu audio is off: " + e.Message); }
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            return s;
        }

        static AudioClip Clip(Sound s, int rate)
        {
            var samples = Synth.Make(s, rate);
            var clip = AudioClip.Create("Menu " + s, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void Update()
        {
            if (fade >= 1f) return;
            fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / FadeSeconds);
            if (music != null) music.volume = MusicVolume * fade;
            if (wind != null) wind.volume = WindVolume * fade;
        }

        public void Play(Cue cue)
        {
            if (ui == null || click == null) return;
            switch (cue)
            {
                case Cue.Hover:
                    // A run of hovers (a sweep across a row) ticks at most every 60 ms.
                    if (Time.unscaledTime - lastHover < 0.06f) return;
                    lastHover = Time.unscaledTime;
                    ui.pitch = 1.9f; ui.PlayOneShot(click, 0.18f); break;
                case Cue.Press: ui.pitch = 1f; ui.PlayOneShot(click, 0.7f); break;
                case Cue.Back: ui.pitch = 0.72f; ui.PlayOneShot(click, 0.55f); break;
                default: ui.pitch = 0.85f; ui.PlayOneShot(click, 0.4f); break;
            }
        }

        void OnDestroy()
        {
            if (MenuSounds.Local == this) MenuSounds.Local = null;
            foreach (var s in new[] { ui, music, wind }) if (s != null && s.clip != null) Destroy(s.clip);
            if (click != null) Destroy(click);
        }
    }
}
