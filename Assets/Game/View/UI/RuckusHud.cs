using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: an orc town's Ruckus meter, a thin bar with its name over it that comes with the first blow, glows
    /// while the town roars, drains as the roar runs out and goes once it has stood empty for a while. Also says each people's one tip (RaceDef.tip) once a match.
    /// </summary>
    public sealed class RuckusHud : IHudPart
    {
        public const string RowName = "ruckus-row";
        static readonly Color Ember = new Color(0.86f, 0.36f, 0.14f, 1f), Trough = new Color(0.07f, 0.045f, 0.03f, 1f);
        const int TipUntilTick = 3000, EmptyTicks = 100;

        MatchRunner runner;
        VisualElement row, fill;
        Label words;
        int shown = -1, fedAt;
        Match boundTo;
        bool tipped;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            boundTo = null;
            var old = root.Q(RowName);
            if (old != null) old.RemoveFromHierarchy();
            row = new VisualElement { name = RowName, pickingMode = PickingMode.Position };
            var s = row.style;
            s.position = Position.Absolute; s.left = 4; s.bottom = 518; s.width = 260; s.height = 30;
            var trough = new VisualElement { pickingMode = PickingMode.Ignore };
            row.Add(trough);
            s = trough.style;
            s.position = Position.Absolute; s.left = 0; s.right = 0; s.bottom = 0; s.height = 10;
            s.backgroundColor = Trough;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = HudArt.Brass;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 3;
            fill = new VisualElement { name = "ruckus-fill", pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute; fill.style.left = 0; fill.style.top = 0; fill.style.bottom = 0;
            trough.Add(fill);
            words = new Label { name = "ruckus-words", pickingMode = PickingMode.Ignore };
            words.style.position = Position.Absolute; words.style.left = 0; words.style.right = 0; words.style.bottom = 11;
            words.style.marginTop = words.style.marginBottom = words.style.paddingTop = words.style.paddingBottom = 0;
            words.style.fontSize = 14; words.style.color = HudArt.Cream; words.style.unityFontStyleAndWeight = FontStyle.Bold; words.style.textShadow = new TextShadow { offset = new Vector2(1f, 1f), color = Color.black };
            row.Add(words);
            row.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(row);
            HoverCard.Attach(row, () => new CardInfo { Title = "The Ruckus", Icon = "boon", Hint = Hover(runner.Match.Defs.houseRules.stream.ruckus) });
        }

        /// <summary>What fills the bar and what it does, with the numbers of the match.</summary>
        public static string Hover(RuckusRules r)
        {
            return "Every blow your side gives or takes fills it. Full: your buildings send soldiers " + (r.roarWaitPercent == 50 ? "twice" : (100f / r.roarWaitPercent).ToString("0.#") + " times") + " as fast for " + HudArt.Seconds(r.roarTicks) + " seconds.";
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (row == null || m == null) return;
            var s = m.State;
            int me = runner.HumanPlayer;
            bool core = Stream.On(s);
            if (boundTo != m)
            {
                boundTo = m; shown = -1; tipped = false; fedAt = int.MinValue / 2;
            }
            if (core && RuckusSystem.Has(s, me) && s.Peoples.Ruckus.Meter[me] > 0) fedAt = s.Tick;
            row.style.display = s.Tick - fedAt < EmptyTicks ? DisplayStyle.Flex : DisplayStyle.None;
            if (!core) return;
            if (!tipped && s.Tick < TipUntilTick) // the list takes it when tips may speak
            {
                var race = RaceSystem.Def(s, m.Defs, me);
                tipped = race == null || string.IsNullOrEmpty(race.tip) || EventFeed.Post(NewsKind.Brass, "people", race.tip);
            }
            if (!RuckusSystem.Has(s, me)) return;
            bool roar = RuckusSystem.Roaring(s, me);
            int points = RuckusSystem.Points(s, me), key = points + (roar ? 1000 : 0);
            if (key == shown) return;
            shown = key;
            fill.style.width = Length.Percent(points * 100f / RuckusSystem.Rules(s, m.Defs).max);
            fill.style.backgroundColor = roar ? HudArt.Noon : Ember;
            words.style.color = roar ? HudArt.Noon : HudArt.Cream;
            words.text = roar ? "THE RUCKUS ROARS!" : "The Ruckus";
        }
    }
}
