using System.Collections;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Whether text really reaches the screen: a line in white on black, over every document of a panel, drawn into the
    /// panel's own texture, and its lit pixels counted. A panel whose font sheet lost its glyphs draws nothing there (boxes
    /// and frames still draw), though every label still holds its text, so only pixels tell.
    /// </summary>
    internal static class TextPixels
    {
        public const string Probe = "Age of Villages 0123456789";

        /// <summary>Fewest lit pixels <see cref="Probe"/> makes at 32 px when it draws (it makes about 3,300, the symbol line about 1,200).</summary>
        public const int Enough = 400;

        /// <summary>Height of <see cref="Show"/>'s text in pixels of <see cref="Measure"/>'s texture.</summary>
        public const float TextSize = 32f;

        /// <summary>A black box with a white line of text at the top of the panel of <paramref name="doc"/>.</summary>
        public static VisualElement Show(UIDocument doc, string text, FontStyle style = FontStyle.Normal)
        {
            var box = new VisualElement { name = "text-pixels-probe", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0; box.style.top = 0; box.style.width = 1024; box.style.height = 256;
            box.style.backgroundColor = Color.black;
            var label = new Label(text);
            label.style.color = Color.white;
            label.style.fontSize = TextSize;
            label.style.unityFontStyleAndWeight = style;
            label.style.whiteSpace = WhiteSpace.Normal;
            box.Add(label);
            doc.rootVisualElement.panel.visualTree.Add(box); // above every document on the panel
            box.BringToFront();
            return box;
        }

        /// <summary>Lit pixels of what <paramref name="box"/> (from <see cref="Show"/>) draws, the panel drawn into its own texture.</summary>
        public static IEnumerator Measure(UIDocument doc, VisualElement box, System.Action<int> result)
        {
            var settings = doc.panelSettings;
            var before = settings.targetTexture;
            bool clearBefore = settings.clearColor;
            var beforeColor = settings.colorClearValue;
            var rt = new RenderTexture(1024, 256, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = Color.black;
            box.BringToFront();
            yield return null; yield return null; // the panel takes the texture's size and its scale
            // The panel scales with the screen, not with this texture (in batch mode about 0.46 texture pixels per
            // point): sized in points the box would cover a corner of the texture, the rest showing the screen under it
            // (the main menu's own text, as bright as its fade-in has got), and the text would draw at under half its
            // size. So the box covers the whole texture and the text is 32 texture pixels tall.
            var root = box.panel.visualTree;
            float ppp = rt.width / Mathf.Max(1f, root.layout.width); // texture pixels per panel point
            box.style.width = rt.width / ppp; box.style.height = rt.height / ppp;
            box.Query<Label>().ForEach(l => l.style.fontSize = TextSize / ppp);
            for (int i = 0; i < 4; i++) yield return null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            int lit = 0;
            foreach (var p in t.GetPixels32()) if (p.r > 128 && p.g > 128 && p.b > 128) lit++;
            Object.Destroy(t);
            settings.targetTexture = before;
            settings.clearColor = clearBefore;
            settings.colorClearValue = beforeColor;
            rt.Release(); Object.Destroy(rt);
            result(lit);
        }

        /// <summary>Lit pixels of <paramref name="text"/> drawn at 32 px on the panel of <paramref name="doc"/>.</summary>
        public static IEnumerator Count(UIDocument doc, string text, System.Action<int> result, FontStyle style = FontStyle.Normal)
        {
            var box = Show(doc, text, style);
            yield return Measure(doc, box, result);
            box.RemoveFromHierarchy();
        }

        /// <summary>Fails the test, with every font sheet described, unless text draws on the panel of <paramref name="doc"/>
        /// and each glyph of <see cref="ShapeProbe"/> comes out the size the font says.</summary>
        public static IEnumerator AssertDraws(UIDocument doc, string where)
        {
            int lit = 0, bold = 0;
            yield return Count(doc, Probe, n => lit = n);
            yield return Count(doc, Probe, n => bold = n, FontStyle.Bold);
            if (lit < Enough || bold < Enough)
                NUnit.Framework.Assert.Fail("Text does not draw " + where + ": " + lit + " lit pixels plain, " + bold + " bold (want "
                    + Enough + "+)\n" + FontProbe.Describe(true));
            string wrong = null;
            yield return Shapes(doc, ShapeProbe, w => wrong = w);
            if (!string.IsNullOrEmpty(wrong))
                NUnit.Framework.Assert.Fail("Text draws wrong glyphs " + where + ":\n" + wrong + FontProbe.Describe(true));
        }

        /// <summary>As <see cref="AssertDraws"/>, on the screen showing now: the match HUD, else the main menu, else any document.</summary>
        public static IEnumerator AssertDrawsOnScreen(string where)
        {
            UIDocument doc = null;
            var hud = Object.FindAnyObjectByType<View.HudController>();
            if (hud != null) doc = hud.GetComponent<UIDocument>();
            if (doc == null) { var menu = Object.FindAnyObjectByType<View.MainMenu>(); if (menu != null) doc = menu.GetComponent<UIDocument>(); }
            if (doc == null) doc = Object.FindAnyObjectByType<UIDocument>();
            if (doc == null || doc.rootVisualElement == null || doc.rootVisualElement.panel == null) yield break;
            var shots = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(shots)) yield return Capture(doc, System.IO.Path.Combine(shots, "screen-" + System.DateTime.Now.ToString("HHmmss-fff") + ".png"));
            yield return AssertDraws(doc, where);
        }

        /// <summary>The panel of <paramref name="doc"/> drawn at 1920 x 1080 into a PNG (diagnostics).</summary>
        public static IEnumerator Capture(UIDocument doc, string path)
        {
            var settings = doc.panelSettings;
            var before = settings.targetTexture;
            bool clearBefore = settings.clearColor;
            var beforeColor = settings.colorClearValue;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = Color.black;
            for (int i = 0; i < 4; i++) yield return null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = before; settings.clearColor = clearBefore; settings.colorClearValue = beforeColor;
            rt.Release(); Object.Destroy(rt);
        }

        /// <summary>Characters whose drawn size <see cref="Shapes"/> checks: tall, short, wide, narrow and descending ones.</summary>
        public const string ShapeProbe = "AaBbeGgjKMNQRWxy0123456789?&";

        /// <summary>Glyph height drawn by <see cref="Shapes"/>, in pixels of its texture.</summary>
        public const float ShapePixels = 48f;

        /// <summary>
        /// Draws each character of <paramref name="chars"/> alone in its own column of a texture, in white on black with the
        /// game font, and compares the box of its lit pixels with the glyph's size on the font's sheet. Blank text has no
        /// box; scrambled text (each quad showing stretched pieces of other glyphs) has boxes far off the glyph's size.
        /// Reports one line per glyph that is off, or an empty string when all are right.
        /// </summary>
        public static IEnumerator Shapes(UIDocument doc, string chars, System.Action<string> result)
        {
            var font = GameFont.Asset;
            var settings = doc.panelSettings;
            var before = settings.targetTexture;
            bool clearBefore = settings.clearColor;
            var beforeColor = settings.colorClearValue;
            int cell = 64;
            var rt = new RenderTexture(cell * chars.Length, 128, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = Color.black;
            var box = new VisualElement { name = "text-shapes-probe", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0; box.style.top = 0; box.style.right = 0; box.style.bottom = 0;
            box.style.flexDirection = FlexDirection.Row;
            box.style.backgroundColor = Color.black;
            var root = doc.rootVisualElement.panel.visualTree;
            root.Add(box);
            box.BringToFront();
            yield return null; yield return null;
            float ppp = rt.width / Mathf.Max(1f, root.layout.width); // texture pixels per panel point
            foreach (char c in chars)
            {
                var label = new Label(c.ToString()) { pickingMode = PickingMode.Ignore };
                label.style.width = cell / ppp; label.style.height = rt.height / ppp;
                label.style.marginLeft = 0; label.style.marginRight = 0; label.style.marginTop = 0; label.style.marginBottom = 0;
                label.style.paddingLeft = 0; label.style.paddingRight = 0; label.style.paddingTop = 0; label.style.paddingBottom = 0;
                label.style.fontSize = ShapePixels / ppp;
                label.style.color = Color.white;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.unityFontStyleAndWeight = FontStyle.Normal;
                box.Add(label);
            }
            box.BringToFront();
            for (int i = 0; i < 4; i++) yield return null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            var px = t.GetPixels32();
            // AOV_TEXT_SHOTS=<folder>: each shape probe is written there as a PNG, to look at a failing one.
            var shots = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(shots))
            {
                System.IO.Directory.CreateDirectory(shots);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(shots, "shapes-" + System.DateTime.Now.ToString("HHmmss-fff") + ".png"), t.EncodeToPNG());
            }
            Object.Destroy(t);
            settings.targetTexture = before;
            settings.clearColor = clearBefore;
            settings.colorClearValue = beforeColor;
            box.RemoveFromHierarchy();
            rt.Release(); Object.Destroy(rt);

            var wrong = new System.Text.StringBuilder();
            float scale = ShapePixels / font.faceInfo.pointSize * font.faceInfo.scale;
            for (int i = 0; i < chars.Length; i++)
            {
                if (!font.characterLookupTable.TryGetValue(chars[i], out var ch) || ch.glyph == null)
                {
                    wrong.Append("  '" + chars[i] + "' is not on the sheet\n");
                    continue;
                }
                int x0 = int.MaxValue, x1 = -1, y0 = int.MaxValue, y1 = -1;
                for (int y = 0; y < rt.height; y++)
                    for (int x = i * cell; x < (i + 1) * cell; x++)
                    {
                        var p = px[y * rt.width + x];
                        if (p.r < 128) continue;
                        if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
                var m = ch.glyph.metrics;
                float ew = m.width * scale, eh = m.height * scale;
                if (x1 < 0) { wrong.AppendFormat("  '{0}' draws nothing (want {1:F0} x {2:F0} px)\n", chars[i], ew, eh); continue; }
                int w = x1 - x0 + 1, h = y1 - y0 + 1;
                bool edge = x0 == i * cell || x1 == (i + 1) * cell - 1 || y0 == 0 || y1 == rt.height - 1;
                if (edge || Mathf.Abs(w - ew) > Mathf.Max(4f, ew * 0.25f) || Mathf.Abs(h - eh) > Mathf.Max(4f, eh * 0.25f))
                    wrong.AppendFormat("  '{0}' draws {1} x {2} px{3} (want {4:F0} x {5:F0})\n", chars[i], w, h, edge ? " up to its column's edge" : "", ew, eh);
            }
            result(wrong.ToString());
        }

        /// <summary>Lit texels on every sheet of a font asset, read back through the GPU (sheets are not readable).</summary>
        public static int SheetTexels(FontAsset font)
        {
            int lit = 0;
            if (font == null || font.atlasTextures == null) return -1;
            foreach (var sheet in font.atlasTextures)
            {
                if (sheet == null || sheet.width < 2) continue;
                var rt = RenderTexture.GetTemporary(sheet.width, sheet.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(sheet, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                t.Apply();
                RenderTexture.active = prev;
                foreach (var p in t.GetPixels32()) if (p.a > 0 || p.r > 0) lit++;
                Object.Destroy(t);
                RenderTexture.ReleaseTemporary(rt);
            }
            return lit;
        }
    }
}
