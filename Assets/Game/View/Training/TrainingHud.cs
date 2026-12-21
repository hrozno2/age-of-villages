using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Keeps everything a mission has not shown yet off the HUD. It works from what may show, not from what must hide:
    /// an element nobody listed here stays off the screen, so a panel added to the HUD later cannot leak into a lesson.
    /// </summary>
    public static class TrainingHud
    {
        public const string OffClass = "training-off";

        // What each word of a mission's unlock lists brings on screen, by element name.
        static readonly Dictionary<string, string[]> Elements = new Dictionary<string, string[]>
        {
            { "ui:hero", new[] { "hero-portrait", "hero-name", "hero-level", "hero-hp-fill", "hero-hp-ticks", "hero-hp", "hero-intent" } },
            { "order:focus", new[] { "hero-focuses" } },
            { "order:stance", new[] { "hero-stances" } },
            { "ui:items", new[] { "hero-items" } },
            { "ui:purse", new[] { "hero-purse" } },
            { "ui:signature", new[] { "hero-ability" } },
            { "ui:stock", new[] { "food-value", "wood-value", "gold-value" } },
            { "ui:people", new[] { "population-value", "free-value" } },
            { "ui:wave", new[] { "wave-timer" } },
            { "order:board", new[] { "board-panel" } },
            { "order:workers", new[] { "info-name", "info-workers-panel" } },
            { "order:craft", new[] { "shop-panel" } },
            { "order:path", new[] { PathPicker.RegionName } },
            { "ui:plan", new[] { TownPlanPanel.ToggleName, TownPlanPanel.PanelName } },
            { "ui:minimap", new[] { "minimap" } },
        };

        static readonly string[] Always = { "world-labels", "pause-menu", "end-screen" };

        static readonly HashSet<string> shown = new HashSet<string>();

        /// <summary>The names of the elements on screen at this step.</summary>
        public static HashSet<string> Shown(MatchState s, GameDefs d)
        {
            shown.Clear();
            foreach (var n in Always) shown.Add(n);
            foreach (var kv in Elements)
                if (TrainingSystem.Unlocked(s, d, kv.Key)) foreach (var n in kv.Value) shown.Add(n);
            foreach (var b in d.buildings) if (TrainingSystem.Unlocked(s, d, "build:" + b.id)) shown.Add("build-" + b.id);
            if (TrainingSystem.Unlocked(s, d, "order:wall")) shown.Add(BuildBar.WallButton);
            return shown;
        }

        /// <summary>Puts the HUD in step with what the mission has shown.</summary>
        public static void Apply(VisualElement hud, MatchState s, GameDefs d)
        {
            var on = Shown(s, d);
            for (int i = 0; i < hud.childCount; i++) Mark(hud[i], on);
            // The shop's recipes: only those this mission makes.
            hud.Query<VisualElement>(className: "shop-item").ForEach(c =>
                c.EnableInClassList(OffClass, !TrainingSystem.Unlocked(s, d, "item:" + c.name.Replace("shop-item-", ""))));
            bool fuse = TrainingSystem.Unlocked(s, d, "order:fuse");
            for (int i = 0; i < s.Players[0].BoardSlots.Length; i++)
            {
                var f = hud.Q("slot-fuse-" + i);
                if (f != null) f.EnableInClassList(OffClass, !fuse);
            }
            foreach (var n in Extras) { var e = hud.Q(n); if (e != null) e.AddToClassList(OffClass); }
            // The sheet keeps its numbers on the stats board; a lesson that has shown the purse shows that one row.
            var stats = hud.Q("hero-stats");
            if (stats != null) stats.style.display = TrainingSystem.Unlocked(s, d, "ui:purse") ? DisplayStyle.Flex : StyleKeyword.Null;
            var coin = hud.Q(className: "hero-panel__coin");
            if (coin != null) coin.EnableInClassList(OffClass, !TrainingSystem.Unlocked(s, d, "ui:purse"));
            var recipes = hud.Q("shop-by-item");
            if (recipes != null) recipes.RemoveFromClassList("hidden");
        }

        // Parts of a shown panel that no lesson talks about.
        static readonly string[] Extras = { "shop-auto", "shop-auto-next", "shop-discount", "shop-discount-line", "shop-send-wagon", "shop-view-hero", "shop-view-item", "shop-by-hero",
            "hero-focus-hunt", "hero-focus-points" }; // and the two orders no lesson uses

        /// <summary>Takes the marks off again (a match that is no lesson in the same HUD).</summary>
        public static void Clear(VisualElement hud)
        {
            hud.Query<VisualElement>(className: OffClass).ForEach(e => e.RemoveFromClassList(OffClass));
            var stats = hud.Q("hero-stats");
            if (stats != null) stats.style.display = StyleKeyword.Null;
        }

        static readonly HashSet<string> Whole = new HashSet<string> { "hero-focuses", "hero-stances", "hero-items", "shop-panel", "board-panel", "info-workers-panel" };
        static readonly System.Action<VisualElement> Unmark = c => c.RemoveFromClassList(OffClass);

        // True when the element, or something in it, may show.
        static bool Mark(VisualElement e, HashSet<string> on)
        {
            if (!string.IsNullOrEmpty(e.name) && on.Contains(e.name))
            {
                e.RemoveFromClassList(OffClass);
                // A row of orders shows whole, its buttons too: a step that closed it had marked them off one by one.
                if (Whole.Contains(e.name)) e.Query<VisualElement>(className: OffClass).ForEach(Unmark);
                return true;
            }
            int n = e.childCount;
            bool any = false;
            bool next = false;
            for (int i = n - 1; i >= 0; i--)
            {
                var c = e[i];
                // A caption or an icon stays with what it stands before.
                bool loose = string.IsNullOrEmpty(c.name) && c.childCount == 0;
                bool show = loose ? next : Mark(c, on);
                if (loose) c.EnableInClassList(OffClass, !show);
                next = show;
                any |= show;
            }
            e.EnableInClassList(OffClass, !any);
            return any;
        }
    }
}
