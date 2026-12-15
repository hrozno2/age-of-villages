using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The UI's own font sheet. Without one, UI Toolkit borrows a system font through a 1024 x 1024 glyph sheet sampled at
    /// 90 points, which the game's own character set fills to about four fifths; once it overflows, every text in every
    /// panel turns to scrambled fragments (or goes blank) until the editor restarts. This sheet is four times the area at
    /// about half the glyph size, filled with the usual characters up front, so it never runs out. Glyphs are plain
    /// smoothed bitmaps: a distance-field sheet made at run time drew no text at all on Metal (every label blank).
    /// </summary>
    public static class GameFont
    {
        public const int SheetSize = 2048, PointSize = 48, Padding = 5;

        static FontAsset asset;
        static PanelTextSettings settings;

        public static FontAsset Asset
        {
            get
            {
                if (asset != null) return asset;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                asset = FontAsset.CreateFontAsset(font, PointSize, Padding, GlyphRenderMode.SMOOTH, SheetSize, SheetSize,
                    AtlasPopulationMode.Dynamic, false);
                asset.name = "Game font";
                var usual = new System.Text.StringBuilder();
                for (int c = 0x20; c < 0x7f; c++) usual.Append((char)c);
                for (int c = 0xa1; c < 0x180; c++) usual.Append((char)c);
                asset.TryAddCharacters(usual.ToString());
                return asset;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            asset = null; settings = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void First() { ApplyToAll(); }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { ApplyToAll(); }

        /// <summary>Gives every panel in the loaded scenes the game's font sheet.</summary>
        public static void ApplyToAll()
        {
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Apply(doc.panelSettings);
        }

        public static void Apply(PanelSettings panel)
        {
            if (panel == null) return;
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelTextSettings>();
                settings.name = "Game text settings";
                settings.defaultFontAsset = Asset;
            }
            if (panel.textSettings != settings) panel.textSettings = settings;
        }
    }
}
