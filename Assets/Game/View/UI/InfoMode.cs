using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The round i beside the small map (owner, 25 Dec): press it, then click anything, on the map or on the screen, and its
    /// page opens. The match waits from the press until the page is closed (never in a LAN match, whose clock nobody can
    /// stop). A right-click or Esc ends it. What a page says is what the hover card says, from the game's own data.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class InfoMode : IHudPart
    {
        public const string ButtonName = "info-button", CatchName = "info-catch", PageName = "info-page";
        const float UnitPixels = 34f; // a click this near a figure means it

        static InfoMode current;
        /// <summary>A page was opened since somebody last looked (the tutorial).</summary>
        public static bool Asked;
        /// <summary>Whether the next click asks, or a page is open.</summary>
        public static bool On { get { return current != null && current.on; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { current = null; Asked = false; }

        /// <summary>Esc: ends it, and says whether there was anything to end.</summary>
        public static bool CloseOnEscape() { if (!On) return false; current.End(); return true; }

        MatchRunner runner;
        PlacementController placement;
        VisualElement root, shade, page;
        Label hint;
        Button button;
        Match boundTo;
        bool on;

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            current = this;
            on = false;
            runner = matchRunner;
            root = hudRoot;
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { ButtonName, CatchName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var parent = root.Q("hud") ?? root;
            button = new Button(Toggle) { name = ButtonName, focusable = false, text = "i" };
            button.ClearClassList();
            button.AddToClassList("info-button");
            HoverCard.Attach(button, () => PanelKit.Words("Ask about anything", "board", "Press this, then click a building, a hero, a soldier or a button to read what it is.", runner.Lan ? "" : "The match waits while you read."));
            parent.Add(button);

            shade = HudArt.Box("info-catch", parent, CatchName);
            shade.pickingMode = PickingMode.Position;
            shade.RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); if (e.button == 0) Ask(e.position); else End(); });
            hint = HudArt.Text("", "info-hint", shade, "info-hint");
            page = StreamControls.Panel(PageName);
            page.RegisterCallback<PointerDownEvent>(e => e.StopPropagation());
            shade.Add(page);
            shade.style.display = DisplayStyle.None;
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (button == null || m == null) return;
            if (boundTo != m) { boundTo = m; if (on) End(); }
            bool show = Stream.On(m.State) && m.State.Winner == Winner.None;
            button.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (on && !show) End();
        }

        public void Toggle()
        {
            if (on) { End(); return; }
            if (runner.Match == null || runner.Paused || runner.MenuUp) return;
            on = true;
            runner.Paused = true; // a LAN match runs on
            if (placement != null) placement.Cancel();
            HoverCard.Hide();
            hint.text = "Click anything to read what it is. A right-click or Esc ends it.";
            page.style.display = DisplayStyle.None;
            button.AddToClassList("info-button--on");
            shade.style.display = DisplayStyle.Flex;
            shade.BringToFront();
        }

        void End()
        {
            on = false;
            shade.style.display = DisplayStyle.None;
            button.RemoveFromClassList("info-button--on");
            if (!runner.MenuUp) runner.Paused = false;
        }

        // The panel's point: first what is drawn over the map there, then the map.
        void Ask(Vector2 at)
        {
            shade.style.display = DisplayStyle.None; // out of the way of the look underneath
            var under = root.panel.Pick(at);
            shade.style.display = DisplayStyle.Flex;
            var c = under == null ? OnMap() : FaceAt(under) ?? HoverCard.For(under, at);
            if (c == null) { hint.text = "Nothing to read there. Try a building, a hero, a soldier or a button."; return; }
            Show(c);
        }

        /// <summary>Opens the page of this card (the tests ask for one straight away).</summary>
        public void Show(CardInfo c)
        {
            Asked = true;
            page.Clear();
            var head = HudArt.Box("info-page__head", page);
            if (!string.IsNullOrEmpty(c.IconClass)) head.Add(HudArt.Icon(c.IconClass, "info-page__icon"));
            else { var icon = new DrawnIcon(string.IsNullOrEmpty(c.Icon) ? "board" : c.Icon, HudArt.Cream); icon.AddToClassList("info-page__icon"); head.Add(icon); }
            HudArt.Text(c.Title, "info-page__title", head, "info-page-title");
            head.Add(PanelKit.Close("info-page-close", End));
            foreach (var f in c.From) HudArt.Text("Belongs to " + f.faction, "info-page__note", page);
            foreach (var line in c.Effects) HudArt.Text(line, "info-page__text", page);
            if (c.Beside.Length > 0) HudArt.Text(c.Beside, "info-page__text", page);
            string cost = c.CostLine();
            if (cost.Length > 0) HudArt.Text(cost, "info-page__note", page);
            foreach (var line in c.Needs) HudArt.Text(line, "info-page__note", page);
            if (!string.IsNullOrEmpty(c.Blocked)) HudArt.Text(c.Blocked, "info-page__note", page);
            page.style.display = DisplayStyle.Flex;
            hint.text = "Click the next thing, or close the page to play on.";
        }

        // One of the player's five faces: the hero's page, not what the hero is doing just now.
        CardInfo FaceAt(VisualElement e)
        {
            const string tile = "roster-tile-";
            for (; e != null; e = e.parent)
                if (e.name != null && e.name.StartsWith(tile, System.StringComparison.Ordinal) && int.TryParse(e.name.Substring(tile.Length), out int slot))
                    foreach (var h in runner.Match.State.Heroes) if (h.Owner == runner.HumanPlayer && h.Slot == slot) return HeroPanel.About(runner.Match, h);
            return null;
        }

        CardInfo OnMap()
        {
            var m = runner.Match;
            var s = m.State;
            var d = m.Defs;
            int me = runner.HumanPlayer;
            var u = UnitAt(s);
            if (u != null && BattleThird.Is(s, u)) return PanelKit.Words("Outlaws", "outpost", "They belong to no town, attack both, and pay nobody when they fall.");
            if (u != null) return u.IsHero ? Hero(m, u) : u.Owner == Camps.Neutral ? PanelKit.Words("A wild camp", "outpost", "Beasts and outlaws that belong to nobody. Your heroes clear a camp when they pass; it pays gold, and now and then what a strong drink is made of.") : Soldier(s, d, u);
            int id = placement != null ? placement.BuildingUnderPointer() : 0;
            var b = id != 0 ? s.Buildings.Find(x => x.Id == id) : null;
            if (b != null) return Building(s, d, me, BattleFalseTowers.Shown(s, d, b).Def);
            if (placement == null || !placement.PointerGround(out var at)) return null;
            var t = new TilePos(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.z));
            if (!s.Map.InBounds(t.X, t.Y)) return null;
            if (Land.WoodAt(s, t.X, t.Y) > 0) return PanelKit.Words("Trees", "lumbercamp", "A Lumber camp beside them brings the wood home. They do not grow back: when the woods are gone, build the next camp farther out.");
            int p = HandGather.PointAt(s, d, t);
            if (p < 0 || p >= HandGather.TreeBase) return null;
            switch (s.Map.ResourcePoints[p].Kind)
            {
                case Resource.Gold: return PanelKit.Words("Gold vein", "mine", "A Mine beside it digs the gold out. Every vein runs out in time; there are richer ones out in the country.");
                case Resource.Food: return PanelKit.Words("Field", "homestead", "A Homestead on it grows food. The ground gets poorer with the years; there are better fields out in the country.");
                default: return PanelKit.Words("Rock", "quarry", "A Quarry on it cuts stone. Rock never runs out.");
            }
        }

        // The figure nearest the click, of those in sight.
        Unit UnitAt(MatchState s)
        {
            var cam = Camera.main;
            if (cam == null || placement == null) return null;
            Unit best = null;
            float near = UnitPixels * UnitPixels;
            foreach (var u in s.Units)
            {
                if (u.Hp <= 0 || FogOfWar.Hides(u.Owner, u.Pos)) continue;
                var at = cam.WorldToScreenPoint(WorldSpace.FromMilli(u.Pos) + Vector3.up * 0.6f);
                float off = ((Vector2)at - placement.Pointer).sqrMagnitude;
                if (at.z > 0f && off < near) { near = off; best = u; }
            }
            return best;
        }

        static CardInfo Hero(Match m, Unit u)
        {
            foreach (var h in m.State.Heroes) if (h.UnitId == u.Id) return HeroPanel.About(m, h);
            return null;
        }

        static CardInfo Soldier(MatchState s, GameDefs d, Unit u)
        {
            var def = d.units[u.Def];
            var c = new CardInfo { Title = def.name, Icon = "workers" };
            var kind = StreamKinds.Of(d, u.Def);
            if (kind != null && !string.IsNullOrEmpty(kind.text)) c.Effects.Add(kind.text);
            c.Effects.Add(u.Hp + " of " + u.MaxHp + " health, " + u.Damage + " damage a hit");
            var from = StreamKinds.Building(d, x => x.unlocksUnit == def.id);
            if (from != null) c.Effects.Add("Comes from the " + from.name + ".");
            return c;
        }

        static CardInfo Building(MatchState s, GameDefs d, int me, int def)
        {
            var c = GameCards.ForBuilding(s, d, me, def);
            c.Blocked = "";
            int unit = string.IsNullOrEmpty(d.buildings[def].unlocksUnit) ? -1 : DefIndex.Unit(d, d.buildings[def].unlocksUnit);
            if (unit >= 0) c.Effects.Add("Sends " + d.units[unit].name + ": " + d.units[unit].hp + " health, " + d.units[unit].damage + " damage a hit.");
            return c;
        }
    }
}
