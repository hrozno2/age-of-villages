using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Every window that opens during a match can be moved by its top edge and resized by the grip in its bottom right corner
    /// (owner, 26 Dec). Where the player put it is kept until the game closes; a double click on the top edge puts it back.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WindowFrame
    {
        const float Head = 40f, Slack = 4f, LeastWidth = 260f, LeastHeight = 140f, OnScreen = 60f;
        static readonly Dictionary<string, Rect> kept = new Dictionary<string, Rect>(); // in the panel's own units

        /// <summary>Makes the window movable and resizable; calling it again on the same element changes nothing.</summary>
        public static void Attach(VisualElement w)
        {
            if (w == null || w.Q("window-grip") != null) return;
            var grip = new VisualElement { name = "window-grip", pickingMode = PickingMode.Position, tooltip = "" };
            var g = grip.style;
            g.position = Position.Absolute; g.right = 0; g.bottom = 0; g.width = g.height = 20;
            grip.generateVisualContent += Draw;
            w.Add(grip);

            bool down = false, moving = false, sizing = false;
            Vector2 from = Vector2.zero;
            var start = new Rect();
            w.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                sizing = e.target == grip;
                if (!sizing && (w.WorldToLocal(e.position).y > Head || Busy(e.target as VisualElement, w))) return;
                if (e.clickCount == 2 && !sizing) { Reset(w); return; }
                down = true; moving = false; from = e.position; start = w.worldBound;
            });
            w.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!down) return;
                Vector2 by = (Vector2)e.position - from;
                if (!moving && by.magnitude < Slack) return;
                if (!moving) { moving = true; w.CapturePointer(e.pointerId); }
                var r = start;
                if (sizing) { r.width = Mathf.Max(LeastWidth, start.width + by.x); r.height = Mathf.Max(LeastHeight, start.height + by.y); }
                else r.position += by;
                Put(w, r);
                e.StopPropagation();
            });
            w.RegisterCallback<PointerUpEvent>(e => { down = moving = false; if (w.HasPointerCapture(e.pointerId)) w.ReleasePointer(e.pointerId); });
            w.RegisterCallback<PointerCaptureOutEvent>(_ => down = moving = false);
            // Opened again, or built again for a new match: back to where the player had it.
            w.RegisterCallback<GeometryChangedEvent>(e => { if (!down && e.oldRect.width <= 0f && kept.TryGetValue(w.name, out var r)) Put(w, r); });
        }

        // On something of its own to press or type in.
        static bool Busy(VisualElement e, VisualElement window)
        {
            for (; e != null && e != window; e = e.parent)
                if (e is Button || e is Scroller || e is TextField || e is Toggle || e is Slider || e is DropdownField) return true;
            return false;
        }

        static void Put(VisualElement w, Rect r)
        {
            var parent = w.parent;
            if (parent == null || w.panel == null) return;
            var screen = w.panel.visualTree.worldBound;
            if (!(screen.width > 0f)) return;
            r.width = Mathf.Min(r.width, screen.width); r.height = Mathf.Min(r.height, screen.height);
            r.x = Mathf.Clamp(r.x, screen.xMin + OnScreen - r.width, screen.xMax - OnScreen);
            r.y = Mathf.Clamp(r.y, screen.yMin, screen.yMax - Head);
            kept[w.name] = r;
            var at = parent.WorldToLocal(r.position);
            var s = w.style;
            s.position = Position.Absolute;
            s.left = at.x; s.top = at.y; s.right = s.bottom = StyleKeyword.Auto;
            s.marginLeft = s.marginTop = s.marginRight = s.marginBottom = 0;
            s.translate = new Translate(0, 0);
            s.width = r.width; s.height = r.height;
            s.maxWidth = s.maxHeight = StyleKeyword.None;
        }

        static void Reset(VisualElement w)
        {
            kept.Remove(w.name);
            var s = w.style;
            s.position = StyleKeyword.Null;
            s.left = s.top = s.right = s.bottom = s.width = s.height = s.maxWidth = s.maxHeight = StyleKeyword.Null;
            s.marginLeft = s.marginTop = s.marginRight = s.marginBottom = StyleKeyword.Null;
            s.translate = StyleKeyword.Null;
        }

        static void Draw(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            var p = ctx.painter2D;
            p.strokeColor = new Color(0.95f, 0.85f, 0.57f, 0.8f);
            p.lineWidth = 2f;
            for (int i = 1; i <= 3; i++)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMax - 4f, r.yMax - 5f * i));
                p.LineTo(new Vector2(r.xMax - 5f * i, r.yMax - 4f));
                p.Stroke();
            }
        }
    }
}
