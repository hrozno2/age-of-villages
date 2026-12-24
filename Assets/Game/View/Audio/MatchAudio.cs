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
        readonly List<AudioEvent> pending = new List<AudioEvent>(256);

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
            engine.SetBirds(tuning.BirdsOn(runner.Layout.ToString()));
            engine.SetWeather(default, 0f);
            weatherNow = null;
            engine.ClearEmitters();
            var halls = runner.Match.State.Map.TownHalls;
            if (halls != null) for (int i = 0; i < halls.Length && i < 2; i++) engine.AddEmitter(Bed.Campfire, WorldSpace.TileCenter(halls[i]) + new Vector3(2.5f, 0f, -2.5f));
            FindShores(runner.Match.State.Map);
        }

        // The water and the lava of the map, every third tile: a loop sits on the nearest of them to the camera.
        readonly List<Vector3> water = new List<Vector3>(256), lava = new List<Vector3>(64);
        int waterLoop = -1, lavaLoop = -1;
        string weatherNow;

        void FindShores(Sim.MapDef map)
        {
            water.Clear(); lava.Clear();
            waterLoop = lavaLoop = -1;
            for (int y = 0; y < map.Height; y += 3)
                for (int x = 0; x < map.Width; x += 3)
                {
                    var t = map.At(x, y);
                    if (t == Sim.Terrain.Water || t == Sim.Terrain.Ford) water.Add(WorldSpace.TileCenter(new Sim.TilePos(x, y)));
                    else if (t == Sim.Terrain.Lava) lava.Add(WorldSpace.TileCenter(new Sim.TilePos(x, y)));
                }
            if (water.Count > 0) waterLoop = engine.AddEmitter(tuning.WaterFor(runner.Layout.ToString()), water[0]);
            if (lava.Count > 0) lavaLoop = engine.AddEmitter(Bed.LavaField, lava[0]);
        }

        static Vector3 Nearest(List<Vector3> of, Vector3 to)
        {
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < of.Count; i++)
            {
                float x = of[i].x - to.x, z = of[i].z - to.z, d = x * x + z * z;
                if (d < bestD) { bestD = d; best = i; }
            }
            return of[best];
        }

        void FollowTheLand()
        {
            var s = runner.Match.State;
            if (s.Tick % 5 == 0)
            {
                if (waterLoop >= 0) engine.MoveEmitter(waterLoop, Nearest(water, events.Focus));
                if (lavaLoop >= 0) engine.MoveEmitter(lavaLoop, Nearest(lava, events.Focus));
            }
            string w = s.Weather != null && Sim.WeatherSystem.Active(s) ? s.Weather.id : null;
            if (w == weatherNow) return;
            weatherNow = w;
            if (tuning.WeatherFor(w, out var bed, out float level)) engine.SetWeather(bed, level); else engine.SetWeather(default, 0f);
        }

        void OnTicked()
        {
            if (runner.Match == null) return;
            Acquire();
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            diff.Start();
            pending.Clear();
            if (engine != null) events.Focus = engine.ListenerNow().Focus;
            events.Ordered = Ordered(runner.Session, events.HumanPlayer);
            events.Collect(runner.Match, pending);
            Requested += pending.Count;
            diff.Stop();
            ticks++;
            TickAllocatedBytes += System.Math.Max(0L, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
            if (engine == null) return;
            FollowTheLand();
            engine.PlayAll(pending);
            engine.SetIntensity(events.Combat / Mathf.Max(0.1f, tuning.music.tensionAt));
            if (events.HighNoonNow) engine.CueMusic(Cue.HighNoon);
            if (events.EndedNow != 0) engine.CueMusic(events.EndedNow > 0 ? Cue.Victory : Cue.Defeat);
        }

        /// <summary>Whether the player himself (not a bot in his seat) gave an order that this tick carried out.</summary>
        static bool Ordered(Sim.MatchSession session, int player)
        {
            var orders = session.Recorded;
            int tick = session.Match.State.Tick - 1;
            for (int i = orders.Count - 1; i >= 0 && orders[i].Tick == tick; i--)
                if (!orders[i].AfterBots && orders[i].Command.Player == player) return true;
            return false;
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
