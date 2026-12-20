using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The drawn part of the wood look (Wood.uss holds the rest): a wooden board's trim, a thin lit line inside its edge
    /// and a brass nail in each corner. <see cref="Nail"/> puts it behind a panel's content, once. Painted when the
    /// panel's size changes, never per frame. The menus use it, and the match's own cards (pause, end, loading, tutorial).
    /// </summary>
    public static class Wood
    {
        /// <summary>The shared class of a wooden board (Wood.uss).</summary>
        public const string Panel = "wood-panel";

        /// <summary>
        /// Makes the element a wooden board: the planks from the sheet, the nails from here, and (unless told not to)
        /// plain dark leather set into it, so text never stands on the grain.
        /// </summary>
        public static VisualElement Nail(VisualElement board, bool leather = true)
        {
            if (board == null) return null;
            board.AddToClassList(Panel);
            foreach (var child in board.Children()) if (child is WoodTrim) return child;
            var t = new WoodTrim();
            board.Insert(0, t);
            if (leather)
            {
                var inset = new VisualElement { name = "wood-inset", pickingMode = PickingMode.Ignore };
                inset.AddToClassList("wood-inset");
                board.Insert(0, inset);
            }
            return t;
        }

        /// <summary>"THE LONG TABLE" as "The long table": the menus write in normal letters. Text with any small letter is left alone.</summary>
        public static string Plain(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            foreach (char c in s) if (char.IsLower(c)) return s;
            var a = s.ToLowerInvariant().ToCharArray();
            a[0] = char.ToUpperInvariant(a[0]);
            return new string(a);
        }
    }

    /// <summary>The lit inner line and the four brass nails of a wooden board.</summary>
    public sealed class WoodTrim : VisualElement
    {
        public WoodTrim()
        {
            name = "wood-trim";
            pickingMode = PickingMode.Ignore;
            AddToClassList("wood-trim");
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            generateVisualContent += Paint;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 30f || r.height < 30f) return;
            var p = ctx.painter2D;
            p.lineJoin = LineJoin.Miter;
            p.lineWidth = 1f;
            p.strokeColor = new Color(0.62f, 0.43f, 0.23f, 0.75f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + 0.5f, r.yMin + 0.5f)); p.LineTo(new Vector2(r.xMax - 0.5f, r.yMin + 0.5f));
            p.LineTo(new Vector2(r.xMax - 0.5f, r.yMax - 0.5f)); p.LineTo(new Vector2(r.xMin + 0.5f, r.yMax - 0.5f));
            p.ClosePath(); p.Stroke();
            const float c = 9f;
            Head(p, new Vector2(r.xMin + c, r.yMin + c));
            Head(p, new Vector2(r.xMax - c, r.yMin + c));
            Head(p, new Vector2(r.xMax - c, r.yMax - c));
            Head(p, new Vector2(r.xMin + c, r.yMax - c));
        }

        /// <summary>One brass nail head, lit from the top left.</summary>
        public static void Head(Painter2D p, Vector2 c, float size = 4f)
        {
            Disc(p, c + new Vector2(0.6f, 1.2f), size + 0.8f, new Color(0.05f, 0.03f, 0.01f, 0.7f));
            Disc(p, c, size, new Color(0.65f, 0.48f, 0.20f));
            Disc(p, c + new Vector2(-0.4f, -0.4f), size * 0.68f, new Color(0.84f, 0.67f, 0.32f));
            Disc(p, c + new Vector2(-1f, -1.1f), size * 0.32f, new Color(0.98f, 0.90f, 0.67f));
        }

        static void Disc(Painter2D p, Vector2 c, float radius, Color colour)
        {
            p.fillColor = colour;
            p.BeginPath(); p.Arc(c, radius, 0f, 360f); p.Fill();
        }
    }
}
