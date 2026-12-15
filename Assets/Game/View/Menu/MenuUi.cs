using System;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>Small element factories for the menus, in the HUD's look (Hud.uss menu buttons, Menu.uss for the rest).</summary>
    public static class MenuUi
    {
        public static VisualElement Box(string cls, VisualElement parent = null, string name = null)
        {
            var e = new VisualElement();
            if (name != null) e.name = name;
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) e.AddToClassList(c);
            if (parent != null) parent.Add(e);
            return e;
        }

        public static Label Text(string text, string cls, VisualElement parent = null, string name = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (name != null) l.name = name;
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) l.AddToClassList(c);
            if (parent != null) parent.Add(l);
            return l;
        }

        public static Button Button(string name, string text, Action onClick, bool primary, string extra = null)
        {
            var b = new Button(onClick) { name = name, text = text, focusable = false };
            b.ClearClassList();
            b.AddToClassList("menu-button");
            if (primary) b.AddToClassList("menu-button--primary");
            if (!string.IsNullOrEmpty(extra)) foreach (var c in extra.Split(' ')) b.AddToClassList(c);
            return b;
        }

        public static VisualElement Rule(VisualElement parent)
        {
            var r = Box("info-card__rule", parent);
            r.pickingMode = PickingMode.Ignore;
            return r;
        }
    }
}
