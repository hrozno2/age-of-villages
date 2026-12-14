using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The match's sound. Synthesises every clip at load (<see cref="Synth"/>), plays a quiet wind and music bed,
    /// and after every tick turns the sim's changes (<see cref="AudioEvents"/>) into one-shots on a fixed pool of
    /// AudioSources, through the <see cref="SoundDirector"/>'s distance, zoom and voice limits. UI buttons click.
    /// M mutes, minus and equals step the master volume; both are kept in PlayerPrefs. Attaches itself to the scene's
    /// <see cref="MatchRunner"/>, so the scene needs no edit. Without an audio device it stays silent and never throws.
    /// </summary>
    public sealed class MatchAudio : MonoBehaviour
    {
        public const string MasterKey = "audio.master", MutedKey = "audio.muted";
        const float VolumeStep = 0.1f;

        MatchRunner runner;
        AudioTuning tuning;
        AudioEvents events;
        SoundDirector director;
        AudioClip[] clips;
        AudioSource[] pool;
        AudioSource music, wind;
        readonly List<AudioEvent> pending = new List<AudioEvent>();
        RtsCamera rts;
        Camera cam;
        UIDocument ui;
        int salt;
        bool silent;

        /// <summary>The master volume 0..1 and mute, as stored in PlayerPrefs.</summary>
        public float Master { get; private set; }
        public bool Muted { get; private set; }
        /// <summary>Milliseconds spent synthesising the clips at load.</summary>
        public float SynthMs { get; private set; }
        /// <summary>Average milliseconds of this component's own work per frame (event diff, planning, playing).</summary>
        public float AverageFrameMs { get { return frames > 0 ? (float)(work.Elapsed.TotalMilliseconds / frames) : 0f; } }
        /// <summary>Voices started and refused since the match started.</summary>
        public int Started { get; private set; }
        public int Refused { get; private set; }
        public bool Silent { get { return silent; } }
        public SoundDirector Director { get { return director; } }

        readonly Stopwatch work = new Stopwatch();
        int frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachToRunner();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { AttachToRunner(); }

        static void AttachToRunner()
        {
            var r = FindAnyObjectByType<MatchRunner>();
            if (r != null && r.GetComponent<MatchAudio>() == null) r.gameObject.AddComponent<MatchAudio>();
        }

        void Awake()
        {
            runner = GetComponent<MatchRunner>();
            tuning = AudioTuning.Load();
            events = new AudioEvents(tuning);
            Master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, tuning.masterDefault));
            Muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;

            int n = Enum.GetValues(typeof(Sound)).Length;
            var peaks = new float[n];
            var secs = new float[n];
            clips = new AudioClip[n];
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++)
            {
                var samples = Synth.Make((Sound)i, tuning.sampleRate);
                var st = ClipStats.Of(samples, tuning.sampleRate);
                peaks[i] = st.Peak; secs[i] = st.Seconds;
                try
                {
                    var clip = AudioClip.Create(((Sound)i).ToString(), samples.Length, 1, tuning.sampleRate, false);
                    clip.SetData(samples, 0);
                    clips[i] = clip;
                }
                catch (Exception) { silent = true; }
            }
            SynthMs = (float)sw.Elapsed.TotalMilliseconds;
            director = new SoundDirector(tuning, peaks, secs);
            director.Limiter.Cut = slot => { if (pool != null && pool[slot] != null) pool[slot].Stop(); };

            var holder = new GameObject("Audio");
            holder.transform.SetParent(transform, false);
            pool = new AudioSource[tuning.maxVoices];
            for (int i = 0; i < pool.Length; i++) pool[i] = Source(holder, false);
            music = Source(holder, true);
            wind = Source(holder, true);
            if (!silent)
            {
                music.clip = clips[(int)Sound.Music]; music.volume = tuning.musicGain;
                wind.clip = clips[(int)Sound.Wind]; wind.volume = tuning.windGain;
            }
            ApplyMaster();
        }

        static AudioSource Source(GameObject holder, bool loop)
        {
            var a = holder.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            a.dopplerLevel = 0f;
            a.priority = loop ? 0 : 128;
            return a;
        }

        void OnEnable()
        {
            if (runner == null) return;
            runner.MatchStarted += OnMatchStarted;
            runner.Ticked += OnTicked;
        }

        void OnDisable()
        {
            if (runner == null) return;
            runner.MatchStarted -= OnMatchStarted;
            runner.Ticked -= OnTicked;
        }

        void Start()
        {
            OnMatchStarted();
            Play(music); Play(wind);
            HookUi();
        }

        static void Play(AudioSource a)
        {
            try { if (a != null && a.clip != null && !a.isPlaying) a.Play(); } catch (Exception) { }
        }

        void OnMatchStarted()
        {
            if (runner == null || runner.Match == null) return;
            events.Reset(runner.Match, runner.HumanPlayer);
            director.Limiter.Clear();
            for (int i = 0; i < pool.Length; i++) if (pool[i] != null) pool[i].Stop();
            Started = Refused = 0;
        }

        void OnTicked()
        {
            work.Start();
            pending.Clear();
            events.Collect(runner.Match, pending);
            var pose = Pose();
            double now = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < pending.Count; i++) PlayEvent(pending[i], now, pose);
            work.Stop();
        }

        void PlayEvent(AudioEvent e, double now, ListenerPose pose)
        {
            if (!director.Plan(e, now, pose, ++salt, out var v)) { Refused++; return; }
            Started++;
            if (silent) return;
            var a = pool[v.Slot];
            try
            {
                a.Stop();
                a.clip = clips[(int)v.Sound];
                a.volume = v.Volume;
                a.panStereo = v.Pan;
                a.pitch = v.Pitch;
                if (v.Delay > 0f) a.PlayDelayed(v.Delay); else a.Play();
            }
            catch (Exception) { silent = true; }
        }

        /// <summary>Plays a sound heard everywhere (UI feedback, tests).</summary>
        public void PlayGlobal(Sound s)
        {
            PlayEvent(new AudioEvent { Sound = s, Global = true, Seed = (int)s }, Time.realtimeSinceStartupAsDouble, Pose());
        }

        ListenerPose Pose()
        {
            if (rts == null) rts = FindAnyObjectByType<RtsCamera>();
            if (rts != null) return new ListenerPose { Focus = rts.Focus, Height = rts.Height, Right = rts.transform.right };
            if (cam == null) cam = Camera.main;
            if (cam == null) return new ListenerPose { Everywhere = true };
            var p = cam.transform.position;
            return new ListenerPose { Focus = new Vector3(p.x, 0f, p.z), Height = p.y, Right = cam.transform.right };
        }

        void HookUi()
        {
            ui = FindAnyObjectByType<UIDocument>();
            if (ui != null && ui.rootVisualElement != null)
                ui.rootVisualElement.RegisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
        }

        void OnDestroy()
        {
            if (ui != null && ui.rootVisualElement != null) ui.rootVisualElement.UnregisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
            if (clips != null) foreach (var c in clips) if (c != null) Destroy(c);
        }

        void OnUiClick(ClickEvent e)
        {
            for (var el = e.target as VisualElement; el != null; el = el.parent)
                if (el is Button) { PlayGlobal(Sound.UiClick); return; }
        }

        void Update()
        {
            work.Start();
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.mKey.wasPressedThisFrame) SetMuted(!Muted);
                if (k.minusKey.wasPressedThisFrame) SetMaster(Master - VolumeStep);
                if (k.equalsKey.wasPressedThisFrame) SetMaster(Master + VolumeStep);
            }
            work.Stop();
            frames++;
        }

        public void SetMaster(float v)
        {
            Master = Mathf.Clamp01(Mathf.Round(v * 10f) / 10f);
            PlayerPrefs.SetFloat(MasterKey, Master);
            ApplyMaster();
        }

        public void SetMuted(bool m)
        {
            Muted = m;
            PlayerPrefs.SetInt(MutedKey, m ? 1 : 0);
            ApplyMaster();
        }

        void ApplyMaster() { AudioListener.volume = Muted ? 0f : Master; }
    }
}
