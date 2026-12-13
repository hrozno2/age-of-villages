using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The human's heroes, one tile each in slot order (stream B): name, health, level, purse, lane and what the hero
    /// is doing. A click selects that hero in the <see cref="HeroPanel"/>. A dead hero's tile is greyed.
    /// </summary>
    public sealed class RosterStrip : IHudPart
    {
        const string StripName = "roster-strip";

        MatchRunner runner;
        HeroPanel panel;
        VisualElement root, strip;
        Tile[] tiles = new Tile[0];
        Match boundTo;

        sealed class Tile
        {
            public Button Box;
            public VisualElement Fill;
            public Label Name, Level, Purse, Lane, Intent;
            public int Hp = int.MinValue, Max = -1, Lv = -1, Gold = -1, Def = -1;
            public string LaneText = "", IntentText = "";
            public bool Selected, Dead, Fresh = true;
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            var old = root.Q(StripName);
            if (old != null) old.RemoveFromHierarchy();
            strip = new VisualElement { name = StripName, pickingMode = PickingMode.Ignore };
            strip.AddToClassList("roster-strip");
            root.Add(strip);
            tiles = new Tile[0];
            boundTo = null;
        }

        public void Refresh()
        {
            if (strip == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            if (boundTo != m || tiles.Length != s.TeamSize) MakeTiles(m);
            if (panel == null) panel = Object.FindAnyObjectByType<HeroPanel>();
            int selected = panel != null ? panel.Slot : 0;
            var heroes = m.Defs.heroes;
            for (int slot = 0; slot < tiles.Length; slot++)
            {
                var h = Teams.At(s, runner.HumanPlayer, slot);
                if (h == null) continue;
                var t = tiles[slot];
                var unit = HeroSystem.HeroUnit(s, h);
                bool dead = unit == null;
                if (h.Def != t.Def && heroes != null && h.Def >= 0 && h.Def < heroes.Count)
                {
                    t.Name.text = heroes[h.Def].name;
                    t.Def = h.Def;
                }
                int max = dead ? Mathf.Max(1, t.Max) : Mathf.Max(1, unit.MaxHp);
                int hp = dead ? 0 : unit.Hp;
                if (hp != t.Hp || max != t.Max)
                {
                    t.Fill.style.width = Length.Percent(100f * hp / max);
                    t.Fill.EnableInClassList("low", hp * 100 < max * 35);
                    t.Hp = hp; t.Max = max;
                }
                if (h.Level != t.Lv) { t.Level.text = "Lv " + h.Level; t.Lv = h.Level; }
                int gold = h.Purse / 1000;
                if (gold != t.Gold) { t.Purse.text = gold + " gold"; t.Gold = gold; }
                var plan = TeamSystem.Of(s, h);
                string lane = HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams);
                if (lane != t.LaneText) { t.Lane.text = lane; t.LaneText = lane; }
                string intent = HeroPanel.Intent(h);
                if (intent != t.IntentText) { t.Intent.text = intent; t.IntentText = intent; }
                if (t.Fresh || dead != t.Dead) { t.Box.EnableInClassList("dead", dead); t.Dead = dead; }
                bool sel = slot == selected;
                if (t.Fresh || sel != t.Selected) { t.Box.EnableInClassList("selected", sel); t.Selected = sel; }
                t.Fresh = false;
            }
        }

        void MakeTiles(Match m)
        {
            strip.Clear();
            boundTo = m;
            int n = m.State.TeamSize;
            tiles = new Tile[n];
            // A single hero already has the hero panel; the strip earns its space with a team.
            strip.EnableInClassList("hidden", n <= 1);
            for (int slot = 0; slot < n; slot++)
            {
                int pick = slot;
                var t = tiles[slot] = new Tile();
                t.Box = new Button(() => Select(pick)) { name = "roster-tile-" + slot, focusable = false, text = "" };
                t.Box.ClearClassList();
                t.Box.AddToClassList("roster-tile");
                var head = new VisualElement { pickingMode = PickingMode.Ignore };
                head.AddToClassList("roster-tile__head");
                t.Name = NewLabel("roster-name", head);
                t.Level = NewLabel("roster-level", head);
                t.Box.Add(head);
                var bar = new VisualElement { name = "roster-hp", pickingMode = PickingMode.Ignore };
                bar.AddToClassList("roster-tile__bar");
                t.Fill = new VisualElement { name = "roster-hp-fill", pickingMode = PickingMode.Ignore };
                t.Fill.AddToClassList("roster-tile__fill");
                bar.Add(t.Fill);
                t.Box.Add(bar);
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("roster-tile__head");
                t.Lane = NewLabel("roster-lane", row);
                t.Purse = NewLabel("roster-purse", row);
                t.Box.Add(row);
                t.Intent = NewLabel("roster-intent", t.Box);
                strip.Add(t.Box);
            }
        }

        static Label NewLabel(string name, VisualElement parent)
        {
            var l = new Label { name = name, pickingMode = PickingMode.Ignore };
            l.AddToClassList("roster-tile__" + name.Substring("roster-".Length));
            parent.Add(l);
            return l;
        }

        void Select(int slot)
        {
            if (panel == null) panel = Object.FindAnyObjectByType<HeroPanel>();
            if (panel != null) panel.Select(slot);
        }
    }
}
