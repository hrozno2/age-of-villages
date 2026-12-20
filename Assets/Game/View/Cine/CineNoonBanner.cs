using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// High noon declared (a HUD part): when the match's High noon begins, a bold banner comes down under the score
    /// header, between the side columns: "THE CLOCK STRIKES TWELVE", "HIGH NOON" in big letters between two rules in
    /// the noon colour, and a line saying what it means. It stamps in, holds and fades in about four seconds, takes
    /// no clicks and never stops the match (the bell is the audio's own High noon toll, which rings on the same
    /// tick). Read from the match itself; the small poster the Announcer used to show for High noon
    /// is replaced by this. Elements are made when the HUD is built.
    /// Match screen redesign: the middle of the screen is for a big fight, a fallen tower, a show-stopper and the end, so
    /// the banner is no longer drawn (<see cref="Drawn"/>): High noon is a line in the message list and a word under the
    /// clock. The part still keeps the moment, for what asks whether it was declared.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CineNoonBanner : IHudPart
    {
        public const float Seconds = 4.2f;
        /// <summary>Whether the banner is drawn over the middle of the screen.</summary>
        public static bool Drawn = false;
        const float InSeconds = 0.32f, OutSeconds = 0.7f;

        public static CineNoonBanner Current { get; private set; }

        VisualElement box, ruleTop, ruleBottom;
        Label kicker, title, sub;
        float shownAt = -1f;

        /// <summary>True while the banner is on screen (for tests).</summary>
        public bool Showing { get { return shownAt >= 0f; } }
        /// <summary>The banner's big words (for tests).</summary>
        public string Title { get { return title != null ? title.text : ""; } }
        /// <summary>How many times the banner came up since the HUD was built (for tests).</summary>
        public int Declared { get; private set; }

        public void Build(VisualElement root, MatchRunner runner)
        {
            Current = this;
            var old = root.Q("cine-noon");
            if (old != null) old.RemoveFromHierarchy();
            var region = root.Q("announce") ?? root.Q("hud") ?? root;
            var cream = new Color(0.96f, 0.9f, 0.78f);
            box = new VisualElement { name = "cine-noon", pickingMode = PickingMode.Ignore };
            var b = box.style;
            b.position = Position.Absolute;
            b.top = 72; b.left = 0; b.right = 0;
            b.alignItems = Align.Center;
            b.paddingTop = 8; b.paddingBottom = 10;
            b.backgroundColor = new Color(0.1f, 0.06f, 0.03f, 0.9f);
            b.display = DisplayStyle.None;
            ruleTop = Rule();
            box.Add(ruleTop);
            kicker = Line(13, HudArt.Noon, 5);
            kicker.style.marginTop = 7;
            box.Add(kicker);
            title = Line(60, cream, 12);
            title.style.marginTop = -4; title.style.marginBottom = -4;
            box.Add(title);
            sub = Line(14, new Color(cream.r, cream.g, cream.b, 0.85f), 1);
            sub.style.marginBottom = 8;
            sub.style.whiteSpace = WhiteSpace.Normal;
            box.Add(sub);
            ruleBottom = Rule();
            box.Add(ruleBottom);
            region.Add(box);
            shownAt = -1f;
            Declared = 0;
            this.runner = runner;
            seenMatch = null;
        }

        static VisualElement Rule()
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.height = 3;
            r.style.alignSelf = Align.Stretch;
            r.style.marginLeft = 18; r.style.marginRight = 18;
            r.style.backgroundColor = HudArt.Noon;
            return r;
        }

        static Label Line(int size, Color color, int spacing)
        {
            var l = new Label("") { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            l.style.letterSpacing = spacing;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.style.marginLeft = 0; l.style.marginRight = 0;
            return l;
        }

        MatchRunner runner;
        object seenMatch;
        bool noonWas;

        /// <summary>Declares on the tick High noon begins, read from the match itself (an event can be raised before
        /// this part is listening). A match that is loaded already at noon is not declared again.</summary>
        void Watch()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null) return;
            bool now = AgeOfVillages.Sim.LaneSystem.HighNoonSteps(m.State, m.Defs) > 0;
            if (!ReferenceEquals(m, seenMatch)) { seenMatch = m; noonWas = now; return; }
            if (now && !noonWas) Declare();
            noonWas = now;
        }

        /// <summary>Brings the banner up now (High noon began).</summary>
        public void Declare()
        {
            if (box == null) return;
            var text = CineData.File.text;
            kicker.text = (text.duelKicker ?? "").ToUpperInvariant();
            title.text = (text.duelTitle ?? "High noon").ToUpperInvariant();
            sub.text = text.noonLine ?? "";
            shownAt = Time.unscaledTime;
            Declared++;
            box.style.display = Drawn ? DisplayStyle.Flex : DisplayStyle.None;
            box.style.opacity = 0f;
        }

        public void Refresh()
        {
            if (box == null) return;
            Watch();
            if (shownAt < 0f) return;
            float t = Time.unscaledTime - shownAt;
            if (t >= Seconds)
            {
                shownAt = -1f;
                box.style.display = DisplayStyle.None;
                return;
            }
            // Stamped in (a little big, settling), held, faded out; the rules draw outward from the middle.
            float k = Mathf.Clamp01(t / InSeconds);
            float e = 1f - (1f - k) * (1f - k);
            float gone = Mathf.Clamp01((t - (Seconds - OutSeconds)) / OutSeconds);
            box.style.opacity = e * (1f - gone);
            float sc = Mathf.Lerp(1.35f, 1f, e);
            title.style.scale = new Scale(new Vector3(sc, sc, 1f));
            float wide = Mathf.Clamp01(t / 0.6f);
            var s = new Scale(new Vector3(wide, 1f, 1f));
            ruleTop.style.scale = s;
            ruleBottom.style.scale = s;
        }
    }
}
