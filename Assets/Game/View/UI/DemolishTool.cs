using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's Demolish button in the bottom bar (owner, 25 Dec): press it, then click the building that shall go.
    /// The one under the pointer lights up red and the line over the bar says what it gives back. One click ends it; with
    /// Shift held it goes on to the next. Right-click, Esc or the button again leave it.
    /// </summary>
    public sealed class DemolishTool : IHudPart
    {
        public const string ButtonName = "tool-demolish", HintName = "demolish-hint";
        static readonly Color Red = new Color(1f, 0.22f, 0.12f);

        MatchRunner runner;
        PlacementController placement;
        OverlayView overlay;
        Button button;
        Label hint;
        readonly List<int> under = new List<int>();
        bool shown;
        int shownId = -1;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            overlay = runner.GetComponent<OverlayView>();
            var old = root.Q(HintName);
            if (old != null) old.RemoveFromHierarchy();
            button = null;
            shown = false;
            var tools = root.Q(MatchScreen.ToolsName);
            if (tools == null || placement == null || !CoreScreen.On(runner)) return;
            button = new Button(() => { if (!placement.InputBlocked) placement.SetDemolishing(!placement.Demolishing); }) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("tool-button");
            HudArt.Text("Demolish", "tool-button__word", button);
            HoverCard.Attach(button, () => new CardInfo { Title = "Demolish", Icon = "down", Hint = "Press it, then click the building that shall go. Hold Shift for several." });
            tools.Add(button);
            hint = HudArt.Text("", "demolish-hint", root.Q("hud") ?? root, HintName);
            hint.style.display = DisplayStyle.None;
        }

        public void Refresh()
        {
            if (button == null) return;
            bool on = placement.Demolishing;
            if (on != shown)
            {
                shown = on;
                shownId = -1;
                button.EnableInClassList("current", on);
                hint.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on && overlay != null) overlay.Light(null);
            }
            if (!on || placement.DemolishUnder == shownId) return;
            shownId = placement.DemolishUnder;
            under.Clear();
            var s = runner.Match.State; var d = runner.Match.Defs;
            var b = shownId == 0 ? null : s.Buildings.Find(x => x.Id == shownId);
            string word = "Click the building that shall go. Right-click or Esc to stop";
            if (b != null && b.Owner == runner.HumanPlayer)
            {
                string name = d.buildings[b.Def].name;
                if (DemolishActions.May(s, d, runner.HumanPlayer, b.Id)) { under.Add(b.Id); word = name + ": gives back " + DemolishActions.GivesBack(s, d, b); }
                else word = name + (Demolition.TearingDown(s, b.Id) ? " is coming down" : " has to stay");
            }
            PanelKit.Set(hint, word);
            if (overlay != null) overlay.Light(under, Red);
        }
    }
}
