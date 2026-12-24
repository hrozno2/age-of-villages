using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Keyboard and gamepad focus for the front end, independent of the pointer: arrow keys, the d-pad or the left stick
    /// move a brass focus ring to the nearest button in that direction, Tab and Shift-Tab step through them in order,
    /// Enter, Space or the south button press it, and Esc or the east button goes back. Moving the mouse over a button
    /// moves the ring there too. While a text field has the keyboard, only Esc and Enter are read.
    /// </summary>
    public sealed class MenuNav
    {
        public const string FocusClass = "fe-focus", SkipClass = "fe-nonav";

        readonly VisualElement root;
        readonly List<VisualElement> candidates = new List<VisualElement>();
        VisualElement current;
        string wanted;
        float stickReady;

        /// <summary>The ring was moved here by key or pad (null: the screen changed): its hover text follows (<see cref="MenuTip"/>).</summary>
        public System.Action<VisualElement> Moved;

        public MenuNav(VisualElement root) { this.root = root; }

        public VisualElement Current { get { return current; } }

        /// <summary>After a screen is built: focus goes to the element named <paramref name="name"/> (else the first primary button).</summary>
        public void Reset(string name = null) { wanted = name; Set(null); if (Moved != null) Moved(null); }

        /// <summary>Keeps the ring on the element of this name if a refresh rebuilt it.</summary>
        public void Keep() { wanted = current != null ? current.name : wanted; }

        public void Set(VisualElement e)
        {
            if (current == e) return;
            if (current != null) current.RemoveFromClassList(FocusClass);
            current = e;
            if (current != null) current.AddToClassList(FocusClass);
        }

        /// <summary>Hover moved here (from the pointer): the ring follows.</summary>
        public void Hovered(VisualElement e) { if (Usable(e)) Set(e); }

        static bool Shown(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 1f;
        }

        static bool Usable(VisualElement e)
        {
            return e != null && (e is Button || e is TextField) && !e.ClassListContains(SkipClass) && e.enabledInHierarchy && Shown(e);
        }

        void Collect()
        {
            candidates.Clear();
            Scope().Query<VisualElement>().ForEach(e => { if (Usable(e)) candidates.Add(e); });
        }

        // A card that must be answered (class "fe-modal", shown) keeps the ring to itself.
        VisualElement Scope()
        {
            VisualElement modal = root.Q(className: "fe-modal");
            return modal != null && modal.resolvedStyle.display != DisplayStyle.None ? modal : root;
        }

        /// <summary>Reads the keys and pad. Returns true when back was asked for.</summary>
        public bool Tick()
        {
            if (root == null || root.panel == null) return false;
            if (current != null && (current.panel == null || !Usable(current)))
            {
                if (current.panel == null) wanted = wanted ?? current.name;
                Set(null);
            }
            if (current != null) { var scope = Scope(); if (scope != root && !scope.Contains(current)) Set(null); }
            if (current == null)
            {
                Collect();
                VisualElement pick = null;
                if (!string.IsNullOrEmpty(wanted)) foreach (var c in candidates) if (c.name == wanted) { pick = c; break; }
                if (pick == null) foreach (var c in candidates) if (c.ClassListContains("menu-button--primary")) { pick = c; break; }
                if (pick == null && candidates.Count > 0) pick = candidates[0];
                if (pick != null) { wanted = null; Set(pick); }
            }

            var k = Keyboard.current;
            var pad = Gamepad.current;
            bool typing = root.panel.focusController != null && root.panel.focusController.focusedElement is TextField
                || root.panel.focusController != null && root.panel.focusController.focusedElement is VisualElement fe && fe.parent is TextField;
            bool back = (k != null && k.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (typing)
            {
                if (back || (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)))
                {
                    root.panel.focusController.focusedElement?.Blur();
                    return false;
                }
                return false;
            }

            Vector2 dir = Vector2.zero;
            if (k != null)
            {
                if (k.upArrowKey.wasPressedThisFrame) dir = Vector2.down;
                else if (k.downArrowKey.wasPressedThisFrame) dir = Vector2.up;
                else if (k.leftArrowKey.wasPressedThisFrame) dir = Vector2.left;
                else if (k.rightArrowKey.wasPressedThisFrame) dir = Vector2.right;
                if (k.tabKey.wasPressedThisFrame) Step(k.shiftKey.isPressed ? -1 : 1);
            }
            if (pad != null)
            {
                if (pad.dpad.up.wasPressedThisFrame) dir = Vector2.down;
                else if (pad.dpad.down.wasPressedThisFrame) dir = Vector2.up;
                else if (pad.dpad.left.wasPressedThisFrame) dir = Vector2.left;
                else if (pad.dpad.right.wasPressedThisFrame) dir = Vector2.right;
                var s = pad.leftStick.ReadValue();
                if (s.magnitude < 0.3f) stickReady = 0f;
                else if (Time.unscaledTime >= stickReady)
                {
                    dir = Mathf.Abs(s.x) > Mathf.Abs(s.y) ? (s.x > 0 ? Vector2.right : Vector2.left) : (s.y > 0 ? Vector2.down : Vector2.up);
                    stickReady = Time.unscaledTime + (stickReady == 0f ? 0.4f : 0.15f);
                }
            }
            if (dir != Vector2.zero) Move(dir);

            bool submit = (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
            if (submit) Submit();
            return back;
        }

        public void Step(int by)
        {
            Collect();
            if (candidates.Count == 0) return;
            int i = current != null ? candidates.IndexOf(current) : -1;
            i = ((i + by) % candidates.Count + candidates.Count) % candidates.Count;
            Set(candidates[i]);
            Arrived();
        }

        /// <summary>Moves the ring to the nearest usable element in that screen direction (y down).</summary>
        public void Move(Vector2 dir)
        {
            Collect();
            if (current == null) { if (candidates.Count > 0) Set(candidates[0]); return; }
            var from = current.worldBound;
            VisualElement best = null;
            float bestScore = float.MaxValue;
            foreach (var c in candidates)
            {
                if (c == current) continue;
                var to = c.worldBound;
                var d = to.center - from.center;
                float along = Vector2.Dot(d, dir);
                // Must lie past the current element's edge in that direction (rows of cards overlap in the other axis).
                float edge = dir.x != 0f ? (from.width + to.width) * 0.25f : (from.height + to.height) * 0.25f;
                if (along <= edge * 0.5f) continue;
                float across = Mathf.Abs(dir.x != 0f ? d.y : d.x);
                float score = along + across * 2.2f;
                if (score < bestScore) { bestScore = score; best = c; }
            }
            if (best != null) { Set(best); Arrived(); }
        }

        // The ring got somewhere by key or pad: it ticks, a list scrolls to it, and its hover text opens.
        void Arrived()
        {
            Sfx.Play(Sound.UiHover);
            var list = current.GetFirstAncestorOfType<ScrollView>();
            if (list != null) list.ScrollTo(current);
            if (Moved != null) Moved(current);
        }

        public void Submit()
        {
            if (current == null) return;
            if (current is TextField tf) { tf.Focus(); return; }
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = current; current.SendEvent(e); }
        }
    }
}
