using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A bone die drawn in code for the seed's Roll button; <see cref="Roll"/> shows a new face and gives it a turn.</summary>
    public sealed class DieIcon : VisualElement
    {
        int face = 5;
        float turn;

        public DieIcon()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("fe-die__icon");
            generateVisualContent += Paint;
        }

        public void Roll(int seed)
        {
            face = 1 + (int)((uint)seed % 6u);
            turn += 90f + (seed % 3) * 90f;
            style.rotate = new Rotate(new Angle(turn, AngleUnit.Degree));
            MarkDirtyRepaint();
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            float s = Mathf.Min(r.width, r.height);
            if (float.IsNaN(s) || s < 6f) return;
            var o = new Vector2(r.x + (r.width - s) * 0.5f, r.y + (r.height - s) * 0.5f);
            var p = ctx.painter2D;
            float rad = s * 0.2f;
            p.fillColor = new Color(0.12f, 0.07f, 0.03f, 0.6f);
            Rounded(p, o + new Vector2(s * 0.06f, s * 0.08f), s * 0.94f, rad);
            p.Fill();
            p.fillColor = new Color(0.95f, 0.9f, 0.78f);
            Rounded(p, o, s * 0.94f, rad);
            p.Fill();
            p.fillColor = new Color(0.22f, 0.12f, 0.06f);
            float d = s * 0.094f, a = s * 0.24f, m = s * 0.47f, b = s * 0.7f;
            foreach (var at in Pips(face, a, m, b))
            {
                p.BeginPath();
                p.Arc(o + at, d, 0f, 360f);
                p.Fill();
            }
        }

        static Vector2[] Pips(int face, float a, float m, float b)
        {
            switch (face)
            {
                case 1: return new[] { new Vector2(m, m) };
                case 2: return new[] { new Vector2(a, a), new Vector2(b, b) };
                case 3: return new[] { new Vector2(a, a), new Vector2(m, m), new Vector2(b, b) };
                case 4: return new[] { new Vector2(a, a), new Vector2(b, a), new Vector2(a, b), new Vector2(b, b) };
                case 6: return new[] { new Vector2(a, a), new Vector2(b, a), new Vector2(a, m), new Vector2(b, m), new Vector2(a, b), new Vector2(b, b) };
                default: return new[] { new Vector2(a, a), new Vector2(b, a), new Vector2(m, m), new Vector2(a, b), new Vector2(b, b) };
            }
        }

        static void Rounded(Painter2D p, Vector2 o, float s, float r)
        {
            p.BeginPath();
            p.MoveTo(o + new Vector2(r, 0));
            p.LineTo(o + new Vector2(s - r, 0));
            p.ArcTo(o + new Vector2(s, 0), o + new Vector2(s, r), r);
            p.LineTo(o + new Vector2(s, s - r));
            p.ArcTo(o + new Vector2(s, s), o + new Vector2(s - r, s), r);
            p.LineTo(o + new Vector2(r, s));
            p.ArcTo(o + new Vector2(0, s), o + new Vector2(0, s - r), r);
            p.LineTo(o + new Vector2(0, r));
            p.ArcTo(o, o + new Vector2(r, 0), r);
            p.ClosePath();
        }
    }
}
