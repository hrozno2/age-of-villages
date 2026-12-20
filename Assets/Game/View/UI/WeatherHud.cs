using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Weather round: one line under the announcement strip, top centre, in a match that has weather. While the
    /// weather is on: its name, what it does and the time left. Between spells: its name and the time until the next.
    /// Hidden in a match without weather. The text is rebuilt only when the shown second or state changes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class WeatherHud : IHudPart
    {
        /// <summary>The last line shown, empty when hidden (tests).</summary>
        public static string LastLine { get; private set; }

        MatchRunner runner;
        Label line;
        int shownSeconds = -2;
        bool shownOn, shownVisible = true;
        WeatherDef shownDef;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q("weather-readout");
            if (old != null) old.RemoveFromHierarchy();
            line = new Label { name = "weather-readout", pickingMode = PickingMode.Ignore };
            line.AddToClassList("caption");
            line.AddToClassList("weather-readout");
            var s = line.style;
            s.position = Position.Absolute; s.left = new Length(50, LengthUnit.Percent); s.marginLeft = -300; s.width = 600; s.top = 170; s.whiteSpace = WhiteSpace.Normal;
            s.fontSize = 13; s.color = HudArt.Cream; s.unityTextAlign = TextAnchor.MiddleCenter;
            s.paddingLeft = s.paddingRight = 8; s.paddingTop = s.paddingBottom = 3;
            s.marginTop = s.marginBottom = 0;
            s.backgroundColor = new Color(0.16f, 0.11f, 0.07f, 0.86f);
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4;
            (root.Q("hud") ?? root).Add(line);
            shownSeconds = -2; shownDef = null; shownVisible = true;
            LastLine = "";
            Refresh();
        }

        public void Refresh()
        {
            if (line == null) return;
            var m = runner != null ? runner.Match : null;
            var w = m != null ? m.State.Weather : null;
            bool visible = w != null && m.State.Winner == Winner.None;
            if (visible != shownVisible)
            {
                shownVisible = visible;
                line.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) LastLine = "";
            }
            if (!visible) return;
            bool on = WeatherSystem.Active(m.State);
            int ticks = WeatherSystem.TicksToChange(m.State);
            int seconds = ticks < 0 ? -1 : Mathf.CeilToInt(ticks * MatchRunner.TickSeconds);
            if (seconds == shownSeconds && on == shownOn && w == shownDef) return;
            shownSeconds = seconds; shownOn = on; shownDef = w;
            string clock = seconds < 0 ? "" : (seconds / 60) + ":" + (seconds % 60).ToString("00");
            LastLine = on
                ? w.name + ": " + Effects(w, m.Defs) + (clock.Length > 0 ? "  (" + clock + " left)" : "")
                : w.name + " in " + clock;
            line.text = LastLine;
            line.style.color = on ? HudArt.Noon : HudArt.Neutral;
        }

        /// <summary>What a weather does while it is on, in words with its numbers: the rules' own text (WeatherSystem.Effects), so the two cannot disagree.</summary>
        public static string Effects(WeatherDef w, GameDefs defs)
        {
            return WeatherSystem.Effects(w, defs);
        }
    }
}
