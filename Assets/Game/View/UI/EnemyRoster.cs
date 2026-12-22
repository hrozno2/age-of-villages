using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The enemy five on the right while the builder panels are collapsed (Hud.uxml "enemy-column"): the roster
    /// mirrored, portrait on the right in a square frame, with name, level, health and what each is doing.
    /// Refreshed only while it shows.
    /// </summary>
    public sealed class EnemyRoster : IHudPart
    {
        sealed class Tile
        {
            public HeroPortrait Portrait;
            public VisualElement Fill;
            public Label Name, Intent;
            public int Hp = int.MinValue, Max = 1;
        }

        MatchRunner runner;
        VisualElement column, hud;
        Tile[] tiles = new Tile[0];
        Match boundTo;

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            hud = root.Q("hud") ?? root;
            column = root.Q("enemy-column");
            column.Clear();
            tiles = new Tile[0];
            boundTo = null;
        }

        void Make(Match m)
        {
            column.Clear();
            boundTo = m;
            var s = m.State;
            int them = Sides.Rival(s, runner.HumanPlayer);
            var head = HudArt.Box("enemy-column__head panel-wood", column);
            HudArt.Text("AMBUSH", "caption", head);
            tiles = new Tile[s.TeamSize];
            var list = HudArt.Box("enemy-column__list panel-wood", column);
            for (int slot = 0; slot < s.TeamSize; slot++)
            {
                var t = tiles[slot] = new Tile();
                var box = HudArt.Box("roster-tile enemy", list, "enemy-tile-" + slot);
                var body = HudArt.Box("roster-tile__body", box);
                t.Name = HudArt.Text("", "roster-tile__name", body);
                var bar = HudArt.Box("roster-tile__bar", body);
                t.Fill = HudArt.Box("roster-tile__fill", bar);
                t.Intent = HudArt.Text("", "roster-tile__intent", body);
                t.Portrait = new HeroPortrait(false);
                box.Add(t.Portrait.Root);
                var h = Teams.At(s, them, slot);
                if (h != null) { t.Name.text = MatchEvents.HeroName(m.Defs, h.Def); t.Name.EnableInClassList("roster-tile__name--long", t.Name.text.Length > 12); }
            }
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || column == null || !hud.ClassListContains("hud--collapsed")) return;
            if (boundTo != m || tiles.Length != m.State.TeamSize) Make(m);
            var s = m.State;
            int them = Sides.Rival(s, runner.HumanPlayer);
            for (int slot = 0; slot < tiles.Length; slot++)
            {
                var h = Teams.At(s, them, slot);
                if (h == null) continue;
                var t = tiles[slot];
                // Fog of war: out of sight the health stays as last seen, and nothing says what the hero is up to.
                bool hidden = FogOfWar.HidesHero(s, h);
                t.Fill.parent.style.opacity = hidden ? 0.4f : 1f;
                if (hidden)
                {
                    t.Portrait.Show(m.Defs, h, true);
                    if (t.Hp == int.MinValue || t.Hp == 0) { t.Fill.style.width = Length.Percent(100f); t.Hp = int.MinValue; }
                    t.Intent.text = "Out of sight";
                    continue;
                }
                var u = HeroSystem.HeroUnit(s, h);
                t.Portrait.Show(m.Defs, h, u != null, StreamPlaces.InJail(s, h)); // the core game: "In jail"
                int hp = u != null ? u.Hp : 0;
                if (u != null) t.Max = Mathf.Max(1, u.MaxHp);
                if (hp != t.Hp) { t.Fill.style.width = Length.Percent(100f * hp / t.Max); t.Hp = hp; }
                t.Intent.text = HeroPanel.Intent(h);
            }
        }
    }
}
