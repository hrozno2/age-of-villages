using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>What a menu hover card says: a name, a sentence or two, then facts (green helps, red costs).</summary>
    public sealed class TipText
    {
        public string Title = "", Body = "";
        public readonly List<SetupChip> Facts = new List<SetupChip>();

        public TipText(string title, string body) { Title = title ?? ""; Body = body ?? ""; }

        public TipText Fact(string text, int tone = 0)
        {
            if (!string.IsNullOrEmpty(text)) Facts.Add(new SetupChip(text, tone));
            return this;
        }
    }

    /// <summary>
    /// The menus' one hover card: the long explanations live here, so a screen shows names and numbers only. It opens
    /// 0.15 s after the pointer rests on a thing, or after the keyboard's or pad's ring lands on it (<see cref="MenuNav.Moved"/>),
    /// beside that thing and never over it, always inside the screen. <see cref="On"/> gives an element its text.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MenuTip
    {
        const long DelayMs = 150;
        const float Gap = 10f, Margin = 8f;

        static readonly ConditionalWeakTable<VisualElement, Func<TipText>> texts = new ConditionalWeakTable<VisualElement, Func<TipText>>();

        /// <summary>The card of the menu that is open, set by <see cref="MainMenu"/>.</summary>
        public static MenuTip Current;

        readonly VisualElement root;
        public readonly VisualElement Card;
        readonly Label title, body;
        readonly VisualElement facts;
        VisualElement anchor;
        IVisualElementScheduledItem waiting;
        // The screen changed under a pointer that rests: whatever came to stand there opens no card until the pointer moves.
        bool still;
        Vector2 pointer;

        public MenuTip(VisualElement root)
        {
            this.root = root;
            Card = MenuUi.Box("menu-tip hidden", root, "menu-tip");
            Card.pickingMode = PickingMode.Ignore;
            title = MenuUi.Text("", "menu-tip__title", Card, "menu-tip-title");
            body = MenuUi.Text("", "menu-tip__body", Card, "menu-tip-body");
            facts = MenuUi.Box("menu-tip__facts", Card, "menu-tip-facts");
            facts.pickingMode = PickingMode.Ignore;
            Card.RegisterCallback<GeometryChangedEvent>(_ => Place());
            root.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (((Vector2)e.position - pointer).sqrMagnitude < 1f) return;
                pointer = e.position;
                still = false;
            }, TrickleDown.TrickleDown);
        }

        /// <summary>Whether the card shows now.</summary>
        public bool Open { get { return !Card.ClassListContains("hidden"); } }

        /// <summary>The element the card belongs to now; null when it is away.</summary>
        public VisualElement Anchor { get { return anchor; } }

        /// <summary>Gives an element its hover text (read when the card opens, so it is never out of date).</summary>
        public static T On<T>(T target, Func<TipText> text) where T : VisualElement
        {
            if (target == null || text == null) return target;
            bool had = texts.TryGetValue(target, out _);
            if (had) texts.Remove(target);
            texts.Add(target, text);
            if (had) return target;
            target.RegisterCallback<PointerEnterEvent>(_ => { if (Current != null && !Current.still) Current.Want(target); });
            target.RegisterCallback<PointerMoveEvent>(_ => { if (Current != null && !Current.still) Current.Want(target); });
            target.RegisterCallback<PointerLeaveEvent>(_ => { if (Current != null) Current.Leave(target); });
            target.RegisterCallback<DetachFromPanelEvent>(_ => { if (Current != null) Current.Leave(target); });
            return target;
        }

        public static T On<T>(T target, string title, string body) where T : VisualElement { return On(target, () => new TipText(title, body)); }

        /// <summary>Whether this element has a hover text.</summary>
        public static bool Has(VisualElement e) { return e != null && texts.TryGetValue(e, out _); }

        /// <summary>The ring moved here by key or pad (null: nowhere): its card opens, or the open one goes.</summary>
        public void Follow(VisualElement e) { if (e == null) still = true; if (Has(e)) Want(e); else Hide(); }

        void Want(VisualElement target)
        {
            if (anchor == target) return;
            Hide();
            anchor = target;
            waiting = root.schedule.Execute(() => { if (anchor == target) Show(target); });
            waiting.ExecuteLater(DelayMs);
        }

        void Leave(VisualElement target) { if (anchor == target) Hide(); }

        public void Hide()
        {
            if (waiting != null) waiting.Pause();
            waiting = null;
            anchor = null;
            Card.AddToClassList("hidden");
        }

        /// <summary>Opens the card for this element at once (tests and pictures; the pointer waits 0.15 s).</summary>
        public void Show(VisualElement target)
        {
            if (target == null || target.panel == null || !texts.TryGetValue(target, out var text)) { Hide(); return; }
            var t = text();
            if (t == null || t.Title.Length + t.Body.Length + t.Facts.Count == 0) { Hide(); return; }
            anchor = target;
            title.text = t.Title;
            title.EnableInClassList("hidden", t.Title.Length == 0);
            body.text = t.Body;
            body.EnableInClassList("hidden", t.Body.Length == 0);
            facts.Clear();
            foreach (var f in t.Facts) MenuUi.Text(f.Text, "menu-tip__fact" + (f.Tone > 0 ? " menu-tip__fact--good" : f.Tone < 0 ? " menu-tip__fact--bad" : ""), facts);
            facts.EnableInClassList("hidden", t.Facts.Count == 0);
            Card.style.visibility = Visibility.Hidden; // until it has its size and place
            Card.RemoveFromClassList("hidden");
            Card.schedule.Execute(() => { Place(); Card.style.visibility = Visibility.Visible; }).ExecuteLater(20);
        }

        // Right of its thing, else left, else under it, else over it: the first that fits whole.
        void Place()
        {
            if (anchor == null || anchor.panel == null || !Open) return;
            var screen = root.layout;
            var a = root.WorldToLocal(anchor.worldBound);
            float w = Card.layout.width, h = Card.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 1f) return;
            float x, y = Mathf.Clamp(a.yMin, Margin, Mathf.Max(Margin, screen.height - Margin - h));
            if (a.xMax + Gap + w <= screen.width - Margin) x = a.xMax + Gap;
            else if (a.xMin - Gap - w >= Margin) x = a.xMin - Gap - w;
            else
            {
                x = Mathf.Clamp(a.center.x - w * 0.5f, Margin, Mathf.Max(Margin, screen.width - Margin - w));
                y = a.yMax + Gap + h <= screen.height - Margin ? a.yMax + Gap : Mathf.Max(Margin, a.yMin - Gap - h);
            }
            if (Mathf.Abs(Card.resolvedStyle.left - x) > 0.5f) Card.style.left = x;
            if (Mathf.Abs(Card.resolvedStyle.top - y) > 0.5f) Card.style.top = y;
        }
    }
}
