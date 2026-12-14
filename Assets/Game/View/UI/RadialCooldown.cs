using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A cooldown sweep over an ability icon: the remaining part of the cooldown as a dark wedge from twelve o'clock,
    /// drawn with Painter2D. The fraction is quantised to 60 steps, so it repaints at most 60 times per cooldown.
    /// </summary>
    public sealed class RadialCooldown : VisualElement
    {
        const int Steps = 60;
        int shownStep = -1;
        float fraction;

        public RadialCooldown()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("radial-cooldown");
            generateVisualContent += Draw;
        }

        /// <summary>The part of the cooldown still to run, 0 (ready) to 1 (just cast).</summary>
        public void SetRemaining(float remaining)
        {
            int step = Mathf.Clamp(Mathf.CeilToInt(Mathf.Clamp01(remaining) * Steps), 0, Steps);
            if (step == shownStep) return;
            shownStep = step;
            fraction = step / (float)Steps;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (fraction <= 0f) return;
            var r = contentRect;
            if (r.width <= 0f || r.height <= 0f) return;
            var c = r.center;
            float radius = Mathf.Max(r.width, r.height) * 0.75f; // past the corners; the element clips the square
            var p = ctx.painter2D;
            p.fillColor = new Color(0.07f, 0.04f, 0.02f, 0.72f);
            p.BeginPath();
            p.MoveTo(c);
            if (fraction >= 1f) p.Arc(c, radius, 0f, 360f);
            else p.Arc(c, radius, -90f, -90f + 360f * fraction);
            p.ClosePath();
            p.Fill();
        }
    }
}
