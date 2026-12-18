using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD theme round: the one visual language of the match HUD, the parts that need code. HudSkin.uss holds the
    /// colours, the type and spacing scales, the three panel frames and every hover, press and disabled state; this puts
    /// the drawn trim on the frames (<see cref="FrameTrim"/>: brass corner brackets on wood, an ink rule on paper, a
    /// stitch on leather), marks the HUD still on the Low graphics preset (no transitions, no pulses), and runs the
    /// small motions: a panel easing in when it opens (<see cref="Enter"/>) and a short pulse class (<see cref="Pulse"/>).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class HudSkin
    {
        /// <summary>On #hud for the Low graphics preset: HudSkin.uss turns every transition and pulse off.</summary>
        public const string StillClass = "hud--still";
        public const string EnterClass = "hud-enter";

        static bool still;

        /// <summary>True on the Low graphics preset (read when the HUD binds).</summary>
        public static bool Still { get { return still; } }

        /// <summary>Marks the HUD still or moving by the graphics preset and puts the trim on its frames.</summary>
        public static void Apply(VisualElement root)
        {
            if (root == null) return;
            var hud = root.Q("hud") ?? root;
            still = GraphicsQuality.Current == GraphicsQuality.Level.Low;
            hud.EnableInClassList(StillClass, still);
            Trim(hud.Q("roster-mount"), FrameTrim.Kind.Leather);
            Trim(hud.Q("score-header"), FrameTrim.Kind.Wood);
            Trim(hud.Q("minimap"), FrameTrim.Kind.Wood);
            Trim(hud.Q("army-header"), FrameTrim.Kind.Wood);
            Trim(hud.Q("resource-strip"), FrameTrim.Kind.Wood);
            Trim(hud.Q("build-bar"), FrameTrim.Kind.Wood);
            Trim(hud.Q("shop-panel"), FrameTrim.Kind.Paper);
            Trim(hud.Q("info-card"), FrameTrim.Kind.Paper);
            Trim(hud.Q("hero-panel"), FrameTrim.Kind.Leather);
            Trim(hud.Q(PathPicker.RegionName), FrameTrim.Kind.Wood);
        }

        /// <summary>Puts one trim on the frame (once; a second call changes nothing).</summary>
        public static void Trim(VisualElement frame, FrameTrim.Kind kind)
        {
            if (frame == null) return;
            foreach (var child in frame.Children()) if (child is FrameTrim) return;
            frame.Add(new FrameTrim(kind));
        }

        /// <summary>Eases a panel in that has just been shown: it starts a little lower and clear, and settles.</summary>
        public static void Enter(VisualElement panel)
        {
            if (panel == null || still) return;
            panel.AddToClassList(EnterClass);
            panel.schedule.Execute(() => panel.RemoveFromClassList(EnterClass)).StartingIn(16);
        }

        /// <summary>Adds the class for a moment (a pulse the stylesheet animates by transition), then takes it off.</summary>
        public static void Pulse(VisualElement e, string cls, long ms = 650)
        {
            if (e == null || still) return;
            e.AddToClassList(cls);
            e.schedule.Execute(() => e.RemoveFromClassList(cls)).StartingIn(ms);
        }

        // Number strings, made once each (the resource bar's pops ask for the same few again and again).
        static readonly Dictionary<int, string> signed = new Dictionary<int, string>();

        /// <summary>"+25" or "−100" (a true minus sign), cached.</summary>
        public static string Signed(int n)
        {
            if (signed.TryGetValue(n, out var s)) return s;
            s = n >= 0 ? "+" + n : "−" + (-n);
            if (signed.Count < 4096) signed[n] = s;
            return s;
        }
    }

    /// <summary>
    /// The drawn trim inside a panel frame, filling its padding box and taking no pointer: on wood four brass corner
    /// brackets with a rivet each, on paper a fine ink rule inset from the edge with small corner ticks, on leather a
    /// stitch line all round. Drawn with Painter2D only when the panel's size changes.
    /// </summary>
    public sealed class FrameTrim : VisualElement
    {
        public enum Kind { Wood, Paper, Leather }

        static readonly Color Brass = new Color(0.86f, 0.69f, 0.33f, 1f), BrassDark = new Color(0.42f, 0.30f, 0.12f, 1f);
        static readonly Color Ink = new Color(0.36f, 0.25f, 0.15f, 0.55f), Stitch = new Color(0.85f, 0.70f, 0.46f, 0.45f);

        readonly Kind kind;

        public FrameTrim(Kind kind)
        {
            this.kind = kind;
            pickingMode = PickingMode.Ignore;
            AddToClassList("frame-trim");
            AddToClassList("frame-trim--" + kind.ToString().ToLowerInvariant());
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width < 24f || r.height < 18f) return;
            var p = ctx.painter2D;
            switch (kind)
            {
                case Kind.Wood: Brackets(p, r); break;
                case Kind.Paper: Rule(p, r); break;
                default: Stitches(p, r); break;
            }
        }

        static void Brackets(Painter2D p, Rect r)
        {
            float arm = Mathf.Min(14f, Mathf.Min(r.width, r.height) * 0.3f), w = 2.5f, i = 1.5f;
            for (int c = 0; c < 4; c++)
            {
                float x = c % 2 == 0 ? r.xMin + i : r.xMax - i, y = c < 2 ? r.yMin + i : r.yMax - i;
                float dx = c % 2 == 0 ? 1f : -1f, dy = c < 2 ? 1f : -1f;
                // A dark under-stroke, then the brass on it, so the bracket reads on light and dark wood.
                p.lineCap = LineCap.Butt; p.lineJoin = LineJoin.Miter;
                p.strokeColor = BrassDark; p.lineWidth = w + 1.5f;
                p.BeginPath(); p.MoveTo(new Vector2(x + dx * arm, y)); p.LineTo(new Vector2(x, y)); p.LineTo(new Vector2(x, y + dy * arm)); p.Stroke();
                p.strokeColor = Brass; p.lineWidth = w;
                p.BeginPath(); p.MoveTo(new Vector2(x + dx * arm, y)); p.LineTo(new Vector2(x, y)); p.LineTo(new Vector2(x, y + dy * arm)); p.Stroke();
                p.fillColor = Brass;
                p.BeginPath(); p.Arc(new Vector2(x + dx * 4.5f, y + dy * 4.5f), 1.6f, 0f, 360f); p.Fill();
            }
        }

        static void Rule(Painter2D p, Rect r)
        {
            float i = 4f;
            p.strokeColor = Ink; p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + i, r.yMin + i)); p.LineTo(new Vector2(r.xMax - i, r.yMin + i));
            p.LineTo(new Vector2(r.xMax - i, r.yMax - i)); p.LineTo(new Vector2(r.xMin + i, r.yMax - i));
            p.ClosePath();
            p.Stroke();
            p.fillColor = new Color(Ink.r, Ink.g, Ink.b, 0.9f);
            for (int c = 0; c < 4; c++)
            {
                float x = c % 2 == 0 ? r.xMin + i : r.xMax - i, y = c < 2 ? r.yMin + i : r.yMax - i;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y - 3f)); p.LineTo(new Vector2(x + 3f, y)); p.LineTo(new Vector2(x, y + 3f)); p.LineTo(new Vector2(x - 3f, y));
                p.ClosePath();
                p.Fill();
            }
        }

        static void Stitches(Painter2D p, Rect r)
        {
            float i = 3.5f, dash = 4f, gap = 3f;
            p.strokeColor = Stitch; p.lineWidth = 1.2f; p.lineCap = LineCap.Round;
            p.BeginPath();
            Dashes(p, new Vector2(r.xMin + i, r.yMin + i), new Vector2(r.xMax - i, r.yMin + i), dash, gap);
            Dashes(p, new Vector2(r.xMax - i, r.yMin + i), new Vector2(r.xMax - i, r.yMax - i), dash, gap);
            Dashes(p, new Vector2(r.xMax - i, r.yMax - i), new Vector2(r.xMin + i, r.yMax - i), dash, gap);
            Dashes(p, new Vector2(r.xMin + i, r.yMax - i), new Vector2(r.xMin + i, r.yMin + i), dash, gap);
            p.Stroke();
        }

        static void Dashes(Painter2D p, Vector2 a, Vector2 b, float dash, float gap)
        {
            float len = Vector2.Distance(a, b);
            if (len <= 0f) return;
            var dir = (b - a) / len;
            for (float t = 0f; t < len; t += dash + gap)
            {
                p.MoveTo(a + dir * t);
                p.LineTo(a + dir * Mathf.Min(len, t + dash));
            }
        }
    }
}
