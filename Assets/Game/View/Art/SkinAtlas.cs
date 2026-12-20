using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Buildings lane: one model material per faction skin. Each is the shared swatch atlas with the building-material
    /// cells repainted in that faction's materials: the Compact's old grey boards, the Saints' riveted hull plates and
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
            var table = SurfaceLayers.Table(s =>
            {
                foreach (var c in cells) if (c.Swatch == s) return LayerOf(c.Paint);
                return null;
            });
            mat.SetTexture("_SwatchTable", table);
            textures[skin + " table"] = table;
            materials[skin] = mat;
            textures[skin] = tex;
            return mat;
        }

        static SurfaceLayer LayerOf(Paint p)
        {
            switch (p)
            {
                case Paint.Boards: return SurfaceLayer.Planks;
                case Paint.Plates: case Paint.Girder: return SurfaceLayer.Iron;
                case Paint.Corrugated: return SurfaceLayer.Tin;
                case Paint.Hide: return SurfaceLayer.Leather;
                case Paint.Cloth: case Paint.Rug: return SurfaceLayer.Cloth;
                case Paint.Bricks: return SurfaceLayer.Brick;
                case Paint.Ashlar: return SurfaceLayer.Stone;
                case Paint.Slate: return SurfaceLayer.Shingles;
                case Paint.Poles: return SurfaceLayer.Bark;
                default: return SurfaceLayer.Plaster;
            }
        }

        static Color Hex(int rgb) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f); }

        static Cell C(Swatch s, int rgb, Paint p) { return new Cell { Swatch = s, Color = Hex(rgb), Paint = p }; }

        static Cell[] compact, saints, kin, dominion;

        static Cell[] CellsOf(string skin)
        {
            switch (skin)
            {
                case FactionLook.Compact:
                    // Grey old timber and limewashed plaster; the body colours and the rest as in the plain atlas.
                    return compact ?? (compact = new[]
                    {
                        C(Swatch.Weathered, 0xA79E90, Paint.Boards),
                        C(Swatch.Adobe, 0xE2DACB, Paint.Concrete),
                    });
                case FactionLook.Saints:
                    return saints ?? (saints = new[]
                    {
                        C(Swatch.Weathered, 0x8C5A3A, Paint.Plates),
                        C(Swatch.Plank, 0x9C9486, Paint.Corrugated),
                        C(Swatch.Paint, 0xB9B5A9, Paint.Plates),
                        C(Swatch.Shingle, 0x7A4A30, Paint.Corrugated),
                        C(Swatch.Cedar, 0x8A7F74, Paint.Corrugated),
                        C(Swatch.Adobe, 0x9A6A48, Paint.Plates),
                        C(Swatch.Timber, 0x5D5852, Paint.Girder),
                        C(Swatch.TimberDark, 0x45403B, Paint.Girder),
                        C(Swatch.Stone, 0x8E8A82, Paint.Concrete),
                        C(Swatch.Brick, 0x7E4B33, Paint.Plates),
                        C(Swatch.BarnRed, 0x8A4E36, Paint.Plates),
                        C(Swatch.Ochre, 0xA07A48, Paint.Plates),
                        C(Swatch.Whitewash, 0xA9A59A, Paint.Plates),
                        C(Swatch.Sage, 0x76806E, Paint.Plates),
                        C(Swatch.Tin, 0x8A7F74, Paint.Corrugated),
                    });
                case FactionLook.Kin:
                    return kin ?? (kin = new[]
                    {
                        C(Swatch.Weathered, 0xB08A5E, Paint.Hide),
                        C(Swatch.Plank, 0xCDB08A, Paint.Hide),
                        C(Swatch.Paint, 0xC9472E, Paint.Cloth),
                        C(Swatch.Shingle, 0x7A5638, Paint.Hide),
                        C(Swatch.Cedar, 0xA08058, Paint.Hide),
                        C(Swatch.Adobe, 0xB98A55, Paint.Hide),
                        C(Swatch.Timber, 0x6E5034, Paint.Poles),
                        C(Swatch.TimberDark, 0x4E3824, Paint.Poles),
                        C(Swatch.Brick, 0xB23A2A, Paint.Rug),
                        C(Swatch.Stone, 0xB49A78, Paint.Concrete),
                        C(Swatch.BarnRed, 0xA0603E, Paint.Hide),
                        C(Swatch.Ochre, 0xC09A5C, Paint.Hide),
                        C(Swatch.Whitewash, 0xCDB894, Paint.Hide),
                        C(Swatch.Sage, 0x9A9468, Paint.Hide),
                        C(Swatch.Tin, 0xA08058, Paint.Hide),
                    });
                case FactionLook.Dominion:
                    return dominion ?? (dominion = new[]
                    {
                        C(Swatch.Weathered, 0x9A4A34, Paint.Bricks),
                        C(Swatch.Plank, 0xCDBB98, Paint.Ashlar),
                        C(Swatch.Paint, 0xDCCFB0, Paint.Ashlar),
                        C(Swatch.Shingle, 0x4E5560, Paint.Slate),
                        C(Swatch.Cedar, 0x6A6F76, Paint.Slate),
                        C(Swatch.Adobe, 0x9E4C36, Paint.Bricks),
                        C(Swatch.Timber, 0x3E4A40, Paint.Girder),
                        C(Swatch.TimberDark, 0x2E302C, Paint.Girder),
                        C(Swatch.Stone, 0x7A766E, Paint.Ashlar),
                        C(Swatch.BarnRed, 0x8C4230, Paint.Bricks),
                        C(Swatch.Ochre, 0xC7AE7E, Paint.Ashlar),
                        C(Swatch.Whitewash, 0xD4C8AC, Paint.Ashlar),
                        C(Swatch.Sage, 0x9AA08A, Paint.Ashlar),
                        C(Swatch.Tin, 0x6A6F76, Paint.Slate),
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
            int wide = tex.width;
            System.Threading.Tasks.Parallel.ForEach(cells, c =>
            {
                int i = (int)c.Swatch;
                int ox = (i % cols) * cell, oy = (i / cols) * cell;
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        // The patterns are laid out on a cell of 32 by 32; drawn finer, their lines stay thin.
                        float fx = (x + 0.5f) * 32f / cell, fy = (y + 0.5f) * 32f / cell;
                        float grain = Noise.Value(fx * 0.7f, fy * 5f, i * 13 + 5) * 0.6f + Noise.Hash(x, y, i * 13 + 5) * 0.4f;
                        float foot = Mathf.Clamp01((fy - 5f) / 7f);
                        var col = Shade(c, fx, fy, i) * ((0.84f + 0.2f * fy / 32f) * (0.9f + 0.2f * grain) * (0.84f + 0.16f * foot));
                        col.a = 1f;
                        px[(oy + y) * wide + ox + x] = col;
                    }
            });
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static int Floor(float v) { return Mathf.FloorToInt(v); }

        // The colour of one point of a repainted cell; f is the same point to a fraction, for lines thinner than a step.
        static Color Shade(Cell c, float fx, float fy, int seed)
        {
            var b = c.Color;
            int x = Floor(fx), y = Floor(fy);
            switch (c.Paint)
            {
                case Paint.Boards:
                {
                    // Limewash over clapboard, worn through to the grey wood here and there.
                    var m = SurfacePaint.Shade(SwatchPattern.Boards, (fx - 4f) / 24f * SurfacePaint.Wide, (fy - 4f) / 24f * SurfacePaint.Tall, seed);
                    float worn = Noise.Value(fx * 0.35f, fy * 1.1f, seed + 2) * 0.7f + Noise.Value(fx * 2f, fy * 6f, seed + 3) * 0.3f;
                    var wood = worn > 0.66f ? Color.Lerp(b, Palette.Weathered, 0.75f) : b;
                    return new Color(Mathf.Clamp01(wood.r * m.x), Mathf.Clamp01(wood.g * m.y), Mathf.Clamp01(wood.b * m.z));
                }
                case Paint.Plates:
                {
                    // Riveted plates of slightly different tone, offset each row, a dark seam, rivet heads, rust running down.
                    int row = y / 11;
                    float sx = fx + row * 7f, px = sx - 14f * Floor(sx / 14f), py = fy - 11f * row;
                    float tone = 0.86f + Noise.Hash(Floor(sx / 14f), row, seed) * 0.26f;
                    bool seam = py < 0.5f || px < 0.5f;
                    float ry = Mathf.Min(Mathf.Abs(py - 2f), Mathf.Abs(py - 9.2f)), rx = Mathf.Abs(px - 2.2f - 2.5f * Mathf.Clamp(Floor(px / 2.5f), 0, 4));
                    bool rivet = rx * rx + ry * ry < 0.2f;
                    float run = Noise.Value(fx * 1.3f, fy * 0.22f, seed + 9) * 0.6f + Noise.Value(fx * 0.4f, fy * 0.4f, seed + 8) * 0.4f;
                    var rust = Color.Lerp(b, Hex(0x7A3E22), Mathf.Clamp01(run * 1.6f - 0.5f) * 0.7f);
                    return rust * (seam ? 0.5f : rivet ? 1.3f : py < 1f ? tone * 1.12f : tone);
                }
                case Paint.Corrugated:
                {
                    // Sheets of wave iron, lapped, the rust in the troughs and along the laps.
                    float wave = Mathf.Abs(Mathf.Sin(fx * 1.3f));
                    float lap = fy - 12f * Floor(fy / 12f);
                    float eaten = Noise.Value(fx * 0.3f, fy * 0.3f, seed + 3) * 0.7f + (lap < 2f ? 0.2f : 0f) + (1f - wave) * 0.15f;
                    return Color.Lerp(b, Hex(0x7A4428), Mathf.Clamp01(eaten * 1.5f - 0.45f)) * ((0.72f + 0.4f * wave) * (lap < 0.5f ? 0.6f : 1f));
                }
                case Paint.Hide:
                {
                    // Sewn patches of hide: soft blotches, a running stitch along the seams.
                    int row = y / 13;
                    float sx = fx + row * 9f, px = sx - 16f * Floor(sx / 16f), py = fy - 13f * row;
                    float tone = 0.84f + Noise.Hash(Floor(sx / 16f), row, seed) * 0.28f;
                    bool seam = py < 0.35f || px < 0.35f;
                    bool stitch = (py < 0.9f && Floor(fx * 1.2f) % 2 == 0 && Mathf.Abs(py - 0.6f) < 0.3f) || (px < 0.9f && Floor(fy * 1.2f) % 2 == 0 && Mathf.Abs(px - 0.6f) < 0.3f);
                    float blot = 0.86f + Noise.Value(fx * 0.4f, fy * 0.4f, seed + 1) * 0.28f;
                    return seam ? b * 0.55f : stitch ? Hex(0xE8D8B4) : b * (tone * blot);
                }
                case Paint.Cloth:
                {
                    // Bright woven bands: red, ochre, turquoise and bone with zigzags between, over a visible weave.
                    int band = (y / 5) % 5;
                    var col = band == 0 ? b : band == 1 ? Hex(0xC8923E) : band == 2 ? Hex(0x3A8A82) : band == 3 ? Hex(0xDDD0B2) : b;
                    if (band == 4 && Mathf.Abs(fx - 6f * Floor(fx / 6f) - 3f) < fy - 5f * Floor(fy / 5f)) col = Hex(0x2B2522);
                    return col * (0.88f + 0.12f * Mathf.Abs(Mathf.Sin(fy * 6f)));
                }
                case Paint.Rug:
                {
                    float d = Mathf.Abs(fx - 12f * Floor(fx / 12f) - 6f) + Mathf.Abs(fy - 12f * Floor(fy / 12f) - 6f);
                    return (d < 2f ? Hex(0xDDD0B2) : d < 4f ? Hex(0xC8923E) : d > 4.6f && d < 5.4f ? Hex(0x2B2522) : b) * (0.88f + 0.12f * Mathf.Abs(Mathf.Sin(fy * 6f)));
                }
                case Paint.Bricks:
                {
                    var m = SurfacePaint.Shade(SwatchPattern.Bricks, (fx - 4f) / 24f * SurfacePaint.Wide, (fy - 4f) / 24f * SurfacePaint.Tall, seed);
                    return new Color(Mathf.Clamp01(b.r * m.x), Mathf.Clamp01(b.g * m.y), Mathf.Clamp01(b.b * m.z));
                }
                case Paint.Ashlar:
                {
                    // Cut blocks: a fine joint, a worn bright edge under it, pits in the face.
                    int row = y / 6;
                    float sx = fx + (row % 2) * 5f, px = sx - 10f * Floor(sx / 10f), py = fy - 6f * row;
                    float tone = 0.88f + Noise.Hash(Floor(sx / 10f), row, seed) * 0.2f;
                    if (py < 0.4f || px < 0.4f) return b * 0.6f;
                    if (py > 5.4f) tone *= 1.1f;
                    return b * (Noise.Value(fx * 3f, fy * 3f, seed + 4) < 0.16f ? tone * 0.82f : tone);
                }
                case Paint.Slate:
                {
                    int row = y / 3;
                    float sx = fx + (row % 2) * 1.5f, px = sx - 3f * Floor(sx / 3f), py = fy - 3f * row - 0.5f * Noise.Hash(Floor(sx / 3f), row, seed + 2);
                    return b * ((py < 0.35f ? 0.5f : px < 0.25f ? 0.65f : 1f) * (0.78f + Noise.Hash(Floor(sx / 3f), row, seed) * 0.4f));
                }
                case Paint.Girder:
                {
                    float gx = fx - 16f * Floor(fx / 16f) - 4f, gy = fy - 4f * Floor(fy / 4f) - 2f;
                    return b * (gx * gx + gy * gy < 0.5f ? 1.4f : 0.86f + 0.26f * Noise.Value(fx * 0.6f, fy * 0.9f, seed));
                }
                case Paint.Poles:
                    return b * (0.68f + 0.42f * Mathf.Abs(Mathf.Sin(fx * 0.8f + Noise.Hash(0, y / 6, seed) * 2f)));
                default:
                    return b * (0.82f + Noise.Value(fx * 0.5f, fy * 0.5f, seed) * 0.28f + (Noise.Hash(Floor(fx * 4f), Floor(fy * 4f), seed) - 0.5f) * 0.08f);
            }
        }
    }
}
