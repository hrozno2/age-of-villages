using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Rock round: each map's own stone, worked out from its <see cref="MapLook"/> (red sandstone, grey mountain rock
    /// under snow, dark lava, ice, mossy banks), and the material all its rock is drawn with. The sheet of beds is the
    /// same for every map and made once; only the colours differ.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class RockLook
    {
        /// <summary>The colours of one map's stone.</summary>
        public struct Stone
        {
            /// <summary>In the creases, a dark bed, the stone itself, a pale bed, the worn top, the ground at its foot.</summary>
            public Color Deep, Dark, Mid, Light, Cap, Foot;
            /// <summary>The worn top: from and to (how level the face lies), its share, how uneven its edge is.</summary>
            public Vector4 CapRange;
            /// <summary>The beds: per world unit up and along, how far they bend, how strongly their lips catch the light.</summary>
            public Vector4 Beds;
        }

        static Color Hsv(float h, float s, float v) { return Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v)); }
        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        public static Stone Of(MapLook look)
        {
            // The look's own rock colour, with the strength a standing body needs (the ground wears it dusted over).
            var rock = look.Recolour ? look.Rock : Swatches.ColorOf(look.MesaSide);
            Color.RGBToHSV(rock, out float h, out float s, out float v);
            bool red = s > 0.36f && (h < 0.075f || h > 0.94f);
            var st = new Stone { Foot = look.Recolour ? Color.Lerp(look.Earth, rock, 0.35f) : rock };
            if (red)
            {
                // Sandstone: rust in the creases, brick red beds, rose and cream where the sun has bleached it.
                h = Mathf.Clamp(h, 0.028f, 0.06f);
                s = Mathf.Max(s, 0.48f);
                st.Mid = Hsv(h + 0.002f, s * 1.5f, Mathf.Clamp(v * 1.1f, 0.68f, 0.78f));
                st.Dark = Hsv(h - 0.008f, s * 1.6f, Mathf.Clamp(v * 0.74f, 0.46f, 0.54f));
                st.Deep = Hsv(h - 0.004f, s * 1.6f, 0.2f);
                st.Light = Hsv(h + 0.02f, s * 1.22f, 0.86f);
                st.Cap = Hsv(h + 0.03f, s * 1.02f, 0.88f);
                st.CapRange = new Vector4(0.5f, 1f, 0.6f, 0.7f);
                st.Beds = new Vector4(0.24f, 0.13f, 0.6f, 1.4f);
                return st;
            }
            st.Mid = Hsv(h, s * 1.15f, v * 1.02f);
            st.Dark = Hsv(h, s * 1.25f, v * 0.68f);
            st.Deep = Hsv(h, s * 1.3f, v * 0.3f);
            st.Light = Hsv(h, s * 0.8f, Mathf.Min(0.86f, v * 1.36f));
            st.Beds = new Vector4(0.16f, 0.08f, 0.9f, 1.1f);
            switch (look.Biome)
            {
                case MapBiome.Snow:
                    if (look.MesaTop == Swatch.Snow)
                    {
                        // The winter map: rock sheathed in blue ice.
                        st.Mid = Color.Lerp(st.Mid, Hex(0x7FA6C2), 0.6f); st.Light = Color.Lerp(st.Light, Hex(0xC4DEEC), 0.7f);
                        st.Dark = Color.Lerp(st.Dark, Hex(0x486C8A), 0.6f); st.Deep = Color.Lerp(st.Deep, Hex(0x22384C), 0.6f);
                    }
                    st.Cap = Hex(0xEEF3F8);
                    st.CapRange = new Vector4(0.42f, 0.66f, 0.96f, 0.5f);
                    st.Foot = look.Grass;
                    break;
                case MapBiome.Ash:
                    st.Light = Hsv(h, s * 0.8f, v * 1.6f);
                    st.Cap = Color.Lerp(look.Dune, st.Mid, 0.35f);
                    st.CapRange = new Vector4(0.6f, 0.98f, 0.45f, 0.6f);
                    st.Beds = new Vector4(0.13f, 0.12f, 1.5f, 1.5f);
                    break;
                case MapBiome.River: case MapBiome.Prairie: case MapBiome.Mission: case MapBiome.Trail:
                    // Moss and grass in the hollows of the tops.
                    st.Cap = Color.Lerp(look.Grass, look.GrassDark, 0.45f);
                    st.CapRange = new Vector4(0.62f, 0.98f, look.Biome == MapBiome.Trail ? 0.3f : 0.7f, 0.9f);
                    break;
                case MapBiome.Shore:
                    st.Cap = Hex(0xB4AE9E);
                    st.CapRange = new Vector4(0.5f, 0.95f, 0.5f, 0.7f);
                    break;
                default:
                    st.Cap = Color.Lerp(st.Light, look.Recolour ? look.SaltFlat : Color.white, 0.5f);
                    st.CapRange = new Vector4(0.45f, 0.98f, 0.55f, 0.55f);
                    break;
            }
            return st;
        }

        /// <summary>The rock material of a map (the caller owns it). Without the shader: the plain lit ground in the stone's
        /// colour.</summary>
        public static Material Material(MapLook look, ViewArt art)
        {
            var st = Of(look);
            var shader = Resources.Load<Shader>("DesertRock");
            if (shader == null || !shader.isSupported)
            {
                var plain = new Material(art.Ground) { name = "Rock (runtime, plain)" };
                plain.SetTexture("_BaseMap", Texture2D.whiteTexture);
                plain.SetColor("_BaseColor", st.Mid);
                plain.SetFloat("_Smoothness", 0.05f);
                return plain;
            }
            var mat = new Material(shader) { name = "Rock (runtime)" };
            mat.SetTexture("_Strata", Beds);
            mat.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            mat.SetColor("_Deep", st.Deep); mat.SetColor("_Dark", st.Dark); mat.SetColor("_Mid", st.Mid); mat.SetColor("_Light", st.Light);
            mat.SetColor("_Cap", st.Cap); mat.SetColor("_Foot", st.Foot);
            mat.SetVector("_CapRange", st.CapRange); mat.SetVector("_Beds", st.Beds);
            return mat;
        }

        static Texture2D beds;

        static Texture2D Beds
        {
            get
            {
                if (beds == null)
                {
                    beds = new Texture2D(BedW, BedH, TextureFormat.RGBA32, true, true)
                    {
                        name = "Rock beds (runtime)", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2,
                    };
                    beds.SetPixels32(BedPixels());
                    beds.Apply(true, true);
                }
                return beds;
            }
        }

        public const int BedW = 128, BedH = 512;

        /// <summary>
        /// The sheet of beds, tiling both ways: red how pale the bed is, green its hue's drift, blue the slope of its face
        /// (above a half: it leans back and faces the sky), alpha the dark seam under it. Thick beds of uneven height,
        /// each split into leaves, wandering along the rock and pinching out.
        /// </summary>
        public static Color32[] BedPixels()
        {
            const int thick = 14, thin = 64;
            var at = Edges(thick, 8831); var leaf = Edges(thin, 8832);
            var height = new float[BedW * BedH];
            var px = new Color32[BedW * BedH];
            for (int y = 0; y < BedH; y++)
                for (int x = 0; x < BedW; x++)
                {
                    float u = x / (float)BedW, v = y / (float)BedH;
                    float bend = (Noise.Value(u * 4f, v * 6f, 8833, 4) - 0.5f) * 0.05f + (Noise.Value(u * 12f, v * 24f, 8834, 12) - 0.5f) * 0.022f;
                    // The bend dies at the sheet's top and bottom edge, so it tiles upwards too.
                    float vv = Mathf.Repeat(v + bend * Mathf.Sin(Mathf.PI * v), 1f);
                    int b = Find(at, vv, out float fb), l = Find(leaf, vv, out float fl);
                    float fade = Noise.Value(u * 6f, l * 0.7f, 8835, 6);
                    float pale = 0.5f + (Noise.Hash(b, 1, 8836) - 0.5f) * 0.62f + (Noise.Hash(l, 2, 8836) - 0.5f) * 0.5f * fade + (Noise.Hash(x, y, 8837) - 0.5f) * 0.06f;
                    if (Noise.Hash(b, 3, 8836) > 0.8f) pale += 0.24f; // a bleached bed
                    float seam = Mathf.Max(1f - DesertZones.Step(0f, 0.16f, fb), (1f - DesertZones.Step(0f, 0.3f, fl)) * 0.55f * fade);
                    // Each bed is a rounded belly over a notch; the leaves are small ones on it.
                    height[y * BedW + x] = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(fb)), 0.5f) * (0.6f + 0.6f * Noise.Hash(b, 4, 8836)) + Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(fl)), 0.6f) * 0.35f * fade;
                    px[y * BedW + x] = new Color32(B(pale), B(Noise.Hash(b, 5, 8836)), 0, B(seam));
                }
            for (int y = 0; y < BedH; y++)
                for (int x = 0; x < BedW; x++)
                {
                    float slope = height[((y + BedH - 1) % BedH) * BedW + x] - height[((y + 1) % BedH) * BedW + x];
                    px[y * BedW + x].b = B(0.5f + slope * 0.9f);
                }
            return px;
        }

        static float[] Edges(int n, int seed)
        {
            var e = new float[n + 1];
            for (int i = 0; i < n; i++) e[i + 1] = e[i] + 0.35f + 1.3f * Noise.Hash(i, 7, seed);
            float all = e[n];
            for (int i = 1; i <= n; i++) e[i] /= all;
            e[n] = 1f;
            return e;
        }

        static int Find(float[] e, float v, out float within)
        {
            int i = 0;
            while (i < e.Length - 2 && e[i + 1] <= v) i++;
            within = Mathf.Clamp01((v - e[i]) / (e[i + 1] - e[i]));
            return i;
        }

        static byte B(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }
    }
}
