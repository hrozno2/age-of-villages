using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The cells of the leaf sheet: what one card of a tree or plant shows.</summary>
    public enum Leaf : byte
    {
        Broad, BroadThin, Fine, Bough, Needles, Pads, Grass, Fern,
        Moss, Bark, Petals, TallGrass, Litter, Ivy, Twigs, Blade,
        Oak, Sage, SnowPad, Whip, PineTwig, LeafTwig, OakTwig, FineTwig,
        Berries,
    }

    /// <summary>
    /// Art round, plants: the leaf sheet (drawn in code: sprays of leaves, needle boughs, grass, ferns, moss, bark, all in
    /// grey, so each card takes its colour from its corners) and the one material trees and plants are drawn with. That
    /// material (Flora.shader) also draws the plain swatch faces in the same mesh, so a map's trees stay a few merged
    /// meshes with one material each.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class Flora
    {
        public const int Columns = 8, Rows = 4, Cell = 128;
        const int Over = 2; // drawn at twice the size and halved, for soft edges

        static Texture2D sheet;
        static Material material, grand;

        /// <summary>0 low (under 120 triangles a tree), 1 medium, 2 high. Read when a map is built.</summary>
        public static int Detail
        {
            get
            {
                if (forced >= 0) return forced;
                return (int)GraphicsQuality.Applied;
            }
        }
        static int forced = -1;

        /// <summary>Pins the detail (tests and pictures); -1 lets the graphics setting decide again.</summary>
        public static void ForceDetail(int level) { forced = level; }

        /// <summary>The part of the sheet a card shows, a hair inside its cell.</summary>
        public static Rect CellRect(Leaf l)
        {
            int i = (int)l;
            const float w = Columns * Cell, h = Rows * Cell, inset = 1.5f;
            return new Rect((i % Columns * Cell + inset) / w, (i / Columns * Cell + inset) / h, (Cell - 2f * inset) / w, (Cell - 2f * inset) / h);
        }

        /// <summary>The material for a mesh: the plants' own when it has leaf cards in it, else the one given.</summary>
        public static Material For(Mesh mesh, Material plain)
        {
            if (mesh == null || !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color)) return plain;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("Flora");
                if (shader == null || !shader.isSupported) return plain;
                material = new Material(shader) { name = "Plants (runtime)" };
            }
            if (sheet == null) sheet = Draw();
            material.SetTexture("_LeafMap", sheet);
            material.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            // The swatch atlas goes with its scene, this material stays: it takes the scene's own each time.
            material.SetTexture("_BaseMap", plain.GetTexture("_BaseMap"));
            return material;
        }

        /// <summary>
        /// The material the detailed trees are drawn with, many at a time (<see cref="Forest"/>): the same shader, with a
        /// slightly different green for each tree and bark that stands out. Null when it cannot be had. It starts from an
        /// asset because only an asset keeps the shader's instanced variants in a built game.
        /// </summary>
        public static Material Grand(Material plain)
        {
            if (grand == null)
            {
                var asset = Resources.Load<Material>("FloraGrand");
                if (asset == null || asset.shader == null || !asset.shader.isSupported) return null;
                grand = new Material(asset) { name = "Detailed trees (runtime)", enableInstancing = true };
            }
            if (sheet == null) sheet = Draw();
            grand.SetTexture("_LeafMap", sheet);
            grand.SetTexture("_NoiseMap", DesertTextures.NoiseMap);
            grand.SetTexture("_BaseMap", plain.GetTexture("_BaseMap"));
            grand.SetFloat("_Vary", 1f);
            grand.SetFloat("_Bump", Detail >= 2 ? 0.014f : 0f);
            return grand;
        }

        // ---------------------------------------------------------------- The sheet

        sealed class Page
        {
            public const int Size = Cell * Over;
            public readonly float[] L = new float[Size * Size], A = new float[Size * Size];
            int n;
            public readonly int Seed;
            public Page(int seed) { Seed = seed; }
            public float R() { return Noise.Hash(n++, 17, Seed); }
            public float R(float a, float b) { return a + (b - a) * R(); }

            /// <summary>One leaf from its stalk at p along angle a: len long, wide across, widest at belly (0 to 1).</summary>
            public void Blade(Vector2 p, float a, float len, float wide, float belly, float tone, float rib = 0.2f, float curl = 0f)
            {
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float reach = len + wide;
                int x0 = Px(p.x - reach), x1 = Px(p.x + reach), y0 = Px(p.y - reach), y1 = Px(p.y + reach);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float qx = (x + 0.5f) / Size - p.x, qy = (y + 0.5f) / Size - p.y;
                        float t = (qx * d.x + qy * d.y) / len;
                        if (t < 0f || t > 1f) continue;
                        float s = -qx * d.y + qy * d.x - curl * t * t * len;
                        float w = t < belly ? Mathf.Sqrt(t / belly) : Mathf.Sqrt(Mathf.Max(0f, 1f - (t - belly) / (1f - belly)));
                        if (t >= belly) w = Mathf.Pow(w, 1.35f);
                        w *= wide * 0.5f;
                        float off = Mathf.Abs(s);
                        if (off > w) continue;
                        float side = s > 0f ? 1.06f : 0.9f; // the two halves of a leaf catch the light differently
                        float vein = 1f - rib * Mathf.Clamp01(1f - off / (wide * 0.12f));
                        Put(x, y, tone * side * vein * (0.88f + 0.2f * t));
                    }
            }

            public void Line(Vector2 a, Vector2 b, float w0, float w1, float tone)
            {
                var d = b - a; float len = d.magnitude;
                if (len < 1e-5f) return;
                d /= len;
                float r = Mathf.Max(w0, w1);
                int x0 = Px(Mathf.Min(a.x, b.x) - r), x1 = Px(Mathf.Max(a.x, b.x) + r), y0 = Px(Mathf.Min(a.y, b.y) - r), y1 = Px(Mathf.Max(a.y, b.y) + r);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float qx = (x + 0.5f) / Size - a.x, qy = (y + 0.5f) / Size - a.y;
                        float t = Mathf.Clamp01((qx * d.x + qy * d.y) / len);
                        float ex = qx - d.x * t * len, ey = qy - d.y * t * len;
                        float w = Mathf.Lerp(w0, w1, t) * 0.5f;
                        if (ex * ex + ey * ey <= w * w) Put(x, y, tone);
                    }
            }

            static int Px(float v) { return Mathf.Clamp((int)(v * Size), 1, Size - 2); }
            void Put(int x, int y, float l) { L[y * Size + x] = l; A[y * Size + x] = 1f; }
        }

        // A spray: leaves set round a blob of uneven outline, the outer ones pointing out, darker underneath, lighter on top.
        static void Spray(Page p, int count, float len, float wide, float belly, float fill, float rib)
        {
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count;
                float a = p.R() * Mathf.PI * 2f, edge = 0.36f + 0.1f * Mathf.Sin(a * 3f + p.Seed) + 0.06f * Mathf.Sin(a * 7f + p.Seed * 2f);
                // The last ones drawn lie on top: nearer the middle, in the light.
                float r = edge * Mathf.Sqrt(p.R()) * Mathf.Lerp(1f, fill, u);
                var at = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
                float l = len * p.R(0.75f, 1.2f);
                p.Blade(at, a + p.R(-0.9f, 0.9f), l, l * wide, belly, Mathf.Lerp(0.5f, 1f, u) * p.R(0.86f, 1.1f), rib);
            }
        }

        static void DrawCell(Leaf leaf, Page p)
        {
            switch (leaf)
            {
                case Leaf.Broad: Spray(p, 78, 0.16f, 0.62f, 0.42f, 0.8f, 0.2f); break;
                case Leaf.BroadThin:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = -0.4f + i * 0.75f + p.R(-0.2f, 0.2f);
                        p.Line(new Vector2(0.5f, 0.3f), new Vector2(0.5f + Mathf.Cos(a) * 0.36f, 0.4f + Mathf.Sin(a) * 0.4f), 0.016f, 0.008f, 0.42f);
                    }
                    Spray(p, 44, 0.16f, 0.6f, 0.42f, 1f, 0.2f);
                    break;
                case Leaf.Fine: Spray(p, 210, 0.085f, 0.55f, 0.5f, 0.85f, 0f); break;
                case Leaf.Oak: Spray(p, 120, 0.125f, 0.75f, 0.55f, 0.85f, 0.12f); break;
                case Leaf.Sage:
                    for (int i = 0; i < 15; i++)
                    {
                        float a = Mathf.PI * (0.12f + 0.76f * p.R());
                        var tip = new Vector2(0.5f + Mathf.Cos(a) * 0.4f, 0.05f + Mathf.Sin(a) * p.R(0.45f, 0.85f));
                        p.Line(new Vector2(0.5f, 0.02f), tip, 0.02f, 0.01f, 0.45f);
                        for (int j = 0; j < 11; j++)
                        {
                            float t = 0.3f + 0.7f * j / 10f;
                            p.Blade(Vector2.Lerp(new Vector2(0.5f, 0.02f), tip, t), a + (j % 2 == 0 ? 0.7f : -0.7f) + p.R(-0.3f, 0.3f), p.R(0.07f, 0.11f), 0.04f, 0.5f, p.R(0.62f, 1.05f), 0f);
                        }
                    }
                    break;
                case Leaf.Bough:
                    // A spruce bough from its root at the foot of the cell to its tip: side twigs thick with needles.
                    for (int i = 0; i < 17; i++)
                    {
                        float t = i / 16f, reach = 0.42f * Mathf.Sin(Mathf.PI * Mathf.Pow(0.14f + 0.8f * t, 0.75f)) * p.R(0.78f, 1.12f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            var root = new Vector2(0.5f, 0.02f + t * 0.84f);
                            float a = Mathf.PI * 0.5f - s * p.R(0.85f, 1.15f);
                            var tip = root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * reach;
                            tip.x = Mathf.Clamp(tip.x, 0.05f, 0.95f);
                            float tone = p.R(0.6f, 0.95f);
                            p.Line(root, tip, 0.014f, 0.008f, 0.4f);
                            int n = 6 + (int)(reach * 42f);
                            for (int j = 0; j < n; j++)
                            {
                                float u = (j + 0.5f) / n;
                                var q = Vector2.Lerp(root, tip, u);
                                for (int v = -1; v <= 1; v += 2)
                                    p.Blade(q, a + v * p.R(0.45f, 0.9f), p.R(0.06f, 0.085f), 0.017f, 0.5f, tone * p.R(0.8f, 1.15f) * (0.8f + 0.35f * u), 0f);
                            }
                        }
                    }
                    p.Line(new Vector2(0.5f, 0.01f), new Vector2(0.5f, 0.9f), 0.026f, 0.01f, 0.42f);
                    for (int j = 0; j < 9; j++) p.Blade(new Vector2(0.5f, 0.86f), Mathf.PI * 0.5f + p.R(-0.7f, 0.7f), p.R(0.07f, 0.11f), 0.018f, 0.5f, 1.05f, 0f);
                    break;
                case Leaf.Needles:
                case Leaf.Pads:
                {
                    // Bursts of needles, as a pine carries them at its twig ends.
                    int bursts = leaf == Leaf.Needles ? 9 : 26;
                    float len = leaf == Leaf.Needles ? 0.17f : 0.1f;
                    for (int i = 0; i < bursts; i++)
                    {
                        float u = i / (float)bursts, a = i * 2.4f + p.R(), r = (1f - u * 0.75f) * 0.33f * p.R(0.75f, 1.1f);
                        var c = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r * 0.9f);
                        p.Line(new Vector2(0.5f, 0.45f), c, 0.018f, 0.01f, 0.4f);
                        float tone = Mathf.Lerp(0.55f, 1f, u) * p.R(0.9f, 1.08f);
                        int n = leaf == Leaf.Needles ? 34 : 20;
                        for (int j = 0; j < n; j++) p.Blade(c, j * Mathf.PI * 2f / n + p.R(-0.15f, 0.15f), len * p.R(0.7f, 1.1f), 0.019f, 0.45f, tone * p.R(0.72f, 1.14f), 0f);
                    }
                    break;
                }
                case Leaf.Grass:
                    for (int i = 0; i < 46; i++)
                    {
                        float x = p.R(-1f, 1f), u = i / 46f;
                        p.Blade(new Vector2(0.5f + x * 0.2f, 0.01f), Mathf.PI * 0.5f - x * 0.75f + p.R(-0.2f, 0.2f), p.R(0.45f, 0.92f) * (1f - 0.35f * Mathf.Abs(x)), 0.034f, 0.25f, Mathf.Lerp(0.55f, 1.05f, u) * p.R(0.85f, 1.1f), 0f, -x * 0.22f);
                    }
                    break;
                case Leaf.TallGrass:
                    for (int i = 0; i < 26; i++)
                    {
                        float x = p.R(-1f, 1f), u = i / 26f, a = Mathf.PI * 0.5f - x * 0.34f + p.R(-0.08f, 0.08f), len = p.R(0.6f, 0.9f);
                        var root = new Vector2(0.5f + x * 0.22f, 0.01f);
                        p.Blade(root, a, len, 0.022f, 0.2f, Mathf.Lerp(0.55f, 0.95f, u), 0f, -x * 0.1f);
                        if (i % 2 == 0)
                        {
                            var tip = root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len * 0.95f;
                            for (int j = 0; j < 8; j++) p.Blade(tip - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * j * 0.02f, a + (j % 2 == 0 ? 0.5f : -0.5f), 0.05f, 0.02f, 0.5f, p.R(0.95f, 1.15f), 0f);
                        }
                    }
                    break;
                case Leaf.Fern:
                    p.Line(new Vector2(0.5f, 0.01f), new Vector2(0.5f, 0.96f), 0.02f, 0.006f, 0.55f);
                    for (int i = 0; i < 22; i++)
                    {
                        float t = i / 21f, len = 0.43f * Mathf.Sin(Mathf.PI * Mathf.Pow(0.16f + 0.8f * t, 0.7f));
                        for (int s = -1; s <= 1; s += 2)
                            p.Blade(new Vector2(0.5f, 0.05f + t * 0.87f), Mathf.PI * 0.5f - s * 1.12f, len * p.R(0.9f, 1.08f), 0.055f, 0.3f, p.R(0.72f, 1.05f), 0.2f, s * -0.14f);
                    }
                    break;
                case Leaf.Moss:
                    for (int i = 0; i < 30; i++)
                    {
                        float x = 0.1f + 0.8f * i / 29f, len = p.R(0.35f, 0.95f) * (1f - 0.5f * Mathf.Abs(x - 0.5f));
                        p.Blade(new Vector2(x, 0.99f), -Mathf.PI * 0.5f + p.R(-0.08f, 0.08f), len, 0.06f, 0.2f, p.R(0.6f, 1.05f), 0f, p.R(-0.08f, 0.08f));
                    }
                    break;
                case Leaf.Bark:
                    for (int y = 0; y < Page.Size; y++)
                        for (int x = 0; x < Page.Size; x++)
                        {
                            float u = x / (float)Page.Size, v = y / (float)Page.Size;
                            float ridge = Noise.Value(u * 14f + Noise.Value(u * 4f, v * 5f, 31, 4) * 1.2f, v * 3.2f, 32, 14);
                            float crack = Mathf.Clamp01((ridge - 0.28f) * 4f);
                            p.L[y * Page.Size + x] = (0.46f + 0.46f * crack) * (0.84f + 0.32f * Noise.Value(u * 28f, v * 12f, 33, 28));
                            p.A[y * Page.Size + x] = 1f;
                        }
                    break;
                case Leaf.Petals:
                    for (int i = 0; i < 15; i++)
                    {
                        var c = new Vector2(p.R(0.12f, 0.88f), p.R(0.15f, 0.88f));
                        float r = p.R(0.055f, 0.085f), a = p.R() * 6f;
                        for (int j = 0; j < 5; j++) p.Blade(c, a + j * Mathf.PI * 0.4f, r, r * 0.85f, 0.6f, p.R(0.9f, 1.1f), 0.1f);
                        p.Line(c, c + new Vector2(0.001f, 0f), r * 0.5f, r * 0.5f, 0.62f);
                    }
                    break;
                case Leaf.Berries:
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 2.4f, r = 0.36f * Mathf.Sqrt((i + 0.5f) / 10f), wide = p.R(0.19f, 0.24f);
                        var c = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r);
                        // Rings on one another, each lighter and nearer the shoulder the sun is on.
                        for (int j = 0; j < 5; j++) p.Line(c + new Vector2(-0.012f, 0.014f) * j, c + new Vector2(-0.012f, 0.0141f) * j + Vector2.right * 0.0001f, wide * (1f - 0.2f * j), wide * (1f - 0.2f * j), 0.42f + 0.17f * j + (j == 4 ? 0.35f : 0f));
                    }
                    break;
                case Leaf.Litter:
                    for (int i = 0; i < 230; i++)
                    {
                        float a = p.R() * Mathf.PI * 2f, r = 0.45f * Mathf.Pow(p.R(), 0.62f) * (0.8f + 0.2f * Mathf.Sin(a * 3f));
                        float l = p.R(0.04f, 0.075f);
                        p.Blade(new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r), p.R() * Mathf.PI * 2f, l, l * 0.6f, 0.45f, p.R(0.55f, 1.15f), 0.1f);
                    }
                    break;
                case Leaf.Ivy:
                    // A creeper hanging from the top of the cell, thick above and ragged below.
                    for (int i = 0; i < 12; i++)
                    {
                        float x = p.R(0.12f, 0.88f), y = 0.98f, stop = p.R(0.04f, 0.5f);
                        while (y > stop)
                        {
                            float nx = Mathf.Clamp(x + p.R(-0.05f, 0.05f), 0.08f, 0.92f), ny = y - 0.06f;
                            p.Line(new Vector2(x, y), new Vector2(nx, ny), 0.01f, 0.01f, 0.4f);
                            for (int j = 0; j < 3; j++)
                            {
                                float l = p.R(0.07f, 0.115f);
                                p.Blade(new Vector2(nx + p.R(-0.05f, 0.05f), ny + p.R(-0.03f, 0.03f)), p.R(-2.7f, -0.4f), l, l * 0.8f, 0.4f, p.R(0.6f, 1.1f), 0.15f);
                            }
                            x = nx; y = ny;
                        }
                    }
                    break;
                case Leaf.Twigs:
                    Branch(p, new Vector2(0.5f, 0.01f), Mathf.PI * 0.5f, 0.3f, 0.06f, 5);
                    break;
                case Leaf.Whip:
                    p.Line(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.95f), 0.1f, 0.05f, 0.6f);
                    for (int i = 0; i < 60; i++)
                    {
                        float t = i / 59f;
                        p.Blade(new Vector2(0.5f, 0.02f + t * 0.92f), Mathf.PI * 0.5f + (i % 2 == 0 ? 1f : -1f) * p.R(0.5f, 1.3f), p.R(0.16f, 0.26f) * (1f - 0.4f * t), 0.07f, 0.5f, p.R(0.7f, 1.1f), 0f);
                    }
                    break;
                case Leaf.Blade:
                    for (int y = 0; y < Page.Size; y++)
                        for (int x = 0; x < Page.Size; x++)
                        {
                            float v = y / (float)Page.Size, s = (x + 0.5f) / Page.Size - 0.5f;
                            float w = v < 0.35f ? Mathf.Lerp(0.32f, 0.46f, v / 0.35f) : 0.46f * Mathf.Pow(1f - (v - 0.35f) / 0.65f, 0.72f);
                            if (Mathf.Abs(s) > w) continue;
                            float rim = Mathf.Clamp01((Mathf.Abs(s) / Mathf.Max(0.02f, w) - 0.8f) * 6f);
                            p.L[y * Page.Size + x] = (0.62f + 0.34f * v) * (s > 0f ? 1.05f : 0.82f) * (1f + 0.28f * rim) * (0.95f + 0.1f * Noise.Value(x / 5f, y / 40f, 35));
                            p.A[y * Page.Size + x] = 1f;
                        }
                    break;
                case Leaf.PineTwig:
                    // A pine's branch end: a few forks, each ending in a brush of long needles, sky between them.
                    p.Line(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.82f), 0.026f, 0.012f, 0.42f);
                    for (int i = 0; i < 11; i++)
                    {
                        float t = 0.16f + 0.72f * i / 10f, s = i % 2 == 0 ? 1f : -1f, a = Mathf.PI * 0.5f - s * p.R(0.6f, 0.95f);
                        float l = 0.36f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * p.R(0.8f, 1.15f) + 0.05f;
                        var root = new Vector2(0.5f, t * 0.9f); var tip = root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * l;
                        if (i == 10) { root = new Vector2(0.5f, 0.72f); tip = new Vector2(0.5f, 0.84f); a = Mathf.PI * 0.5f; }
                        tip.x = Mathf.Clamp(tip.x, 0.14f, 0.86f); tip.y = Mathf.Min(tip.y, 0.86f);
                        p.Line(root, tip, 0.015f, 0.009f, 0.42f);
                        for (int b = 0; b < 2; b++)
                        {
                            var c = Vector2.Lerp(root, tip, b == 0 ? 0.6f : 1f);
                            float tone = p.R(0.72f, 1f) * (b == 0 ? 0.8f : 1f);
                            for (int j = 0; j < 30; j++)
                            {
                                float spread = p.R(-1.5f, 1.5f);
                                p.Blade(c, a + spread, p.R(0.09f, 0.14f) * (1f - 0.2f * Mathf.Abs(spread)), 0.0125f, 0.4f, tone * p.R(0.75f, 1.2f), 0f);
                            }
                        }
                    }
                    break;
                case Leaf.LeafTwig:
                case Leaf.OakTwig:
                {
                    // A leafy branch from its root at the foot of the cell.
                    bool oak = leaf == Leaf.OakTwig;
                    p.Line(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.8f), 0.024f, 0.01f, 0.4f);
                    for (int i = 0; i < 12; i++)
                    {
                        float t = 0.12f + 0.74f * i / 11f, s = i % 2 == 0 ? 1f : -1f, a = Mathf.PI * 0.5f - s * p.R(0.6f, 1.1f);
                        float l = 0.4f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) * p.R(0.75f, 1.1f) + 0.03f;
                        var root = new Vector2(0.5f, t * 0.9f); var tip = root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * l;
                        if (i == 11) { root = new Vector2(0.5f, 0.7f); tip = new Vector2(0.5f, 0.86f); a = Mathf.PI * 0.5f; }
                        tip.x = Mathf.Clamp(tip.x, 0.12f, 0.88f); tip.y = Mathf.Min(tip.y, 0.87f);
                        p.Line(root, tip, 0.012f, 0.006f, 0.4f);
                        int n = oak ? 11 : 6;
                        for (int j = 0; j < n; j++)
                        {
                            float u = (j + 1f) / n, len = oak ? p.R(0.085f, 0.12f) : p.R(0.15f, 0.2f);
                            p.Blade(Vector2.Lerp(root, tip, u), a + (j == n - 1 ? 0f : (j % 2 == 0 ? 1f : -1f) * p.R(0.5f, 1.3f)), len, len * (oak ? 0.55f : 0.72f), 0.42f, Mathf.Lerp(0.74f, 0.98f, u) * p.R(0.7f, 1.2f), 0.22f);
                        }
                    }
                    break;
                }
                case Leaf.FineTwig:
                    p.Line(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.84f), 0.022f, 0.008f, 0.4f);
                    for (int i = 0; i < 15; i++)
                    {
                        float t = 0.1f + 0.78f * i / 14f, s = i % 2 == 0 ? 1f : -1f, a = Mathf.PI * 0.5f - s * p.R(0.55f, 1f);
                        float l = 0.38f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) * p.R(0.75f, 1.1f) + 0.04f;
                        var root = new Vector2(0.5f, t * 0.92f); var tip = root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * l;
                        tip.x = Mathf.Clamp(tip.x, 0.1f, 0.9f); tip.y = Mathf.Min(tip.y, 0.92f);
                        p.Line(root, tip, 0.01f, 0.005f, 0.4f);
                        for (int j = 0; j < 17; j++)
                        {
                            float u = (j + 1f) / 17f;
                            p.Blade(Vector2.Lerp(root, tip, u), a + (j % 2 == 0 ? 1f : -1f) * p.R(0.35f, 0.95f), p.R(0.045f, 0.07f), 0.022f, 0.5f, Mathf.Lerp(0.62f, 1.02f, u) * p.R(0.82f, 1.15f), 0f);
                        }
                    }
                    break;
                case Leaf.SnowPad:
                    for (int i = 0; i < 26; i++)
                    {
                        float a = p.R() * Mathf.PI * 2f, r = 0.3f * Mathf.Sqrt(p.R()), l = p.R(0.16f, 0.3f);
                        p.Blade(new Vector2(0.5f + Mathf.Cos(a) * r - l * 0.5f, 0.5f + Mathf.Sin(a) * r), p.R(-0.4f, 0.4f), l, l * 0.8f, 0.5f, Mathf.Lerp(0.86f, 1f, i / 26f), 0f);
                    }
                    break;
            }
        }

        static void Branch(Page p, Vector2 at, float a, float len, float wide, int left)
        {
            var to = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len;
            to = new Vector2(Mathf.Clamp(to.x, 0.04f, 0.96f), Mathf.Clamp(to.y, 0.01f, 0.97f));
            p.Line(at, to, wide, wide * 0.6f, p.R(0.7f, 1f));
            if (left == 0) return;
            int n = left > 2 ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                float u = i == 0 ? 1f : p.R(0.4f, 0.85f);
                Branch(p, Vector2.Lerp(at, to, u), a + (i == 0 ? p.R(-0.25f, 0.25f) : (i == 1 ? 1f : -1f) * p.R(0.45f, 0.85f)), len * p.R(0.6f, 0.78f), wide * 0.62f, left - 1);
            }
        }

        // Every cell is halved from its large drawing; where nothing is drawn the colour runs on from the leaves beside it.
        // Each smaller picture keeps as much leaf as the first, or far trees would go thin and vanish.
        internal static Color32[][] Pixels()
        {
            int count = System.Enum.GetValues(typeof(Leaf)).Length, levels = 6;
            var all = new Color32[levels][];
            for (int l = 0; l < levels; l++) all[l] = new Color32[(Columns * Cell >> l) * (Rows * Cell >> l)];
            Parallel.For(0, count, c =>
            {
                var page = new Page(8801 + c * 13);
                DrawCell((Leaf)c, page);
                int size = Page.Size;
                float[] lum = new float[size * size], a = page.A;
                double sum = 0, weight = 0;
                for (int i = 0; i < lum.Length; i++) { lum[i] = page.L[i] * a[i]; sum += lum[i]; weight += a[i]; }
                float mean = weight > 0 ? (float)(sum / weight) : 0.5f;
                float cover = -1f;
                for (int l = 0; l < levels; l++)
                {
                    // lum is weighted by a; halve both.
                    int half = size / 2;
                    var hl = new float[half * half]; var ha = new float[half * half];
                    for (int y = 0; y < half; y++)
                        for (int x = 0; x < half; x++)
                        {
                            int i = y * 2 * size + x * 2;
                            hl[y * half + x] = (lum[i] + lum[i + 1] + lum[i + size] + lum[i + size + 1]) * 0.25f;
                            ha[y * half + x] = (a[i] + a[i + 1] + a[i + size] + a[i + size + 1]) * 0.25f;
                        }
                    lum = hl; a = ha; size = half;
                    float boost = 1f;
                    if (cover < 0f) cover = Covered(a, 1f);
                    else
                    {
                        float lo = 0.5f, hi = 4f;
                        for (int k = 0; k < 9; k++) { boost = (lo + hi) * 0.5f; if (Covered(a, boost) < cover) lo = boost; else hi = boost; }
                    }
                    int w = Columns * Cell >> l, ox = c % Columns * size, oy = c / Columns * size;
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            float al = a[y * size + x];
                            float v = al > 0.02f ? lum[y * size + x] / al : mean * 0.85f;
                            byte b = (byte)(Mathf.Clamp01(v * 0.8f) * 255f); // 0.8: room for the light edges above 1
                            all[l][(oy + y) * w + ox + x] = new Color32(b, b, b, (byte)(Mathf.Clamp01(al * boost) * 255f));
                        }
                }
            });
            return all;
        }

        static float Covered(float[] a, float boost)
        {
            int n = 0;
            for (int i = 0; i < a.Length; i++) if (a[i] * boost > 0.4f) n++;
            return n / (float)a.Length;
        }

        static Texture2D Draw()
        {
            var levels = Pixels();
            var tex = new Texture2D(Columns * Cell, Rows * Cell, TextureFormat.RGBA32, levels.Length, false)
            {
                name = "Leaf sheet",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2,
            };
            for (int l = 0; l < levels.Length; l++) tex.SetPixels32(levels[l], l);
            tex.Apply(false, true);
            return tex;
        }
    }
}
