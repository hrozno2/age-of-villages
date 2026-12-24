using System;
using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>The surfaces in the shared texture array, in its order. New ones go at the end.</summary>
    public enum SurfaceLayer : byte { Smooth, Planks, Shingles, Tin, Stone, Brick, Plaster, Cloth, Leather, Iron, Bark, Thatch, Earth, Fur, Scales }

    /// <summary>
    /// Cinematic round: what every <see cref="Swatch"/> is made of. A swatch still gives a part its colour (one cell of the
    /// atlas); its layer gives the detail: light and dark, bumps, gloss and the shade in the cracks, from one texture array
    /// shared by all models (Weathered.shader). Where the detail lies comes from <see cref="MeshKit"/>.
    /// <para>The layers are made here in code. A pair of packed pictures Resources/Surfaces/{Layer}_tone and
    /// {Layer}_bump takes a layer's place: "Age of Villages / Pack Surface Photos" makes them from a folder of images named
    /// by layer (see SurfacePacker). Eight layers come from CC0 photographs of Poly Haven (see the credits): Planks wood_planks_grey,
    /// Shingles roof_09, Tin worn_corrugated_iron, Iron rusty_metal_02, Stone rustic_stone_wall_02, Brick red_brick_03, Plaster
    /// plaster_grey_04, Cloth hessian_230; the colour is taken out, the swatch gives it. Leather, bark, thatch, earth, fur and scales are made here. The array is <see cref="Size"/> texels on every level; pictures may be larger (<see cref="PhotoSize"/>).</para>
    /// <para>tone: rgb light and dark round a middle grey (0.5 linear leaves the swatch as it is), alpha gloss.
    /// bump: alpha and green the normal's x and y, red the open sky a crack sees.</para>
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SurfaceLayers
    {
        public const int Count = (int)SurfaceLayer.Scales + 1;
        public const int Size = 512, PhotoSize = 1024;
        /// <summary>Boards on one repeat of <see cref="SurfaceLayer.Planks"/>, and the units one repeat of any layer covers.</summary>
        public const int Boards = 12;
        public const float Repeat = 1.6f;
        public const float BoardWide = Repeat / Boards;
        public const string Folder = "Surfaces/";

        static Texture2DArray tone, bump;
        static int builtSize;

        public static SurfaceLayer Of(Swatch s)
        {
            switch (s)
            {
                case Swatch.Timber: case Swatch.TimberDark: case Swatch.Weathered: case Swatch.Plank: case Swatch.Birch:
                case Swatch.Paint: case Swatch.Cedar: case Swatch.RanchRed: case Swatch.BarnRed: case Swatch.Ochre: case Swatch.Whitewash: case Swatch.Sage: return SurfaceLayer.Planks;
                case Swatch.Shingle: case Swatch.TeamRedDark: case Swatch.TeamBlueDark: case Swatch.IceDark: case Swatch.Lapis: return SurfaceLayer.Shingles;
                case Swatch.Tin: return SurfaceLayer.Tin;
                case Swatch.Stone: case Swatch.IceStone: return SurfaceLayer.Stone;
                case Swatch.Brick: return SurfaceLayer.Brick;
                case Swatch.Adobe: return SurfaceLayer.Plaster;
                case Swatch.Canvas: case Swatch.TeamRed: case Swatch.TeamBlue: case Swatch.ClothRed: case Swatch.ClothRedDark: case Swatch.ClothBlue: case Swatch.ClothBlueDark: case Swatch.Shirt: case Swatch.Denim: case Swatch.Duster: case Swatch.PlumCanvas: return SurfaceLayer.Cloth;
                case Swatch.Leather: case Swatch.Felt: case Swatch.FeltBlack: case Swatch.LizardHide: case Swatch.WingSkin: return SurfaceLayer.Leather;
                case Swatch.Iron: case Swatch.Copper: case Swatch.BlackIron: return SurfaceLayer.Iron;
                case Swatch.Bark: return SurfaceLayer.Bark;
                case Swatch.Hay: case Swatch.Crop: case Swatch.CamelHide: case Swatch.CamelHair: case Swatch.HangMoss: return SurfaceLayer.Thatch;
                case Swatch.CoyoteCoat: case Swatch.BearCoat: case Swatch.CatCoat: case Swatch.Horse: case Swatch.HorseDark: return SurfaceLayer.Fur;
                case Swatch.GatorHide: return SurfaceLayer.Scales;
                case Swatch.StumpHide: return SurfaceLayer.Bark;
                case Swatch.Rock: case Swatch.RockDark: case Swatch.Mesa: case Swatch.MesaLight: case Swatch.Dirt: case Swatch.Soil: case Swatch.Furrow: return SurfaceLayer.Earth;
                default: return SurfaceLayer.Smooth;
            }
        }

        /// <summary>How large the layer is drawn on this swatch: 1 is <see cref="Repeat"/> units a repeat, 0.5 twice as fine.</summary>
        public static float Scale(Swatch s)
        {
            switch (s)
            {
                case Swatch.Shirt: case Swatch.Denim: case Swatch.Duster: case Swatch.Leather: case Swatch.Felt: case Swatch.FeltBlack: return 0.4f;
                case Swatch.Rock: case Swatch.RockDark: return 1.5f;
                case Swatch.LizardHide: case Swatch.WingSkin: return 2f; // a beast as big as a house has big creases
                case Swatch.CamelHide: case Swatch.StumpHide: return 0.5f; // short fur, finer than the locks
                case Swatch.CoyoteCoat: case Swatch.GatorHide: return 0.35f;
                case Swatch.CatCoat: case Swatch.Horse: case Swatch.HorseDark: return 0.25f;
                case Swatch.BearCoat: return 0.6f;
                case Swatch.Mesa: case Swatch.MesaLight: return 2.5f;
                default: return 1f;
            }
        }

        /// <summary>The layer's lines run up a roof or a sheet, not along the wall.</summary>
        public static bool RunsDownSlope(Swatch s) { return s == Swatch.Cedar; }

        // Pictures in the atlas: read sharply, with no surface over them.
        static bool Lettered(Swatch s) { return s == Swatch.SignA || s == Swatch.SignB || s == Swatch.SignC; }

        static bool Rusts(Swatch s) { return s == Swatch.Tin || s == Swatch.Iron || s == Swatch.Copper; }

        // The sides' colours, gold, glass, skin: full colour always, nearly clean.
        static bool Clear(Swatch s)
        {
            switch (s)
            {
                case Swatch.TeamRed: case Swatch.TeamRedDark: case Swatch.TeamBlue: case Swatch.TeamBlueDark: case Swatch.Neutral:
                case Swatch.Electric: case Swatch.GoldFleck: case Swatch.Window: case Swatch.Skin: case Swatch.SkinOrc: case Swatch.SkinElf:
                case Swatch.SkinGlacian: case Swatch.Snow: case Swatch.Lapis: case Swatch.CoyoteCoat: case Swatch.BearCoat: case Swatch.CatCoat: case Swatch.GatorHide: case Swatch.StumpHide: case Swatch.HangMoss: return true;
                default: return false;
            }
        }

        /// <summary>
        /// The table the shader reads, one texel a swatch: r the layer, g its scale (times 32; 0: a lettered sign), b 255 where it rusts, a 255
        /// where it stays clear. swap gives some swatches another layer (a people's materials); null for the plain table.
        /// </summary>
        public static Texture2D Table(Func<Swatch, SurfaceLayer?> swap = null)
        {
            var px = new Color32[PlaceholderTextures.AtlasColumns * PlaceholderTextures.AtlasRows];
            for (int i = 0; i < px.Length; i++)
            {
                var s = (Swatch)i;
                var layer = i >= Swatches.Count ? SurfaceLayer.Smooth : swap?.Invoke(s) ?? Of(s);
                bool rust = layer == SurfaceLayer.Tin || (Rusts(s) && layer == Of(s));
                px[i] = new Color32((byte)layer, Lettered(s) ? (byte)0 : (byte)Mathf.RoundToInt(Scale(s) * 32f), rust ? (byte)255 : (byte)0, Clear(s) ? (byte)255 : (byte)0);
            }
            var tex = new Texture2D(px.Length, 1, TextureFormat.RGBA32, false, true) { name = "Swatch table", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Makes the arrays if need be (once a session, again when the graphics level asks for another size) and hands
        /// them to the shader.</summary>
        public static void Bind()
        {
            // One size on every level: 512 texels over 1.6 units is 3 mm a texel, finer than any screen shows a wall;
            // a photograph gives up its largest size. Low leaves out the bumps, not the sharpness.
            if (tone == null || bump == null || builtSize != Size) Build(Size);
            Shader.SetGlobalTexture("_LayerTone", tone);
            Shader.SetGlobalTexture("_LayerBump", bump);
        }

        static Texture2D Photo(int layer, string part) { return Resources.Load<Texture2D>(Folder + (SurfaceLayer)layer + part); }

        static void Build(int size)
        {
            if (tone != null) UnityEngine.Object.DestroyImmediate(tone);
            if (bump != null) UnityEngine.Object.DestroyImmediate(bump);
            tone = null; bump = null;
            for (int i = 0; i < Count; i++)
            {
                var t = Photo(i, "_tone"); var b = Photo(i, "_bump");
                // Made in code unless both pictures are there in the array's own format.
                if (!Into(ref tone, t, b, i, size, false) || !Into(ref bump, b, t, i, size, true))
                {
                    Make((SurfaceLayer)i, size, out var ct, out var cb);
                    Into(ref tone, ct, cb, i, size, false); Into(ref bump, cb, ct, i, size, true);
                    UnityEngine.Object.DestroyImmediate(ct); UnityEngine.Object.DestroyImmediate(cb);
                }
            }
            builtSize = size;
        }

        // Copies a picture with all its smaller sizes into the array; a larger one loses its largest sizes.
        static bool Into(ref Texture2DArray to, Texture2D from, Texture2D other, int layer, int size, bool linear)
        {
            if (from == null || other == null) return false;
            int skip = 0;
            while (from.width >> skip > size) skip++;
            int mips = Mathf.RoundToInt(Mathf.Log(size, 2f)) - 1; // down to 4 by 4, the compressed block
            if (from.width >> skip != size || from.height != from.width || from.mipmapCount - skip < mips) return false;
            if (to == null)
                to = new Texture2DArray(size, size, Count, TextureFormat.DXT5, mips, linear)
                { name = linear ? "Surface bump" : "Surface tone", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            if (from.format != to.format) return false;
            for (int m = 0; m < mips; m++) Graphics.CopyTexture(from, 0, m + skip, to, layer, m);
            return true;
        }

        // ---------------------------------------------------------------- layers made in code

        struct Point { public float H, Gloss; public Vector3 Tone; }

        /// <summary>One layer painted in code: its two packed pictures, with mip levels, compressed.</summary>
        public static void Make(SurfaceLayer layer, int size, out Texture2D toneTex, out Texture2D bumpTex)
        {
            var pts = new Point[size * size];
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++) pts[y * size + x] = At(layer, (x + 0.5f) / size, (y + 0.5f) / size);
            });
            // Round the middle grey: a layer never makes its swatch darker or lighter as a whole.
            double sum = 0;
            for (int i = 0; i < pts.Length; i++) sum += (pts[i].Tone.x + pts[i].Tone.y + pts[i].Tone.z) / 3f;
            float even = (float)(pts.Length / System.Math.Max(1e-3, sum));
            var a = new Color32[pts.Length]; var b = new Color32[pts.Length];
            float texel = Repeat / size;
            Parallel.For(0, size, y =>
            {
                int up = (y + 1) % size, down = (y + size - 1) % size, far = size / 64;
                for (int x = 0; x < size; x++)
                {
                    int l = (x + size - 1) % size, r = (x + 1) % size, i = y * size + x;
                    var p = pts[i];
                    float dx = (pts[y * size + l].H - pts[y * size + r].H) / (2f * texel), dy = (pts[down * size + x].H - pts[up * size + x].H) / (2f * texel);
                    float inv = 1f / Mathf.Sqrt(1f + dx * dx + dy * dy);
                    // The sky a point sees: how far it lies under what is round it.
                    float round = (pts[y * size + (x + far) % size].H + pts[y * size + (x + size - far) % size].H
                        + pts[(y + far) % size * size + x].H + pts[(y + size - far) % size * size + x].H) * 0.25f;
                    float sky = Mathf.Clamp01(1f - Mathf.Max(0f, round - p.H) * 34f);
                    var t = p.Tone * (even * 0.5f);
                    a[i] = new Color32(Gamma(t.x), Gamma(t.y), Gamma(t.z), Byte(p.Gloss));
                    b[i] = new Color32(Byte(0.25f + 0.75f * sky), Byte(dy * inv * 0.5f + 0.5f), 128, Byte(dx * inv * 0.5f + 0.5f));
                }
            });
            toneTex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = layer + " tone" };
            bumpTex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = layer + " bump" };
            toneTex.SetPixels32(a); toneTex.Apply(true, false); toneTex.Compress(true); toneTex.Apply(false, false);
            bumpTex.SetPixels32(b); bumpTex.Apply(true, false); bumpTex.Compress(true); bumpTex.Apply(false, false);
        }

        static byte Byte(float v) { return (byte)(Mathf.Clamp01(v) * 255f + 0.5f); }
        static byte Gamma(float v) { return Byte(v <= 0f ? 0f : Mathf.Pow(Mathf.Min(1f, v), 1f / 2.2f)); }

        // Value noise on a grid of nx by ny cells over the repeat, so both ways it meets itself.
        static float N(float u, float v, int nx, int ny, int seed)
        {
            float x = u * nx, y = v * ny;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            int x1 = Mod(x0 + 1, nx), y1 = Mod(y0 + 1, ny); x0 = Mod(x0, nx); y0 = Mod(y0, ny);
            return Mathf.Lerp(Mathf.Lerp(Noise.Hash(x0, y0, seed), Noise.Hash(x1, y0, seed), tx), Mathf.Lerp(Noise.Hash(x0, y1, seed), Noise.Hash(x1, y1, seed), tx), ty);
        }

        static float Cloud(float u, float v, int n, int seed) { return N(u, v, n, n, seed) * 0.55f + N(u, v, n * 2, n * 2, seed + 1) * 0.3f + N(u, v, n * 5, n * 5, seed + 2) * 0.15f; }
        static int Mod(int a, int m) { int r = a % m; return r < 0 ? r + m : r; }
        static float Step(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        static Vector3 Grey(float t) { return new Vector3(t, t, t); }
        static Vector3 Warm(float t, float w) { return new Vector3(t * (1f + w), t, t * (1f - w)); }

        // Rough stones or bricks: rows of blocks; gives the distance to the joint, the block's number and where we are in it.
        static float Block(float u, float v, int cols, int rows, float jitter, int seed, out int id, out float x, out float y)
        {
            float fy = v * rows; int row = Mathf.FloorToInt(fy); y = fy - row;
            float fx = u * cols + (row & 1) * 0.5f + (Noise.Hash(Mod(row, rows), 1, seed) - 0.5f) * jitter;
            int col = Mathf.FloorToInt(fx);
            float lo = col + (Noise.Hash(Mod(col, cols), Mod(row, rows), seed + 1) - 0.5f) * jitter, hi = col + 1 + (Noise.Hash(Mod(col + 1, cols), Mod(row, rows), seed + 1) - 0.5f) * jitter;
            if (fx < lo) { col--; hi = lo; lo = col + (Noise.Hash(Mod(col, cols), Mod(row, rows), seed + 1) - 0.5f) * jitter; }
            else if (fx > hi) { col++; lo = hi; hi = col + 1 + (Noise.Hash(Mod(col + 1, cols), Mod(row, rows), seed + 1) - 0.5f) * jitter; }
            id = Mod(col, cols) * 131 + Mod(row, rows);
            x = (fx - lo) / (hi - lo);
            float w = (hi - lo) / cols, h = 1f / rows;
            return Mathf.Min(Mathf.Min(x, 1f - x) * w, Mathf.Min(y, 1f - y) * h) * Repeat; // units
        }

        // u runs along the grain, v across it; both 0 to 1 over the repeat. Heights are in units.
        static Point At(SurfaceLayer layer, float u, float v)
        {
            Point p; int id; float x, y, d;
            switch (layer)
            {
                case SurfaceLayer.Planks:
                {
                    float fy = v * Boards; int b = Mathf.FloorToInt(fy); y = fy - b;
                    // Each board in two lengths, its own tone, set a little deeper or prouder.
                    float cut = Noise.Hash(b, 1, 11); float along = u - cut; along -= Mathf.Floor(along);
                    int half = along > 0.5f ? 1 : 0; float end = Mathf.Min(Mathf.Abs(along - 0.5f), Mathf.Min(along, 1f - along)) * Repeat;
                    id = b * 2 + half;
                    float edge = Mathf.Min(y, 1f - y) * BoardWide;
                    d = Mathf.Min(edge, end);
                    float shift = Noise.Hash(id, 2, 12);
                    // Grain: long fibres that bend round a knot or two.
                    float bend = N(u, v, 5, Boards * 2, 13) * 0.02f;
                    float fibre = N(u, v + bend, 7, 190, 14 + half) * 0.6f + N(u, v + bend, 16, 400, 15) * 0.4f;
                    float broad = N(u, v + bend * 2f, 3, 60, 16);
                    float split = Step(0.8f, 0.9f, N(u + shift, v, 4, 110, 17)) * Step(0.35f, 0.6f, N(u, v, 6, Boards, 18));
                    float kx = (along - half * 0.5f - 0.1f - 0.3f * Noise.Hash(id, 3, 19)) * Repeat, ky = (y - 0.3f - 0.4f * Noise.Hash(id, 4, 19)) * BoardWide;
                    float knot = Noise.Hash(id, 5, 19) > 0.5f ? Mathf.Exp(-(kx * kx * 1600f + ky * ky * 5200f)) : 0f;
                    float nx = (along - half * 0.5f) * Repeat; nx = Mathf.Min(Mathf.Abs(nx - 0.035f), Mathf.Abs(nx - Repeat * 0.5f + 0.035f));
                    float ny = Mathf.Min(Mathf.Abs(y - 0.25f), Mathf.Abs(y - 0.75f)) * BoardWide;
                    float nail = 1f - Step(0.004f, 0.007f, Mathf.Sqrt(nx * nx + ny * ny));
                    float gap = 1f - Step(0.0015f, 0.0065f, d);
                    float round = Step(0f, 0.016f, edge);
                    float t = (0.74f + 0.5f * shift) * (0.7f + 0.36f * fibre + 0.24f * broad);
                    t *= (1f - 0.75f * gap) * (1f - 0.55f * split) * (1f - 0.45f * knot) * (1f - 0.6f * nail);
                    // Iron bleeds a dark tail along the board from its nail.
                    t *= 1f - 0.22f * Mathf.Exp(-nx * 22f) * (1f - Step(0.004f, 0.012f, ny));
                    p.Tone = Warm(t, (Noise.Hash(id, 6, 20) - 0.5f) * 0.1f - 0.03f * split);
                    p.H = 0.007f * round + 0.006f * Noise.Hash(id, 7, 21) * round + 0.0028f * fibre - 0.014f * gap - 0.006f * split + 0.002f * nail;
                    p.Gloss = 0.2f + 0.16f * broad * (1f - gap) + 0.25f * nail;
                    return p;
                }
                case SurfaceLayer.Shingles:
                {
                    const int rows = 12, cols = 13;
                    // Split shakes: each row laps the one below, butts at uneven heights; v runs up the slope.
                    Vector3 best = Vector3.zero; float h = -1f, gloss = 0f;
                    for (int k = 0; k < 2; k++)
                    {
                        float fy = v * rows + k * 0.0f; int row = Mathf.FloorToInt(fy) - k;
                        int r = Mod(row, rows);
                        float fx = u * cols + (r & 1) * 0.5f + Noise.Hash(r, 1, 31) * 0.3f; int col = Mathf.FloorToInt(fx); x = fx - col;
                        int cid = Mod(col, cols) * 37 + r;
                        float low = (Noise.Hash(cid, 2, 32) - 0.35f) * 0.3f; // the butt hangs lower or sits higher
                        y = fy - row - low;
                        if (y < 0f) continue;
                        float side = Mathf.Min(x, 1f - x) * Repeat / cols;
                        float gap = 1f - Step(0.002f, 0.007f, side);
                        float lift = 0.02f * (1f - y / 2f) + 0.006f * Noise.Hash(cid, 3, 33);
                        float here = lift - 0.02f * gap;
                        if (here <= h) continue;
                        float fib = N(u, v, 210, 14, 34) * 0.6f + N(u, v, 420, 30, 35) * 0.4f;
                        float butt = Step(0f, 0.12f, y);
                        float t = (0.72f + 0.52f * Noise.Hash(cid, 4, 36)) * (0.74f + 0.5f * fib) * (1f - 0.7f * gap) * (0.75f + 0.25f * butt);
                        t *= 1f - 0.45f * Step(0.75f, 1.15f, y) * (k == 0 ? 1f : 0.5f); // shade under the next row
                        h = here + 0.0022f * fib; best = Warm(t, (Noise.Hash(cid, 5, 37) - 0.5f) * 0.14f); gloss = 0.16f + 0.14f * fib;
                    }
                    p.H = Mathf.Max(h, -0.01f); p.Tone = h < -0.5f ? Grey(0.3f) : best; p.Gloss = gloss;
                    return p;
                }
                case SurfaceLayer.Tin:
                {
                    // Corrugated sheets, ridges up the slope (along v), lapped, each its own age.
                    const int waves = 26, sheets = 3, rows = 2;
                    int s = Mathf.FloorToInt(u * sheets); float sx = u * sheets - s;
                    float fv = v * rows + Noise.Hash(Mod(s, sheets), 1, 41) * 0.5f; int row = Mathf.FloorToInt(fv); float sy = fv - row;
                    id = Mod(s, sheets) * 7 + Mod(row, rows);
                    float wave = Mathf.Cos(u * waves * Mathf.PI * 2f) * 0.5f + 0.5f;
                    float lapX = 1f - Step(0.004f, 0.01f, sx * Repeat / sheets), lapY = 1f - Step(0.004f, 0.012f, sy * Repeat / rows);
                    float run = N(u, v, 60, 5, 42) * 0.55f + Cloud(u, v, 5, 43) * 0.55f;
                    float rust = Step(0.52f, 0.78f, run + (1f - wave) * 0.1f + 0.35f * (Noise.Hash(id, 2, 44) - 0.45f) + 0.22f * Mathf.Exp(-sy * 7f));
                    float bolt = wave > 0.9f && Mathf.Abs(sy - 0.06f) < 0.012f ? 1f : 0f;
                    float tone = (0.9f + 0.24f * Noise.Hash(id, 3, 45)) * (0.8f + 0.28f * wave) * (0.92f + 0.16f * Cloud(u, v, 24, 46)) * (1f - 0.5f * Mathf.Max(lapX, lapY));
                    p.Tone = Vector3.Scale(Grey(tone), Vector3.Lerp(Vector3.one, new Vector3(0.86f, 0.47f, 0.27f), rust * 0.85f));
                    p.H = 0.014f * wave + 0.006f * (1f - sx) + 0.01f * (1f - sy) + 0.006f * bolt + 0.001f * rust * N(u, v, 180, 180, 47);
                    p.Gloss = Mathf.Lerp(0.62f, 0.14f, rust);
                    return p;
                }
                case SurfaceLayer.Stone:
                {
                    d = Block(u + 0.008f * (N(u, v, 12, 12, 51) - 0.5f), v + 0.014f * (N(u, v, 10, 10, 52) - 0.5f), 6, 9, 0.6f, 53, out id, out x, out y);
                    float face = Cloud(u, v, 14, 54), pit = Step(0.72f, 0.9f, N(u, v, 90, 90, 56));
                    float dome = Step(0.003f, 0.035f, d), joint = 1f - Step(0.004f, 0.012f, d);
                    float t = (0.76f + 0.46f * Noise.Hash(id, 1, 57)) * (0.72f + 0.56f * face) * (1f - 0.25f * pit);
                    p.Tone = Vector3.Lerp(Warm(t, (Noise.Hash(id, 2, 58) - 0.5f) * 0.12f), Warm(0.62f + 0.2f * N(u, v, 120, 120, 59), 0.06f), joint);
                    p.H = 0.022f * dome + 0.012f * face * (1f - joint) - 0.003f * pit + 0.006f * Noise.Hash(id, 3, 60) * dome;
                    p.Gloss = 0.14f + 0.1f * face;
                    return p;
                }
                case SurfaceLayer.Brick:
                {
                    d = Block(u + 0.003f * (N(u, v, 30, 30, 61) - 0.5f), v, 8, 20, 0.12f, 62, out id, out x, out y);
                    float joint = 1f - Step(0.004f, 0.009f, d), grit = Cloud(u, v, 40, 63), chip = Step(0.7f, 0.85f, N(u, v, 36, 48, 64));
                    float t = (0.74f + 0.5f * Noise.Hash(id, 1, 65)) * (0.82f + 0.36f * grit);
                    p.Tone = Vector3.Lerp(Warm(t, (Noise.Hash(id, 2, 66) - 0.5f) * 0.2f), new Vector3(1.0f, 1.12f, 1.2f) * (0.95f + 0.25f * grit), joint * 0.9f);
                    p.H = 0.01f * Step(0.003f, 0.014f, d) + 0.004f * grit - 0.004f * chip * (1f - joint);
                    p.Gloss = 0.13f + 0.08f * grit;
                    return p;
                }
                case SurfaceLayer.Plaster:
                {
                    float big = Cloud(u, v, 3, 71), trowel = N(u + 0.06f * big, v, 9, 34, 72), grit = N(u, v, 200, 200, 73);
                    float crack = 1f - Step(0.0f, 0.03f, Mathf.Abs(N(u, v, 5, 5, 74) * 0.5f + N(u, v, 13, 13, 75) * 0.3f + N(u, v, 41, 41, 78) * 0.2f - 0.5f));
                    crack *= 0.7f * Step(0.6f, 0.75f, N(u, v, 4, 4, 76));
                    float fallen = Step(0.7f, 0.73f, Cloud(u, v, 5, 77) + 0.08f * (N(u, v, 60, 60, 79) - 0.5f));
                    float t = (0.86f + 0.26f * big) * (0.94f + 0.12f * trowel) * (0.96f + 0.08f * grit) * (1f - 0.35f * crack);
                    p.Tone = Vector3.Lerp(Grey(t), Warm(0.7f + 0.2f * grit, 0.1f), fallen * 0.8f);
                    p.H = 0.006f * trowel + 0.0012f * grit - 0.006f * crack - 0.012f * fallen + 0.006f * big;
                    p.Gloss = 0.12f + 0.08f * trowel;
                    return p;
                }
                case SurfaceLayer.Cloth:
                {
                    float wu = Mathf.Sin(u * 128f * Mathf.PI * 2f), wv = Mathf.Sin(v * 128f * Mathf.PI * 2f);
                    float fold = N(u, v, 7, 3, 81) * 0.65f + N(u, v, 15, 6, 82) * 0.35f, slub = N(u, v, 10, 160, 83) * 0.5f + N(u, v, 160, 10, 84) * 0.5f;
                    p.Tone = Grey((0.8f + 0.3f * fold) * (0.9f + 0.2f * slub) * (1f + 0.05f * wu * wv));
                    p.H = 0.022f * fold + 0.0006f * wu * wv + 0.0008f * slub;
                    p.Gloss = 0.1f;
                    return p;
                }
                case SurfaceLayer.Leather:
                {
                    float crease = Cloud(u, v, 22, 91), pore = N(u, v, 130, 130, 92), worn = Cloud(u, v, 4, 93);
                    p.Tone = Warm((0.7f + 0.5f * worn) * (0.86f + 0.18f * crease) * (0.95f + 0.1f * pore), 0.03f * worn);
                    p.H = 0.005f * crease + 0.0012f * pore + 0.006f * worn;
                    p.Gloss = 0.22f + 0.26f * worn;
                    return p;
                }
                case SurfaceLayer.Iron:
                {
                    float scale = Cloud(u, v, 8, 101), pit = Step(0.62f, 0.85f, N(u, v, 110, 110, 102));
                    float rust = Step(0.5f, 0.68f, Cloud(u, v, 6, 103) * 0.8f + 0.2f * N(u, v, 60, 60, 104));
                    p.Tone = Vector3.Scale(Grey((0.78f + 0.44f * scale) * (1f - 0.3f * pit)), Vector3.Lerp(Vector3.one, new Vector3(1.5f, 0.85f, 0.5f), rust * 0.6f));
                    p.H = 0.004f * scale - 0.003f * pit + 0.003f * rust * N(u, v, 160, 160, 105);
                    p.Gloss = Mathf.Lerp(0.55f, 0.16f, rust);
                    return p;
                }
                case SurfaceLayer.Bark:
                {
                    // Long plates along the trunk with deep furrows between them, cracked across here and there.
                    float bend = 0.03f * N(u, v, 5, 7, 111) + 0.012f * N(u, v, 17, 23, 115);
                    float fib = N(u, v + bend, 24, 220, 114), coarse = N(u, v + bend, 5, 34, 112) * 0.65f + N(u, v + bend, 13, 80, 113) * 0.35f;
                    float ridge = Step(0.3f, 0.62f, coarse) * (1f - 0.35f * Step(0.7f, 0.85f, N(u, v + bend, 60, 30, 116)));
                    p.Tone = Warm((0.45f + 0.7f * ridge) * (0.8f + 0.36f * fib), 0.05f * (1f - ridge));
                    p.H = 0.026f * ridge + 0.004f * fib;
                    p.Gloss = 0.12f;
                    return p;
                }
                case SurfaceLayer.Thatch:
                {
                    float a = N(u + 0.02f * N(u, v, 9, 9, 121), v, 12, 150, 122), b = N(u, v + 0.02f * N(u, v, 11, 11, 123), 26, 330, 124);
                    p.Tone = Warm(0.5f + 0.62f * a + 0.36f * b, 0.06f * a);
                    p.H = 0.014f * a + 0.006f * b;
                    p.Gloss = 0.2f;
                    return p;
                }
                case SurfaceLayer.Earth:
                {
                    float big = Cloud(u, v, 5, 131), mid = Cloud(u, v, 17, 132), grit = N(u, v, 190, 190, 133), stone = Step(0.76f, 0.84f, N(u, v, 46, 46, 134));
                    p.Tone = Warm((0.68f + 0.36f * big + 0.28f * mid) * (0.9f + 0.2f * grit) * (1f + 0.16f * stone), 0.04f * (big - 0.5f));
                    p.H = 0.03f * big + 0.016f * mid + 0.002f * grit + 0.006f * stone;
                    p.Gloss = 0.12f + 0.1f * stone;
                    return p;
                }
                case SurfaceLayer.Fur:
                {
                    // Hair in small pointed tufts, each lying over the root of the next: dark at the root, light at the tip.
                    const int along = 22, across = 64;
                    float best = -1f, tuft = 0f, tip = 0f;
                    for (int k = 0; k < 6; k++)
                    {
                        float fv = v * across + 0.9f * (N(u, v, 9, 9, 151) - 0.5f); int row = Mathf.FloorToInt(fv) - 1 + k % 3;
                        float fu = u * along + Noise.Hash(Mod(row, across), 1, 152); int cell = Mathf.FloorToInt(fu) - k / 3;
                        id = Mod(cell, along) * 97 + Mod(row, across);
                        x = (fu - cell) / 1.75f; y = Mathf.Abs(fv - row - 0.5f - 0.5f * (Noise.Hash(id, 2, 153) - 0.5f)) / (1.05f * Mathf.Sqrt(Mathf.Max(0.001f, 1f - x)));
                        if (y >= 1f || x >= 1f || x + 0.3f * Noise.Hash(id, 3, 154) <= best) continue;
                        best = x + 0.3f * Noise.Hash(id, 3, 154); tuft = Noise.Hash(id, 4, 155); tip = x * (1f - 0.5f * y * y);
                    }
                    float hair = N(u, v, 40, 420, 156) * 0.6f + N(u, v, 90, 640, 157) * 0.4f;
                    p.Tone = Warm((0.5f + 0.55f * tip + 0.22f * tuft) * (0.72f + 0.5f * hair), 0.05f * tip);
                    p.H = 0.012f * tip + 0.004f * hair;
                    p.Gloss = 0.16f + 0.16f * tip;
                    return p;
                }
                case SurfaceLayer.Scales:
                {
                    d = Block(u + 0.004f * (N(u, v, 40, 40, 161) - 0.5f), v + 0.004f * (N(u, v, 40, 40, 162) - 0.5f), 22, 30, 0.35f, 163, out id, out x, out y);
                    float plate = Step(0.002f, 0.02f, d), wear = Cloud(u, v, 9, 164);
                    p.Tone = Warm((0.42f + 0.5f * plate) * (0.8f + 0.36f * Noise.Hash(id, 1, 165)) * (0.8f + 0.4f * wear), 0.06f * (wear - 0.5f));
                    p.H = 0.016f * plate + 0.004f * wear;
                    p.Gloss = 0.24f + 0.22f * plate * wear;
                    return p;
                }
                default:
                {
                    float soft = Cloud(u, v, 6, 141);
                    p.Tone = Grey(0.94f + 0.12f * soft); p.H = 0.002f * soft; p.Gloss = 0.22f;
                    return p;
                }
            }
        }
    }
}
