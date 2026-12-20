using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD theme round: the one visual language of the match HUD, the parts that need code. Theme.uss holds the
    /// colours and the type, spacing and corner scales, HudSkin.uss the three panel frames and the HUD's states; this puts
    /// the drawn trim on the frames (<see cref="FrameTrim"/>: an inner line, a sheen and brass corner brackets on wood,
    /// an ink rule on paper, a stitch on leather), stitches the leather buttons (<see cref="Stitch"/>), makes the
    /// ornament rule (<see cref="OrnamentRule"/>), marks the HUD still on the Low graphics preset (no transitions, no pulses), and runs the
    /// small motions: a panel easing in when it opens (<see cref="Enter"/>) and a short pulse class (<see cref="Pulse"/>).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class HudSkin
    {
        /// <summary>On #hud for the Low graphics preset: HudSkin.uss turns every transition and pulse off.</summary>
        public const string StillClass = "hud--still";
        public const string EnterClass = "hud-enter";

        // The panels with a wood frame (what is inside one is leather, and draws no frame of its own).
        static readonly string[] Planks =
        {
            "score-header", "minimap", "resource-strip", "build-dock", "army-column", "shop-panel", "hero-panel",
            "town-drawer", "team-calls", "stats-board", "town-plan", "scoreboard", "hover-card", PathPicker.RegionName,
        };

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
            // One frame for every panel of the match screen: dark planks with a brass nail in each corner.
            foreach (var name in Planks) Trim(hud.Q(name), FrameTrim.Kind.Nails);
        }

        /// <summary>Puts one trim on the frame (once; a second call changes nothing).</summary>
        public static void Trim(VisualElement frame, FrameTrim.Kind kind)
        {
            if (frame == null) return;
            foreach (var child in frame.Children()) if (child is FrameTrim) return;
            frame.Add(new FrameTrim(kind));
        }

        /// <summary>The stitch of a leather button (the menus' and the pause menu's), once.</summary>
        /// Drawn by the button itself: a text element with a child stops measuring its own text, so a trim child
        /// collapses the button to its padding and the label wraps one letter a line.
        public static void Stitch(VisualElement button)
        {
            if (button == null || button.ClassListContains(StitchedClass)) return;
            button.AddToClassList(StitchedClass);
            button.generateVisualContent += FrameTrim.DrawStitch;
        }

        const string StitchedClass = "stitched";

        /// <summary>A rule with a diamond at its middle, for under a card's title. It keeps the plain rule's class.</summary>
        public static VisualElement OrnamentRule()
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.AddToClassList("info-card__rule");
            r.AddToClassList("rule-ornament");
            r.Add(new FrameTrim(FrameTrim.Kind.Divider));
            return r;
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
    /// The drawn trim inside a panel frame, filling its padding box and taking no pointer: on wood a dark line inside
    /// the brass edge, a faint sheen along the top, a shade along the bottom and four brass corner brackets with a rivet
    /// each; on paper a fine ink rule inset from the edge with small corner ticks; on leather a stitch line all round;
    /// as a divider, a rule with a diamond at its middle. Drawn with Painter2D only when the frame's size changes.
    /// </summary>
    public sealed class FrameTrim : VisualElement
    {
        public enum Kind { Wood, Paper, Leather, Divider, Nails }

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

        /// <summary>The leather stitch, drawn inside the border of whatever element is being painted.</summary>
        public static void DrawStitch(MeshGenerationContext ctx)
        {
            var e = ctx.visualElement;
            if (e == null) return;
            float bl = e.resolvedStyle.borderLeftWidth, bt = e.resolvedStyle.borderTopWidth;
            var r = new Rect(bl, bt, e.layout.width - bl - e.resolvedStyle.borderRightWidth, e.layout.height - bt - e.resolvedStyle.borderBottomWidth);
            if (float.IsNaN(r.width) || r.width < 24f || r.height < 18f) return;
            Stitches(ctx.painter2D, r);
        }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width < 24f || r.height < (kind == Kind.Divider ? 6f : 18f)) return;
            var p = ctx.painter2D;
            switch (kind)
            {
                case Kind.Wood: Depth(p, r); Brackets(p, r); break;
                case Kind.Nails: Depth(p, r); Nails(p, r); break;
                case Kind.Divider: Divider(p, r); break;
                case Kind.Paper: Rule(p, r); break;
                default: Stitches(p, r); break;
            }
        }

        // The plank's depth: light catching the top edge, shade gathering at the bottom, and a dark line just inside
        // the brass edge. A few flat bands each, a pixel or two high, so it costs a handful of quads per panel.
        static void Depth(Painter2D p, Rect r)
        {
            Band(p, r.xMin, r.yMin, r.width, 2f, new Color(1f, 0.93f, 0.78f, 0.07f));
            Band(p, r.xMin, r.yMin + 2f, r.width, 2f, new Color(1f, 0.93f, 0.78f, 0.03f));
            Band(p, r.xMin, r.yMax - 6f, r.width, 2f, new Color(0f, 0f, 0f, 0.06f));
            Band(p, r.xMin, r.yMax - 4f, r.width, 2f, new Color(0f, 0f, 0f, 0.11f));
            Band(p, r.xMin, r.yMax - 2f, r.width, 2f, new Color(0f, 0f, 0f, 0.17f));
            p.strokeColor = new Color(0.04f, 0.02f, 0.01f, 0.6f); p.lineWidth = 1f; p.lineJoin = LineJoin.Miter;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + 0.5f, r.yMin + 0.5f)); p.LineTo(new Vector2(r.xMax - 0.5f, r.yMin + 0.5f));
            p.LineTo(new Vector2(r.xMax - 0.5f, r.yMax - 0.5f)); p.LineTo(new Vector2(r.xMin + 0.5f, r.yMax - 0.5f));
            p.ClosePath();
            p.Stroke();
        }

        static void Band(Painter2D p, float x, float y, float w, float h, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
            p.ClosePath();
            p.Fill();
        }

        // A rule across the middle, broken at the centre for a diamond, with a small diamond closing each end.
        static void Divider(Painter2D p, Rect r)
        {
            float y = r.center.y, cx = r.center.x, half = Mathf.Min(r.width * 0.5f - 4f, 240f), gap = 10f;
            var ink = new Color(Ink.r, Ink.g, Ink.b, 0.8f);
            p.strokeColor = ink; p.lineWidth = 1.2f; p.lineCap = LineCap.Butt;
            p.BeginPath();
            p.MoveTo(new Vector2(cx - half, y)); p.LineTo(new Vector2(cx - gap, y));
            p.MoveTo(new Vector2(cx + gap, y)); p.LineTo(new Vector2(cx + half, y));
            p.Stroke();
            p.fillColor = ink;
            Diamond(p, cx, y, Mathf.Min(4.5f, r.height * 0.5f));
            Diamond(p, cx - half, y, 2.2f);
            Diamond(p, cx + half, y, 2.2f);
        }

        static void Diamond(Painter2D p, float x, float y, float s)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x, y - s)); p.LineTo(new Vector2(x + s, y)); p.LineTo(new Vector2(x, y + s)); p.LineTo(new Vector2(x - s, y));
            p.ClosePath();
            p.Fill();
        }

        // A domed brass nail in each corner: its shadow, the head, and the light on it.
        static void Nails(Painter2D p, Rect r)
        {
            const float i = 6f, size = 2.6f;
            for (int c = 0; c < 4; c++)
            {
                float x = c % 2 == 0 ? r.xMin + i : r.xMax - i, y = c < 2 ? r.yMin + i : r.yMax - i;
                Dot(p, x + 0.5f, y + 1f, size + 1.1f, new Color(0f, 0f, 0f, 0.55f));
                Dot(p, x, y, size, BrassDark);
                Dot(p, x - 0.3f, y - 0.4f, size - 0.6f, Brass);
                Dot(p, x - 0.8f, y - 0.9f, 0.8f, new Color(1f, 0.95f, 0.78f, 1f));
            }
        }

        static void Dot(Painter2D p, float x, float y, float radius, Color c)
        {
            p.fillColor = c;
            p.BeginPath(); p.Arc(new Vector2(x, y), radius, 0f, 360f); p.Fill();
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
