using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The game's window among the other windows: the sizes it may have, and the pointer, which stays inside while a
    /// match fills the screen.
    /// </summary>
    public static class GameWindow
    {
        // ---------------- Sizes ----------------

        /// <summary>The display the window is on.</summary>
        static Vector2Int Display { get { var d = Screen.mainWindowDisplayInfo; return new Vector2Int(d.width, d.height); } }

        public static Vector2Int Largest(bool fullscreen) { return Largest(Display, fullscreen); }

        /// <summary>The whole display, or nine tenths of it: then a window's title and edges can be reached, and the
        /// system's own bars cover none of it.</summary>
        public static Vector2Int Largest(Vector2Int display, bool fullscreen)
        {
            return fullscreen ? display : new Vector2Int(display.x * 9 / 10, display.y * 9 / 10);
        }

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
        /// menu and on the end page.</summary>
        public static bool HoldsPointer(bool fullscreen, MatchRunner runner)
        {
            return fullscreen && runner != null && runner.Match != null && runner.Match.State.Winner == Sim.Winner.None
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
