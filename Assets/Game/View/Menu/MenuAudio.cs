using System;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The main menu's own sound, synthesised like the match's (<see cref="Synth"/>): the match's wooden
    /// taps on hover and press, a drawer pushed home going back and pulled out opening a page, and the music bed with the wind under it, faded in. Volume and mute
    /// follow the settings (they set AudioListener.volume). Replaced wholesale by <see cref="MenuSounds.Override"/>.
    /// </summary>
    public sealed class MenuAudio : MonoBehaviour
    {
        public enum Cue { Hover, Press, Back, Open }

        AudioSource ui, music, wind;
        AudioClip hover, click, back, open;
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
                hover = Clip(Sound.UiHover, rate); click = Clip(Sound.UiClick, rate); back = Clip(Sound.UiClose, rate); open = Clip(Sound.UiOpen, rate);
                ui = Source(false);
                // The title theme and the wind now come from the sound lane's music and ambience; this keeps the clicks.
            }
            catch (Exception e) { Debug.Log("Menu audio is off: " + e.Message); }
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f;
            s.mute = Application.isBatchMode; // a scripted run (tests) is never heard
            return s;
        }

        static AudioClip Clip(Sound s, int rate)
        {
            var samples = Synth.Make(s, 0, rate);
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
                    ui.PlayOneShot(hover, 0.07f); break;
                case Cue.Press: ui.PlayOneShot(click, 0.3f); break;
                case Cue.Back: ui.PlayOneShot(back, 0.24f); break;
                default: ui.PlayOneShot(open, 0.24f); break;
            }
        }

        void OnDestroy()
        {
            if (MenuSounds.Local == this) MenuSounds.Local = null;
            foreach (var s in new[] { ui, music, wind }) if (s != null && s.clip != null) Destroy(s.clip);
            foreach (var c in new[] { hover, click, back, open }) if (c != null) Destroy(c);
        }
    }
}
