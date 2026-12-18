using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The match's side of the sound: after every tick turns the sim's changes (<see cref="AudioEvents"/>) into sounds
    /// on the <see cref="AudioEngine"/>, feeds the fight level to the music, cues High noon and the end stings, sets the
    /// map's wind and puts a campfire at each town hall. M mutes, minus and equals step the master volume; both are kept
    /// in PlayerPrefs. Attaches itself to the scene's <see cref="MatchRunner"/>, so the scene needs no edit.
    /// </summary>
    public sealed class MatchAudio : MonoBehaviour
    {
        public const string MasterKey = "audio.master", MutedKey = "audio.muted";
        const float VolumeStep = 0.1f;

        MatchRunner runner;
        AudioTuning tuning;
        AudioEvents events;
        AudioEngine engine;
        readonly List<AudioEvent> pending = new List<AudioEvent>(64);

        /// <summary>The master volume 0..1 and mute, as stored in PlayerPrefs.</summary>
        public float Master { get; private set; }
        public bool Muted { get; private set; }
        /// <summary>The engine now (it outlives scenes, but may be replaced; the match sets a new one up on its next tick).</summary>
        public AudioEngine Engine { get { Acquire(); return engine; } }
        public AudioEvents Events { get { return events; } }
        /// <summary>Events the sim asked for since the match started (before the engine's limits).</summary>
        public int Requested { get; private set; }
        /// <summary>Average milliseconds of the event diff per tick.</summary>
        public float AverageTickMs { get { return ticks > 0 ? (float)(diff.Elapsed.TotalMilliseconds / ticks) : 0f; } }
        public long TickAllocatedBytes { get; private set; }

        readonly Stopwatch diff = new Stopwatch();
        int ticks;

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
            engine = AudioEngine.Ensure();
            tuning = engine != null ? engine.Tuning : AudioTuning.Load();
            events = new AudioEvents(tuning);
            Master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, tuning.masterDefault));
            Muted = PlayerPrefs.GetInt(MutedKey, 0) != 0;
            ApplyMaster();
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
            Acquire();
            OnMatchStarted();
            if (engine != null) engine.RescanUi();
        }

        void OnDestroy() { if (engine != null && engine == AudioEngine.Instance) engine.LeaveMatch(); }

        void OnMatchStarted()
        {
            if (runner == null || runner.Match == null) return;
            events.Reset(runner.Match, runner.HumanPlayer);
            Requested = 0; ticks = 0; diff.Reset(); TickAllocatedBytes = 0;
            SetUp();
        }

        /// <summary>Takes the current engine; a new one gets the match's music, wind and campfires.</summary>
        void Acquire()
        {
            var e = AudioEngine.Ensure();
            if (e == engine) return;
            engine = e;
            if (runner != null && runner.Match != null) SetUp();
        }

        void SetUp()
        {
            if (engine == null) return;
            engine.Director.Limiter.Clear();
            engine.CueMusic(Cue.Town);
            engine.Prepare(Cue.HighNoon); engine.Prepare(Cue.Victory); engine.Prepare(Cue.Defeat);
            engine.SetWind(tuning.WindFor(runner.Layout.ToString()));
            engine.ClearEmitters();
            var halls = runner.Match.State.Map.TownHalls;
            if (halls != null) for (int i = 0; i < halls.Length && i < 2; i++) engine.AddEmitter(Bed.Campfire, WorldSpace.TileCenter(halls[i]) + new Vector3(2.5f, 0f, -2.5f));
        }

        void OnTicked()
        {
            if (runner.Match == null) return;
            Acquire();
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            diff.Start();
            pending.Clear();
            if (engine != null) events.Focus = engine.ListenerNow().Focus;
            events.Collect(runner.Match, pending);
            Requested += pending.Count;
            diff.Stop();
            ticks++;
            TickAllocatedBytes += System.Math.Max(0L, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
            if (engine == null) return;
            engine.PlayAll(pending);
            engine.SetIntensity(events.Combat / Mathf.Max(0.1f, tuning.music.tensionAt));
            if (events.HighNoonNow) engine.CueMusic(Cue.HighNoon);
            if (events.EndedNow != 0) engine.CueMusic(events.EndedNow > 0 ? Cue.Victory : Cue.Defeat);
        }

        /// <summary>Plays a sound heard everywhere (UI feedback, tests).</summary>
        public void PlayGlobal(Sound s) { if (engine != null) engine.Play(s, true, Vector3.zero); }

        void Update()
        {
            var k = Keyboard.current;
            if (k == null) return;
            if (k.mKey.wasPressedThisFrame) SetMuted(!Muted);
            if (k.minusKey.wasPressedThisFrame) SetMaster(Master - VolumeStep);
            if (k.equalsKey.wasPressedThisFrame) SetMaster(Master + VolumeStep);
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
