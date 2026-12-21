using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The front end's two soft shades, made in code once per run: a screen vignette and a side shade behind the title.
    /// <see cref="Skin"/> puts them on every element that carries fe-vignette or fe-shade. Boards, wells and buttons are
    /// the shared wood look (Wood.uss, Wood.cs); <see cref="Trim"/> nails a board. Nothing here runs per frame.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FrontendArt
    {
        static Texture2D vignette, shade;

        public static Texture2D Vignette { get { if (vignette == null) vignette = MakeVignette(256); return vignette; } }
        public static Texture2D Shade { get { if (shade == null) shade = MakeShade(256); return shade; } }

        /// <summary>Gives every shaded element under <paramref name="root"/> its texture.</summary>
        public static void Skin(VisualElement root)
        {
            if (root == null) return;
            Put(root, "fe-vignette", Vignette);
            Put(root, "fe-shade", Shade);
        }

        static void Put(VisualElement root, string cls, Texture2D t)
        {
            var bg = new StyleBackground(t);
            if (root.ClassListContains(cls)) root.style.backgroundImage = bg;
            root.Query(className: cls).ForEach(e => e.style.backgroundImage = bg);
        }

        /// <summary>Makes the sheet a wooden board with a brass nail in each corner (behind its content).</summary>
        public static VisualElement Trim(VisualElement panel) { return Wood.Nail(panel); }

        // ---------------- Textures ----------------

        static Texture2D New(int w, int h, string name)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
        }

        static Texture2D MakeVignette(int n)
        {
            var t = New(n, n, "Front end vignette");
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)(n - 1) * 2f - 1f, v = y / (float)(n - 1) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u * 0.8f + v * v);
                    float a = Mathf.Clamp01((d - 0.55f) / 0.9f);
                    px[y * n + x] = new Color32(10, 8, 12, (byte)(a * a * 90f));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        // Dark at the left edge fading to clear: the shade behind the title column.
        static Texture2D MakeShade(int n)
        {
            var t = New(n, 4, "Front end side shade");
            var px = new Color32[n * 4];
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1);
                float a = Mathf.Clamp01(1f - u);
                a = a * a * (3f - 2f * a);
                for (int y = 0; y < 4; y++) px[y * n + x] = new Color32(14, 11, 14, (byte)(a * 165f));
            }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
    }
}
