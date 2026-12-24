using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The one clock of everything that moves in the world: walk cycles, idle sway, flags, smoke, water, townsfolk,
    /// wagons, the train, shots and blasts, and the HUD marks that belong to the match (minimap pings, the tape).
    /// It follows <c>Time.time</c> (so a cine's slow motion slows it too) but stands still while the match is held:
    /// paused, or loading a save. After the match ends it keeps going, so the town behind the end screen lives on.
    /// Menus, the pause menu, toasts and the camera stay on Unity's own clocks.
    /// Advanced once per frame (a hidden driver, or the first read of a frame); reading it never allocates.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ViewClock
    {
        /// <summary>The global shader float that holds <see cref="Time"/> (the water and the heat haze read it
        /// instead of <c>_Time</c>).</summary>
        public const string ShaderName = "_ViewTime";
        static readonly int ShaderId = Shader.PropertyToID(ShaderName);

        // Starts well above zero, so "never happened" marks (a last shot at -1, a last hit at -10) read as long ago.
        const float StartAt = 100f;
        static float time = StartAt, delta, lastUnity;
        static int frame = -1;
        static bool frozen;
        static MatchRunner runner;

        /// <summary>Seconds of world animation so far: stands still while the match is held.</summary>
        public static float Time { get { Sync(); return time; } }

        /// <summary>This frame's step of <see cref="Time"/>: 0 while the match is held.</summary>
        public static float Delta { get { Sync(); return delta; } }

        /// <summary>True while the match is held (paused or loading): nothing in the world moves.</summary>
        public static bool Frozen { get { Sync(); return frozen; } }

        /// <summary>The runner whose pause holds the clock: the match scene's runner names itself while enabled.</summary>
        public static void Follow(MatchRunner r) { runner = r; }

        /// <summary>The runner lets go when it is disabled or destroyed (back to the menu: the clock runs free).</summary>
        public static void Release(MatchRunner r) { if (ReferenceEquals(runner, r)) runner = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            time = StartAt; delta = 0f; lastUnity = 0f; frame = -1; frozen = false; runner = null; held.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartDriver()
        {
            var go = new GameObject("View clock") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Driver>();
        }

        /// <summary>Advances the clock for this frame if it has not been yet. Safe to call any number of times.</summary>
        public static void Sync()
        {
            int f = UnityEngine.Time.frameCount;
            if (f == frame) return;
            bool first = frame < 0;
            frame = f;
            float now = UnityEngine.Time.time;
            float step = first ? 0f : now - lastUnity;
            lastUnity = now;
            if (step < 0f) step = 0f;
            bool was = frozen;
            frozen = Held();
            if (frozen != was) HoldParticles(frozen);
            delta = frozen ? 0f : runner != null ? step * runner.Speed : step;
            time += delta;
            Shader.SetGlobalFloat(ShaderId, time);
        }

        // Held: a paused match or a load. Not after the match has ended, and not while a cine scene holds the match (the intro, the duel's held beat, a
        // replay): the scene wants the town alive behind its camera, as it always was.
        static bool Held()
        {
            // A destroyed runner compares equal to null: the clock then runs free.
            if (runner == null || !runner.isActiveAndEnabled || runner.Match == null) return false;
            if (runner.IsLoading) return true;
            if (!runner.Paused) return false;
            // The end screen pauses the runner too, but the town behind it lives on.
            if (runner.Match.State.Winner != AgeOfVillages.Sim.Winner.None) return false;
            var cine = Cine.CineDirector.Current;
            return cine == null || !cine.Playing;
        }

        // Smoke and dust are Unity particle systems on their own clock: they are stopped in place while the clock is
        // held and let go after. Only on the frame the hold starts or ends (the search allocates), never per frame.
        static readonly System.Collections.Generic.List<ParticleSystem> held = new System.Collections.Generic.List<ParticleSystem>();

        static void HoldParticles(bool hold)
        {
            if (hold)
            {
                held.Clear();
                var all = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include);
                for (int i = 0; i < all.Length; i++)
                {
                    var main = all[i].main;
                    // One already stopped by its owner (a view with its own pause) is left to its owner.
                    if (main.simulationSpeed <= 0f) continue;
                    main.simulationSpeed = 0f;
                    held.Add(all[i]);
                }
                return;
            }
            for (int i = 0; i < held.Count; i++)
            {
                if (held[i] == null) continue;
                var main = held[i].main;
                if (main.simulationSpeed <= 0f) main.simulationSpeed = 1f;
            }
            held.Clear();
        }

        // Makes sure the clock (and the shader's copy of it) advances every frame even when nothing reads it. It runs
        // just after the runner (-100), so a load that started this frame already holds the clock.
        [DefaultExecutionOrder(-99)]
        sealed class Driver : MonoBehaviour
        {
            void Update() { Sync(); }
        }
    }
}
