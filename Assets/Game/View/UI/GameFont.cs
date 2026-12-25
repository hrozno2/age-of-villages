using System.Collections.Generic;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The UI's own font sheets. Without them, UI Toolkit borrows a system font through a 1024 x 1024 glyph sheet sampled
    /// at 90 points, and symbols it lacks go to yet another borrowed sheet. Here the letters come from Unity's built-in
    /// <see cref="Face"/> on a 2048 x 2048 sheet that can grow more sheets, filled up front with every character the game
    /// writes, and the few symbols that font lacks (stars, open and filled diamonds, ticks) come from a second sheet the
    /// game also owns, built from a system symbol font when one is installed.
    ///
    /// The first texts drawn with a font are laid out with no job worker threads (<see cref="Warm"/>). UI Toolkit lays
    /// out text on several job threads at once, and when that happens to the very first texts of a font, the glyph data
    /// Unity keeps for that font file can come out wrong for the rest of the process: in about one launch in four every
    /// text was blank, missing some letters or scrambled into stretched fragments, the same in every panel, while our
    /// sheets and their GPU copies were bit for bit those of a good launch, and a new font asset made from the same font
    /// file drew just as wrongly. With no worker threads for those first frames no launch went wrong (see the fix's commit).
    /// The data that goes wrong belongs to the Font object, which lives as long as the process (in the editor, through
    /// every play session): sheets made from a copy of the font (<c>Object.Instantiate</c>, which Unity does not support
    /// for dynamic fonts) drew right where new sheets from the built-in font drew wrong. So the warm-up runs whenever new
    /// sheets reach a panel, not only at launch: a test run, or Play in the editor from a scene with no panel, has no
    /// panel at launch, and its first panel laid the font out with every worker thread on.
    ///
    /// Glyphs reach the GPU copy of a sheet one by one as they are added, and nothing ever writes the whole sheet again.
    /// So if that GPU copy loses its contents, every text in every panel stops drawing (boxes and frames still draw)
    /// until the sheet is made anew. <see cref="CheckSheets"/> looks for that on every scene load, when the window gets
    /// focus back and every few seconds, and rebuilds the sheets when it finds the ink gone.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameFont
    {
        public const int SheetSize = 2048, PointSize = 48, Padding = 5;
        public const int SymbolSheetSize = 512;

        /// <summary>Symbols the game writes that its own font does not have.</summary>
        public const string Symbols = "★☆◆◇✓✔✗";

        /// <summary>System fonts tried, in order, for <see cref="Symbols"/>: macOS, Windows, Linux.</summary>
        public static readonly string[] SymbolFonts = { "Arial Unicode MS", "Apple Symbols", "Segoe UI Symbol", "DejaVu Sans" };

        /// <summary>How often the running game checks that the sheets still hold their ink, in seconds.</summary>
        public const float CheckEvery = 5f;

        /// <summary>Frames the first texts of the game's fonts are laid out with no job worker threads.</summary>
        public const int WarmFrames = 10;

        static int warmUntil = -1, savedWorkers;
        // The sheets were made and no panel has yet laid out their first texts with no worker threads.
        static bool cold;
        static readonly List<VisualElement> warmText = new List<VisualElement>();

        /// <summary>True while the first texts are laid out with no job worker threads.</summary>
        public static bool Warming { get { return warmUntil >= 0; } }

        static FontAsset asset, symbols;
        static PanelTextSettings settings;

        /// <summary>Times the sheets were found empty and made anew since the game started (for tests and logs).</summary>
        public static int Rebuilds { get; private set; }

        public static FontAsset Asset
        {
            get
            {
                if (asset == null || asset.atlasTexture == null) Build();
                return asset;
            }
        }

        /// <summary>The game's own symbol sheet, or null when no symbol font is installed (the symbols then draw as boxes).</summary>
        public static FontAsset SymbolAsset { get { var a = Asset; return symbols; } }

        /// <summary>The letters sheet if it was made already (null otherwise); never makes one.</summary>
        public static FontAsset Current { get { return asset; } }
        public static FontAsset CurrentSymbols { get { return symbols; } }

        public static PanelTextSettings Settings
        {
            get
            {
                if (settings == null || asset == null || asset.atlasTexture == null) { var a = Asset; }
                if (settings == null) MakeSettings();
                return settings;
            }
        }

        /// <summary>Every character on the letters sheet from the start: printable ASCII, Latin-1, Latin Extended-A,
        /// general punctuation, arrows, the geometric shapes and the other symbols the game writes.</summary>
        public static string Prefill
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                for (int c = 0x20; c < 0x7f; c++) sb.Append((char)c);
                for (int c = 0xa1; c < 0x180; c++) sb.Append((char)c);
                for (int c = 0x2010; c < 0x2030; c++) sb.Append((char)c);
                for (int c = 0x2190; c < 0x219a; c++) sb.Append((char)c);
                for (int c = 0x25a0; c < 0x25d0; c++) sb.Append((char)c);
                sb.Append("−±×÷·•…€£™♦♥♣♠♪√∞≈≠≤≥");
                return sb.ToString();
            }
        }

        /// <summary>The game's own letters, the same on every system. Unity's built-in font borrows the system's: on Linux that is
        /// DejaVu Sans, a sixth wider, and panels measured on a Mac cut their texts there. Liberation Sans has Arial's widths.</summary>
        public static Font Face
        {
            get
            {
                var f = Resources.Load<Font>("Fonts/LiberationSans");
                return f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }

        static void Build()
        {
            var font = Face;
            asset = FontAsset.CreateFontAsset(font, PointSize, Padding, GlyphRenderMode.SDFAA, SheetSize, SheetSize,
                AtlasPopulationMode.Dynamic, true);
            asset.name = "Game font";
            asset.TryAddCharacters(Prefill, out string _);
            cold = true;

            symbols = MakeSymbols();
            if (symbols != null) asset.fallbackFontAssetTable = new List<FontAsset> { symbols };
            if (settings != null) MakeSettings();
        }

        static FontAsset MakeSymbols()
        {
            var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
            foreach (var name in SymbolFonts)
            {
                if (!installed.Contains(name)) continue;
                var os = Font.CreateDynamicFontFromOSFont(name, PointSize);
                if (os == null) continue;
                var a = FontAsset.CreateFontAsset(os, PointSize, Padding, GlyphRenderMode.SDFAA, SymbolSheetSize, SymbolSheetSize,
                    AtlasPopulationMode.Dynamic, true);
                if (a == null) continue;
                a.TryAddCharacters(Symbols, out string missing);
                if (string.IsNullOrEmpty(missing)) { a.name = "Game symbols (" + name + ")"; return a; }
            }
            return null;
        }

        static void MakeSettings()
        {
            settings = ScriptableObject.CreateInstance<PanelTextSettings>();
            settings.name = "Game text settings";
            settings.defaultFontAsset = asset;
            settings.fallbackFontAssets = symbols != null ? new List<FontAsset> { symbols } : new List<FontAsset>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            // Domain reload is off on entering play mode: the last play's sheets are dropped here, not reused.
            EndWarm();
            asset = null; symbols = null; settings = null; Rebuilds = 0; cold = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.focusChanged -= OnFocus;
            Application.focusChanged += OnFocus;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void First()
        {
            ApplyToAll();
            // Hidden objects outlive Play mode in the editor: the keeper of an earlier play goes, so there is one.
            foreach (var old in Resources.FindObjectsOfTypeAll<Keeper>()) if (old != null) Object.DestroyImmediate(old.gameObject);
            var keeper = new GameObject(KeeperName) { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(keeper);
            keeper.AddComponent<Keeper>();
            Application.quitting -= DropKeeper;
            Application.quitting += DropKeeper;
            Warm();
        }

        /// <summary>
        /// For the next <see cref="WarmFrames"/> frames jobs run on the main thread only, and every panel holds an
        /// invisible text with every character on the sheets in each style, so the fonts' first glyphs are all laid out
        /// one at a time. The worker threads come back afterwards.
        /// </summary>
        public static void Warm()
        {
            var panels = Panels();
            // No panel yet (a test run starts in an empty scene): nothing lays out text, so the warm-up waits for one.
            if (panels.Count == 0) return;
            cold = false;
            if (warmUntil < 0)
            {
                savedWorkers = JobsUtility.JobWorkerCount;
                JobsUtility.JobWorkerCount = 0;
            }
            warmUntil = Time.frameCount + WarmFrames;
            RemoveWarmText();
            string all = Prefill + Symbols;
            foreach (var panel in panels)
            {
                var box = new VisualElement { name = "game-font-warm", pickingMode = PickingMode.Ignore };
                box.style.position = Position.Absolute;
                box.style.left = 0; box.style.top = 0; box.style.right = 0;
                foreach (var style in new[] { FontStyle.Normal, FontStyle.Bold, FontStyle.Italic, FontStyle.BoldAndItalic })
                {
                    var label = new Label(all) { pickingMode = PickingMode.Ignore };
                    label.style.whiteSpace = WhiteSpace.Normal;
                    label.style.fontSize = 8;
                    label.style.unityFontStyleAndWeight = style;
                    label.style.color = new Color(0f, 0f, 0f, 1f / 255f);
                    box.Add(label);
                }
                panel.visualTree.Add(box);
                box.SendToBack();
                warmText.Add(box);
            }
        }

        static void EndWarm()
        {
            RemoveWarmText();
            if (warmUntil < 0) return;
            warmUntil = -1;
            JobsUtility.JobWorkerCount = savedWorkers;
        }

        static void RemoveWarmText()
        {
            foreach (var box in warmText) box.RemoveFromHierarchy();
            warmText.Clear();
        }

        static HashSet<IPanel> Panels()
        {
            var panels = new HashSet<IPanel>();
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Exclude))
                if (doc.rootVisualElement != null && doc.rootVisualElement.panel != null) panels.Add(doc.rootVisualElement.panel);
            return panels;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            CheckSheets();
            ApplyToAll();
        }

        static void OnFocus(bool focused) { if (focused) CheckSheets(); }

        /// <summary>On a document's root while the texts are larger than normal: BigText.uss lays out what would not fit.</summary>
        public const string BigTextClass = "big-text";

        /// <summary>Gives every panel in the loaded scenes the game's font sheets and the player's text size.</summary>
        public static void ApplyToAll()
        {
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include))
            {
                Apply(doc.panelSettings);
                if (doc.rootVisualElement != null) doc.rootVisualElement.EnableInClassList(BigTextClass, GameSettings.TextSize > 0);
            }
            // Sheets made just now (the first scene with a panel, or a rebuild) are warmed before any panel lays them out.
            if (cold) Warm();
        }

        public static void Apply(PanelSettings panel)
        {
            if (panel == null) return;
            var s = Settings;
            if (panel.textSettings != s) panel.textSettings = s;
            panel.scale = GameSettings.TextScale;
        }

        /// <summary>
        /// Reads back a few glyphs of the letters sheet from the GPU; if they hold no ink the sheets are made anew and
        /// every panel gets them, which redraws all text. Returns true when it had to rebuild.
        /// </summary>
        public static bool CheckSheets()
        {
            if (asset == null) return false;
            int ink = Ink(asset, "AeN0");
            if (ink != 0) return false;
            Rebuild("the letters sheet lost its glyphs on the GPU");
            return true;
        }

        /// <summary>Makes the sheets and the text settings anew and gives them to every panel.</summary>
        public static void Rebuild(string why)
        {
            Rebuilds++;
            Debug.Log("Game font: " + why + "; made the font sheets anew");
            Build(); // new letters and symbol sheets, and new text settings holding them
            if (settings == null) MakeSettings();
            ApplyToAll();
            RedrawAllText();
            Warm();
        }

        /// <summary>Every text element on every panel lays out and draws its text again, with the current sheets
        /// (a panel keeps each text's drawn glyphs until the text changes, and a new font sheet alone does not change it).</summary>
        static readonly System.Reflection.MethodInfo refreshFont = TextMethod("RefreshCachedFontAsset");
        static readonly System.Reflection.MethodInfo markText = TextMethod("MarkDirtyText");

        static System.Reflection.MethodInfo TextMethod(string name)
        {
            return typeof(UnityEngine.UIElements.TextElement).GetMethod(name,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null, System.Type.EmptyTypes, null);
        }

        public static void RedrawAllText()
        {
            foreach (var panel in Panels())
                panel.visualTree.Query<UnityEngine.UIElements.TextElement>().ForEach(te =>
                {
                    // Not public in UI Toolkit: looked up by name, and skipped if a later Unity renames them.
                    if (refreshFont != null) refreshFont.Invoke(te, null);
                    if (markText != null) markText.Invoke(te, null);
                    te.MarkDirtyRepaint();
                });
        }

        /// <summary>Lit texels, read back from the GPU, under the glyphs of <paramref name="chars"/> on their sheet; -1 when
        /// the characters are not on the sheet.</summary>
        public static int Ink(FontAsset font, string chars)
        {
            if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) return -1;
            int total = 0; bool any = false;
            foreach (char c in chars)
            {
                if (!font.characterLookupTable.TryGetValue(c, out var ch) || ch.glyph == null) continue;
                var r = ch.glyph.glyphRect;
                if (r.width <= 0 || r.height <= 0) continue;
                int index = Mathf.Clamp(ch.glyph.atlasIndex, 0, font.atlasTextures.Length - 1);
                var sheet = font.atlasTextures[index];
                if (sheet == null) return 0;
                any = true;
                total += InkIn(sheet, r.x, r.y, r.width, r.height);
            }
            return any ? total : -1;
        }

        static int InkIn(Texture sheet, int x, int y, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var scale = new Vector2((float)w / sheet.width, (float)h / sheet.height);
            var offset = new Vector2((float)x / sheet.width, (float)y / sheet.height);
            Graphics.Blit(sheet, rt, scale, offset);
            var prev = RenderTexture.active;
            // A temporary texture released while still active comes back here: do not leave it active once released.
            if (prev == rt) prev = null;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            int lit = 0;
            var px = t.GetPixelData<Color32>(0); // a view of the texture's own memory, no managed copy
            for (int i = 0; i < px.Length; i++) if (px[i].a > 8 || px[i].r > 8) lit++;
            Object.Destroy(t);
            return lit;
        }

        /// <summary>The name of the hidden object that checks the sheets (for tests).</summary>
        public const string KeeperName = "Game font keeper";

        // Play stops in the editor: the keeper is not left behind in edit mode.
        static void DropKeeper()
        {
            Application.quitting -= DropKeeper;
            if (!Application.isEditor) return;
            foreach (var k in Resources.FindObjectsOfTypeAll<Keeper>()) if (k != null) Object.DestroyImmediate(k.gameObject);
        }

        /// <summary>Checks the sheets every few seconds while the game runs.</summary>
        sealed class Keeper : MonoBehaviour
        {
            float next;
            void OnDestroy() { EndWarm(); }
            void Update()
            {
                if (warmUntil >= 0 && Time.frameCount >= warmUntil) EndWarm();
                if (cold && asset != null) Warm();
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + CheckEvery;
                if (asset != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) CheckSheets();
            }
        }
    }
}
