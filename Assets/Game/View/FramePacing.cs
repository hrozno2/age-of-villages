using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Holds the game to the display's refresh rate. With neither vsync nor a frame cap set, the player draws as many
    /// frames as the GPU can make, which on a laptop means full GPU load and fans for a game that needs 60.
    /// Test runs are left uncapped so frame-counting tests stay fast.
    /// </summary>
    public static class FramePacing
    {
        public const int Cap = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isBatchMode || UnderTest()) return;
            // The editor's Game view ignores vsync unless its own VSync box is ticked, and a frame cap is ignored
            // while vsync is on: so in the editor the cap alone is used.
            QualitySettings.vSyncCount = Application.isEditor ? 0 : 1;
            Application.targetFrameRate = Cap;
        }

        static bool UnderTest()
        {
            foreach (var a in System.Environment.GetCommandLineArgs())
                if (a == "-runTests" || a == "-menuShots") return true;
            return !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("AOV_HUD_SHOTS"));
        }
    }
}
