using System.Threading.Tasks;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The terrain shaders' one shared tiling noise texture, generated in code: R broad fbm, G fine grain, B cracked
    /// cell edges (0 on a crack), A a second fbm for warping and clouds. Every channel tiles.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class DesertTextures
    {
        const int Size = 256;
        const int Cells = 9;
        static Texture2D noise;

        public static Texture2D NoiseMap
        {
            get
            {
                if (noise == null) noise = Build();
                return noise;
            }
        }

        static Texture2D Build()
        {
            var px = new Color32[Size * Size];
            // Jittered cell centres for the crack pattern, on a wrapping grid.
            var centres = new Vector2[Cells * Cells];
            for (int j = 0; j < Cells; j++)
                for (int i = 0; i < Cells; i++)
                    centres[j * Cells + i] = new Vector2(i + 0.15f + Noise.Hash(i, j, 7101) * 0.7f, j + 0.15f + Noise.Hash(i, j, 7102) * 0.7f);
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = x / (float)Size, v = y / (float)Size;
                    float r = Fbm(u, v, 7201, 4, 4);
                    float g = Noise.Value(u * 64f, v * 64f, 7202, 64) * 0.6f + Noise.Hash(x, y, 7203) * 0.4f;
                    float b = Crack(u * Cells, v * Cells, centres);
                    float a = Fbm(u, v, 7204, 3, 4);
                    px[y * Size + x] = new Color32(B(r), B(g), B(b), B(a));
                }
            });
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "Desert noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Fbm(float u, float v, int seed, int basePeriod, int octaves)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Noise.Value(u * period, v * period, seed + o * 17, period) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / norm;
        }

        // Distance to the nearest cell border (second-nearest minus nearest centre), scaled so a crack is about 0.
        static float Crack(float x, float y, Vector2[] centres)
        {
            int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
            float d1 = 9f, d2 = 9f;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = cx + i, gy = cy + j;
                    int wx = ((gx % Cells) + Cells) % Cells, wy = ((gy % Cells) + Cells) % Cells;
                    var c = centres[wy * Cells + wx] + new Vector2(gx - wx, gy - wy);
                    float d = (c - new Vector2(x, y)).magnitude;
                    if (d < d1) { d2 = d1; d1 = d; }
                    else if (d < d2) d2 = d;
                }
            return Mathf.Clamp01((d2 - d1) * 2.2f);
        }

        static byte B(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }
    }
}
