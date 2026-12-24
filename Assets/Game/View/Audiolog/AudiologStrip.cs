using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The recording machine on screen: two turning spools, who is speaking, the words being spoken, and Play or
    /// Pause, Next and Close. Docked in a sheet that leaves room for it (<see cref="Slot"/>), top right on the
    /// title screen; in a match above the hero panel, and only while a log is loaded.
    /// </summary>
    public sealed class AudiologStrip
    {
        // The wood look's colours (Wood.uss), set here because the machine also stands in the match.
        static readonly Color Brass = new Color(0.85f, 0.68f, 0.32f), Cream = new Color(0.97f, 0.93f, 0.82f), Dim = new Color(0.79f, 0.7f, 0.55f), Dark = new Color(0.118f, 0.075f, 0.043f, 0.96f), Edge = new Color(0.06f, 0.03f, 0.016f);

        readonly UIDocument host;
        readonly bool match, docked;
        readonly VisualElement home;
        public readonly VisualElement Box;
        readonly VisualElement reels, bar, fill;
        readonly Label title, who, words;
        readonly Button play, next, close;
        float turn;
        bool turning;

        public AudiologStrip(UIDocument host, bool match, Action onPlay, Action onNext, Action onClose)
        {
            this.host = host;
            this.match = match;
            home = match ? host.rootVisualElement : SlotIn(host) ?? host.rootVisualElement;
            docked = home != host.rootVisualElement;
            Box = new VisualElement { name = "audiolog" };
            var s = Box.style;
            if (docked) { s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.height = Length.Percent(100); s.justifyContent = Justify.Center; }
            else
            {
                s.position = Position.Absolute;
                s.right = match ? 10 : 18;
                if (match) s.top = Length.Percent(36); else s.top = 14;
                s.width = match ? 250 : 360;
            }
            s.backgroundColor = Dark;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = Edge;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            s.paddingLeft = s.paddingRight = 10; s.paddingTop = docked ? 2 : 7; s.paddingBottom = docked ? 2 : 8;
            s.unityFontDefinition = FontDefinition.FromSDFFont(GameFont.Asset);

            var head = Row(Box);
            reels = new VisualElement { pickingMode = PickingMode.Ignore };
            reels.style.width = 46; reels.style.height = 24; reels.style.marginRight = 8; reels.style.flexShrink = 0;
            reels.generateVisualContent += DrawReels;
            head.Add(reels);
            var names = new VisualElement { pickingMode = PickingMode.Ignore };
            names.style.flexGrow = 1; names.style.flexShrink = 1;
            head.Add(names);
            title = Text(names, 15, Cream, FontStyle.Bold);
            who = Text(names, 13, Dim, FontStyle.Normal);

            words = Text(docked ? names : Box, docked ? 13 : 14, Cream, FontStyle.Normal);
            words.name = "audiolog-words";
            if (!docked) { words.style.marginTop = 5; words.style.minHeight = match ? 54 : 36; }

            bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.height = 3; bar.style.marginTop = 6; bar.style.marginBottom = 6;
            bar.style.backgroundColor = new Color(1f, 0.9f, 0.7f, 0.16f);
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = 3; fill.style.backgroundColor = Brass; fill.style.width = Length.Percent(0);
            bar.Add(fill);
            if (!docked) Box.Add(bar);

            var foot = docked ? Row(head) : Row(Box);
            foot.style.flexShrink = 0;
            if (docked) foot.style.marginLeft = 8;
            play = Button(foot, "audiolog-play", "Play", onPlay, true); // a brass edge, not gold: gold is the panel's next step
            next = Button(foot, "audiolog-next", "Next", onNext, false);
            close = Button(foot, "audiolog-close", "Close", onClose, false);
            home.Add(Box);
        }

        const float SlotHeight = 62f;
        const string QuietClass = "audiolog-slot--quiet";

        /// <summary>The place a menu sheet keeps free for the machine; a quiet one shows it only while a recording is on, to stop it.</summary>
        public static VisualElement Slot(float height = SlotHeight, bool quiet = false)
        {
            var e = new VisualElement { name = "audiolog-slot", pickingMode = PickingMode.Ignore };
            e.style.flexGrow = 1; e.style.flexShrink = 1; e.style.flexBasis = 0; e.style.height = height;
            e.style.flexDirection = FlexDirection.Row;
            e.style.marginLeft = 16; e.style.marginRight = 12;
            e.EnableInClassList(QuietClass, quiet);
            return e;
        }

        static VisualElement SlotIn(UIDocument h)
        {
            VisualElement found = null;
            h.rootVisualElement.Query<VisualElement>("audiolog-slot").ForEach(e => { if (Seen(e)) found = e; });
            return found;
        }

        static bool Seen(VisualElement e)
        {
            for (; e != null; e = e.parent) if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>Whether this strip still belongs to the screen that shows now.</summary>
        public bool On(UIDocument h) { return h == host && h != null && Box.panel != null && Box.parent == home && (match || (SlotIn(h) ?? h.rootVisualElement) == home); }

        public void Destroy() { Box.RemoveFromHierarchy(); }

        public void Tick(AudiologPlayer p, Audiologs logs, float dt)
        {
            var log = p.Current ?? (match ? null : logs.Next(null));
            bool quiet = home.ClassListContains(QuietClass);
            bool show = log != null && !p.Held && (p.Current != null || !quiet);
            Show(Box, show);
            if (!show) return;
            var speaker = logs.Who(log);
            bool loaded = p.Current != null;
            string name = speaker != null ? speaker.name : "";
            Set(title, docked ? log.title + ", " + name : log.title);
            Set(who, match ? name : docked ? log.place : name + ", " + log.place);
            if (docked) Show(who, !loaded);
            Show(words, loaded); Show(bar, loaded); Show(close, loaded); Show(next, !quiet && p.More);
            if (loaded)
            {
                Set(words, p.Caption);
                fill.style.width = Length.Percent(p.Length > 0f ? 100f * Mathf.Clamp01(p.At / p.Length) : 0f);
            }
            string verb = p.Running ? "Pause" : loaded && p.At > 0f ? "Continue" : p.Voiced || !loaded ? "Play" : "Read";
            if (play.text != verb) play.text = verb;
            if (p.Running) { turn += dt * 2.6f; reels.MarkDirtyRepaint(); }
            else if (turning) reels.MarkDirtyRepaint();
            turning = p.Running;
        }

        void DrawReels(MeshGenerationContext ctx)
        {
            var g = ctx.painter2D;
            for (int r = 0; r < 2; r++)
            {
                var c = new Vector2(12f + r * 22f, 12f);
                g.strokeColor = Brass; g.lineWidth = 1.6f;
                g.BeginPath(); g.Arc(c, 9.5f, 0f, 360f); g.Stroke();
                for (int k = 0; k < 3; k++)
                {
                    float a = turn + k * Mathf.PI * 2f / 3f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    g.BeginPath(); g.MoveTo(c + d * 2.5f); g.LineTo(c + d * 8f); g.Stroke();
                }
                g.fillColor = Brass;
                g.BeginPath(); g.Arc(c, 2.6f, 0f, 360f); g.Fill();
            }
        }

        static void Show(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        static void Set(Label l, string t) { if (l.text != t) l.text = t; }

        static VisualElement Row(VisualElement parent)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center;
            parent.Add(r);
            return r;
        }

        static Label Text(VisualElement parent, float size, Color color, FontStyle style)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = color; l.style.unityFontStyleAndWeight = style;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            parent.Add(l);
            return l;
        }

        static Button Button(VisualElement parent, string name, string text, Action onClick, bool main)
        {
            var b = new Button(onClick) { name = name, text = text, focusable = false };
            b.ClearClassList();
            var s = b.style;
            s.fontSize = 13; s.color = Cream; s.unityFontStyleAndWeight = FontStyle.Bold; s.unityTextAlign = TextAnchor.MiddleCenter;
            s.paddingLeft = s.paddingRight = 10; s.paddingTop = s.paddingBottom = 3; s.marginRight = 6;
            s.marginLeft = s.marginTop = s.marginBottom = 0;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = main ? Brass : new Color(0.42f, 0.28f, 0.15f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            Color rest = new Color(0.23f, 0.137f, 0.082f), over = new Color(0.35f, 0.21f, 0.12f);
            s.backgroundColor = rest;
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = over);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = rest);
            parent.Add(b);
            return b;
        }
    }
}
