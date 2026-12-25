using System.Globalization;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A play style's emblem (owner, 25 Dec): a small shield with waves in the three colours its town is painted in, and its
    /// own picture in the middle. On every building of that style, in the hover cards and in the picker; grey for a style
    /// the player did not take. Drawn in code, no image files.
    /// </summary>
    public sealed class StyleEmblem : VisualElement
    {
        const float Top = 0.05f, Left = 0.06f, Wide = 0.88f;
        const int Steps = 24;
        static Color Dark { get { return new Color32(27, 16, 10, 255); } }
        static Color Grey { get { return new Color32(150, 150, 150, 255); } }

        BoardBuild build;
        bool grey;
        Color[] colours;
        string[] glyph;

        public StyleEmblem(string cls)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("style-emblem");
            foreach (var c in cls.Split(' ')) if (c.Length > 0) AddToClassList(c);
            generateVisualContent += Draw;
        }

        /// <summary>The style shown (tests).</summary>
        public BoardBuild Build { get { return build; } }
        public bool IsGrey { get { return grey; } }

        /// <summary>Which style's emblem, and whether in grey; null hides it.</summary>
        public void Set(BoardBuild of, bool inGrey = false)
        {
            style.display = of != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (of == null || (of == build && inGrey == grey)) return;
            build = of; grey = inGrey;
            colours = PlaceholderModels.LookColours(of.look);
            for (int i = 0; i < colours.Length && grey; i++) { float g = (colours[i].r + colours[i].g + colours[i].b) * 0.2f; colours[i] = new Color(g, g, g); }
            glyph = Glyph(of.id).Split(';');
            MarkDirtyRepaint();
        }

        static float Bottom(float x) { return 0.97f - 0.45f * Mathf.Pow(Mathf.Abs((x - 0.5f) / 0.44f), 2.6f); }

        // The edge above band k at x, kept inside the shield.
        static float Edge(int k, float x)
        {
            if (k == 0) return Top;
            return k == 4 ? Bottom(x) : Mathf.Clamp(Top + 0.23f * k + 0.035f * Mathf.Sin((x * 2f + k * 0.35f) * Mathf.PI * 2f), Top, Bottom(x));
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (build == null || s <= 1f) return;
            var o = new Vector2(r.x + (r.width - s) * 0.5f, r.y + (r.height - s) * 0.5f);
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            for (int k = 0; k < 4; k++)
            {
                p.fillColor = colours[k % colours.Length];
                Outline(p, o, s, k, k + 1);
                p.Fill();
            }
            Outline(p, o, s, 0, 4);
            p.strokeColor = Dark; p.lineWidth = s * 0.09f; p.Stroke();
            p.strokeColor = grey ? Grey : HudArt.Brass; p.lineWidth = Mathf.Max(1f, s * 0.04f); p.Stroke();
            p.fillColor = Dark;
            p.BeginPath(); p.Arc(o + new Vector2(0.5f, 0.47f) * s, 0.315f * s, 0f, 360f); p.Fill();
            foreach (var part in glyph) Part(p, part, o + new Vector2(0.275f, 0.245f) * s, 0.45f * s);
        }

        static void Outline(Painter2D p, Vector2 o, float s, int above, int below)
        {
            p.BeginPath();
            for (int i = 0; i <= Steps; i++)
            {
                float x = Left + Wide * i / Steps;
                var at = o + new Vector2(x, Edge(above, x)) * s;
                if (i == 0) p.MoveTo(at); else p.LineTo(at);
            }
            for (int i = Steps; i >= 0; i--) { float x = Left + Wide * i / Steps; p.LineTo(o + new Vector2(x, Edge(below, x)) * s); }
            p.ClosePath();
        }

        // One stroke of the picture, in hundredths: F and K filled shapes, L and M lines, D and X dots, O a ring (K, M, X in the dark of the middle).
        void Part(Painter2D p, string part, Vector2 o, float s)
        {
            var w = part.Split(' ');
            char kind = w[0][0];
            var ink = kind == 'K' || kind == 'M' || kind == 'X' ? Dark : grey ? Grey : HudArt.Cream;
            p.fillColor = ink; p.strokeColor = ink; p.lineWidth = Mathf.Max(1f, s * 0.085f);
            float N(int i) { return float.Parse(w[i], CultureInfo.InvariantCulture) * 0.01f * s; }
            p.BeginPath();
            if (kind == 'D' || kind == 'X' || kind == 'O') p.Arc(o + new Vector2(N(1), N(2)), N(3), 0f, 360f);
            else
            {
                p.MoveTo(o + new Vector2(N(1), N(2)));
                for (int i = 3; i + 1 < w.Length; i += 2) p.LineTo(o + new Vector2(N(i), N(i + 1)));
            }
            if (kind == 'L' || kind == 'M' || kind == 'O') p.Stroke();
            else { p.ClosePath(); p.Fill(); }
        }

        /// <summary>Each style's picture; a plain dot for one without.</summary>
        public static string Glyph(string id)
        {
            switch (id)
            {
                case "ironhorse": return "F 10 40 16 26 21 20 26 26 32 40 32 70 10 70;F 8 75 34 75 34 88 8 88;F 38 30 44 14 50 7 56 14 62 30 62 70 38 70;F 37 75 63 75 63 88 37 88;F 68 40 74 26 79 20 84 26 90 40 90 70 68 70;F 66 75 92 75 92 88 66 88";
                case "openrange": return "L 48 88 41 62 45 36 62 22 79 36 83 62 76 88;L 6 36 28 36;L 2 56 24 56;L 8 76 28 76";
                case "medicineshow": return "F 36 8 64 8 64 36 92 36 92 64 64 64 64 92 36 92 36 64 8 64 8 36 36 36";
                case "brawlpit": return "F 12 22 29 18 29 48 12 48;F 32 14 48 14 48 48 32 48;F 51 14 67 14 67 48 51 48;F 70 18 86 22 86 48 70 48;F 12 51 88 51 88 70 74 88 30 88 12 72;M 14 64 56 64 60 52";
                case "scrapyard": return "F 50 4 59 28 83 17 72 41 96 50 72 59 83 83 59 72 50 96 41 72 17 83 28 59 4 50 28 41 17 17 41 28;X 50 50 11";
                case "wildhunt": return "D 50 68 22;D 17 46 11;D 37 24 12;D 63 24 12;D 83 46 11";
                case "heartwood": return "D 50 28 23;D 28 44 18;D 72 44 18;D 50 48 18;F 44 50 56 50 60 94 40 94";
                case "longshot": return "O 50 50 30;L 50 6 50 34;L 50 66 50 94;L 6 50 34 50;L 66 50 94 50;D 50 50 7";
                case "windriders": return "F 34 94 40 64 24 70 10 58 32 30 42 20 46 5 57 18 78 34 90 62 88 94;X 43 36 5";
                case "deeproad": return "L 12 90 12 48 25 22 50 11 75 22 88 48 88 90;F 50 32 72 58 59 58 59 90 41 90 41 58 28 58";
                case "frozenwall": return "F 8 90 8 18 26 18 26 32 41 32 41 18 59 18 59 32 74 32 74 18 92 18 92 90;K 43 42 57 42 57 54 69 54 69 68 57 68 57 80 43 80 43 68 31 68 31 54 43 54";
                case "longwinter": return "L 50 50 88 72;L 72 63 87 59;L 72 63 76 77;L 50 50 50 94;L 50 76 60 86;L 50 76 39 86;L 50 50 11 72;L 27 63 23 77;L 27 63 12 59;L 50 50 11 28;L 27 37 12 40;L 27 37 23 22;L 50 50 49 6;L 49 24 39 13;L 49 24 60 13;L 50 50 88 28;L 72 37 76 22;L 72 37 87 40";
                case "stormspire": return "F 60 3 20 55 45 55 36 97 80 40 54 40";
                case "brightgrid": return "F 50 5 88 18 84 60 50 96 16 60 12 18;K 50 26 65 48 50 72 35 48";
                case "walkinglight": return "D 14 82 10;L 14 66 24 36 46 24 64 36 72 54;F 54 56 92 50 78 90";
                case "blackkettle": return "F 14 46 86 46 82 74 66 90 34 90 18 74;F 6 36 94 36 94 46 6 46;D 34 22 8;D 55 12 9;D 70 25 6;L 28 88 22 96;L 72 88 78 96";
                case "crookedcourt": return "D 50 40 35;F 32 62 68 62 66 92 34 92;X 36 42 10;X 64 42 10;K 50 54 56 65 44 65;M 44 78 44 92;M 56 78 56 92";
                case "nightmarket": return "F 20 88 20 40 31 18 50 9 69 18 80 40 80 88;F 8 88 92 88 92 97 8 97;X 50 48 21;D 50 48 14";
                default: return "D 50 50 30";
            }
        }
    }
}
