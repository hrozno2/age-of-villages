using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What a building is made of, up close: boards that each have their own tone, dark gaps, splits and nail heads,
    /// silvered roof boards, shake and slate rows, brick, rough masonry, and plaster fallen off the stones. Painted into
    /// the swatch atlas, so it costs no triangle. Every cell stands for a piece <see cref="Wide"/> by <see cref="Tall"/>
    /// units, and <see cref="Fit"/> cuts from it what a face of that size needs: a plank is as wide on a shed as on a
    /// town hall, and runs along a post, not across it.
    /// </summary>
    public static class SurfacePaint
    {
        public const float Wide = 2f, Tall = 1.5f;

        /// <summary>Patterns drawn to scale; the rest (cloth, skin, metal, leaves) stretch over a face as they always did.</summary>
        public static bool ToScale(SwatchPattern p)
        {
            return p == SwatchPattern.Boards || p == SwatchPattern.RoofBoards || p == SwatchPattern.Shingles
                || p == SwatchPattern.Bricks || p == SwatchPattern.Masonry || p == SwatchPattern.Plaster
                || p == SwatchPattern.Sheet || p == SwatchPattern.Cloth || p == SwatchPattern.Thatch
                || p == SwatchPattern.WaveIron;
        }

        /// <summary>True for a long upright piece of board: its corners are to be given a quarter turn on, so the grain runs its length.</summary>
        public static bool RunsUp(Swatch s, float width, float height)
        {
            return height > width * 2.4f && width < 0.35f && Swatches.Pattern(s) == SwatchPattern.Boards;
        }

        /// <summary>The part of a swatch's cell a face of this size shows (v0 and v1 as the caller gave them, 0 to 1).</summary>
        public static Rect Fit(Rect cell, Swatch s, Vector3 at, float width, float height, ref float v0, ref float v1)
        {
            var p = Swatches.Pattern(s);
            if (!ToScale(p)) return cell;
            int key = Mathf.FloorToInt(at.x * 50f + 0.5f) * 7 + Mathf.FloorToInt(at.z * 50f + 0.5f) * 31, row = Mathf.FloorToInt(at.y * 50f + 0.5f);
            float du = Mathf.Min(1f, width / Wide), dv = Mathf.Min(1f, height / Tall);
            float u0 = Noise.Hash(key, row, 5) * (1f - du);
            bool small = width < 0.3f || height < 0.3f;
            if (small && (p == SwatchPattern.Sheet || p == SwatchPattern.Cloth || p == SwatchPattern.Thatch))
            {
                // A gun barrel, a shirt or a straw hat is a clean piece from between the seams, shaded as it always was.
                float u = (0.08f + 0.3f * (key & 3)) / Wide;
                return new Rect(cell.x + cell.width * u, cell.y, cell.width * 0.16f / Wide, cell.height);
            }
            if (small && s == Swatch.Paint)
            {
                // Paint on a small thing (a window frame, a stripe on a coat) is one clean strip of one board.
                const float lap = 0.15f / Tall;
                float strip = (3 + (key & 3)) * lap;
                v0 = strip + lap * (0.35f + 0.5f * v0);
                v1 = strip + lap * (0.35f + 0.5f * v1);
            }
            else if (v0 == 0f && v1 == 1f)
            {
                // A wall keeps its foot at the foot of the cell, where the grime is; a small piece comes from anywhere above.
                if (height < 0.45f) v0 = 0.2f + Noise.Hash(key, row, 6) * Mathf.Max(0f, 0.78f - dv);
                v1 = Mathf.Min(1f, v0 + dv);
            }
            else if (v0 >= 0.8f && v1 == 1f) v0 = 1f - Mathf.Clamp(dv, 0.05f, 0.75f); // a box's top
            return new Rect(cell.x + cell.width * u0, cell.y, cell.width * du, cell.height);
        }

        /// <summary>Earth lies flat and is drawn as seen from above, the same size everywhere; the path is the same earth turned round.</summary>
        public static Vector2 OnGround(Rect cell, Vector3 p, bool path)
        {
            float u = p.x / 4.4f + 0.5f, v = p.z / 4.4f + 0.5f;
            if (path) { u = 1f - u; v = 1f - v; }
            return new Vector2(Mathf.Lerp(cell.xMin, cell.xMax, u), Mathf.Lerp(cell.yMin, cell.yMax, v));
        }

        static float Line(float at, float width) { return Mathf.Clamp01(1f - Mathf.Abs(at) / width); }

        /// <summary>The share of red, green and blue a point of the pattern keeps; u across and v up, in units.</summary>
        public static Vector3 Shade(SwatchPattern p, float u, float v, int seed)
        {
            float foot = Mathf.Clamp01(v / 0.45f); // rain and dust splashed up a wall
            switch (p)
            {
                case SwatchPattern.Boards:
                {
                    const float high = 0.085f;
                    int row = Mathf.FloorToInt(v / high);
                    float y = v - row * high, shift = Noise.Hash(row, 1, seed) * 0.9f;
                    int n = Mathf.FloorToInt((u + shift) / 0.9f);
                    float x = u + shift - n * 0.9f;
                    var c = Board(row * 13 + n, u * 2.2f, v * 55f, seed, 0.09f, 0.04f);
                    // The lap of the board above throws a line of shade; its own lower edge catches the sun.
                    c *= 1f - 0.46f * Line(y, 0.018f) - 0.12f * Mathf.Clamp01((y - high * 0.6f) / (high * 0.4f));
                    c *= 1f - 0.45f * Line(x, 0.014f);
                    if (Line(x - 0.05f, 0.012f) > 0f && Line(y - high * 0.45f, 0.013f) > 0f) c *= 0.55f;
                    float grime = (1f - foot) * (0.6f + 0.4f * Noise.Value(u * 5f, v * 9f, seed + 2));
                    return new Vector3(c.x * (1f - 0.3f * grime), c.y * (1f - 0.35f * grime), c.z * (1f - 0.42f * grime));
                }
                case SwatchPattern.RoofBoards:
                {
                    // Boards laid down the slope in two courses, no two the same width, length or grey.
                    const float wide = 0.08f;
                    int col = Mathf.FloorToInt(u / wide);
                    float x = u - col * wide - (Noise.Hash(col, 9, seed) - 0.5f) * 0.016f;
                    float cut = 0.55f + Noise.Hash(col, 2, seed) * 0.5f;
                    int course = v > cut ? 1 : 0;
                    var c = Board(col * 7 + course, v * 2.2f, u * 60f, seed, 0.15f, 0.04f);
                    c *= 1f - 0.5f * Line(x, 0.015f);
                    c *= 1f - 0.5f * Line(v - cut + 0.012f, 0.026f);
                    if (Noise.Hash(col * 3 + course, 4, seed) > 0.95f) c *= 0.62f; // a board gone, the dark under it
                    return c * (0.8f + 0.2f * Mathf.Clamp01(v / 0.2f) + 0.06f * v);
                }
                case SwatchPattern.Shingles:
                {
                    const float high = 0.11f, wide = 0.1f;
                    int row = Mathf.FloorToInt(v / high);
                    float shift = (row & 1) * 0.06f + Noise.Hash(row, 3, seed) * 0.05f;
                    int n = Mathf.FloorToInt((u + shift) / wide);
                    float x = u + shift - n * wide, y = v - row * high - Noise.Hash(n, row, seed + 1) * 0.028f;
                    float tone = 0.86f + 0.24f * Noise.Hash(n, row, seed), warm = (Noise.Hash(n, row, seed + 5) - 0.5f) * 0.07f;
                    tone *= 0.93f + 0.14f * Noise.Value(u * 60f, v * 8f, seed);
                    tone *= 1f - 0.6f * Line(y, 0.022f) - 0.4f * Line(x, 0.012f);
                    if (y < 0f) tone *= 0.55f;
                    return new Vector3(tone * (1f + warm), tone, tone * (1f - warm));
                }
                case SwatchPattern.Bricks:
                {
                    const float high = 0.075f, wide = 0.17f;
                    int row = Mathf.FloorToInt(v / high);
                    float shift = (row & 1) * wide * 0.5f;
                    int n = Mathf.FloorToInt((u + shift) / wide);
                    float x = u + shift - n * wide, y = v - row * high;
                    float tone = 0.84f + 0.28f * Noise.Hash(n, row, seed), warm = (Noise.Hash(n, row, seed + 5) - 0.5f) * 0.16f;
                    tone *= 0.8f + 0.22f * foot;
                    float mortar = Mathf.Max(Line(x - 0.008f, 0.015f), Line(y - 0.008f, 0.015f));
                    if (mortar > 0.25f) return new Vector3(1.12f, 1.35f, 1.4f) * (0.72f + 0.2f * foot);
                    return new Vector3(tone * (1f + warm), tone, tone * (1f - warm));
                }
                case SwatchPattern.Masonry:
                    return Rubble(u, v, seed) * (0.74f + 0.28f * foot);
                case SwatchPattern.Plaster:
                {
                    // Plaster, sun-stained, with the stones showing where it has come away, most of all near the ground.
                    float patch = Noise.Value(u * 2.1f, v * 2.6f, seed) * 0.7f + Noise.Value(u * 9f, v * 11f, seed + 1) * 0.3f + (1f - foot) * 0.13f;
                    if (patch > 0.69f) return Rubble(u, v, seed) * 0.74f;
                    float tone = 0.9f + 0.16f * Noise.Value(u * 3.5f, v * 1.4f, seed + 2) + 0.05f * (Noise.Value(u * 24f, v * 24f, seed + 3) - 0.5f);
                    if (patch > 0.67f) tone *= 0.7f; // the broken edge's shadow
                    tone *= 0.8f + 0.2f * foot;
                    return new Vector3(tone, tone * (0.96f + 0.04f * foot), tone * (0.88f + 0.12f * foot));
                }
                case SwatchPattern.Sheet:
                {
                    // Tarred sheet iron: a standing seam every 0.3, laps across, rust bleeding down from them.
                    int col = Mathf.FloorToInt(u / 0.3f);
                    float x = u - col * 0.3f, cut = 0.45f + 0.5f * Noise.Hash(col, 2, seed);
                    float tone = (0.86f + 0.3f * v / Tall) * (0.9f + 0.2f * Noise.Hash(col, v > cut ? 3 : 4, seed)) * (1f - 0.4f * Line(x, 0.014f) + 0.25f * Line(x - 0.022f, 0.012f)) * (1f - 0.4f * Line(v - cut, 0.014f));
                    float rust = Mathf.Clamp01((Noise.Value(u * 9f, v * 2.2f, seed + 1) * 0.65f + Noise.Value(u * 26f, v * 9f, seed + 2) * 0.35f - 0.56f) * 3.2f);
                    return new Vector3(tone * (1f + 0.95f * rust), tone * (1f + 0.28f * rust), tone * (1f - 0.1f * rust));
                }
                case SwatchPattern.WaveIron:
                {
                    // Wave iron, patched: sheets of their own tone lapped over each other, rust run down from the laps and nails.
                    const float sheet = 0.36f;
                    int col = Mathf.FloorToInt(u / sheet);
                    float x = u - col * sheet, cut = 0.5f + 0.45f * Noise.Hash(col, 2, seed);
                    int course = v > cut ? 1 : 0;
                    float own = Noise.Hash(col, course, seed + 3), top = course == 1 ? Tall : cut;
                    float tone = (0.74f + 0.44f * Noise.Hash(col, course + 5, seed)) * (0.84f + 0.2f * Mathf.Sin(u * Mathf.PI * 2f / 0.072f));
                    tone *= (1f - 0.45f * Line(x, 0.014f)) * (1f - 0.55f * Line(v - cut + 0.012f, 0.03f));
                    float run = Noise.Value(u * 19f, v * 1.5f, seed + 1) * 0.6f + Noise.Value(u * 5f, v * 3f, seed + 2) * 0.4f;
                    float rust = Mathf.Clamp01((run - 0.5f + 0.3f * Mathf.Clamp01(1f - (top - v) / 0.5f)) * 2.6f);
                    if (own > 0.72f) rust = 0.55f + 0.45f * run; // a sheet rusted through and through
                    return new Vector3(tone * (1f + 0.1f * rust), tone * (1f - 0.36f * rust), tone * (1f - 0.58f * rust));
                }
                case SwatchPattern.Cloth:
                {
                    // Cloth sewn from widths, sun-bleached above, dust-stained below, with soft folds down it.
                    int col = Mathf.FloorToInt(u / 0.3f);
                    float x = u - col * 0.3f, stain = Noise.Value(u * 3.1f, v * 2.3f, seed + 1) * 0.65f + Noise.Value(u * 11f, v * 8f, seed + 2) * 0.35f;
                    float tone = (0.86f + 0.17f * Mathf.Clamp01(v / Tall)) * (0.94f + 0.12f * stain) * (0.97f + 0.06f * Mathf.Sin(u * 19f + Noise.Value(v * 2f, u, seed) * 4f));
                    tone *= 1f - 0.2f * Line(x, 0.013f);
                    float dust = Mathf.Clamp01((stain - 0.6f) * 2.4f);
                    return new Vector3(tone, tone * (1f - 0.05f * dust), tone * (1f - 0.16f * dust));
                }
                case SwatchPattern.Thatch:
                {
                    // Bundles of straw in courses, the ends of each hanging over the next.
                    int row = Mathf.FloorToInt(v / 0.3f + 0.1f * Noise.Value(u * 14f, 2f, seed));
                    float y = v / 0.3f + 0.1f * Noise.Value(u * 14f, 2f, seed) - row;
                    float straw = Noise.Value(u * 75f, v * 5f + row * 3f, seed + row) * 0.6f + Noise.Value(u * 24f, v * 3f, seed + 4) * 0.4f;
                    float tone = (0.7f + 0.5f * straw) * (1f - 0.42f * Line(y, 0.16f)) * (0.9f + 0.1f * v);
                    return new Vector3(tone, tone * (0.95f + 0.05f * straw), tone * (0.82f + 0.18f * straw));
                }
                default:
                    return Vector3.one;
            }
        }

        /// <summary>How far the paint on a painted wall has worn off, 0 to 1: along the boards, and most at the foot.</summary>
        public static float Bare(float u, float v, int seed)
        {
            int row = Mathf.FloorToInt(v / 0.085f);
            float worn = Noise.Value(u * 2.4f + row * 7f, row * 0.7f, seed + 11) * 0.55f + Noise.Value(u * 9f, v * 24f, seed + 12) * 0.45f;
            return Mathf.Clamp01((worn - 0.56f + 0.16f * (1f - Mathf.Clamp01(v / 0.4f))) * 5f) * 0.8f;
        }

        // One board: close to its neighbours in tone, now and then an odd one, with grain along it and here and there a split.
        static Vector3 Board(int id, float along, float across, int seed, float spread, float hue)
        {
            float tone = 1f + (Noise.Hash(id, 5, seed) - 0.5f) * spread * 1.5f, age = (Noise.Hash(id, 6, seed) - 0.5f) * hue;
            float grain = Noise.Value(along, across * 0.5f, seed + id) * 0.6f + Noise.Value(along * 3f, across, seed + id + 3) * 0.4f;
            if (Noise.Hash(id, 8, seed) > 0.93f) tone *= 0.84f;
            tone *= 0.88f + 0.22f * grain;
            if (grain < 0.2f) tone *= 0.82f;
            return new Vector3(tone * (1f + age), tone, tone * (1f - age));
        }

        // Rough stones in uneven courses, each its own tone, the joints dark.
        static Vector3 Rubble(float u, float v, int seed)
        {
            v += (Noise.Value(u * 4f, v * 2f, seed + 7) - 0.5f) * 0.05f;
            const float high = 0.155f;
            int row = Mathf.FloorToInt(v / high);
            float wide = 0.2f + 0.08f * Noise.Hash(row, 8, seed), shift = Noise.Hash(row, 7, seed) * 0.2f;
            int n = Mathf.FloorToInt((u + shift) / wide);
            float x = u + shift - n * wide, y = v - row * high;
            float tone = 0.87f + 0.2f * Noise.Hash(n, row, seed + 4), warm = (Noise.Hash(n, row, seed + 6) - 0.5f) * 0.08f;
            tone *= 0.9f + 0.2f * Noise.Value(u * 22f, v * 22f, seed + 5);
            float edge = Mathf.Min(Mathf.Min(x, wide - x), Mathf.Min(y, high - y));
            tone *= edge < 0.013f ? 0.56f : y > high * 0.72f ? 1.1f : 1f;
            return new Vector3(tone * (1f + warm), tone, tone * (1f - warm));
        }
    }
}
