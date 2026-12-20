using System;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Element factories for the front end's look (Frontend.uss): buttons that tick on hover, click when pressed and
    /// take the keyboard focus ring when the pointer is over them, choice chips, and panel boxes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FrontendUi
    {
        /// <summary>The menu's focus ring, set by <see cref="MainMenu"/> (hover moves it).</summary>
        public static MenuNav Nav;

        public static Button Button(string name, string text, Action onClick, bool primary, string extra = null, bool quiet = false)
        {
            var b = MenuUi.Button(name, text, onClick, primary, "fe-button" + (string.IsNullOrEmpty(extra) ? "" : " " + extra));
            // The plain leather buttons (a sheet's footer, the start buttons) carry a stitch; the title's list and its
            // links are bare words, and the other styled kinds keep their own look.
            if (string.IsNullOrEmpty(extra) || extra == "fe-start" || extra == "campaign-continue") HudSkin.Stitch(b);
            Hook(b, quiet);
            return b;
        }

        /// <summary>A button with no text of its own, for building cards inside (map tabs, faction cards, chips).</summary>
        public static Button Card(string name, string cls, Action onClick)
        {
            var b = new Button(onClick) { name = name, focusable = false, text = "" };
            b.ClearClassList();
            foreach (var c in cls.Split(' ')) if (c.Length > 0) b.AddToClassList(c);
            Hook(b, false);
            return b;
        }

        static void Hook(Button b, bool quiet)
        {
            b.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!b.enabledInHierarchy) return;
                MenuSounds.Hover();
                if (Nav != null) Nav.Hovered(b);
            });
            if (!quiet) b.clicked += MenuSounds.Press;
        }

        /// <summary>Fades an element in: it starts clear and the stylesheet's transition brings it up.</summary>
        public static void FadeIn(VisualElement e)
        {
            if (e == null) return;
            e.AddToClassList("fe-enter");
            e.schedule.Execute(() => e.RemoveFromClassList("fe-enter")).StartingIn(20);
        }
    }
}
