using System;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Element factories for the front end's look (Frontend.uss): buttons that take the keyboard focus ring when the
    /// pointer is over them, choice chips, and panel boxes. The <see cref="AudioEngine"/> makes every button tick and click.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FrontendUi
    {
        /// <summary>The menu's focus ring, set by <see cref="MainMenu"/> (hover moves it).</summary>
        public static MenuNav Nav;

        public static Button Button(string name, string text, Action onClick, bool primary, string extra = null)
        {
            var b = MenuUi.Button(name, text, onClick, primary, "fe-button" + (string.IsNullOrEmpty(extra) ? "" : " " + extra));
            Hook(b);
            return b;
        }

        /// <summary>A button with no text of its own, for building cards inside (map tabs, faction cards, chips).</summary>
        public static Button Card(string name, string cls, Action onClick)
        {
            var b = new Button(onClick) { name = name, focusable = false, text = "" };
            b.ClearClassList();
            foreach (var c in cls.Split(' ')) if (c.Length > 0) b.AddToClassList(c);
            Hook(b);
            return b;
        }

        static void Hook(Button b) { b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledInHierarchy && Nav != null) Nav.Hovered(b); }); }

        /// <summary>Fades an element in: it starts clear and the stylesheet's transition brings it up.</summary>
        public static void FadeIn(VisualElement e)
        {
            if (e == null) return;
            e.AddToClassList("fe-enter");
            e.schedule.Execute(() => e.RemoveFromClassList("fe-enter")).StartingIn(20);
        }
    }
}
