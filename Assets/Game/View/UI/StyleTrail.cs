using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The play style board's ground (BuildBoardHud): a desert drawn like an old map, the trails that run across it and the
    /// stops on them. The board says where, in its own units; a new page's trail grows from its start once.
    /// </summary>
    public sealed class StyleTrail : VisualElement
    {
        /// <summary>How a stop looks: still ahead, the one to choose at now, or behind you.</summary>
        public enum Stop { Ahead, Now, Passed }

        const float GrowSeconds = 0.6f, Bend = 14; // points drawn between two of a way's own

        static readonly Color Sky = Hex(0xF3E3BC), Sun = Hex(0xF6C667), Far = Hex(0xDDAE78), Near = Hex(0xC98E5A), Sand = Hex(0xEBD3A0), Dune = Hex(0xE3C68D),
            Low = Hex(0xDABA7F), Edge = Hex(0xC39B62), Track = Hex(0xFAEDCB), Ink = Hex(0x3A2414), Walked = Hex(0xA8421F), Brass = Hex(0xE9B949), Cactus = Hex(0x7E8B55);

        readonly List<(List<Vector2> points, bool walked)> ways = new List<(List<Vector2>, bool)>();
        readonly List<(Vector2 at, Stop look)> stops = new List<(Vector2, Stop)>();
        float started;

        public StyleTrail()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("style-trail");
            generateVisualContent += Draw;
        }

        /// <summary>An empty desert, and the time the next trail starts to grow.</summary>
        public void Wipe()
        {
            ways.Clear(); stops.Clear();
            started = HudSkin.Still ? -GrowSeconds : Time.unscaledTime;
            MarkDirtyRepaint();
            schedule.Execute(MarkDirtyRepaint).Every(16).Until(() => Grown >= 1f);
        }

        float Grown { get { return Mathf.Clamp01((Time.unscaledTime - started) / GrowSeconds); } }

        /// <summary>A trail through these points, one bend after the other.</summary>
        public void Way(bool walked, params Vector2[] through)
        {
            var line = new List<Vector2>();
            for (int i = 0; i + 1 < through.Length; i++)
            {
                Vector2 a = through[Mathf.Max(0, i - 1)], b = through[i], c = through[i + 1], d = through[Mathf.Min(through.Length - 1, i + 2)];
                for (int k = 0; k < Bend; k++)
                {
                    float t = k / Bend;
                    line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }
            line.Add(through[through.Length - 1]);
            ways.Add((line, walked));
        }

        public void Mark(Vector2 at, Stop look) { stops.Add((at, look)); }

        void Draw(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float w = contentRect.width, h = contentRect.height;
            if (!(w > 0f) || !(h > 0f)) return;
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;

            // The land: a pale sky, the sun, two rows of mesas and the sand in three long dunes.
            Shape(p, Sky, V(0, 0), V(w, 0), V(w, 80), V(0, 80));
            Dot(p, V(w * 0.71f, 48), 22, Sun);
            Mesa(p, Far, w * 0.50f, 74, 150, 26); Mesa(p, Far, w * 0.82f, 74, 210, 34); Mesa(p, Far, w * 0.05f, 74, 170, 22);
            Mesa(p, Near, w * 0.62f, 76, 74, 32); Mesa(p, Near, w * 0.93f, 76, 96, 24);
            Hill(p, Sand, w, h, 72, 5); Hill(p, Dune, w, h, h * 0.52f, 15); Hill(p, Low, w, h, h * 0.84f, -13);

            float grown = Grown;
            foreach (var (points, walked) in ways)
            {
                int end = Mathf.CeilToInt((points.Count - 1) * grown);
                Line(p, points, end, 21, Edge); Line(p, points, end, 16, Track);
                if (walked) Line(p, points, end, 5, Walked);
                else
                    for (int i = 0; i + 1 <= end; i += 3) { p.strokeColor = Ink; p.lineWidth = 3; p.BeginPath(); p.MoveTo(points[i]); p.LineTo(points[i + 1]); p.Stroke(); }
            }
            foreach (var (at, look) in stops)
            {
                if (look == Stop.Now) Dot(p, at, 23, Track);
                Dot(p, at, look == Stop.Now ? 18 : 15, Ink);
                Dot(p, at, look == Stop.Now ? 14 : 11, look == Stop.Ahead ? Track : look == Stop.Now ? Brass : Walked);
                if (look != Stop.Passed) continue;
                p.strokeColor = Track; p.lineWidth = 3.5f; // a tick: this one is chosen
                p.BeginPath(); p.MoveTo(at + V(-5, 0)); p.LineTo(at + V(-1, 4.5f)); p.LineTo(at + V(6, -5)); p.Stroke();
            }
        }

        /// <summary>A cactus of the board's ground, wherever a page has room for one.</summary>
        public static VisualElement Plant(float size)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = size; e.style.height = size;
            e.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.strokeColor = Cactus; p.lineWidth = size * 0.17f;
                p.BeginPath(); p.MoveTo(V(0.5f, 0.95f) * size); p.LineTo(V(0.5f, 0.12f) * size); p.Stroke();
                p.lineWidth = size * 0.12f;
                p.BeginPath(); p.MoveTo(V(0.5f, 0.66f) * size); p.LineTo(V(0.2f, 0.6f) * size); p.LineTo(V(0.2f, 0.36f) * size); p.Stroke();
                p.BeginPath(); p.MoveTo(V(0.5f, 0.54f) * size); p.LineTo(V(0.8f, 0.48f) * size); p.LineTo(V(0.8f, 0.26f) * size); p.Stroke();
            };
            return e;
        }

        static void Line(Painter2D p, List<Vector2> points, int end, float width, Color c)
        {
            if (end < 1) return;
            p.strokeColor = c; p.lineWidth = width;
            p.BeginPath(); p.MoveTo(points[0]);
            for (int i = 1; i <= end; i++) p.LineTo(points[i]);
            p.Stroke();
        }

        static void Dot(Painter2D p, Vector2 at, float radius, Color c) { p.fillColor = c; p.BeginPath(); p.Arc(at, radius, 0f, 360f); p.Fill(); }

        static void Mesa(Painter2D p, Color c, float x, float foot, float wide, float tall)
        {
            Shape(p, c, V(x - wide * 0.5f, foot), V(x - wide * 0.36f, foot - tall * 0.45f), V(x - wide * 0.31f, foot - tall), V(x + wide * 0.27f, foot - tall), V(x + wide * 0.33f, foot - tall * 0.5f), V(x + wide * 0.5f, foot));
        }

        // Sand from this height down to the foot, its edge a long wave.
        static void Hill(Painter2D p, Color c, float w, float h, float top, float wave)
        {
            p.fillColor = c; p.BeginPath(); p.MoveTo(V(0, top));
            p.BezierCurveTo(V(w * 0.3f, top - wave * 2f), V(w * 0.6f, top + wave * 2f), V(w, top - wave * 0.4f));
            p.LineTo(V(w, h)); p.LineTo(V(0, h)); p.ClosePath(); p.Fill();
        }

        static void Shape(Painter2D p, Color c, params Vector2[] at)
        {
            p.fillColor = c; p.BeginPath(); p.MoveTo(at[0]);
            for (int i = 1; i < at.Length; i++) p.LineTo(at[i]);
            p.ClosePath(); p.Fill();
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        static Color Hex(int rgb) { return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255); }
    }
}
