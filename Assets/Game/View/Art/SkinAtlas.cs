using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Buildings lane: one model material per faction skin. Each is the shared swatch atlas with the building-material
    /// cells repainted in that faction's materials: the Compact's whitewashed boards, the Saints' riveted hull plates and
    /// corrugated scrap, the Kin's stitched hides, poles and bright woven cloth, the Dominion's brick, ashlar and slate.
    /// Team, glass, crop and figure cells are untouched, so a side's colour reads the same in every skin. Four materials
    /// in all, shared by every building of that skin (no per-object material).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class SkinAtlas
    {
        enum Paint : byte { Boards, Plates, Corrugated, Hide, Cloth, Rug, Bricks, Ashlar, Slate, Girder, Concrete, Poles }

        struct Cell { public Swatch Swatch; public Color Color; public Paint Paint; }

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static Material baseMaterial;

        /// <summary>The model material for buildings of this skin (the plain one for the Compact and unknown skins).</summary>
        public static Material For(string skin)
        {
            var art = ViewArt.Require();
            var plain = art.ModelMaterial;
            var cells = CellsOf(skin);
            if (cells == null) return plain;
            if (baseMaterial != plain)
            {
                // A new scene's art: the old copies were made from a destroyed material.
                foreach (var m in materials.Values) if (m != null) Object.Destroy(m);
                foreach (var t in textures.Values) if (t != null) Object.Destroy(t);
                materials.Clear(); textures.Clear();
                baseMaterial = plain;
            }
            if (materials.TryGetValue(skin, out var mat) && mat != null) return mat;
            var tex = Build(skin, cells);
            mat = new Material(plain) { name = "Models " + skin + " (runtime)" };
            mat.SetTexture("_BaseMap", tex);
            materials[skin] = mat;
            textures[skin] = tex;
            return mat;
        }

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        static Cell C(Swatch s, int rgb, Paint p) { return new Cell { Swatch = s, Color = Hex(rgb), Paint = p }; }

        static Cell[] compact, saints, kin, dominion;

        static Cell[] CellsOf(string skin)
        {
            switch (skin)
            {
                case FactionLook.Compact:
                    // Timber and whitewash: limewashed clapboard and plaster, the rest as today.
                    return compact ?? (compact = new[]
                    {
                        C(Swatch.Weathered, 0xD9D2C2, Paint.Boards),
                        C(Swatch.Adobe, 0xE2DACB, Paint.Concrete),
                    });
                case FactionLook.Saints:
                    return saints ?? (saints = new[]
                    {
                        C(Swatch.Weathered, 0x8C5A3A, Paint.Plates),
                        C(Swatch.Plank, 0x9C9486, Paint.Corrugated),
                        C(Swatch.Paint, 0xB9B5A9, Paint.Plates),
                        C(Swatch.Shingle, 0x7A4A30, Paint.Corrugated),
                        C(Swatch.Adobe, 0x9A6A48, Paint.Plates),
                        C(Swatch.Timber, 0x5D5852, Paint.Girder),
                        C(Swatch.TimberDark, 0x45403B, Paint.Girder),
                        C(Swatch.Stone, 0x8E8A82, Paint.Concrete),
                        C(Swatch.Brick, 0x7E4B33, Paint.Plates),
                    });
                case FactionLook.Kin:
                    return kin ?? (kin = new[]
                    {
                        C(Swatch.Weathered, 0xB08A5E, Paint.Hide),
                        C(Swatch.Plank, 0xCDB08A, Paint.Hide),
                        C(Swatch.Paint, 0xC9472E, Paint.Cloth),
                        C(Swatch.Shingle, 0x7A5638, Paint.Hide),
                        C(Swatch.Adobe, 0xB98A55, Paint.Hide),
                        C(Swatch.Timber, 0x6E5034, Paint.Poles),
                        C(Swatch.TimberDark, 0x4E3824, Paint.Poles),
                        C(Swatch.Brick, 0xB23A2A, Paint.Rug),
                        C(Swatch.Stone, 0xB49A78, Paint.Concrete),
                    });
                case FactionLook.Dominion:
                    return dominion ?? (dominion = new[]
                    {
                        C(Swatch.Weathered, 0x9A4A34, Paint.Bricks),
                        C(Swatch.Plank, 0xCDBB98, Paint.Ashlar),
                        C(Swatch.Paint, 0xDCCFB0, Paint.Ashlar),
                        C(Swatch.Shingle, 0x4E5560, Paint.Slate),
                        C(Swatch.Adobe, 0x9E4C36, Paint.Bricks),
                        C(Swatch.Timber, 0x3E4A40, Paint.Girder),
                        C(Swatch.TimberDark, 0x2E302C, Paint.Girder),
                        C(Swatch.Stone, 0x7A766E, Paint.Ashlar),
                    });
                default: return null;
            }
        }

        static Texture2D Build(string skin, Cell[] cells)
        {
            var tex = PlaceholderTextures.Atlas();
            tex.name = "SwatchAtlas " + skin;
            int cols = PlaceholderTextures.AtlasColumns;
            int cell = tex.width / cols;
            var px = tex.GetPixels32(0);
            foreach (var c in cells)
            {
                int i = (int)c.Swatch;
                int ox = (i % cols) * cell, oy = (i / cols) * cell;
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        float t = y / (float)cell;
                        float shade = 0.8f + 0.28f * t + (Noise.Hash(x, y, i * 13 + 5) - 0.5f) * 0.07f;
                        var col = Shade(c, x, y, i) * shade;
                        col.a = 1f;
                        px[(oy + y) * tex.width + ox + x] = col;
                    }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // The colour of one texel of a repainted cell.
        static Color Shade(Cell c, int x, int y, int seed)
        {
            var b = c.Color;
            switch (c.Paint)
            {
                case Paint.Boards:
                    return b * ((y % 6 == 0) ? 0.78f : 1f);
                case Paint.Plates:
                {
                    // Riveted plates of slightly different tone, offset each row, a dark seam and rivet heads.
                    int row = y / 11, col = (x + row * 7) / 14;
                    float tone = 0.86f + Noise.Hash(col, row, seed) * 0.26f;
                    bool seam = y % 11 == 0 || (x + row * 7) % 14 == 0;
                    bool rivet = (y % 11 == 2 || y % 11 == 9) && ((x + row * 7) % 14 == 2 || (x + row * 7) % 14 == 12);
                    var rust = Color.Lerp(b, Hex(0x7A3E22), Noise.Hash(x / 3, y / 3, seed + 9) * 0.45f);
                    return rust * (seam ? 0.55f : rivet ? 1.3f : tone);
                }
                case Paint.Corrugated:
                    return Color.Lerp(b, Hex(0x7A4428), Noise.Hash(x / 4, y / 5, seed + 3) * 0.35f) * (0.82f + 0.3f * Mathf.Abs(Mathf.Sin(x * 0.9f)));
                case Paint.Hide:
                {
                    // Sewn patches of hide: soft blotches, a running stitch along the seams.
                    int row = y / 13, col = (x + row * 9) / 16;
                    float tone = 0.88f + Noise.Hash(col, row, seed) * 0.22f;
                    bool seam = y % 13 == 0 || (x + row * 9) % 16 == 0;
                    bool stitch = seam && ((x + y) & 2) == 0;
                    float blot = 0.94f + Noise.Hash(x / 5, y / 5, seed + 1) * 0.12f;
                    return seam ? (stitch ? Hex(0xE8D8B4) : b * 0.7f) : b * tone * blot;
                }
                case Paint.Cloth:
                {
                    // Bright woven bands: red, ochre, turquoise and bone with zigzags between.
                    int band = (y / 5) % 5;
                    var col = band == 0 ? b : band == 1 ? Hex(0xE0A43A) : band == 2 ? Hex(0x2E9A92) : band == 3 ? Hex(0xEADFC4) : b;
                    if (band == 4 && ((x + (y % 5)) % 6) < 3) col = Hex(0x2B2522);
                    return col;
                }
                case Paint.Rug:
                {
                    int d = Mathf.Abs((x % 12) - 6) + Mathf.Abs((y % 12) - 6);
                    return d < 2 ? Hex(0xEADFC4) : d < 4 ? Hex(0xE0A43A) : d == 5 ? Hex(0x2B2522) : b;
                }
                case Paint.Bricks:
                {
                    int row = y / 4;
                    bool mortar = y % 4 == 0 || (x + (row % 2) * 4) % 8 == 0;
                    return mortar ? Hex(0xC9B9A0) * 0.85f : b * (0.9f + Noise.Hash((x + (row % 2) * 4) / 8, row, seed) * 0.2f);
                }
                case Paint.Ashlar:
                {
                    int row = y / 8;
                    bool joint = y % 8 == 0 || (x + (row % 2) * 7) % 14 == 0;
                    return joint ? b * 0.72f : b * (0.92f + Noise.Hash((x + (row % 2) * 7) / 14, row, seed) * 0.14f);
                }
                case Paint.Slate:
                {
                    int row = y / 5;
                    bool edge = y % 5 == 0 || (x + (row % 2) * 3) % 6 == 0;
                    return b * (edge ? 0.65f : 0.95f + Noise.Hash((x + (row % 2) * 3) / 6, row, seed) * 0.15f);
                }
                case Paint.Girder:
                    return b * ((x % 16 == 3 && y % 4 == 1) ? 1.35f : 1f);
                case Paint.Poles:
                    return b * (0.85f + 0.25f * Mathf.Abs(Mathf.Sin(x * 0.35f + Noise.Hash(0, y / 6, seed) * 2f)));
                default:
                    return b * (0.9f + Noise.Hash(x / 4, y / 4, seed) * 0.2f);
            }
        }
    }
}
