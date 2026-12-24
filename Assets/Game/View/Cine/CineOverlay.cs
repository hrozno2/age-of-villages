using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// What the scenes draw over the picture: the letterbox bars, a white flash, the skip hint, and the text cards in
    /// the game's Western type treatment (wide-set capitals with brass kickers and diamond rules, a paper name plate,
    /// italic subtitle lines, the High noon clock, the campaign leader card with a portrait painted in code, and the
    /// territory card with its stamp). One UIDocument in the HUD's panel (or its own when there is no HUD), drawn
    /// above everything; hidden (display none) and costing nothing while no scene plays. Built once; per frame only
    /// opacities, sizes and already-made strings change.
    /// </summary>
    public sealed class CineOverlay
    {
        public static readonly Color Cream = new Color(0.957f, 0.906f, 0.792f);
        public static readonly Color Brass = new Color(0.79f, 0.63f, 0.26f);
        public static readonly Color Ink = new Color(0.2f, 0.12f, 0.07f);
        public static readonly Color Paper = new Color(0.91f, 0.84f, 0.67f);
        static readonly Color Shade = new Color(0.04f, 0.025f, 0.015f, 0.55f);

        public sealed class Card
        {
            public VisualElement Box;
            public Label Kicker, Title, Sub, Quote, Stamp;
            public Painted Art;
        }

        public enum Style { None, Title, Lower, Name, Line, Clock, Leader, Territory }

        readonly UIDocument document;
        public readonly VisualElement Root;
        readonly VisualElement top, bottom, flash, frame;
        readonly Label skip;
        readonly Card[] cards = new Card[8];
        Style shown = Style.None;

        /// <summary>The style of the card on screen now (None when no card shows), for tests.</summary>
        public Style Showing { get { return shown; } }

        /// <summary>The words of the card on screen now ("" when none), for tests.</summary>
        public string ShowingTitle { get { var c = cards[(int)shown]; return c != null && c.Title != null ? c.Title.text : ""; } }

        public bool Visible { get; private set; }

        public CineOverlay(Transform parent)
        {
            var go = new GameObject("Cine overlay");
            go.transform.SetParent(parent, false);
            document = go.AddComponent<UIDocument>();
            document.panelSettings = PanelFor();
            document.sortingOrder = 1000f;
            Root = document.rootVisualElement;
            Root.name = "cine";
            Root.style.position = Position.Absolute;
            Root.style.left = 0; Root.style.right = 0; Root.style.top = 0; Root.style.bottom = 0;
            Root.pickingMode = PickingMode.Position; // the world takes no clicks while a scene plays
            Root.style.unityFontDefinition = FontDefinition.FromSDFFont(GameFont.Asset);

            frame = Box(Root, "cine-frame");
            Fill(frame);
            frame.pickingMode = PickingMode.Ignore;

            flash = Box(Root, "cine-flash");
            Fill(flash);
            flash.style.backgroundColor = new Color(1f, 0.97f, 0.9f);
            flash.style.opacity = 0f;
            flash.pickingMode = PickingMode.Ignore;

            top = Bar(Root, "cine-bar-top", true);
            bottom = Bar(Root, "cine-bar-bottom", false);

            skip = Text(bottom, "", 13f, Cream, FontStyle.Bold, 4f);
            skip.name = "cine-skip";
            skip.style.position = Position.Absolute;
            skip.style.right = 26; skip.style.bottom = 10;
            skip.style.opacity = 0.55f;

            cards[(int)Style.Title] = TitleCard();
            cards[(int)Style.Lower] = LowerCard();
            cards[(int)Style.Name] = NameCard();
            cards[(int)Style.Line] = LineCard();
            cards[(int)Style.Clock] = ClockCard();
            cards[(int)Style.Leader] = LeaderCard();
            cards[(int)Style.Territory] = TerritoryCard();
            for (int i = 1; i < cards.Length; i++) cards[i].Box.style.display = DisplayStyle.None;
            Hide();
        }

        public void Destroy()
        {
            if (document != null) Object.Destroy(document.gameObject);
        }

        // The HUD's panel, so the cards share its scale and font sheets and sit above it; else any panel's settings;
        // else a panel of our own (a campaign screen with no panel yet).
        static PanelSettings PanelFor()
        {
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud != null ? hud.GetComponent<UIDocument>() : null;
            if (doc != null && doc.panelSettings != null) return doc.panelSettings;
            foreach (var d in Object.FindObjectsByType<UIDocument>())
                if (d.panelSettings != null) return d.panelSettings;
            var p = ScriptableObject.CreateInstance<PanelSettings>();
            p.name = "Cine panel (runtime)";
            p.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            p.referenceResolution = new Vector2Int(1600, 900);
            p.match = 0.5f;
            GameFont.Apply(p);
            return p;
        }

        public static PanelSettings Panel(CineOverlay o) { return o != null && o.document != null ? o.document.panelSettings : null; }

        public void Show(string skipHint)
        {
            Visible = true;
            Root.style.display = DisplayStyle.Flex;
            Root.BringToFront();
            if (skip.text != skipHint) skip.text = skipHint;
        }

        public void Hide()
        {
            Visible = false;
            Root.style.display = DisplayStyle.None;
            SetCard(Style.None);
            flash.style.opacity = 0f;
        }

        /// <summary>Letterbox: 0..1 of the full bar height (a share of the screen).</summary>
        public void Bars(float amount, float share)
        {
            float pct = Mathf.Clamp01(amount) * share * 100f;
            top.style.height = Length.Percent(pct);
            bottom.style.height = Length.Percent(pct);
            skip.style.opacity = 0.55f * Mathf.Clamp01(amount * 2f - 1f);
        }

        /// <summary>Bars only, at full height and in the frame's paper colour (campaign scenes have no bars).</summary>
        public void Backdrop(float alpha)
        {
            frame.style.backgroundColor = new Color(0.07f, 0.045f, 0.03f, 0.82f * Mathf.Clamp01(alpha));
        }

        public void Flash(float a) { flash.style.opacity = Mathf.Clamp01(a); }

        public Card Get(Style s) { return cards[(int)s]; }

        /// <summary>Shows one card (or none). Its words are set by the caller (already made, no new strings here).</summary>
        public Card SetCard(Style s)
        {
            if (s == shown) return cards[(int)s];
            if (cards[(int)shown] != null) cards[(int)shown].Box.style.display = DisplayStyle.None;
            shown = s;
            var c = cards[(int)s];
            if (c != null) c.Box.style.display = DisplayStyle.Flex;
            return c;
        }

        /// <summary>The card's fade and drift in: 0 out, 1 fully in.</summary>
        public void CardIn(float a, float drift)
        {
            var c = cards[(int)shown];
            if (c == null) return;
            c.Box.style.opacity = Mathf.Clamp01(a);
            c.Box.style.translate = new Translate(0f, (1f - Mathf.Clamp01(a)) * drift);
        }

        public static void SetText(Label l, string text)
        {
            if (l == null) return;
            if (!ReferenceEquals(l.text, text) && l.text != text) l.text = text ?? "";
            l.style.display = string.IsNullOrEmpty(text) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ---------------- building ----------------

        static VisualElement Box(VisualElement parent, string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            if (parent != null) parent.Add(e);
            return e;
        }

        static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
        }

        static VisualElement Bar(VisualElement parent, string name, bool atTop)
        {
            var b = Box(parent, name);
            b.style.position = Position.Absolute;
            b.style.left = 0; b.style.right = 0;
            if (atTop) b.style.top = 0; else b.style.bottom = 0;
            b.style.height = 0;
            b.style.backgroundColor = new Color(0.035f, 0.025f, 0.02f, 1f);
            return b;
        }

        static Label Text(VisualElement parent, string text, float size, Color color, FontStyle style, float spacing)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = style;
            l.style.letterSpacing = spacing;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.style.whiteSpace = WhiteSpace.Normal;
            if (parent != null) parent.Add(l);
            return l;
        }

        static void Shadowed(Label l, float outline)
        {
            l.style.unityTextOutlineColor = new Color(0.12f, 0.07f, 0.04f, 0.9f);
            l.style.unityTextOutlineWidth = outline;
            l.style.textShadow = new TextShadow { offset = new Vector2(0f, 3f), blurRadius = 6f, color = new Color(0f, 0f, 0f, 0.65f) };
        }

        // "--- ◆ ---": a brass rule with a diamond in the middle.
        static VisualElement Rule(VisualElement parent, float width)
        {
            var row = Box(parent, "cine-rule");
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = 6; row.style.marginBottom = 6;
            for (int i = 0; i < 2; i++)
            {
                var line = Box(row, null);
                line.style.width = width; line.style.height = 2;
                line.style.backgroundColor = Brass;
                if (i == 0)
                {
                    var d = Text(row, "◆", 14f, Brass, FontStyle.Normal, 0f);
                    d.style.marginLeft = 10; d.style.marginRight = 10;
                }
            }
            return row;
        }

        Card TitleCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-title") };
            Fill(c.Box);
            c.Box.style.alignItems = Align.Center;
            c.Box.style.justifyContent = Justify.Center;
            var col = Box(c.Box, null);
            col.style.alignItems = Align.Center;
            col.style.paddingLeft = 40; col.style.paddingRight = 40; col.style.paddingTop = 22; col.style.paddingBottom = 22;
            col.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.34f);
            col.style.borderTopLeftRadius = 6; col.style.borderTopRightRadius = 6; col.style.borderBottomLeftRadius = 6; col.style.borderBottomRightRadius = 6;
            c.Kicker = Text(col, "", 19f, Brass, FontStyle.Bold, 9f);
            Shadowed(c.Kicker, 0.6f);
            Rule(col, 120f);
            c.Title = Text(col, "", 66f, Cream, FontStyle.Bold, 7f);
            c.Title.style.unityTextAlign = TextAnchor.MiddleCenter;
            Shadowed(c.Title, 1.6f);
            Rule(col, 120f);
            c.Sub = Text(col, "", 23f, Cream, FontStyle.Italic, 1f);
            c.Sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Sub.style.maxWidth = 900;
            Shadowed(c.Sub, 0.5f);
            return c;
        }

        Card LowerCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-lower") };
            c.Box.style.position = Position.Absolute;
            c.Box.style.left = Length.Percent(6);
            c.Box.style.bottom = Length.Percent(17);
            c.Box.style.maxWidth = Length.Percent(88); // five heroes' names on one line
            c.Box.style.flexDirection = FlexDirection.Row;
            var bar = Box(c.Box, null);
            bar.style.width = 5; bar.style.backgroundColor = Brass;
            bar.style.marginRight = 16;
            var col = Box(c.Box, null);
            col.style.flexShrink = 1;
            col.style.paddingTop = 8; col.style.paddingBottom = 10; col.style.paddingRight = 22; col.style.paddingLeft = 4;
            col.style.backgroundColor = new Color(0.05f, 0.03f, 0.02f, 0.5f);
            c.Kicker = Text(col, "", 16f, Brass, FontStyle.Bold, 7f);
            Shadowed(c.Kicker, 0.5f);
            c.Title = Text(col, "", 38f, Cream, FontStyle.Bold, 3f);
            c.Title.style.marginTop = 2;
            Shadowed(c.Title, 1.1f);
            c.Sub = Text(col, "", 20f, Cream, FontStyle.Italic, 0.5f);
            c.Sub.style.marginTop = 4;
            Shadowed(c.Sub, 0.4f);
            return c;
        }

        // A paper tag like the corner of a wanted poster, a little askew.
        Card NameCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-name") };
            c.Box.style.position = Position.Absolute;
            c.Box.style.left = Length.Percent(7);
            c.Box.style.bottom = Length.Percent(18);
            c.Box.style.rotate = new Rotate(new Angle(-2.5f, AngleUnit.Degree));
            c.Box.style.backgroundColor = Paper;
            c.Box.style.paddingLeft = 22; c.Box.style.paddingRight = 26; c.Box.style.paddingTop = 10; c.Box.style.paddingBottom = 12;
            SetBorder(c.Box, 3f, Ink);
            c.Kicker = Text(c.Box, "", 15f, new Color(0.55f, 0.18f, 0.1f), FontStyle.Bold, 6f);
            c.Title = Text(c.Box, "", 42f, Ink, FontStyle.Bold, 4f);
            c.Sub = Text(c.Box, "", 18f, Ink, FontStyle.Italic, 0.5f);
            return c;
        }

        Card LineCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-line") };
            c.Box.style.position = Position.Absolute;
            c.Box.style.left = Length.Percent(10); c.Box.style.right = Length.Percent(10);
            c.Box.style.bottom = Length.Percent(13.5f);
            c.Box.style.alignItems = Align.Center;
            c.Kicker = Text(c.Box, "", 15f, Brass, FontStyle.Bold, 7f);
            Shadowed(c.Kicker, 0.5f);
            c.Title = Text(c.Box, "", 30f, Cream, FontStyle.Italic, 1f);
            c.Title.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Title.style.marginTop = 4;
            Shadowed(c.Title, 0.9f);
            return c;
        }

        Card ClockCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-clock") };
            Fill(c.Box);
            c.Box.style.alignItems = Align.Center;
            c.Box.style.justifyContent = Justify.Center;
            c.Art = new Painted(Painted.Kind.Clock);
            c.Art.style.width = 150; c.Art.style.height = 150;
            c.Art.style.marginBottom = 14;
            c.Box.Add(c.Art);
            c.Kicker = Text(c.Box, "", 19f, Brass, FontStyle.Bold, 9f);
            Shadowed(c.Kicker, 0.6f);
            Rule(c.Box, 110f);
            c.Title = Text(c.Box, "", 78f, Cream, FontStyle.Bold, 10f);
            Shadowed(c.Title, 1.8f);
            return c;
        }

        Card LeaderCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-leader") };
            Fill(c.Box);
            c.Box.style.flexDirection = FlexDirection.Row;
            c.Box.style.alignItems = Align.Center;
            c.Box.style.justifyContent = Justify.Center;
            c.Art = new Painted(Painted.Kind.Portrait);
            c.Art.style.width = 300; c.Art.style.height = 380;
            c.Art.style.marginRight = 48;
            c.Box.Add(c.Art);
            var col = Box(c.Box, null);
            col.style.width = 620;
            c.Kicker = Text(col, "", 18f, Brass, FontStyle.Bold, 8f);
            Shadowed(c.Kicker, 0.5f);
            c.Title = Text(col, "", 54f, Cream, FontStyle.Bold, 4f);
            c.Title.style.marginTop = 6;
            Shadowed(c.Title, 1.4f);
            c.Sub = Text(col, "", 22f, Cream, FontStyle.Italic, 1f);
            c.Sub.style.marginTop = 2;
            Shadowed(c.Sub, 0.4f);
            var r = Rule(col, 90f);
            r.style.alignSelf = Align.FlexStart;
            r.style.marginTop = 16; r.style.marginBottom = 16;
            c.Quote = Text(col, "", 30f, Cream, FontStyle.Italic, 0.5f);
            c.Quote.style.minHeight = 120;
            Shadowed(c.Quote, 0.6f);
            return c;
        }

        Card TerritoryCard()
        {
            var c = new Card { Box = Box(Root, "cine-card-territory") };
            Fill(c.Box);
            c.Box.style.alignItems = Align.Center;
            c.Box.style.justifyContent = Justify.Center;
            c.Kicker = Text(c.Box, "", 18f, Brass, FontStyle.Bold, 9f);
            Shadowed(c.Kicker, 0.5f);
            var plate = new VisualElement { pickingMode = PickingMode.Ignore };
            plate.style.width = 560; plate.style.height = 340;
            plate.style.marginTop = 12; plate.style.marginBottom = 14;
            c.Box.Add(plate);
            c.Art = new Painted(Painted.Kind.Territory);
            Fill(c.Art);
            plate.Add(c.Art);
            c.Stamp = Text(plate, "", 64f, new Color(0.62f, 0.12f, 0.08f), FontStyle.Bold, 8f);
            c.Stamp.style.position = Position.Absolute;
            c.Stamp.style.right = 26; c.Stamp.style.bottom = 30;
            c.Stamp.style.rotate = new Rotate(new Angle(-12f, AngleUnit.Degree));
            c.Stamp.style.paddingLeft = 14; c.Stamp.style.paddingRight = 10; c.Stamp.style.paddingTop = 2; c.Stamp.style.paddingBottom = 2;
            SetBorder(c.Stamp, 5f, new Color(0.62f, 0.12f, 0.08f, 0.9f));
            c.Title = Text(c.Box, "", 56f, Cream, FontStyle.Bold, 6f);
            Shadowed(c.Title, 1.4f);
            c.Sub = Text(c.Box, "", 22f, Cream, FontStyle.Italic, 1f);
            c.Sub.style.maxWidth = 760;
            c.Sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Sub.style.marginTop = 6;
            Shadowed(c.Sub, 0.4f);
            return c;
        }

        static void SetBorder(VisualElement e, float w, Color c)
        {
            e.style.borderTopWidth = w; e.style.borderBottomWidth = w; e.style.borderLeftWidth = w; e.style.borderRightWidth = w;
            e.style.borderTopColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c; e.style.borderRightColor = c;
        }
    }

    /// <summary>
    /// Art painted in code with UI Toolkit's vector painter: the High noon clock face (its hands sweep to twelve), a
    /// leader's portrait in an oval brass frame (a bust in silhouette with a headdress per faction), and a territory's
    /// map plate (torn parchment, the land's outline filled in the taker's ink, hatching). Drawn only on repaint.
    /// </summary>
    public sealed class Painted : VisualElement
    {
        public enum Kind { Clock, Portrait, Territory }

        readonly Kind kind;
        /// <summary>Clock: 0..1 sweep of the hands to twelve, then the strike pulse. Portrait/territory: reveal 0..1.</summary>
        public float Progress;
        public float Pulse;
        public Color InkColor = new Color(0.55f, 0.3f, 0.15f), PaperColor = new Color(0.93f, 0.86f, 0.7f);
        /// <summary>Which headdress (0 hat, 1 hood with goggles, 2 head wrap, 3 tall hat) and the shape seed.</summary>
        public int Variant, Seed;

        public Painted(Kind kind)
        {
            this.kind = kind;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect;
            if (r.width < 2f || r.height < 2f) return;
            var p = mgc.painter2D;
            switch (kind)
            {
                case Kind.Clock: Clock(p, r); break;
                case Kind.Portrait: Portrait(p, r); break;
                case Kind.Territory: Territory(p, r); break;
            }
        }

        static void Oval(Painter2D p, Vector2 c, float rx, float ry)
        {
            p.BeginPath();
            const int n = 72;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var pt = new Vector2(c.x + Mathf.Cos(a) * rx, c.y + Mathf.Sin(a) * ry);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
        }

        void Clock(Painter2D p, Rect r)
        {
            var c = r.center;
            float rad = Mathf.Min(r.width, r.height) * 0.46f;
            // A pulse ring when it strikes.
            if (Pulse > 0f)
            {
                p.strokeColor = new Color(1f, 0.85f, 0.5f, 0.7f * Pulse);
                p.lineWidth = 3f;
                Oval(p, c, rad * (1.05f + (1f - Pulse) * 0.35f), rad * (1.05f + (1f - Pulse) * 0.35f));
                p.Stroke();
            }
            p.fillColor = new Color(0.16f, 0.09f, 0.05f, 0.95f);
            Oval(p, c, rad, rad); p.Fill();
            p.fillColor = CineOverlay.Brass;
            Oval(p, c, rad * 0.94f, rad * 0.94f); p.Fill();
            p.fillColor = new Color(0.96f, 0.91f, 0.78f);
            Oval(p, c, rad * 0.86f, rad * 0.86f); p.Fill();
            p.strokeColor = CineOverlay.Ink;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                p.lineWidth = i % 3 == 0 ? 4f : 2f;
                p.BeginPath();
                p.MoveTo(c + dir * rad * (i % 3 == 0 ? 0.62f : 0.7f));
                p.LineTo(c + dir * rad * 0.8f);
                p.Stroke();
            }
            // The hands sweep up to twelve: the minute hand from a quarter to, the hour hand from eleven.
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Progress));
            float minute = Mathf.Lerp(-Mathf.PI * 0.5f, 0f, t);
            float hour = Mathf.Lerp(-Mathf.PI / 6f, 0f, t);
            Hand(p, c, hour, rad * 0.45f, 6f);
            Hand(p, c, minute, rad * 0.7f, 3.5f);
            p.fillColor = CineOverlay.Ink;
            Oval(p, c, 6f, 6f); p.Fill();
        }

        static void Hand(Painter2D p, Vector2 c, float a, float len, float w)
        {
            p.strokeColor = CineOverlay.Ink;
            p.lineWidth = w;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(c);
            p.LineTo(c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * len);
            p.Stroke();
        }

        void Portrait(Painter2D p, Rect r)
        {
            var c = r.center;
            float rx = r.width * 0.46f, ry = r.height * 0.46f;
            // Frame: dark edge, brass ring, a thin inner line.
            p.fillColor = new Color(0.12f, 0.07f, 0.04f);
            Oval(p, c, rx, ry); p.Fill();
            p.fillColor = CineOverlay.Brass;
            Oval(p, c, rx * 0.95f, ry * 0.96f); p.Fill();
            p.fillColor = new Color(0.45f, 0.33f, 0.12f);
            Oval(p, c, rx * 0.89f, ry * 0.915f); p.Fill();
            // Sepia ground, darker to the edge: stacked ovals.
            for (int i = 0; i < 6; i++)
            {
                float k = 0.87f - i * 0.1f;
                p.fillColor = Color.Lerp(PaperColor * 0.62f, PaperColor, i / 5f);
                var col = p.fillColor; col.a = 1f; p.fillColor = col;
                Oval(p, c + new Vector2(0f, -ry * 0.08f * i / 5f), rx * k, ry * (k + 0.02f));
                p.Fill();
            }
            float reveal = Mathf.Clamp01(Progress);
            var ink = InkColor * 0.55f; ink.a = reveal;
            var face = Color.Lerp(InkColor, PaperColor, 0.25f) * 0.7f; face.a = reveal;
            float s = rx;
            var shoulders = c + new Vector2(0f, ry * 0.62f);
            // Shoulders and chest.
            p.fillColor = ink;
            p.BeginPath();
            p.MoveTo(shoulders + new Vector2(-s * 0.86f, ry * 0.34f));
            p.BezierCurveTo(shoulders + new Vector2(-s * 0.84f, -ry * 0.18f), shoulders + new Vector2(-s * 0.4f, -ry * 0.3f), shoulders + new Vector2(-s * 0.18f, -ry * 0.34f));
            p.LineTo(shoulders + new Vector2(s * 0.18f, -ry * 0.34f));
            p.BezierCurveTo(shoulders + new Vector2(s * 0.4f, -ry * 0.3f), shoulders + new Vector2(s * 0.84f, -ry * 0.18f), shoulders + new Vector2(s * 0.86f, ry * 0.34f));
            p.ClosePath();
            p.Fill();
            // Collar: a pale V.
            var collar = PaperColor * 0.85f; collar.a = reveal;
            p.fillColor = collar;
            p.BeginPath();
            p.MoveTo(shoulders + new Vector2(-s * 0.16f, -ry * 0.33f));
            p.LineTo(shoulders + new Vector2(0f, -ry * 0.08f));
            p.LineTo(shoulders + new Vector2(s * 0.16f, -ry * 0.33f));
            p.ClosePath();
            p.Fill();
            // Neck and head.
            var head = c + new Vector2(0f, -ry * 0.02f);
            p.fillColor = face;
            p.BeginPath();
            p.MoveTo(head + new Vector2(-s * 0.1f, ry * 0.2f));
            p.LineTo(head + new Vector2(-s * 0.12f, ry * 0.32f));
            p.LineTo(head + new Vector2(s * 0.12f, ry * 0.32f));
            p.LineTo(head + new Vector2(s * 0.1f, ry * 0.2f));
            p.ClosePath();
            p.Fill();
            Oval(p, head, s * 0.27f, ry * 0.24f); p.Fill();
            // The headdress.
            p.fillColor = ink;
            switch (Variant & 3)
            {
                case 0: // wide-brimmed hat
                    Oval(p, head + new Vector2(0f, -ry * 0.12f), s * 0.62f, ry * 0.065f); p.Fill();
                    p.BeginPath();
                    p.MoveTo(head + new Vector2(-s * 0.26f, -ry * 0.13f));
                    p.BezierCurveTo(head + new Vector2(-s * 0.28f, -ry * 0.42f), head + new Vector2(-s * 0.05f, -ry * 0.36f), head + new Vector2(0f, -ry * 0.31f));
                    p.BezierCurveTo(head + new Vector2(s * 0.05f, -ry * 0.36f), head + new Vector2(s * 0.28f, -ry * 0.42f), head + new Vector2(s * 0.26f, -ry * 0.13f));
                    p.ClosePath();
                    p.Fill();
                    break;
                case 1: // hood, with goggles
                    p.BeginPath();
                    p.MoveTo(head + new Vector2(-s * 0.4f, ry * 0.3f));
                    p.BezierCurveTo(head + new Vector2(-s * 0.48f, -ry * 0.42f), head + new Vector2(s * 0.48f, -ry * 0.42f), head + new Vector2(s * 0.4f, ry * 0.3f));
                    p.LineTo(head + new Vector2(s * 0.27f, ry * 0.25f));
                    p.BezierCurveTo(head + new Vector2(s * 0.3f, -ry * 0.22f), head + new Vector2(-s * 0.3f, -ry * 0.22f), head + new Vector2(-s * 0.27f, ry * 0.25f));
                    p.ClosePath();
                    p.Fill();
                    var lens = CineOverlay.Brass; lens.a = reveal;
                    p.fillColor = lens;
                    Oval(p, head + new Vector2(-s * 0.1f, -ry * 0.03f), s * 0.075f, s * 0.075f); p.Fill();
                    Oval(p, head + new Vector2(s * 0.1f, -ry * 0.03f), s * 0.075f, s * 0.075f); p.Fill();
                    break;
                case 2: // head wrap with a tail
                    p.BeginPath();
                    p.MoveTo(head + new Vector2(-s * 0.3f, -ry * 0.02f));
                    p.BezierCurveTo(head + new Vector2(-s * 0.34f, -ry * 0.36f), head + new Vector2(s * 0.34f, -ry * 0.36f), head + new Vector2(s * 0.3f, -ry * 0.02f));
                    p.LineTo(head + new Vector2(s * 0.5f, ry * 0.26f));
                    p.LineTo(head + new Vector2(s * 0.36f, ry * 0.3f));
                    p.LineTo(head + new Vector2(s * 0.22f, ry * 0.04f));
                    p.BezierCurveTo(head + new Vector2(s * 0.2f, -ry * 0.16f), head + new Vector2(-s * 0.2f, -ry * 0.16f), head + new Vector2(-s * 0.24f, ry * 0.04f));
                    p.ClosePath();
                    p.Fill();
                    break;
                default: // tall hat
                    Oval(p, head + new Vector2(0f, -ry * 0.15f), s * 0.42f, ry * 0.045f); p.Fill();
                    p.BeginPath();
                    p.MoveTo(head + new Vector2(-s * 0.22f, -ry * 0.16f));
                    p.LineTo(head + new Vector2(-s * 0.2f, -ry * 0.5f));
                    p.LineTo(head + new Vector2(s * 0.2f, -ry * 0.5f));
                    p.LineTo(head + new Vector2(s * 0.22f, -ry * 0.16f));
                    p.ClosePath();
                    p.Fill();
                    var band = CineOverlay.Brass; band.a = reveal;
                    p.fillColor = band;
                    p.BeginPath();
                    p.MoveTo(head + new Vector2(-s * 0.215f, -ry * 0.2f));
                    p.LineTo(head + new Vector2(-s * 0.21f, -ry * 0.25f));
                    p.LineTo(head + new Vector2(s * 0.21f, -ry * 0.25f));
                    p.LineTo(head + new Vector2(s * 0.215f, -ry * 0.2f));
                    p.ClosePath();
                    p.Fill();
                    break;
            }
            // A nameplate under the oval.
            p.fillColor = CineOverlay.Brass;
            p.BeginPath();
            p.MoveTo(new Vector2(c.x - s * 0.34f, r.yMax - ry * 0.06f));
            p.LineTo(new Vector2(c.x + s * 0.34f, r.yMax - ry * 0.06f));
            p.LineTo(new Vector2(c.x + s * 0.3f, r.yMax + ry * 0.04f));
            p.LineTo(new Vector2(c.x - s * 0.3f, r.yMax + ry * 0.04f));
            p.ClosePath();
            p.Fill();
        }

        void Territory(Painter2D p, Rect r)
        {
            uint h = (uint)Seed * 2654435761u + 12345u;
            // Torn parchment.
            p.fillColor = new Color(0.86f, 0.77f, 0.58f);
            p.BeginPath();
            const int edge = 28;
            for (int i = 0; i <= edge * 4; i++)
            {
                int side = i / edge, k = i % edge;
                float f = k / (float)edge;
                h = h * 1664525u + 1013904223u;
                float j = ((h >> 8) & 255) / 255f * 7f;
                Vector2 pt;
                if (side == 0) pt = new Vector2(r.xMin + f * r.width, r.yMin + j);
                else if (side == 1) pt = new Vector2(r.xMax - j, r.yMin + f * r.height);
                else if (side == 2) pt = new Vector2(r.xMax - f * r.width, r.yMax - j);
                else pt = new Vector2(r.xMin + j, r.yMax - f * r.height);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
            // Hatching across the plate.
            p.strokeColor = new Color(0.55f, 0.43f, 0.27f, 0.25f);
            p.lineWidth = 1f;
            int hatches = 0;
            for (float x = r.xMin - r.height; x < r.xMax && hatches < 400; x += 14f, hatches++)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(Mathf.Max(r.xMin + 8f, x), r.yMin + 8f + Mathf.Max(0f, r.xMin + 8f - x)));
                p.LineTo(new Vector2(Mathf.Min(r.xMax - 8f, x + r.height), r.yMax - 8f - Mathf.Max(0f, x + r.height - (r.xMax - 8f))));
                p.Stroke();
            }
            // The land: a lumpy outline from the seed, filled in the taker's ink as it is revealed.
            var c = r.center + new Vector2(-r.width * 0.06f, 0f);
            float rad = Mathf.Min(r.width, r.height) * 0.34f;
            float reveal = Mathf.Clamp01(Progress);
            var land = InkColor; land.a = 0.25f + 0.45f * reveal;
            p.fillColor = land;
            p.strokeColor = new Color(0.22f, 0.13f, 0.07f, 0.9f);
            p.lineWidth = 2.5f;
            uint g = (uint)Seed * 40503u + 7u;
            float a0 = ((g >> 4) & 1023) / 1023f * 6.28f, a1 = ((g >> 14) & 1023) / 1023f * 6.28f;
            p.BeginPath();
            const int n = 40;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float wob = 1f + 0.18f * Mathf.Sin(a * 3f + a0) + 0.1f * Mathf.Sin(a * 5f + a1) + 0.05f * Mathf.Sin(a * 9f + a0 * 2f);
                var pt = c + new Vector2(Mathf.Cos(a) * rad * 1.35f * wob, Mathf.Sin(a) * rad * wob);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
            p.Stroke();
            // A star where the flag goes up.
            var star = new Color(0.62f, 0.12f, 0.08f, reveal);
            p.fillColor = star;
            p.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                float rr = i % 2 == 0 ? 13f : 5.5f;
                var pt = c + new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }
    }
}
