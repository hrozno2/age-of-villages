using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's screen (owner, 23 Dec: "we in general have too much ui"): only the top middle row, the stocks in
    /// the corner, and one bottom bar with everything else in it. Over the minimap stand the five heroes as small squares
    /// (the roster tiles, restyled) and over them the one message list, five lines tall (as wide as the minimap) and scrollable back
    /// (<see cref="EventFeed"/>), which also takes the chat, the next step and the deputy's tips. This part, built last,
    /// puts <see cref="ClassName"/> on the HUD (HudCore.uss hangs the layout on it) and moves the small buttons under the
    /// stocks into the bottom bar's trail block (<see cref="StreamControls"/>). Nothing of the normal game changes.
    /// </summary>
    public sealed class CoreScreen : IHudPart
    {
        public const string ClassName = "hud--core";

        /// <summary>Whether this match is the core game, whose screen this is.</summary>
        public static bool On(MatchRunner r) { return r != null && r.Match != null && Stream.On(r.Match.State); }

        public void Build(VisualElement root, MatchRunner runner)
        {
            var hud = root.Q("hud") ?? root;
            bool on = On(runner);
            hud.EnableInClassList(ClassName, on);
            if (!on) return;
            var tools = root.Q(MatchScreen.ToolsName);
            var slot = root.Q(StreamControls.ToolsSlot);
            if (tools == null || slot == null) return;
            tools.RemoveFromClassList("region");
            slot.Add(tools);
        }

        public void Refresh() { }
    }
}
