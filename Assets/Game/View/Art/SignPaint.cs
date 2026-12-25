using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The lettering on the false fronts: each sign is one strip of a sign cell in the swatch atlas, so a whole word
    /// costs two triangles. The letters are our own: plain strokes on a grid of 4 by 6, drawn with a soft edge.
    /// </summary>
    public static class SignPaint
    {
        /// <summary>Strips in one sign cell.</summary>
        public const int Rows = 5;

        static readonly string[] words =
        {
            "TOWN HALL", "SALOON", "SHERIFF", "SMITHY", "BANK",
            "STABLE", "DOCTOR", "HERO SHOP", "FREIGHT", "BATHS",
            "DEPOT", "POWER", "TELEGRAPH", "MILL", "STAGE",
            "LIVERY", "STATION",
        };

        // The atlas cells they are painted in, five words each.
        static readonly Swatch[] cells = { Swatch.SignA, Swatch.SignB, Swatch.SignC, Swatch.SignD };

        // Strokes as x0 y0 x1 y1, one digit each, from the lower left of the letter.
        static string Strokes(char c)
        {
            switch (c)
            {
                case 'A': return "0026 2640 1232";
                case 'B': return "0006 0636 3645 4534 0333 3342 4231 3100 0030 3041 4142 3443";
                case 'C': return "4536 3616 1605 0501 0110 1030 3041";
                case 'D': return "0006 0626 2644 4442 4220 2000";
                case 'E': return "0006 0646 0333 0040";
                case 'F': return "0006 0646 0333";
                case 'G': return "4536 3616 1605 0501 0110 1030 3041 4143 4323";
                case 'H': return "0006 4046 0343";
                case 'I': return "2026 1030 1636";
                case 'K': return "0006 0246 1340";
                case 'L': return "0600 0040";
                case 'M': return "0006 0623 2346 4640";
                case 'N': return "0006 0640 4046";
                case 'O': return "1636 3645 4541 4130 3010 1001 0105 0516";
                case 'P': return "0006 0636 3645 4544 4433 3303";
                case 'R': return "0006 0636 3645 4544 4433 3303 2340";
                case 'S': return "4536 3616 1605 0504 0413 1333 3342 4241 4130 3010 1001";
                case 'T': return "2026 0646";
                case 'V': return "0620 4620";
                case 'W': return "0610 1024 2430 3046";
                case 'Y': return "0623 2346 2320";
                default: return "";
            }
        }

        /// <summary>Where a word's strip lies: its cell and the part of that cell's height.</summary>
        public static Swatch Strip(string word, out float v0, out float v1)
        {
            int i = Mathf.Max(0, System.Array.IndexOf(words, word));
            v0 = (i % Rows) / (float)Rows;
            v1 = v0 + 1f / Rows;
            return cells[i / Rows];
        }

        /// <summary>Which sign cell a swatch is, from 0.</summary>
        public static int CellOf(Swatch s) { return System.Array.IndexOf(cells, s); }

        /// <summary>One point of a sign cell (u and v 0 to 1 across the cell's used part): dark old board, pale paint.</summary>
        public static Color Pixel(int cell, float u, float v)
        {
            u = Mathf.Clamp(u, 0f, 0.999f); v = Mathf.Clamp(v, 0f, 0.999f);
            int row = Mathf.Min(Rows - 1, (int)(v * Rows));
            float y = v * Rows - row;
            int i = cell * Rows + row;
            string word = words[i % words.Length];
            // In strip heights: the strip is about five long and one high.
            const float longSide = 5f;
            float x = u * longSide, ink = 0f;
            float wide = Mathf.Min(0.46f, (longSide - 0.4f) / word.Length - 0.15f), step = wide + 0.15f;
            float at = x - (longSide - (word.Length * step - 0.15f)) * 0.5f;
            int n = Mathf.FloorToInt(at / step);
            for (int k = n - 1; k <= n + 1; k++)
            {
                if (k < 0 || k >= word.Length) continue;
                string strokes = Strokes(word[k]);
                for (int s = 0; s + 3 < strokes.Length; s += 5)
                {
                    var a = new Vector2(k * step + (strokes[s] - '0') / 4f * wide, 0.19f + (strokes[s + 1] - '0') / 6f * 0.62f);
                    var b = new Vector2(k * step + (strokes[s + 2] - '0') / 4f * wide, 0.19f + (strokes[s + 3] - '0') / 6f * 0.62f);
                    var p = new Vector2(at, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                    ink = Mathf.Max(ink, Mathf.Clamp01(1f - ((p - Vector2.Lerp(a, b, t)).magnitude - 0.045f) / 0.06f));
                }
            }
            float grain = 0.88f + 0.22f * Noise.Value(x * 3f, y * 14f, i * 7 + 3);
            float chip = Noise.Value(x * 7f, y * 7f, i * 5 + 9);
            if (chip > 0.8f) ink *= 0.55f;
            float edge = Mathf.Min(Mathf.Min(y, 1f - y) / 0.07f, Mathf.Min(x, longSide - x) / 0.07f);
            var board = Palette.SignBoard * (grain * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(edge)));
            return Color.Lerp(board, Palette.SignLetters * (0.94f + 0.1f * grain), ink);
        }
    }
}
