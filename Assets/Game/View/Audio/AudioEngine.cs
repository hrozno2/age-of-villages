using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The game's sound, alive across scenes. Synthesises every clip on a worker thread (effects and beds first, music
    /// cues when first wanted) and turns them into AudioClips a few per frame; plays one-shots on a fixed pool of
    /// AudioSources through the <see cref="SoundDirector"/> (distance from the camera, voice limit with priority,
    /// a peak budget so the mix cannot clip); mixes four buses (music, effects, ambience, interface) at the player's
    /// <see cref="SoundSettings"/> volumes; runs the adaptive score (title, the town and tension layers cross-fading by
    /// the fight level, the high-noon cue's tolls and held silence, the end stings, the faction motifs); ducks the music
    /// under big moments; and keeps the map's wind, positional loops (campfire, river) and distant birds and creaks.
    /// The trigger API is <see cref="Sfx"/>, <see cref="Music"/> and <see cref="Ambience"/>. Nothing allocates per frame.
    /// Without an audio device it stays silent and never throws.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class AudioEngine : MonoBehaviour
    {
        public static AudioEngine Instance { get; private set; }

        /// <summary>The engine, made on first use (play mode only; null otherwise).</summary>
        public static AudioEngine Ensure()
        {
            if (Instance != null) return Instance;
            if (!Application.isPlaying) return null;
            var go = new GameObject("AudioEngine");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioEngine>();
            return Instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        /// <summary>The menu plays the title theme; a match is picked up by its <see cref="MatchAudio"/>.</summary>
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (FindAnyObjectByType<MainMenu>() != null) { var e = Ensure(); if (e != null) { e.CueMusic(AgeOfVillages.View.Cue.Title); e.rescanUiAt = 0; } }
            else if (Instance != null) Instance.rescanUiAt = 0;
        }

        enum Mode : byte { Silent, Title, Match, Ended }

        AudioTuning tuning;
        SoundDirector director;
        int rate;

        // Clips, filled as the worker finishes.
        AudioClip[][] sfx;
        AudioClip[] beds, cues;
        float[] peaks, secs;
        int sfxReady;

        // The worker.
        readonly object sync = new object();
        readonly Queue<int> urgent = new Queue<int>(16), normal = new Queue<int>(96), done = new Queue<int>(128);
        float[][][] sfxData;
        float[][] bedData, cueData;
        bool[] cueAsked, bedAsked;
        Thread worker;
        volatile bool quitting;

        // Sources.
        AudioSource[] pool;
        Bus[] poolBus;
        AudioSource title, town, tension, sting, wind, weather;
        // A voice cut short is faded out over a few hundredths of a second on one of these, not stopped dead (which clicked).
        const int Tails = 6;
        const float TailSeconds = 0.06f;
        readonly AudioSource[] tail = new AudioSource[Tails];
        readonly float[] tailFrom = new float[Tails], tailLeft = new float[Tails];
        int nextTail;
        const int Emitters = 4;
        readonly AudioSource[] emitter = new AudioSource[Emitters];
        readonly Bed[] emitterBed = new Bed[Emitters];
        readonly Vector3[] emitterPos = new Vector3[Emitters];
        readonly Vector3[] emitterTo = new Vector3[Emitters];
        readonly bool[] emitterOn = new bool[Emitters];

        // Recorded music (Resources/Music). Where a list is empty the piece made in code (see Score) plays instead.
        AudioClip recTitle, recDefeat;
        AudioClip[] recTown, recFight;
        int townAt = -1, fightAt = -1;

        // Music state.
        Mode mode;
        bool layersStarted;
        float titleLevel, townLevel, tensionLevel, intensity, duckLevel = 1f;
        double holdTensionUntil, silenceUntil, motifUntil, duckUntil;
        Cue pendingSting = (Cue)255;
        Bed windBed = Bed.WindDesert;
        bool windWanted, birds = true;
        Bed weatherBed;
        float weatherWant, weatherLevel;
        double nextBird, nextCreak;
        uint ambRng = 12345;

        // Listener.
        RtsCamera rts;
        Camera cam;
        double nextCameraLook;

        // UI.
        readonly List<VisualElement> hooked = new List<VisualElement>(8);
        UIDocument[] docs;
        int rescanUiAt = -1;
        int frame;

        // Stats.
        readonly Stopwatch work = new Stopwatch();
        long allocated;
        int frames, salt;
        bool silent;

        public SoundDirector Director { get { return director; } }
        public AudioTuning Tuning { get { return tuning; } }
        /// <summary>Every effect clip is made.</summary>
        public bool Ready { get { return sfxReady >= Synth.Count; } }
        public bool Silent { get { return silent; } }
        /// <summary>Voices started and refused (limits, distance) since the last <see cref="ResetStats"/>.</summary>
        public int Started { get; private set; }
        public int Refused { get; private set; }
        /// <summary>Milliseconds the worker spent synthesising so far.</summary>
        public float SynthMs { get; private set; }
        /// <summary>Average milliseconds of the engine's own main-thread work per frame (mixer, music, ambience, plays).</summary>
        public float AverageFrameMs { get { return frames > 0 ? (float)(work.Elapsed.TotalMilliseconds / frames) : 0f; } }
        /// <summary>Bytes the engine's main-thread work allocated since the last <see cref="ResetStats"/> (should be 0 once ready).</summary>
        public long AllocatedBytes { get { return allocated; } }
        public int Frames { get { return frames; } }
        public float Intensity { get { return intensity; } }
        public float TensionLevel { get { return tensionLevel; } }
        public float TownLevel { get { return townLevel; } }
        public float DuckLevel { get { return duckLevel; } }
        public bool InSilence { get { return Now < silenceUntil; } }
        public bool CueReady(Cue c) { return cues[(int)c] != null; }
        public bool BedReady(Bed b) { return beds[(int)b] != null; }
        public string MusicMode { get { return mode.ToString(); } }
        public bool StingPlaying { get { return sting != null && sting.isPlaying; } }

        static double Now { get { return Time.realtimeSinceStartupAsDouble; } }

        public void ResetStats() { work.Reset(); allocated = 0; frames = 0; Started = Refused = 0; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            tuning = AudioTuning.Load();
            rate = tuning.sampleRate;
            int n = Synth.Count;
            sfx = new AudioClip[n][];
            peaks = new float[n]; secs = new float[n];
            sfxData = new float[n][][];
            beds = new AudioClip[Beds.Count]; bedData = new float[Beds.Count][]; bedAsked = new bool[Beds.Count];
            cues = new AudioClip[Score.Count]; cueData = new float[Score.Count][]; cueAsked = new bool[Score.Count];
            LoadRecorded();
            director = new SoundDirector(tuning, peaks, secs, SoundDirector.BedsPeak(tuning));
            director.Limiter.Cut = FadeOut;

            pool = new AudioSource[tuning.maxVoices];
            poolBus = new Bus[tuning.maxVoices];
            for (int i = 0; i < pool.Length; i++) pool[i] = Source(false, 128);
            title = Source(true, 0); town = Source(true, 0); tension = Source(true, 0); sting = Source(false, 0);
            wind = Source(true, 10); weather = Source(true, 10);
            for (int i = 0; i < Tails; i++) tail[i] = Source(false, 128);
            for (int i = 0; i < Emitters; i++) emitter[i] = Source(true, 20);

            lock (sync)
            {
                for (int i = 0; i < n; i++) normal.Enqueue(i);
                // The beds are made when a map or a weather first wants them: each is over 2 MB, and a match uses four or five.
                // The match layers are wanted soon in any session; make them early, behind the effects.
                Ask((int)AgeOfVillages.View.Cue.Town, false); Ask((int)AgeOfVillages.View.Cue.Tension, false);
            }
            // Normal priority: on macOS a below-normal thread drops to background QoS and is throttled hard.
            worker = new Thread(Work) { IsBackground = true, Name = "AudioSynth" };
            worker.Start();
            nextBird = Now + 4.0; nextCreak = Now + 8.0;
        }

        AudioSource Source(bool loop, int priority)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = 0f;
            a.dopplerLevel = 0f;
            a.priority = priority;
            a.volume = 0f;
            a.mute = Application.isBatchMode; // a scripted run (tests) is never heard
            return a;
        }

        void AskBed(Bed b)
        {
            if (bedAsked[(int)b]) return;
            bedAsked[(int)b] = true;
            lock (sync) { normal.Enqueue(Synth.Count + (int)b); Monitor.Pulse(sync); }
        }

        /// <summary>Moves what plays on a pooled source onto a spare one that fades to nothing, and leaves the slot free.</summary>
        void FadeOut(int slot)
        {
            if (pool == null || pool[slot] == null || !pool[slot].isPlaying) return;
            int t = nextTail;
            nextTail = (nextTail + 1) % Tails;
            var spare = tail[t];
            spare.Stop();
            tail[t] = pool[slot];
            tailFrom[t] = tail[t].volume;
            tailLeft[t] = TailSeconds;
            pool[slot] = spare;
        }

        void UpdateTails(float dt)
        {
            for (int i = 0; i < Tails; i++)
            {
                if (tailLeft[i] <= 0f) continue;
                tailLeft[i] -= dt;
                if (tailLeft[i] <= 0f) { tail[i].volume = 0f; tail[i].Stop(); }
                else tail[i].volume = tailFrom[i] * tailLeft[i] / TailSeconds;
            }
        }

        // Called with the lock held.
        void Ask(int cue, bool first)
        {
            if (cueAsked[cue]) return;
            cueAsked[cue] = true;
            (first ? urgent : normal).Enqueue(Synth.Count + Beds.Count + cue);
            Monitor.Pulse(sync);
        }

        void Work()
        {
            var sw = new Stopwatch();
            while (!quitting)
            {
                int job;
                lock (sync)
                {
                    while (urgent.Count == 0 && normal.Count == 0 && !quitting) Monitor.Wait(sync);
                    if (quitting) return;
                    job = urgent.Count > 0 ? urgent.Dequeue() : normal.Dequeue();
                }
                sw.Restart();
                try
                {
                    int n = Synth.Count;
                    if (job < n)
                    {
                        var s = (Sound)job;
                        var vs = new float[Synth.Variants(s)][];
                        for (int v = 0; v < vs.Length; v++) vs[v] = Synth.Make(s, v, rate);
                        sfxData[job] = vs;
                    }
                    else if (job < n + Beds.Count) bedData[job - n] = Beds.Make((Bed)(job - n), rate);
                    else cueData[job - n - Beds.Count] = Score.Render((Cue)(job - n - Beds.Count), rate);
                }
                catch (Exception) { }
                sw.Stop();
                lock (sync) { SynthMs += (float)sw.Elapsed.TotalMilliseconds; done.Enqueue(job); }
            }
        }

        void OnDestroy()
        {
            quitting = true;
            lock (sync) Monitor.PulseAll(sync);
            Unhook();
            if (Instance == this) Instance = null;
            DestroyClips();
        }

        void DestroyClips()
        {
            if (sfx != null) foreach (var vs in sfx) if (vs != null) foreach (var c in vs) if (c != null) Destroy(c);
            if (beds != null) foreach (var c in beds) if (c != null) Destroy(c);
            // The recordings are assets, not clips made here.
            if (cues != null) foreach (var c in cues) if (c != null && c != recTitle && c != recDefeat && Array.IndexOf(recTown, c) < 0 && Array.IndexOf(recFight, c) < 0) Destroy(c);
        }

        static float PeakOf(float[] x) { float m = 0f; for (int i = 0; i < x.Length; i++) { float a = x[i] < 0f ? -x[i] : x[i]; if (a > m) m = a; } return m; }

        AudioClip Clip(string name, float[] x)
        {
            if (x == null || x.Length == 0) return null;
            try
            {
                var c = AudioClip.Create(name, x.Length, 1, rate, false);
                c.SetData(x, 0);
                return c;
            }
            catch (Exception) { silent = true; return null; }
        }

        /// <summary>Turns finished jobs into clips, a few per frame (only while loading; allocation then is expected).</summary>
        void TakeFinished()
        {
            for (int budget = 0; budget < 4; budget++)
            {
                int job;
                lock (sync) { if (done.Count == 0) return; job = done.Dequeue(); }
                int n = Synth.Count;
                if (job < n)
                {
                    var vs = sfxData[job];
                    sfxData[job] = null;
                    if (vs == null) { sfxReady++; continue; }
                    var clips = new AudioClip[vs.Length];
                    float pk = 0f, sec = 0f;
                    for (int v = 0; v < vs.Length; v++)
                    {
                        clips[v] = Clip(Synth.Id((Sound)job), vs[v]);
                        pk = Mathf.Max(pk, PeakOf(vs[v]));
                        sec = Mathf.Max(sec, vs[v].Length / (float)rate);
                    }
                    sfx[job] = clips;
                    secs[job] = sec;
                    peaks[job] = pk;
                    sfxReady++;
                }
                else if (job < n + Beds.Count) { int b = job - n; beds[b] = Clip(Beds.Id((Bed)b), bedData[b]); bedData[b] = null; }
                else { int c = job - n - Beds.Count; cues[c] = Clip(Score.Id((Cue)c), cueData[c]); cueData[c] = null; }
            }
        }

        // ---------------- One-shots ----------------

        /// <summary>Plays a sound event (from the match or the API). False if refused (distance, limits, not made yet).</summary>
        public bool Play(AudioEvent e)
        {
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            work.Start();
            bool ok = PlayInner(e, ListenerNow());
            work.Stop();
            allocated += Math.Max(0L, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
            return ok;
        }

        /// <summary>Plays a batch of events for one tick under one pose.</summary>
        public void PlayAll(List<AudioEvent> list)
        {
            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            work.Start();
            var pose = ListenerNow();
            for (int i = 0; i < list.Count; i++) PlayInner(list[i], pose);
            work.Stop();
            allocated += Math.Max(0L, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
        }

        bool PlayInner(AudioEvent e, ListenerPose pose)
        {
            var clips = sfx[(int)e.Sound];
            if (clips == null) { Refused++; return false; }
            var bus = Synth.BusOf(e.Sound);
            float busGain = SoundSettings.Get(bus);
            if (busGain <= 0f) { Refused++; return false; }
            if (!director.Plan(e, Now, pose, ++salt, out var v)) { Refused++; return false; }
            Started++;
            if (v.Ducks) Duck(v.Seconds);
            if (silent) return true;
            var clip = clips[v.Variant];
            if (clip == null) return true;
            FadeOut(v.Slot); // a cut voice may still sound on this slot
            var a = pool[v.Slot];
            try
            {
                a.clip = clip;
                a.volume = v.Volume * busGain;
                a.panStereo = bus == Bus.Ambience && e.Global ? (SoundDirector.Hash01(e.Seed, salt) * 2f - 1f) * 0.7f : v.Pan;
                a.pitch = v.Pitch;
                poolBus[v.Slot] = bus;
                if (v.Delay > 0f) a.PlayDelayed(v.Delay); else a.Play();
            }
            catch (Exception) { silent = true; }
            return true;
        }

        /// <summary>Plays a sound heard everywhere, or at a place in the world.</summary>
        public bool Play(Sound s, bool global, Vector3 pos, float gain = 0f)
        {
            return Play(new AudioEvent { Sound = s, Global = global, Pos = pos, Seed = (int)s * 131 + salt, Gain = gain });
        }

        // ---------------- Music ----------------

        /// <summary>Starts a music cue (see <see cref="Score"/>); unknown values are ignored.</summary>
        public void CueMusic(Cue c)
        {
            if ((int)c >= Score.Count) return;
            lock (sync) Ask((int)c, true);
            double now = Now;
            switch (c)
            {
                case AgeOfVillages.View.Cue.Title: mode = Mode.Title; StopLayers(); sting.Stop(); break;
                case AgeOfVillages.View.Cue.Town: if (mode != Mode.Match) { mode = Mode.Match; layersStarted = false; sting.Stop(); pendingSting = (Cue)255; } holdTensionUntil = 0; break;
                case AgeOfVillages.View.Cue.Tension: if (mode != Mode.Match) { mode = Mode.Match; layersStarted = false; } holdTensionUntil = now + 20.0; break;
                case AgeOfVillages.View.Cue.HighNoon:
                    if (mode != Mode.Match) { mode = Mode.Match; layersStarted = false; }
                    float len = Score.Of(c).Seconds + 1f;
                    silenceUntil = now + len;
                    holdTensionUntil = now + len + 20.0;
                    pendingSting = c;
                    break;
                case AgeOfVillages.View.Cue.Victory: case AgeOfVillages.View.Cue.Defeat: mode = Mode.Ended; pendingSting = c; break;
                default: motifUntil = now + Score.Of(c).Seconds + 0.5; pendingSting = c; break;
            }
        }

        /// <summary>Makes a cue ahead of time (behind what is already asked for), so it plays at once when cued.</summary>
        public void Prepare(Cue c)
        {
            if ((int)c >= Score.Count) return;
            lock (sync) Ask((int)c, false);
        }

        /// <summary>The fight level 0..1 the tension layer follows.</summary>
        public void SetIntensity(float v) { intensity = Mathf.Clamp01(v); }

        /// <summary>Ducks the music for this many seconds (big moments; also done by any sound at or above the duck's priority).</summary>
        public void Duck(float seconds)
        {
            double until = Now + Mathf.Min(seconds, 4f);
            if (until > duckUntil) duckUntil = until;
        }

        /// <summary>Leaves the match: the layers fade out, the positional loops go.</summary>
        public void LeaveMatch()
        {
            if (mode == Mode.Match || mode == Mode.Ended) mode = Mode.Silent;
            ClearEmitters();
            windWanted = false;
            weatherWant = 0f;
            birds = true;
        }

        void StopLayers() { layersStarted = false; }

        static readonly string[] TownTracks = { "Music/town1", "Music/town2", "Music/town3" }, FightTracks = { "Music/fight1", "Music/fight2" };

        void LoadRecorded()
        {
            recTitle = Resources.Load<AudioClip>("Music/title");
            recDefeat = Resources.Load<AudioClip>("Music/defeat");
            recTown = LoadAll(TownTracks);
            recFight = LoadAll(FightTracks);
            if (recTitle != null) Take(AgeOfVillages.View.Cue.Title, recTitle);
            if (recDefeat != null) Take(AgeOfVillages.View.Cue.Defeat, recDefeat);
            if (Recorded) { Take(AgeOfVillages.View.Cue.Town, recTown[0]); Take(AgeOfVillages.View.Cue.Tension, recFight[0]); }
        }

        static AudioClip[] LoadAll(string[] paths)
        {
            var l = new List<AudioClip>();
            foreach (var p in paths) { var c = Resources.Load<AudioClip>(p); if (c != null) l.Add(c); }
            return l.ToArray();
        }

        void Take(Cue c, AudioClip clip) { cues[(int)c] = clip; cueAsked[(int)c] = true; } // never made in code

        /// <summary>The match plays recordings: the town's and the fight's tracks share no bars, so they cross-fade whole.</summary>
        bool Recorded { get { return recTown != null && recTown.Length > 0 && recFight.Length > 0; } }

        /// <summary>The town's tracks follow one another; a fight takes the next of its own each time the music turns to it.</summary>
        void UpdateRecorded(float wantTension)
        {
            if (!town.isPlaying)
            {
                townAt = (townAt + 1) % recTown.Length;
                town.loop = false; town.clip = recTown[townAt]; town.Play();
            }
            if (wantTension > 0.5f && tensionLevel <= 0f)
            {
                fightAt = (fightAt + 1) % recFight.Length;
                tension.loop = true; tension.clip = recFight[fightAt]; tension.Play();
            }
            else if (wantTension <= 0.5f && tensionLevel <= 0f && tension.isPlaying) tension.Stop();
            layersStarted = true;
        }

        void StartLayers()
        {
            var tc = cues[(int)AgeOfVillages.View.Cue.Town];
            var xc = cues[(int)AgeOfVillages.View.Cue.Tension];
            if (tc == null || xc == null || silent) return;
            try
            {
                town.clip = tc; tension.clip = xc;
                // Started together on the audio clock, so the two layers stay bar for bar in step.
                double at = UnityEngine.AudioSettings.dspTime + 0.1;
                town.PlayScheduled(at); tension.PlayScheduled(at);
                layersStarted = true;
            }
            catch (Exception) { silent = true; }
        }

        static float Toward(float cur, float target, float seconds, float dt)
        {
            if (seconds <= 0f) return target;
            float step = dt / seconds;
            return cur < target ? Mathf.Min(target, cur + step) : Mathf.Max(target, cur - step);
        }

        void UpdateMusic(float dt, double now)
        {
            var mt = tuning.music;
            float bus = SoundSettings.Get(Bus.Music);

            float wantTitle = mode == Mode.Title ? 1f : 0f;
            float wantTension = 0f, wantTown = 0f;
            if (mode == Mode.Match)
            {
                float t = now < holdTensionUntil ? 1f : intensity;
                wantTension = t;
                wantTown = 1f - (1f - mt.townUnderTension) * t;
                if (now < silenceUntil) { wantTension = 0f; wantTown = 0f; }
                else if (now < motifUntil) { wantTension *= 0.35f; wantTown *= 0.35f; }
                if (Recorded)
                {
                    // Half a fight is no song: it is either the town's music or the fight's.
                    wantTension = t > (tensionLevel > 0f ? 0.25f : 0.6f) ? 1f : 0f;
                    wantTown = 1f - wantTension;
                    if (now < silenceUntil) { wantTension = 0f; wantTown = 0f; }
                    else if (now < motifUntil) { wantTension *= 0.35f; wantTown *= 0.35f; }
                    if (!silent) UpdateRecorded(wantTension > 0f ? 1f : 0f);
                }
                else if (!layersStarted) StartLayers();
            }
            titleLevel = Toward(titleLevel, wantTitle, mt.fade, dt);
            float silenceFade = now < silenceUntil ? 0.6f : 0f;
            tensionLevel = Toward(tensionLevel, wantTension, silenceFade > 0f ? silenceFade : wantTension > tensionLevel ? mt.rise : mt.fall, dt);
            townLevel = Toward(townLevel, wantTown, silenceFade > 0f ? silenceFade : mt.fade, dt);

            bool ducked = now < duckUntil;
            var dk = tuning.duck;
            duckLevel = Toward(duckLevel, ducked ? 1f - dk.depth : 1f, ducked ? dk.attack : dk.release, dt);

            if (silent) return;
            // The title theme starts when made, and only while wanted.
            var tclip = cues[(int)AgeOfVillages.View.Cue.Title];
            if (mode == Mode.Title && tclip != null && !title.isPlaying) { title.clip = tclip; title.Play(); }
            if (titleLevel <= 0f && title.isPlaying) title.Stop();
            title.volume = titleLevel * (recTitle != null ? mt.recordedGain : mt.cueGain) * bus * duckLevel;
            float layer = Recorded ? mt.recordedGain : mt.gain;
            town.volume = townLevel * layer * bus * duckLevel;
            tension.volume = tensionLevel * layer * bus * duckLevel;
            if (mode != Mode.Match && townLevel <= 0f && tensionLevel <= 0f && (town.isPlaying || tension.isPlaying)) { town.Stop(); tension.Stop(); layersStarted = false; }

            if ((int)pendingSting < Score.Count)
            {
                var sc = cues[(int)pendingSting];
                if (sc != null)
                {
                    sting.Stop();
                    sting.clip = sc;
                    sting.Play();
                    pendingSting = (Cue)255;
                }
            }
            sting.volume = (sting.clip != null && sting.clip == recDefeat ? mt.recordedGain : mt.cueGain * 1.4f) * bus;
        }

        // ---------------- Ambience ----------------

        public void SetWind(Bed b)
        {
            windBed = b;
            windWanted = true;
            AskBed(b);
            if (wind.clip != beds[(int)b] && wind.isPlaying) wind.Stop();
        }

        /// <summary>The weather's loop and its level 0..1; level 0 fades it out.</summary>
        public void SetWeather(Bed b, float level)
        {
            if (level > 0f) { weatherBed = b; AskBed(b); }
            weatherWant = level;
        }
        public float WeatherLevel { get { return weatherLevel; } }

        /// <summary>Whether songbirds are heard here.</summary>
        public void SetBirds(bool on) { birds = on; }

        /// <summary>Moves a positional loop (the nearest bank of a river as the camera travels); it glides there.</summary>
        public void MoveEmitter(int handle, Vector3 pos) { if (handle >= 0 && handle < Emitters) emitterTo[handle] = pos; }

        /// <summary>A positional loop at a world point; returns its handle, or -1 if all are taken.</summary>
        public int AddEmitter(Bed b, Vector3 pos)
        {
            for (int i = 0; i < Emitters; i++)
                if (!emitterOn[i]) { emitterOn[i] = true; emitterBed[i] = b; emitterPos[i] = emitterTo[i] = pos; AskBed(b); return i; }
            return -1;
        }

        public void RemoveEmitter(int handle)
        {
            if (handle < 0 || handle >= Emitters) return;
            emitterOn[handle] = false;
            if (emitter[handle] != null) emitter[handle].Stop();
        }

        public void ClearEmitters() { for (int i = 0; i < Emitters; i++) RemoveEmitter(i); }

        float NextAmb() { ambRng ^= ambRng << 13; ambRng ^= ambRng >> 17; ambRng ^= ambRng << 5; return (ambRng & 0xFFFF) / 65535f; }

        void UpdateAmbience(double now, ListenerPose pose)
        {
            var at = tuning.ambience;
            float bus = SoundSettings.Get(Bus.Ambience);
            if (silent) return;
            var wc = beds[(int)windBed];
            if (windWanted && wc != null)
            {
                if (wind.clip != wc) { wind.Stop(); wind.clip = wc; }
                if (!wind.isPlaying) wind.Play();
            }
            else if (!windWanted && wind.isPlaying) wind.Stop();
            wind.volume = at.windGain * bus;

            // The weather fades in and out over its spell's edges, over two seconds.
            var rain = beds[(int)weatherBed];
            bool same = rain != null && (weather.clip == rain || weatherLevel <= 0f);
            weatherLevel = Toward(weatherLevel, same ? weatherWant : 0f, 2f, Time.unscaledDeltaTime);
            if (weatherLevel > 0f && rain != null)
            {
                if (weather.clip != rain && weatherLevel < 0.05f) { weather.Stop(); weather.clip = rain; }
                if (weather.clip != null && !weather.isPlaying) weather.Play();
            }
            else if (weatherLevel <= 0f && weather.isPlaying) weather.Stop();
            weather.volume = weatherLevel * at.weatherGain * bus;

            for (int i = 0; i < Emitters; i++)
            {
                if (!emitterOn[i]) continue;
                emitterPos[i] = Vector3.Lerp(emitterPos[i], emitterTo[i], Mathf.Clamp01(Time.unscaledDeltaTime * 2.5f));
                var src = emitter[i];
                var clip = beds[(int)emitterBed[i]];
                if (clip == null) continue;
                float att = SoundDirector.Attenuation(emitterPos[i], pose, tuning.listener, out float pan);
                if (src.clip != clip) { src.Stop(); src.clip = clip; }
                if (att > 0.001f && !src.isPlaying) { src.timeSamples = (int)(NextAmb() * (clip.samples - 1)); src.Play(); }
                src.volume = att * at.emitterGain * bus;
                src.panStereo = pan;
            }

            // Distant birds and timber creaks while a match plays.
            if (mode != Mode.Match) return;
            if (now >= nextBird)
            {
                nextBird = now + Mathf.Lerp(at.birdMin, at.birdMax, NextAmb());
                if (birds) PlayInner(new AudioEvent { Sound = Sound.Bird, Global = true, Seed = (int)(NextAmb() * 9999f) }, pose);
            }
            if (now >= nextCreak)
            {
                nextCreak = now + Mathf.Lerp(at.creakMin, at.creakMax, NextAmb());
                PlayInner(new AudioEvent { Sound = Sound.Creak, Global = true, Seed = (int)(NextAmb() * 9999f) }, pose);
            }
        }

        // ---------------- Listener ----------------

        ListenerPose pose;

        /// <summary>The camera's pose this frame (updated once per frame).</summary>
        public ListenerPose ListenerNow() { return pose; }

        void LookForCamera(double now)
        {
            if (rts != null || now < nextCameraLook) return;
            nextCameraLook = now + 1.0;
            rts = FindAnyObjectByType<RtsCamera>();
            if (rts == null) cam = Camera.main;
        }

        void UpdatePose(double now)
        {
            LookForCamera(now);
            if (rts != null) { pose = new ListenerPose { Focus = rts.Focus, Height = rts.Height, Right = rts.transform.right }; return; }
            if (cam != null)
            {
                var p = cam.transform.position;
                pose = new ListenerPose { Focus = new Vector3(p.x, 0f, p.z), Height = p.y, Right = cam.transform.right };
                return;
            }
            pose = new ListenerPose { Everywhere = true };
        }

        // ---------------- UI ----------------

        void HookUi()
        {
            docs = FindObjectsByType<UIDocument>();
            panelLooks = 3;
            for (int i = 0; i < docs.Length; i++)
            {
                var root = docs[i] != null ? docs[i].rootVisualElement : null;
                if (root == null || hooked.Contains(root)) continue;
                root.RegisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
                root.RegisterCallback<PointerEnterEvent>(OnUiHover, TrickleDown.TrickleDown);
                hooked.Add(root);
            }
            for (int i = hooked.Count - 1; i >= 0; i--) if (hooked[i].panel == null) hooked.RemoveAt(i);
        }

        void Unhook()
        {
            foreach (var root in hooked)
            {
                if (root == null) continue;
                root.UnregisterCallback<ClickEvent>(OnUiClick, TrickleDown.TrickleDown);
                root.UnregisterCallback<PointerEnterEvent>(OnUiHover, TrickleDown.TrickleDown);
            }
            hooked.Clear();
        }

        /// <summary>Hooks clicks and hovers on every UI document now in the scene (a match calls this after its HUD is up).</summary>
        public void RescanUi() { rescanUiAt = 0; }

        void OnUiClick(ClickEvent e)
        {
            for (var el = e.target as VisualElement; el != null; el = el.parent)
                if (el is Button) { Play(Sound.UiClick, true, Vector3.zero); return; }
        }

        void OnUiHover(PointerEnterEvent e)
        {
            if (e.target is Button b && b.enabledInHierarchy) Play(Sound.UiHover, true, Vector3.zero);
        }

        // Panels that open and close by a class: the drawer sound when one appears or goes. Watched from here, so the
        // screens need no sound code of their own.
        static readonly string[] PanelNames = { "info-card", "board-panel", "shop-panel", "path-picker", "town-plan", "stats-board", "pause-menu", "peoples-panel", "lattice-panel",
            "town-board", "build-board", "bargain-window", "selection-slot", "town-drawer" };
        readonly VisualElement[] panels = new VisualElement[PanelNames.Length];
        readonly bool[] panelOpen = new bool[PanelNames.Length];
        double nextPanelLook, quietUntil;
        int panelLooks;
        string refused = "";

        static bool Shown(VisualElement e) { return e != null && e.panel != null && !e.ClassListContains("hidden") && e.resolvedStyle.display != DisplayStyle.None; }

        void PollPanels(double now)
        {
            if (hooked.Count == 0) return;
            // Looked up a few times after a HUD is built (some panels come late), and again when one is rebuilt; a
            // lookup allocates, so never as a matter of course.
            for (int i = 0; i < panels.Length; i++) if (panels[i] != null && panels[i].panel == null) { panels[i] = null; panelLooks = Math.Max(panelLooks, 1); }
            if (panelLooks > 0 && now >= nextPanelLook)
            {
                nextPanelLook = now + 1.0;
                panelLooks--;
                for (int i = 0; i < panels.Length; i++)
                {
                    if (panels[i] != null) continue;
                    for (int h = 0; h < hooked.Count && panels[i] == null; h++) panels[i] = hooked[h].Q(PanelNames[i]);
                    panelOpen[i] = Shown(panels[i]);
                }
            }
            bool opened = false, closed = false;
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] == null) continue;
                bool on = Shown(panels[i]);
                if (on == panelOpen[i]) continue;
                panelOpen[i] = on;
                if (on) opened = true; else closed = true;
            }
            // Swapping one panel for another is one sound.
            if ((opened || closed) && now >= quietUntil) { quietUntil = now + 0.15; PlayInner(new AudioEvent { Sound = opened ? Sound.UiOpen : Sound.UiClose, Global = true, Seed = frame }, pose); }

            // "Out of wood: a Barn needs 80." The line is the HUD's one place for a refused purchase.
            string line = ResourceWarning.Text;
            if (!ReferenceEquals(line, refused) && line != refused)
            {
                refused = line;
                if (line.StartsWith("Out of", StringComparison.Ordinal) && line.IndexOf(" needs ", StringComparison.Ordinal) > 0)
                    PlayInner(new AudioEvent { Sound = Sound.UiError, Global = true, Seed = frame }, pose);
            }
        }

        // ---------------- Frame ----------------

        void Update()
        {
            frame++;
            if (rescanUiAt >= 0 && ++rescanUiAt > 2) { rescanUiAt = -1; HookUi(); }
            bool loading = sfxReady < Synth.Count || (done.Count > 0);
            if (loading) TakeFinished();

            long before = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong();
            work.Start();
            double now = Now;
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            UpdatePose(now);
            UpdateTails(dt);
            PollPanels(now);
            UpdateMusic(dt, now);
            UpdateAmbience(now, pose);
            work.Stop();
            allocated += Math.Max(0L, UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - before);
            frames++;
        }
    }

    /// <summary>
    /// Sound effects by string id, for any lane: <c>Sfx.Play("ui.click")</c> heard everywhere, <c>Sfx.PlayAt("weapon.rifle", pos)</c>
    /// from a world point (distance from the camera, panned). Unknown ids, and calls before the clips are made, are ignored.
    /// </summary>
    public static class Sfx
    {
        public static bool Has(string id) { return Synth.TryParse(id, out _); }

        public static void Play(string id) { if (Synth.TryParse(id, out var s)) Play(s); }
        public static void PlayAt(string id, Vector3 worldPos) { if (Synth.TryParse(id, out var s)) PlayAt(s, worldPos); }
        public static void Play(Sound s) { var e = AudioEngine.Ensure(); if (e != null) e.Play(s, true, Vector3.zero); }
        public static void PlayAt(Sound s, Vector3 worldPos) { var e = AudioEngine.Ensure(); if (e != null) e.Play(s, false, worldPos); }
    }

    /// <summary>
    /// The score by cue id, for any lane: <c>Music.Cue("highNoon")</c>. Ids: title, town, tension, highNoon, victory,
    /// defeat, compact, saints, kin, dominion. Unknown ids are ignored.
    /// </summary>
    public static class Music
    {
        public static bool Has(string id) { return Score.TryParse(id, out _); }
        public static void Cue(string id) { if (Score.TryParse(id, out var c)) Cue(c); }
        public static void Cue(AgeOfVillages.View.Cue c) { var e = AudioEngine.Ensure(); if (e != null) e.CueMusic(c); }
        /// <summary>The fight level 0..1 (a match sets it every tick from the heroes' fighting).</summary>
        public static void SetIntensity(float v) { var e = AudioEngine.Instance; if (e != null) e.SetIntensity(v); }
        /// <summary>Lowers the music for a few seconds under a big moment (a cinematic line, an explosion).</summary>
        public static void Duck(float seconds) { var e = AudioEngine.Instance; if (e != null) e.Duck(seconds); }
    }

    /// <summary>
    /// Ambience by id, for any lane: <c>Ambience.SetWind("amb.wind.canyon")</c>; <c>Ambience.AddEmitter("amb.river", pos)</c>
    /// for a positional loop (also "amb.campfire"), returning a handle for <see cref="Remove"/>. Unknown ids are ignored (-1).
    /// </summary>
    public static class Ambience
    {
        public static bool Has(string id) { return Beds.TryParse(id, out _); }
        public static void SetWind(string id) { var e = AudioEngine.Ensure(); if (e != null && Beds.TryParse(id, out var b)) e.SetWind(b); }
        public static int AddEmitter(string id, Vector3 worldPos)
        {
            var e = AudioEngine.Ensure();
            return e != null && Beds.TryParse(id, out var b) ? e.AddEmitter(b, worldPos) : -1;
        }
        public static void Remove(int handle) { var e = AudioEngine.Instance; if (e != null) e.RemoveEmitter(handle); }
    }
}
