using System.Collections.Generic;
using AgeOfVillages.View.Cine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Plays the audiologs. It outlives the scenes, so a recording started in a menu carries on through the loading
    /// screen into the match, waits while a cutscene plays, and goes on after it. The music ducks under the voice.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class AudiologPlayer : MonoBehaviour
    {
        const float BrowseDelay = 1.5f, GapSeconds = 1.2f, VoiceVolume = 0.35f, HissVolume = 0.013f;

        public static AudiologPlayer Instance { get; private set; }

        /// <summary>Tests: whether recordings start by themselves; null decides by the setting (never in batch runs).</summary>
        public static bool? ForceAuto;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; ForceAuto = null; }

        public static AudiologPlayer Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Audiologs");
            DontDestroyOnLoad(go);
            return Instance = go.AddComponent<AudiologPlayer>();
        }

        Audiologs logs;
        AudioSource voice, hiss;
        AudioClip noise;
        AudiologStrip strip;
        CineDirector cine;
        readonly Queue<Audiologs.Log> waiting = new Queue<Audiologs.Log>();
        List<string> captions = new List<string>();
        Audiologs.Times times;
        float browseAt = -1f, lookAt;
        bool inMatch;

        public Audiologs.Log Current { get; private set; }
        public bool Paused { get; private set; }
        /// <summary>A cutscene has the floor: the recording waits for it.</summary>
        public bool Held { get; private set; }
        public bool Running { get { return Current != null && !Paused && !Held; } }
        public float At { get; private set; }
        public float Length { get { return times != null ? times.length : 0f; } }
        public bool Voiced { get { return voice != null && voice.clip != null; } }
        public AudiologStrip Strip { get { return strip; } }

        static bool Auto { get { return ForceAuto ?? (Audiologs.On && !Application.isBatchMode); } }

        void Awake()
        {
            logs = Audiologs.Load();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0f; voice.priority = 0;
            voice.ignoreListenerPause = true;
            // An old wax machine: no bass, no air.
            gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 220f;
            gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 5200f;
            hiss = new GameObject("Hiss").AddComponent<AudioSource>();
            hiss.transform.SetParent(transform, false);
            hiss.playOnAwake = false; hiss.loop = true; hiss.spatialBlend = 0f; hiss.ignoreListenerPause = true;
            voice.volume = hiss.volume = 0f; // follow the settings from the first frame on
            voice.mute = hiss.mute = Application.isBatchMode; // a scripted run (tests) is never heard
            hiss.clip = noise = Hiss();
            SceneManager.sceneLoaded += OnScene;
            AudioSettings.OnAudioConfigurationChanged += OnNewDevice;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnScene;
            AudioSettings.OnAudioConfigurationChanged -= OnNewDevice;
            if (strip != null) strip.Destroy();
            if (noise != null) Destroy(noise);
            if (Instance == this) Instance = null;
        }

        // A new sound device (headphones in or out) empties what was made in code; the recording itself goes on by Update.
        void OnNewDevice(bool deviceWasChanged) { Destroy(noise); hiss.clip = noise = Hiss(); }

        void OnScene(Scene s, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) { cine = null; lookAt = 0f; browseAt = -1f; }
        }

        // ---------------- What the game asks for ----------------

        /// <summary>A menu where the player takes time to choose has opened: the next recording starts after a moment.</summary>
        public void Browse() { if (browseAt < 0f) browseAt = Time.unscaledTime + BrowseDelay; }

        /// <summary>The player came to a moment that has a recording. It plays now, or after the one that is playing.</summary>
        public void Find(string id)
        {
            var l = logs.Get(id);
            if (l == null) return;
            Audiologs.MarkFound(l);
            if (l == Current || waiting.Contains(l)) return;
            if (Current != null && At > 0f) { waiting.Enqueue(l); return; }
            Open(l, Auto && Audiologs.Voice(l) != null);
        }

        /// <summary>Plays this recording from its start, now.</summary>
        public bool Play(string id)
        {
            var l = logs.Get(id);
            if (l == null) return false;
            Audiologs.MarkFound(l);
            Open(l, true);
            return true;
        }

        public void Toggle()
        {
            if (Current == null) { var l = logs.Next(null); if (l != null) Open(l, true); return; }
            Paused = !Paused;
            Sound();
        }

        public void Next()
        {
            var l = waiting.Count > 0 ? waiting.Dequeue() : logs.Next(Current);
            if (l != null) Open(l, true);
        }

        /// <summary>Puts the machine away until a recording is asked for again.</summary>
        public void Stop()
        {
            Current = null; times = null; At = 0f; Paused = false;
            waiting.Clear();
            browseAt = -1f;
            voice.Stop(); voice.clip = null;
            Sound();
        }

        void Open(Audiologs.Log l, bool play)
        {
            Current = l;
            At = 0f;
            Paused = !play;
            browseAt = -1f;
            voice.Stop();
            voice.clip = Audiologs.Voice(l);
            captions = Audiologs.Captions(l.text);
            times = logs.TimesOf(l, voice.clip);
            Sound();
        }

        // Puts the sources in the state the player and the cutscenes ask for.
        void Sound()
        {
            if (Running && voice.clip != null)
            {
                if (!voice.isPlaying) { voice.time = Mathf.Clamp(At, 0f, Mathf.Max(0f, voice.clip.length - 0.05f)); voice.Play(); }
                if (!hiss.isPlaying) hiss.Play();
            }
            else { if (voice.isPlaying) voice.Pause(); if (hiss.isPlaying) hiss.Stop(); }
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (now >= lookAt) { lookAt = now + 0.25f; Look(); }
            if (browseAt >= 0f && now >= browseAt)
            {
                browseAt = -1f;
                var l = Current == null && Auto ? logs.Next(null) : null;
                if (l != null && !Audiologs.Heard(l) && Audiologs.Voice(l) != null) Open(l, true);
            }
            float volume = SoundSettings.Get(Bus.Voice);
            voice.volume = VoiceVolume * volume; hiss.volume = HissVolume * volume;
            if (Running)
            {
                At += Mathf.Min(Time.unscaledDeltaTime, 0.25f);
                if (voice.isPlaying) At = voice.time;
                else if (voice.clip != null && At < Length - 0.3f) Sound(); // the device or the window went away for a moment
                if (voice.clip != null && AudioEngine.Instance != null) AudioEngine.Instance.Duck(0.4f);
                if (At >= Length - 0.02f) Finish();
            }
            if (strip != null) strip.Tick(this, logs, Time.unscaledDeltaTime);
        }

        void Finish()
        {
            Audiologs.MarkHeard(Current);
            bool voiced = Voiced;
            Put();
            if (waiting.Count > 0) { var l = waiting.Dequeue(); Open(l, true); }
            else if (!inMatch && voiced && Auto) browseAt = Time.unscaledTime + GapSeconds;
        }

        void Put() { Current = null; times = null; At = 0f; voice.Stop(); voice.clip = null; Sound(); }

        // Where we are: a match (a HUD) or a menu, whether a cutscene plays, and a strip in that screen's panel.
        void Look()
        {
            var hud = FindAnyObjectByType<HudController>();
            inMatch = hud != null;
            if (inMatch && Current != null && Paused && At <= 0f) Put(); // only a recording that was started comes along
            if (cine == null) cine = FindAnyObjectByType<CineDirector>();
            bool held = cine != null && cine.Playing;
            if (held != Held) { Held = held; Sound(); }
            UIDocument host = hud != null ? hud.GetComponent<UIDocument>() : null;
            if (host == null) { var menu = FindAnyObjectByType<MainMenu>(); host = menu != null ? menu.GetComponent<UIDocument>() : null; }
            if (strip != null && !strip.On(host)) { strip.Destroy(); strip = null; }
            if (strip == null && host != null && host.rootVisualElement != null && host.rootVisualElement.panel != null)
                strip = new AudiologStrip(host, inMatch, Toggle, Next, Stop);
        }

        /// <summary>The caption being spoken now.</summary>
        public string Caption
        {
            get
            {
                if (times == null || captions.Count == 0) return "";
                int i = 0;
                while (i + 1 < captions.Count && times.starts[i + 1] <= At) i++;
                return captions[i];
            }
        }

        static AudioClip Hiss()
        {
            const int rate = 22050, n = rate * 4;
            var x = new float[n];
            uint s = 2463534242u;
            float low = 0f, tick = 0f;
            for (int i = 0; i < n; i++)
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                float w = s / 2147483648f - 1f;
                low += (w - low) * 0.35f;
                if (s % 5500u == 0u) tick = 0.9f;
                x[i] = Mathf.Clamp(low * 0.35f + tick * w, -1f, 1f);
                tick *= 0.9f;
            }
            var c = AudioClip.Create("Audiolog hiss", n, 1, rate, false);
            c.SetData(x, 0);
            return c;
        }
    }
}
