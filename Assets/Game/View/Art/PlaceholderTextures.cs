using System.Threading.Tasks;
using AgeOfVillages.Sim;
using UnityEngine;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View
{
    /// <summary>Textures generated in code from the <see cref="Palette"/>: the model swatch atlas, the ground, and soft sprites.</summary>
    public static class PlaceholderTextures
    {
        public const int AtlasColumns = 8;
        public const int AtlasRows = (Swatches.Count + AtlasColumns - 1) / AtlasColumns;
        const int Cell = 32;
        // Each face samples only the inner part of a cell, so mip levels never bleed a neighbour's colour in.
        const int Inset = 5;

        /// <summary>One shaded cell per <see cref="Swatch"/>: a bottom-to-top gradient, grain, and the swatch's pattern.</summary>
        public static Texture2D Atlas()
        {
            int w = AtlasColumns * Cell, h = AtlasRows * Cell;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, 3, false)
            {
                name = "SwatchAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 2,
            };
            var px = new Color32[w * h];
            for (int s = 0; s < Swatches.Count; s++)
            {
                var swatch = (Swatch)s;
                var baseColor = Swatches.ColorOf(swatch);
                var pattern = Swatches.Pattern(swatch);
                bool accent = swatch == Swatch.TeamRed || swatch == Swatch.TeamBlue || swatch == Swatch.Electric
                              || swatch == Swatch.GoldFleck || swatch == Swatch.Neutral;
                int ox = (s % AtlasColumns) * Cell, oy = (s / AtlasColumns) * Cell;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        float t = (y - Inset) / (float)(Cell - 2 * Inset);
                        float shade = accent ? 0.9f + 0.14f * Mathf.Clamp01(t) : 0.78f + 0.3f * Mathf.Clamp01(t);
                        shade += (Noise.Hash(x, y, s * 31 + 7) - 0.5f) * (accent ? 0.03f : 0.07f);
                        shade *= PatternShade(pattern, x - Inset, y - Inset, s);
                        var c = baseColor * shade;
                        c.a = 1f;
                        px[(oy + y) * w + ox + x] = c;
                    }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>The UV rectangle a face on this swatch maps across.</summary>
        public static Rect AtlasRect(Swatch s)
        {
            int i = (int)s;
            float w = AtlasColumns * Cell, h = AtlasRows * Cell;
            float x = (i % AtlasColumns) * Cell + Inset, y = (i / AtlasColumns) * Cell + Inset;
            return new Rect(x / w, y / h, (Cell - 2 * Inset) / w, (Cell - 2 * Inset) / h);
        }

        static float PatternShade(SwatchPattern p, int x, int y, int seed)
        {
            switch (p)
            {
                case SwatchPattern.Boards:
                {
                    int row = Mathf.FloorToInt(y / 5.5f);
                    float f = 1f + (Noise.Hash(row, 3, seed) - 0.5f) * 0.16f;
                    f += (Noise.Hash(x / 5, y, seed + 11) - 0.5f) * 0.06f;
                    if (Mod(y, 6) == 0) f *= 0.7f;
                    return f;
                }
                case SwatchPattern.Shingles:
                {
                    int row = Mathf.FloorToInt(y / 5f);
                    float f = 1f + (Noise.Hash(row, (x + (row & 1) * 3) / 6, seed) - 0.5f) * 0.18f;
                    if (Mod(y, 5) == 0) f *= 0.68f;
                    if (Mod(x + (row & 1) * 3, 6) == 0) f *= 0.84f;
                    return f;
                }
                case SwatchPattern.Bricks:
                {
                    int row = Mathf.FloorToInt(y / 4f);
                    if (Mod(y, 4) == 0 || Mod(x + (row & 1) * 4, 8) == 0) return 1.22f;
                    return 1f + (Noise.Hash((x + (row & 1) * 4) / 8, row, seed) - 0.5f) * 0.2f;
                }
                case SwatchPattern.Blotchy:
                    return 0.92f + Noise.Value(x / 5f, y / 5f, seed) * 0.16f;
                case SwatchPattern.Stalks:
                    return 0.9f + Noise.Hash(x, 1, seed) * 0.2f * (Mod(x, 3) == 0 ? 0.6f : 1f);
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// The whole ground as one texture: the map's tiles plus a border of open desert on every side. Each terrain
        /// gets its own grain (dusty dirt, dry grass, furrowed soil, flecked gold veins, needle-strewn forest floor);
        /// edges between terrains are warped by noise so the grid never shows, and roads are worn in along the given
        /// segments (tile coordinates, pairs of points).
        /// </summary>
        public static Texture2D Ground(MapDef map, int border, int size, Vector2[] roads)
        {
            var px = new Color32[size * size];
            float span = map.Width + 2f * border;
            Parallel.For(0, size, row =>
            {
                for (int col = 0; col < size; col++)
                {
                    float fx = -border + (col + 0.5f) / size * span;
                    float fy = -border + (row + 0.5f) / size * span;
                    px[row * size + col] = GroundPixel(map, fx, fy, col, row, roads);
                }
            });
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "Ground",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            tex.Compress(false);
            return tex;
        }

        static Color32 GroundPixel(MapDef map, float fx, float fy, int px, int py, Vector2[] roads)
        {
            // Two samples with differently warped lookups, averaged: borders between terrains come out ragged and soft.
            float wx = (Noise.Value(fx * 1.1f, fy * 1.1f, 101) - 0.5f) * 0.9f;
            float wy = (Noise.Value(fx * 1.1f, fy * 1.1f, 202) - 0.5f) * 0.9f;
            float vx = (Noise.Value(fx * 2.7f, fy * 2.7f, 303) - 0.5f) * 0.45f;
            float vy = (Noise.Value(fx * 2.7f, fy * 2.7f, 404) - 0.5f) * 0.45f;
            var a = Sample(map, fx + wx, fy + wy, fx, fy, px, py);
            var b = Sample(map, fx + vx, fy + vy, fx, fy, px, py);
            var c = Color.Lerp(a, b, 0.5f);

            if (roads != null)
            {
                float d = float.MaxValue;
                var p = new Vector2(fx, fy);
                for (int i = 0; i + 1 < roads.Length; i += 2) d = Mathf.Min(d, SegmentDistance(p, roads[i], roads[i + 1]));
                float width = 0.55f + (Noise.Value(fx * 0.4f, fy * 0.4f, 505) - 0.5f) * 0.5f;
                float road = 1f - Mathf.SmoothStep(width - 0.35f, width + 0.15f, d);
                if (road > 0f)
                {
                    var t = TerrainAt(map, fx, fy);
                    if (t == Terrain.Grass || t == Terrain.Dirt || t == (Terrain)255)
                    {
                        float rut = Mathf.Abs(d - width * 0.45f) < 0.07f ? 0.88f : 1f;
                        var rc = Palette.Road * ((0.94f + Noise.Hash(px, py, 606) * 0.1f) * rut);
                        c = Color.Lerp(c, rc, road * 0.85f);
                    }
                }
            }

            // Broad sun-bleached and shaded patches, plus a barely-there per-tile tint: variation without a checkerboard.
            int tx = Mathf.FloorToInt(fx), ty = Mathf.FloorToInt(fy);
            c *= 0.93f + Noise.Value(fx * 0.3f, fy * 0.3f, 708) * 0.14f;
            c *= 0.99f + Noise.Hash(tx, ty, 707) * 0.02f;
            c.a = 1f;
            return c;
        }

        // Terrain at a tile coordinate; 255 stands for open desert outside the map.
        static Terrain TerrainAt(MapDef map, float x, float y)
        {
            int tx = Mathf.FloorToInt(x), ty = Mathf.FloorToInt(y);
            if (!map.InBounds(tx, ty)) return (Terrain)255;
            return map.At(tx, ty);
        }

        static Color Sample(MapDef map, float sx, float sy, float fx, float fy, int px, int py)
        {
            var t = TerrainAt(map, sx, sy);
            if (t != (Terrain)255) return TerrainColor(t, fx, fy, px, py);
            // Outside the map: grass thins into desert over a few tiles.
            float ox = Mathf.Max(0f, Mathf.Max(-sx, sx - map.Width));
            float oy = Mathf.Max(0f, Mathf.Max(-sy, sy - map.Height));
            float out01 = Mathf.SmoothStep(0f, 7f, Mathf.Sqrt(ox * ox + oy * oy) + (Noise.Value(fx * 0.5f, fy * 0.5f, 808) - 0.5f) * 4f);
            return Color.Lerp(TerrainColor(Terrain.Grass, fx, fy, px, py), DesertColor(fx, fy, px, py), out01);
        }

        static Color DesertColor(float fx, float fy, int px, int py)
        {
            float m = Noise.Value(fx * 0.3f, fy * 0.3f, 909);
            var c = Color.Lerp(Palette.Desert, Palette.DirtDust, m * 0.7f);
            float fine = Noise.Hash(px, py, 910);
            if (fine > 0.965f) c = Palette.RockDark;
            else if (fine < 0.03f) c *= 1.08f;
            return c * (0.94f + Noise.Value(fx * 3f, fy * 3f, 911) * 0.1f);
        }

        static Color TerrainColor(Terrain t, float fx, float fy, int px, int py)
        {
            float large = Noise.Value(fx * 0.35f, fy * 0.35f, 11);
            float mid = Noise.Value(fx * 2.2f, fy * 2.2f, 12);
            float fine = Noise.Hash(px, py, 13);
            switch (t)
            {
                case Terrain.Dirt:
                {
                    var c = Color.Lerp(Palette.DirtDark, Palette.DirtDust, 0.45f + large * 0.35f + mid * 0.2f);
                    if (fine > 0.972f) c = Palette.Rock * 1.05f;
                    else if (fine < 0.025f) c = Palette.DirtDark * 0.85f;
                    return c;
                }
                case Terrain.Fertile:
                {
                    // Furrows run north-south, three to a tile, with a soft ridge between them.
                    float f = Mathf.Abs(Mathf.Sin(fx * Mathf.PI * 3f + (mid - 0.5f) * 0.6f));
                    var c = Color.Lerp(Palette.FertileFurrow, Palette.FertileSoil, Mathf.SmoothStep(0.15f, 0.85f, f));
                    c *= 0.92f + mid * 0.14f;
                    if (fine > 0.985f) c = Palette.Crop * 0.8f;
                    return c;
                }
                case Terrain.GoldVein:
                {
                    var c = Color.Lerp(Palette.VeinRockDark, Palette.VeinRock, 0.35f + mid * 0.65f);
                    float vein = Mathf.Abs(Noise.Value(fx * 1.6f, fy * 1.6f, 14) - 0.5f);
                    if (vein < 0.045f) c = Color.Lerp(Palette.GoldFleck * 0.8f, c, vein / 0.045f);
                    if (fine > 0.955f) c = Palette.GoldFleck * (1.05f + Noise.Hash(px, py, 15) * 0.25f);
                    else if (fine < 0.05f) c *= 0.75f;
                    return c;
                }
                case Terrain.Forest:
                {
                    var c = Color.Lerp(Palette.ForestFloor * 0.85f, Palette.ForestFloor, large * 0.5f + mid * 0.5f);
                    if (fine > 0.93f) c = Palette.Bark;
                    else if (fine < 0.08f) c = Palette.GrassDark * 0.9f;
                    return c;
                }
                default:
                {
                    var c = Color.Lerp(Palette.GrassDark, Palette.GrassDry, 0.35f + large * 0.4f + mid * 0.25f);
                    float patch = Noise.Value(fx * 0.8f, fy * 0.8f, 16);
                    if (patch > 0.72f) c = Color.Lerp(c, Palette.DirtDust, (patch - 0.72f) * 2.4f);
                    if (fine > 0.94f) c *= 0.8f;
                    else if (fine < 0.05f) c = Color.Lerp(c, Palette.Tuft, 0.6f) * 1.06f;
                    return c;
                }
            }
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (a + ab * t - p).magnitude;
        }

        /// <summary>Tiling desert ground for the hills around the map; matches the ground texture's outer border.</summary>
        public static Texture2D Desert(int size)
        {
            var px = new Color32[size * size];
            const int period = 8;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x * period / (float)size, fy = y * period / (float)size;
                    float m = Noise.Value(fx, fy, 909, period);
                    var c = Color.Lerp(Palette.Desert, Palette.DirtDust, m * 0.7f);
                    c *= 0.94f + Noise.Value(fx * 4f, fy * 4f, 911, period * 4) * 0.1f;
                    float fine = Noise.Hash(x, y, 910);
                    if (fine > 0.97f) c = Palette.RockDark;
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "DesertTile",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>A white disc whose alpha falls off softly to the rim: smoke puffs, flashes, contact shadows.</summary>
        public static Texture2D SoftDisc(int size)
        {
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - r) / r, dy = (y + 0.5f - r) / r;
                    float a = 1f - Mathf.SmoothStep(0.25f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false)
            {
                name = "SoftDisc",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>
        /// Tiling dark stained planks for the HUD's wooden panels: horizontal boards with stretched grain, darker seams
        /// and the odd knot. Tiles in both directions.
        /// </summary>
        public static Texture2D WoodPanel(int width, int height)
        {
            var px = new Color32[width * height];
            const int boards = 4;
            int board = height / boards;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int row = y / board, inBoard = y % board;
                    float fx = x / (float)width, fy = y / (float)height;
                    // Grain runs along the board: low frequency across, high along y.
                    float grain = Noise.Value(fx * 6f + row * 3.1f, fy * 48f, 3301 + row, 0);
                    float streak = Noise.Value(fx * 2f, fy * 96f, 3311 + row, 0);
                    var c = Color.Lerp(Palette.TimberDark, Palette.Timber, 0.18f + grain * 0.32f + row * 0.04f);
                    c *= 0.82f + streak * 0.22f;
                    // A dark seam between boards and a faint highlight on each board's upper lip.
                    if (inBoard == 0) c *= 0.45f;
                    else if (inBoard == 1) c *= 0.7f;
                    else if (inBoard == board - 1) c *= 1.12f;
                    float knot = Noise.Value(fx * 5f, fy * 9f, 3321, 0);
                    if (knot > 0.86f) c *= 0.78f;
                    c *= 0.62f;
                    c.a = 1f;
                    px[y * width + x] = c;
                }
            return Make(px, width, height, "HudWood", TextureWrapMode.Repeat);
        }

        /// <summary>Weathered parchment for the HUD's cards: mottled, with a darker, foxed edge.</summary>
        public static Texture2D Paper(int size)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x / (float)size, fy = y / (float)size;
                    float m = Noise.Value(fx * 6f, fy * 6f, 3401, 0) * 0.6f + Noise.Value(fx * 24f, fy * 24f, 3402, 0) * 0.4f;
                    var c = Color.Lerp(Palette.Canvas, Palette.Plank, m * 0.45f);
                    float ex = Mathf.Min(fx, 1f - fx), ey = Mathf.Min(fy, 1f - fy);
                    float edge = 1f - Mathf.SmoothStep(0f, 0.12f, Mathf.Min(ex, ey));
                    c = Color.Lerp(c, Palette.Timber, edge * 0.45f);
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            return Make(px, size, size, "HudPaper", TextureWrapMode.Clamp);
        }

        static Texture2D Make(Color32[] px, int w, int h, string name, TextureWrapMode wrap)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
    }

    /// <summary>Deterministic hash and value noise, safe to call from worker threads. Visual use only.</summary>
    public static class Noise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Smooth value noise in 0..1. With a period, it tiles every period units.</summary>
        public static float Value(float x, float y, int seed, int period = 0)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x1 = x0 + 1, y1 = y0 + 1;
            if (period > 0) { x0 = Wrap(x0, period); x1 = Wrap(x1, period); y0 = Wrap(y0, period); y1 = Wrap(y1, period); }
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static int Wrap(int v, int p) { int r = v % p; return r < 0 ? r + p : r; }
    }
}
