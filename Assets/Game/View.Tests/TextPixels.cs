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

        /// <summary>Fewest lit pixels <see cref="Probe"/> makes at 32 px when it draws (it makes about 1,900).</summary>
        public const int Enough = 400;

        /// <summary>A black box with a white line of text at the top of the panel of <paramref name="doc"/>.</summary>
        public static VisualElement Show(UIDocument doc, string text, FontStyle style = FontStyle.Normal)
        {
            var box = new VisualElement { name = "text-pixels-probe", pickingMode = PickingMode.Ignore };
            box.style.position = Position.Absolute;
            box.style.left = 0; box.style.top = 0; box.style.width = 1024; box.style.height = 256;
            box.style.backgroundColor = Color.black;
            var label = new Label(text);
            label.style.color = Color.white;
            label.style.fontSize = 32;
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

        /// <summary>Fails the test, with every font sheet described, unless text draws on the panel of <paramref name="doc"/>.</summary>
        public static IEnumerator AssertDraws(UIDocument doc, string where)
        {
            int lit = 0, bold = 0;
            yield return Count(doc, Probe, n => lit = n);
            yield return Count(doc, Probe, n => bold = n, FontStyle.Bold);
            if (lit < Enough || bold < Enough)
                NUnit.Framework.Assert.Fail("Text does not draw " + where + ": " + lit + " lit pixels plain, " + bold + " bold (want "
                    + Enough + "+)\n" + FontProbe.Describe(true));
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
