using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>What a hover card says: a name, the effect in numbers, cost and time, what it needs, who wants it.</summary>
    public sealed class CardInfo
    {
        public string Title = "", Icon, IconClass;
        public readonly List<string> Effects = new List<string>();
        public int Wood, Stone, Gold, Food, Ticks;
        public string CostNote;
        /// <summary>The core game: the buildings it is good beside, in words and as their icons.</summary>
        public string Beside = "";
        public readonly List<string> BesideIcons = new List<string>();
        public readonly List<string> Needs = new List<string>();
        public readonly List<string> WantedBy = new List<string>();
        /// <summary>The core game: the play styles it comes from, each with its emblem under the title; empty for none.</summary>
        public readonly List<AgeOfVillages.Sim.BoardBuild> From = new List<AgeOfVillages.Sim.BoardBuild>();
        /// <summary>Why it cannot be done now; empty when it can.</summary>
        public string Blocked = "";
        public string Hint;

        /// <summary>Every line of the card as plain text, for tests.</summary>
        public string AllText()
        {
            var parts = new List<string> { Title };
            foreach (var f in From) parts.Add("Faction: " + f.faction);
            parts.AddRange(Effects);
            if (Beside.Length > 0) parts.Add(Beside);
            parts.Add(CostLine());
            parts.AddRange(Needs);
            parts.AddRange(WantedBy);
            if (!string.IsNullOrEmpty(Blocked)) parts.Add(Blocked);
            if (!string.IsNullOrEmpty(Hint)) parts.Add(Hint);
            return string.Join("\n", parts);
        }

        public string CostLine()
        {
            var c = new List<string>();
            if (Wood > 0) c.Add(Wood + " wood");
            if (Stone > 0) c.Add(Stone + " stone");
            if (Food > 0) c.Add(Food + " food");
            if (Gold > 0) c.Add(Gold + " gold");
            string cost = c.Count > 0 ? "Cost: " + string.Join(", ", c) : (CostNote ?? "");
            if (Ticks > 0) cost += (cost.Length > 0 ? "  ·  " : "") + "Time: " + Time(Ticks);
            return cost;
        }

        public static string Time(int ticks)
        {
            int secs = (ticks + 9) / 10;
            return secs >= 60 && secs % 60 == 0 ? secs / 60 + " min" : secs >= 60 ? secs / 60 + " min " + secs % 60 + " s" : secs + " s";
        }
    }

    /// <summary>
    /// The one hover card of the HUD. Any element can carry one (<see cref="Attach"/>): on pointer enter the card fills
    /// from the element's provider and shows beside it, kept inside the panel at any size (it flips above or left
    /// when there is no room). One card per root, on top of everything, never taking the pointer.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class HoverCard
    {
        const float Gap = 8f, Margin = 6f;

        static VisualElement card, root;
        static Label title, cost, blocked, hint;
        static VisualElement from, effects, beside, needs, wanted, price;
        static PriceTag priceTag;
        static Label priceTime;
        static DrawnIcon icon;
        static VisualElement iconImage;
        static VisualElement anchor;
        static Func<CardInfo> provider;
        static CardInfo lastInfo;
        static float nextFill;

        /// <summary>The card element (for tests), or null before the first Bind.</summary>
        public static VisualElement Card { get { return card; } }

        /// <summary>The last info shown, for tests.</summary>
        public static CardInfo Shown { get { return lastInfo; } }

        /// <summary>Wall-edge round: the name of the element the card is showing for ("" when none), for the wall preview.</summary>
        public static string AnchorName { get { return anchor != null ? anchor.name ?? "" : ""; } }

        /// <summary>Whether the card showing is for an element inside this one (so a part hides only its own card).</summary>
        public static bool IsFor(VisualElement container)
        {
            for (var e = anchor; e != null; e = e.parent) if (e == container) return true;
            return false;
        }

        /// <summary>Whether the card is showing.</summary>
        public static bool Open { get { return card != null && !card.ClassListContains("hidden"); } }

        /// <summary>Makes (or remakes) the card under this root. Called by the HUD on every bind.</summary>
        public static void Bind(VisualElement hudRoot)
        {
            var old = hudRoot.Q("hover-card");
            if (old != null) old.RemoveFromHierarchy();
            root = hudRoot;
            // The one tooltip look (Theme.uss "tip"): a title line, the body, the cost on its own ruled line.
            card = HudArt.Box("hover-card panel-wood tip hidden", null, "hover-card");
            card.pickingMode = PickingMode.Ignore;
            card.style.position = Position.Absolute;
            var head = HudArt.Box("hover-card__head", card);
            icon = new DrawnIcon("building");
            icon.AddToClassList("hover-card__icon");
            head.Add(icon);
            iconImage = HudArt.Icon(null, "hover-card__image hidden");
            head.Add(iconImage);
            title = HudArt.Text("", "hover-card__title tip__title", head, "hover-card-title");
            from = HudArt.Box("hover-card__from", card);
            effects = HudArt.Box("hover-card__effects", card, "hover-card-effects");
            beside = HudArt.Box("hover-card__beside", card, "hover-card-beside");
            cost = HudArt.Text("", "hover-card__cost tip__cost", card, "hover-card-cost");
            // The price as it looks everywhere: pictures and numbers, red when short (the words stay for the tests).
            cost.AddToClassList("action-button__hidden");
            price = HudArt.Box("hover-card__price", card, "hover-card-price");
            priceTag = new PriceTag();
            price.Add(priceTag);
            priceTime = HudArt.Text("", "hover-card__time", price);
            needs = HudArt.Box("hover-card__needs", card, "hover-card-needs");
            wanted = HudArt.Box("hover-card__wanted", card, "hover-card-wanted");
            blocked = HudArt.Text("", "hover-card__blocked tip__note", card, "hover-card-blocked");
            hint = HudArt.Text("", "hover-card__hint tip__note", card, "hover-card-hint");
            PanelKit.Frame(card);
            (hudRoot.Q("hud") ?? hudRoot).Add(card);
            card.RegisterCallback<GeometryChangedEvent>(_ => Place());
            anchor = null; provider = null;
        }

        /// <summary>Gives the element a hover card filled by the provider each time it shows.</summary>
        public static void Attach(VisualElement target, Func<CardInfo> info)
        {
            cards.Remove(target);
            cards.Add(target, info);
            target.RegisterCallback<PointerEnterEvent>(_ => Wait(target, info));
            target.RegisterCallback<PointerLeaveEvent>(_ => Leave(target));
            target.RegisterCallback<DetachFromPanelEvent>(_ => Leave(target));
        }

        // Which card an element has, for the round i (InfoMode); goes with the element.
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, Func<CardInfo>> cards = new System.Runtime.CompilerServices.ConditionalWeakTable<VisualElement, Func<CardInfo>>();

        /// <summary>The card of what is drawn at this point of the panel: the element's own, or that of the nearest thing it is part of; null for none.</summary>
        public static CardInfo For(VisualElement e, Vector2 at)
        {
            for (; e != null; e = e.parent)
            {
                if (cards.TryGetValue(e, out var info) && info() is CardInfo c) return c;
                var tip = TipAt(e, at);
                if (tip != null) return TipCard(tip);
            }
            return null;
        }

        /// <summary>
        /// Gives every button in this box its tooltip as a hover card: UI Toolkit shows tooltips only in the editor. The box
        /// looks for the button under the pointer, because a greyed one takes no pointer and is the one that has to say why.
        /// </summary>
        public static void Tooltips(VisualElement box)
        {
            Button on = null;
            box.RegisterCallback<PointerMoveEvent>(e =>
            {
                var b = TipAt(box, e.position);
                if (b == on) return;
                if (on != null) Leave(on);
                on = b;
                if (b != null) Wait(b, () => TipCard(b));
            }, TrickleDown.TrickleDown);
            box.RegisterCallback<PointerLeaveEvent>(_ => { if (on != null) Leave(on); on = null; });
        }

        /// <summary>A button's tooltip as a card: its word, and what it does or why it cannot.</summary>
        public static CardInfo TipCard(Button b)
        {
            if (string.IsNullOrEmpty(b.tooltip)) return null;
            var word = b.Q<Label>();
            var c = new CardInfo { Title = word != null ? word.text : b.text, Icon = "board" };
            c.Effects.Add(b.tooltip);
            return c;
        }

        static Button TipAt(VisualElement e, Vector2 at)
        {
            if (e.resolvedStyle.display == DisplayStyle.None || !e.worldBound.Contains(at)) return null;
            if (e is Button b && !string.IsNullOrEmpty(b.tooltip)) return b;
            for (int i = 0; i < e.hierarchy.childCount; i++) { var found = TipAt(e.hierarchy[i], at); if (found != null) return found; }
            return null;
        }

        /// <summary>The pointer rests on something this long before its card opens, so a pointer passing by opens none.</summary>
        public const float WaitSeconds = 0.15f;

        static VisualElement waiting;
        static Func<CardInfo> waitingInfo;
        static float waitingSince;

        /// <summary>The pointer is on this element: its card opens once the pointer has rested there.</summary>
        public static void Wait(VisualElement target, Func<CardInfo> info)
        {
            waiting = target; waitingInfo = info; waitingSince = UnityEngine.Time.unscaledTime;
        }

        static void Leave(VisualElement target)
        {
            if (waiting == target) { waiting = null; waitingInfo = null; }
            if (anchor == target) Hide();
        }

        /// <summary>Shows the card for this element now (without the wait).</summary>
        public static void Show(VisualElement target, Func<CardInfo> info)
        {
            if (card == null || info == null) return;
            waiting = null; waitingInfo = null;
            var i = info();
            if (i == null) { Hide(); return; }
            anchor = target; provider = info;
            Fill(i);
            card.RemoveFromClassList("hidden");
            card.BringToFront();
            Place();
        }

        public static void Hide()
        {
            anchor = null; provider = null;
            waiting = null; waitingInfo = null;
            if (card != null) card.AddToClassList("hidden");
        }

        /// <summary>Refills the open card (numbers change as the match runs).</summary>
        public static void Refresh()
        {
            if (waiting != null && UnityEngine.Time.unscaledTime - waitingSince >= WaitSeconds)
            {
                if (waiting.panel != null && Visible(waiting)) Show(waiting, waitingInfo);
                else { waiting = null; waitingInfo = null; }
            }
            if (!Open || provider == null) return;
            if (anchor == null || anchor.panel == null || !Visible(anchor)) { Hide(); return; }
            // Five times a second is enough for the numbers, and leaves the frames between without garbage.
            if (Time.unscaledTime < nextFill && Time.unscaledTime > nextFill - 1f) return;
            nextFill = Time.unscaledTime + 0.2f;
            var i = provider();
            if (i != null) ShowPrice(i);
            if (i != null && i.AllText() != (lastInfo != null ? lastInfo.AllText() : null)) Fill(i);
        }

        static bool Visible(VisualElement e)
        {
            for (var p = e; p != null; p = p.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        static void Fill(CardInfo i)
        {
            lastInfo = i;
            title.text = i.Title;
            from.Clear();
            foreach (var f in i.From)
            {
                var row = HudArt.Box("hover-card__style", from);
                var emblem = new StyleEmblem("hover-card__emblem");
                emblem.Set(f);
                row.Add(emblem);
                HudArt.Text(f.faction, "hover-card__style-name", row);
            }
            bool image = !string.IsNullOrEmpty(i.IconClass);
            iconImage.ClearClassList();
            iconImage.AddToClassList("icon");
            iconImage.AddToClassList("hover-card__image");
            if (image) iconImage.AddToClassList(i.IconClass);
            iconImage.EnableInClassList("hidden", !image);
            icon.EnableInClassList("hidden", image);
            if (!image) icon.Set(i.Icon ?? "building");
            Lines(effects, i.Effects, "hover-card__effect tip__body");
            beside.Clear();
            beside.EnableInClassList("hidden", i.Beside.Length == 0);
            foreach (var key in i.BesideIcons) { var friend = new DrawnIcon(key); friend.AddToClassList("hover-card__friend"); beside.Add(friend); }
            HudArt.Text(i.Beside, "hover-card__effect tip__body", beside);
            string c = i.CostLine();
            cost.text = c;
            cost.EnableInClassList("hidden", c.Length == 0);
            ShowPrice(i);
            i.Needs.Remove(i.Blocked); // said once, in red
            Lines(needs, i.Needs, "hover-card__need tip__body");
            Lines(wanted, i.WantedBy, "hover-card__want tip__body");
            blocked.text = i.Blocked ?? "";
            blocked.EnableInClassList("hidden", string.IsNullOrEmpty(i.Blocked));
            hint.text = i.Hint ?? "";
            hint.EnableInClassList("hidden", string.IsNullOrEmpty(i.Hint));
        }

        static void ShowPrice(CardInfo i)
        {
            bool any = i.Wood + i.Stone + i.Gold + i.Food > 0;
            if (any) priceTag.Set(i.Wood, i.Gold, i.Food, i.Stone); else priceTag.SetShort(i.CostNote ?? "");
            string time = i.Ticks > 0 ? CardInfo.Time(i.Ticks) : "";
            if (priceTime.text != time) priceTime.text = time;
            price.EnableInClassList("hidden", !any && string.IsNullOrEmpty(i.CostNote) && time.Length == 0);
        }

        static void Lines(VisualElement box, List<string> lines, string cls)
        {
            box.Clear();
            foreach (var l in lines)
            {
                // A line that starts with a box is drawn with a real tick.
                bool met = l.StartsWith("[x] ", StringComparison.Ordinal), open = l.StartsWith("[ ] ", StringComparison.Ordinal);
                if (!met && !open) { HudArt.Text(l, cls, box); continue; }
                var row = HudArt.Box("hover-card__check", box);
                var tick = new DrawnIcon("check", met ? new Color(0.56f, 0.83f, 0.42f) : Color.clear);
                tick.AddToClassList("hover-card__tick");
                row.Add(tick);
                HudArt.Text(l.Substring(4), cls + (met ? " hover-card__need--met" : ""), row);
            }
            box.EnableInClassList("hidden", lines.Count == 0);
        }

        // What the card must not lie on: its thing, and the buttons that hang under it while it is hovered (a stock's
        // Buy and Sell). Pictures get a card beside them, never over them.
        static UnityEngine.Rect Covered(VisualElement target)
        {
            var r = target.worldBound;
            var hung = target.Q(className: "hangs-below");
            if (hung == null || hung.resolvedStyle.display == DisplayStyle.None || !(hung.worldBound.height > 0f)) return r;
            var h = hung.worldBound;
            return UnityEngine.Rect.MinMaxRect(Mathf.Min(r.xMin, h.xMin), Mathf.Min(r.yMin, h.yMin), Mathf.Max(r.xMax, h.xMax), Mathf.Max(r.yMax, h.yMax));
        }

        // Beside the anchor: above it when it sits low on the screen, else below; then clamped inside the panel.
        static void Place()
        {
            if (anchor == null || card == null || card.parent == null || card.ClassListContains("hidden")) return;
            var screen = card.parent.layout;
            var a = card.parent.WorldToLocal(Covered(anchor));
            float w = card.layout.width, h = card.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 1f) return;
            float x, y;
            var panel = Holder(anchor);
            if (panel != null && BesidePanel(card.parent.WorldToLocal(panel.worldBound), a, w, h, screen, out x, out y)) { Put(x, y); return; }
            x = a.center.x - w * 0.5f;
            // Over the whole build bar, not only the building: its tabs stay free.
            for (var p = anchor.parent; p != null; p = p.parent) if (p.name == "build-bar") a.yMin = Mathf.Min(a.yMin, card.parent.WorldToLocal(p.worldBound).yMin);
            y = a.yMin - Gap - h;
            if (y < Margin) y = a.yMax + Gap;
            if (y + h > screen.height - Margin)
            {
                // No room above or below: to the side.
                y = Mathf.Clamp(a.center.y - h * 0.5f, Margin, screen.height - Margin - h);
                x = a.xMin - Gap - w;
                if (x < Margin) x = a.xMax + Gap;
            }
            x = Mathf.Clamp(x, Margin, Mathf.Max(Margin, screen.width - Margin - w));
            y = Mathf.Clamp(y, Margin, Mathf.Max(Margin, screen.height - Margin - h));
            Put(x, y);
        }

        // The match panel the anchor stands in, or null.
        static VisualElement Holder(VisualElement e)
        {
            for (var p = e.parent; p != null; p = p.parent) if (p != card && p.ClassListContains(PanelKit.Panel)) return p;
            return null;
        }

        // A column of a panel keeps its card beside it, level with the thing, so the card never hides the panel it is about.
        static bool BesidePanel(Rect panel, Rect a, float w, float h, Rect screen, out float x, out float y)
        {
            y = Mathf.Clamp(a.center.y - h * 0.5f, Margin, Mathf.Max(Margin, screen.height - Margin - h));
            x = panel.xMin - Gap - w;
            if (panel.width > 520f) return false;
            if (x >= Margin) return true;
            x = panel.xMax + Gap;
            return x + w <= screen.width - Margin;
        }

        static void Put(float x, float y)
        {
            if (Mathf.Abs(card.resolvedStyle.left - x) > 0.5f) card.style.left = x;
            if (Mathf.Abs(card.resolvedStyle.top - y) > 0.5f) card.style.top = y;
        }
    }
}
