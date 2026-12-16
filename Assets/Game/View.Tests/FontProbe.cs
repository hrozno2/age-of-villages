using System.Text;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;
using UnityEngine.TextCore.Text;

[assembly: TestRunCallback(typeof(AgeOfVillages.View.Tests.FontProbeCallback))]

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// A description of every font sheet in memory: the game's own, the text settings and Unity's borrowed OS fallback
    /// sheets, with size, sheet count, glyphs, fill and the ink their GPU copy holds. With AOV_FONT_PROBE=&lt;file&gt; it is
    /// appended to that file after every PlayMode test, so a run whose text went missing shows where and how.
    /// </summary>
    public static class FontProbe
    {
        public static string Describe(bool inUseOnly)
        {
            var sb = new StringBuilder();
            foreach (var fa in Resources.FindObjectsOfTypeAll<FontAsset>())
            {
                int glyphs = Count(Get(fa, "glyphTable"));
                bool ours = fa == GameFont.Current || fa == GameFont.CurrentSymbols;
                if (inUseOnly && glyphs == 0 && !ours) continue;
                long used = 0;
                if (Get(fa, "usedGlyphRects") is System.Collections.Generic.List<UnityEngine.TextCore.GlyphRect> rects)
                    foreach (var r in rects) used += (long)r.width * r.height;
                int count = fa.atlasTextures != null ? fa.atlasTextures.Length : 0;
                long area = (long)fa.atlasWidth * fa.atlasHeight * System.Math.Max(1, count);
                string tex = "";
                if (fa.atlasTextures != null)
                    foreach (var t in fa.atlasTextures)
                        tex += t == null ? "null " : t.width + "x" + t.height + (t.isReadable ? "" : " unreadable") + " ";
                sb.AppendFormat("  font '{0}'{1} {2} {3} {4}pt sheet {5}x{6} x{7} [{8}] multi={9} glyphs={10} fill={11:P1} ink={12} from={13}\n",
                    fa.name, ours ? " (ours)" : "", fa.atlasPopulationMode, fa.atlasRenderMode, fa.faceInfo.pointSize, fa.atlasWidth,
                    fa.atlasHeight, count, tex.Trim(), fa.isMultiAtlasTexturesEnabled, glyphs, area > 0 ? (double)used / area : 0,
                    glyphs > 0 ? TextPixels.SheetTexels(fa) : 0, fa.sourceFontFile != null ? fa.sourceFontFile.name : "-");
            }
            foreach (var ts in Resources.FindObjectsOfTypeAll<TextSettings>())
            {
                sb.AppendFormat("  settings '{0}' {1} default={2} fallbacks={3}\n", ts.name, ts.GetType().Name,
                    Get(ts, "defaultFontAsset") is FontAsset d && d != null ? d.name : "null", Count(Get(ts, "fallbackFontAssets")));
            }
            if (Get(typeof(TextSettings), "s_GlobalOSFallbackFontAssets") is System.Collections.IEnumerable g)
                foreach (var x in g) sb.Append("  Unity's own OS fallback: " + (x is Object o && o != null ? o.name : "" + x) + "\n");
            sb.Append("  game font rebuilds so far: " + GameFont.Rebuilds + "\n");
            return sb.ToString();
        }

        static int Count(object o) { return o is System.Collections.ICollection c ? c.Count : 0; }

        /// <summary>A field or property, public or not, of an object (or, given a Type, a static one).</summary>
        public static object Get(object o, string name)
        {
            const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
                | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            var start = o as System.Type ?? o.GetType();
            object target = o is System.Type ? null : o;
            for (var t = start; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, f);
                if (p != null) try { return p.GetValue(target); } catch { return null; }
                var fi = t.GetField(name, f);
                if (fi != null) return fi.GetValue(target);
            }
            return null;
        }

        public static void Write(string head)
        {
            var path = System.Environment.GetEnvironmentVariable("AOV_FONT_PROBE");
            if (string.IsNullOrEmpty(path) || !Application.isPlaying) return;
            System.IO.File.AppendAllText(path, head + "\n" + Describe(true));
        }
    }

    public class FontProbeCallback : ITestRunCallback
    {
        public void RunStarted(ITest testsToRun) { }
        public void RunFinished(ITestResult testResults) { }
        public void TestStarted(ITest test) { }
        public void TestFinished(ITestResult result)
        {
            if (result.Test.IsSuite) return;
            FontProbe.Write("== after " + result.Test.FullName + " " + result.ResultState);
        }
    }
}
