using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The human's heroes, one portrait tile each in slot order (stream B, HUD v2): portrait in its ring with the level
    /// and, while dead, the respawn seconds; name, level, a health bar with a tick every 100 hp, what the hero is
    /// doing; the ability with its cooldown sweep. A click selects that hero in the <see cref="HeroPanel"/>. A dead
    /// hero's tile is greyed. While the Hero Shop is open the tiles show the serving order and each hero's next item
    /// against its purse. Lives in Hud.uxml "roster-mount" (top left).
    /// </summary>
    public sealed class RosterStrip : IHudPart
    {
        const string StripName = "roster-strip";

        MatchRunner runner;
        HeroPanel panel;
        HudController hud;
        VisualElement root, mount, strip;
        Label header;
        Tile[] tiles = new Tile[0];
        Match boundTo;
        bool shownServing;

        sealed class Tile
        {
            public Button Box;
            public HeroPortrait Portrait;
            public VisualElement Fill, Ticks;
            public RadialCooldown Sweep;
            public VisualElement Ability;
            public Label Name, Level, Purse, Lane, Intent, Order;
            public int Hp = int.MinValue, Max = -1, Lv = -1, Gold = -1, Def = -1, Order0 = -1;
            public string LaneText = "", IntentText = "", PurseText = "", AbilityClass;
            public bool Selected, Dead, Fresh = true;
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            var old = root.Q(StripName);
            if (old != null) old.RemoveFromHierarchy();
            mount = root.Q("roster-mount") ?? root;
            var oldHeader = mount.Q("roster-header");
            if (oldHeader != null) oldHeader.RemoveFromHierarchy();
            var head = HudArt.Box("roster-header", mount, "roster-header");
            header = HudArt.Text("POSSE", "caption roster-header__title", head);
            HudArt.Text("Space: next hero", "roster-header__hint", head);
            strip = new VisualElement { name = StripName, pickingMode = PickingMode.Ignore };
            strip.AddToClassList("roster-strip");
            mount.Add(strip);
            tiles = new Tile[0];
            boundTo = null;
            shownServing = false;
        }

        public void Refresh()
        {
            if (strip == null || runner == null || runner.Match == null) return;
            var m = runner.Match;
            var s = m.State;
            if (boundTo != m || tiles.Length != s.TeamSize) MakeTiles(m);
            if (panel == null) panel = Object.FindAnyObjectByType<HeroPanel>();
            if (hud == null) hud = Object.FindAnyObjectByType<HudController>();
            int selected = panel != null ? panel.Slot : 0;
            bool serving = hud != null && hud.State != null && hud.State.ShopOpen;
            if (serving != shownServing)
            {
                strip.EnableInClassList("serving", serving);
                header.text = serving ? "SERVING ORDER" : "POSSE";
                shownServing = serving;
            }
            var sp = serving ? ShopSystem.Of(s, runner.HumanPlayer) : null;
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
                    t.Name.EnableInClassList("roster-tile__name--long", t.Name.text.Length > 12); // wiring: "The Prospector" fits
                    if (t.AbilityClass != null) t.Ability.RemoveFromClassList(t.AbilityClass);
                    t.AbilityClass = HudArt.Ability(m.Defs, h.Def);
                    t.Ability.AddToClassList(t.AbilityClass);
                    t.Def = h.Def;
                }
                t.Portrait.Show(m.Defs, h, !dead);
                int max = dead ? Mathf.Max(1, t.Max) : Mathf.Max(1, unit.MaxHp);
                int hp = dead ? 0 : unit.Hp;
                if (hp != t.Hp || max != t.Max)
                {
                    t.Fill.style.width = Length.Percent(100f * hp / max);
                    t.Fill.EnableInClassList("low", hp * 100 < max * 35);
                    if (max != t.Max) HealthTicks.Draw(t.Ticks, max);
                    t.Hp = hp; t.Max = max;
                }
                if (h.Level != t.Lv) { t.Level.text = "Lv " + h.Level; t.Lv = h.Level; }
                int gold = h.Purse / 1000;
                string purse = serving ? NextItem(s, m.Defs, h, gold) : gold + " gold";
                if (purse != t.PurseText) { t.Purse.text = purse; t.PurseText = purse; }
                var plan = TeamSystem.Of(s, h);
                string lane = HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams);
                if (lane != t.LaneText) { t.Lane.text = lane; t.LaneText = lane; }
                string intent = HeroPanel.Intent(h);
                if (intent != t.IntentText) { t.Intent.text = intent; t.IntentText = intent; }
                if (heroes != null && h.Def >= 0 && h.Def < heroes.Count && plan != null && heroes[h.Def].ability != null)
                {
                    int full = Mathf.Max(1, ShopSystem.AbilityCooldown(m.Defs, h, heroes[h.Def].ability.cooldownTicks));
                    t.Sweep.SetRemaining(dead ? 1f : plan.AbilityCooldown / (float)full);
                    t.Ability.EnableInClassList("ready", !dead && plan.AbilityCooldown <= 0);
                }
                int order = sp != null ? System.Array.IndexOf(sp.Serving, h.Slot) : -1;
                if (order != t.Order0) { t.Order.text = order >= 0 ? (order + 1).ToString() : ""; t.Order0 = order; }
                if (t.Fresh || dead != t.Dead) { t.Box.EnableInClassList("dead", dead); t.Dead = dead; }
                bool sel = slot == selected;
                if (t.Fresh || sel != t.Selected) { t.Box.EnableInClassList("selected", sel); t.Selected = sel; }
                t.Fresh = false;
            }
        }

        static string NextItem(MatchState s, GameDefs d, HeroState h, int gold)
        {
            int next = ShopSystem.NextWanted(s, d, h, false);
            if (next < 0 || d.shop == null || next >= d.shop.items.Count) return gold + " gold, nothing wanted";
            var it = d.shop.items[next];
            return it.name + "  " + gold + " / " + it.price;
        }

        void MakeTiles(Match m)
        {
            strip.Clear();
            boundTo = m;
            int n = m.State.TeamSize;
            tiles = new Tile[n];
            // A single hero already has the hero panel; the strip earns its space with a team.
            strip.EnableInClassList("hidden", n <= 1);
            mount.EnableInClassList("roster-mount--single", n <= 1);
            for (int slot = 0; slot < n; slot++)
            {
                int pick = slot;
                var t = tiles[slot] = new Tile();
                t.Box = new Button(() => Select(pick)) { name = "roster-tile-" + slot, focusable = false, text = "" };
                t.Box.ClearClassList();
                t.Box.AddToClassList("roster-tile");
                t.Box.AddToClassList("ally");
                t.Order = HudArt.Text("", "roster-tile__order", t.Box);
                t.Portrait = new HeroPortrait(true);
                t.Box.Add(t.Portrait.Root);

                var body = HudArt.Box("roster-tile__body", t.Box);
                var head = HudArt.Box("roster-tile__head", body);
                t.Name = NewLabel("roster-name", head);
                t.Level = NewLabel("roster-level", head);
                var bar = new VisualElement { name = "roster-hp", pickingMode = PickingMode.Ignore };
                bar.AddToClassList("roster-tile__bar");
                t.Fill = new VisualElement { name = "roster-hp-fill", pickingMode = PickingMode.Ignore };
                t.Fill.AddToClassList("roster-tile__fill");
                bar.Add(t.Fill);
                t.Ticks = HudArt.Box("hp-ticks", bar);
                body.Add(bar);
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.AddToClassList("roster-tile__row");
                t.Lane = NewLabel("roster-lane", row);
                t.Purse = NewLabel("roster-purse", row);
                body.Add(row);
                t.Intent = NewLabel("roster-intent", body);

                t.Ability = HudArt.Icon(null, "roster-tile__ability");
                t.Sweep = new RadialCooldown();
                t.Ability.Add(t.Sweep);
                t.Box.Add(t.Ability);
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

    /// <summary>Health bar ticks: a light tick every 100 hp, a heavy one every 500 (HUD v2 map language).</summary>
    public static class HealthTicks
    {
        public static void Draw(VisualElement layer, int maxHp)
        {
            layer.Clear();
            if (maxHp <= 0) return;
            for (int hp = 100; hp < maxHp; hp += 100)
            {
                var tick = new VisualElement { pickingMode = PickingMode.Ignore };
                tick.AddToClassList(hp % 500 == 0 ? "hp-tick--heavy" : "hp-tick");
                tick.style.left = Length.Percent(100f * hp / maxHp);
                layer.Add(tick);
            }
        }
    }
}
