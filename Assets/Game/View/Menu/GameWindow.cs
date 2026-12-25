using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The game's window among the other windows: whether another program is in front, the sizes it may have, and the
    /// pointer, which stays inside while a match fills the screen.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameWindow
    {
        /// <summary>Another program is in front: a match alone waits with the pause menu (<see cref="MatchRunner"/>), a match
        /// against people goes on, and the game is silent unless the settings say otherwise.</summary>
        public static bool Away { get; private set; }

        /// <summary>Tests call it themselves: their window is never in front.</summary>
        public static void SetAway(bool away) { Away = away; GameSettings.ApplyVolume(); }

        // Not in the editor, whose other panels take the front all the time, nor in runs nobody watches (measuring, pictures).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Watch()
        {
            Away = false;
            if (Application.isEditor || Application.isBatchMode) return;
            foreach (var a in System.Environment.GetCommandLineArgs()) if (a == "-perfLog" || a == "-menuShots") return;
            Application.focusChanged += front => SetAway(!front);
        }

        // ---------------- Sizes ----------------

        /// <summary>The largest size on the display the window is on: all of it, or a window's share of what the system's
        /// own bars leave free.</summary>
        public static Vector2Int Largest(bool fullscreen)
        {
            var d = Screen.mainWindowDisplayInfo;
            var display = new Vector2Int(d.width, d.height);
            return fullscreen ? display : LargestWindow(d.workArea.width > 0 ? d.workArea.size : display);
        }

        /// <summary>Nine tenths: then a window's title and edges can be reached.</summary>
        public static Vector2Int LargestWindow(Vector2Int free) { return new Vector2Int(free.x * 9 / 10, free.y * 9 / 10); }

        static readonly Vector2Int[] Common = { new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) };

        /// <summary>The next smaller (step -1) or larger size after this one: one the display knows or a common one, never
        /// more than <paramref name="largest"/>. The size itself when there is none.</summary>
        public static Vector2Int Next(Vector2Int from, int step, Vector2Int largest)
        {
            var next = step > 0 && Above(largest, from) ? largest : from;
            void Try(int width, int height)
            {
                var v = new Vector2Int(width, height);
                if (width < 1024 || width > largest.x || height > largest.y) return;
                if (step > 0 ? Above(v, from) && Above(next, v) : Above(from, v) && (next == from || Above(v, next))) next = v;
            }
            foreach (var r in Screen.resolutions) Try(r.width, r.height);
            foreach (var c in Common) Try(c.x, c.y);
            return next;
        }

        static bool Above(Vector2Int a, Vector2Int b) { return a.x != b.x ? a.x > b.x : a.y > b.y; }

        // ---------------- The pointer ----------------

        /// <summary>Whether the pointer stays inside the window: while a match is played on the full screen. With two
        /// displays it slipped off the edge that scrolls the map, and the next click left the game. It is free in every
        /// menu, on the end page and when another program is in front.</summary>
        public static bool HoldsPointer(bool fullscreen, MatchRunner runner)
        {
            return fullscreen && !Away && runner != null && runner.Match != null && runner.Match.State.Winner == Sim.Winner.None
                && !runner.IsLoading && !runner.Paused && !runner.MenuUp;
        }

        /// <summary>The match's camera asks for this every frame.</summary>
        public static void Pointer(MatchRunner runner)
        {
            var want = HoldsPointer(Screen.fullScreen, runner) ? CursorLockMode.Confined : CursorLockMode.None;
            if (Cursor.lockState != want) Cursor.lockState = want;
        }
    }
}
