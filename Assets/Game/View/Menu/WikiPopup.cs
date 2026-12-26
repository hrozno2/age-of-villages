using AgeOfVillages.Sim;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A page of the wiki in a window over the menus: a building or a perk that was clicked on a faction's card. What it says
    /// comes from the core game's own data (a building's two sentences are houseRules.stream.about), so it is always true.
    /// Its cross, a click beside it or Esc close it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WikiPopup
    {
        public const string WindowName = "wiki-popup";
        static VisualElement shade;
        static GameDefs book; // as a match has them, with the core game's own buildings and prices

        /// <summary>Closes the page; false when none is open.</summary>
        public static bool Close()
        {
            bool open = shade != null && shade.panel != null;
            if (open) shade.RemoveFromHierarchy();
            shade = null;
            return open;
        }

        /// <summary>A building's page, under the name this people gives it (the match's own when no people is said).</summary>
        public static void Building(VisualElement from, string id, string race = null)
        {
            var d = Book();
            PeopleNames.Dress(d, race ?? PeopleNames.Mine);
            int def = DefIndex.Building(d, id);
            if (def < 0) return;
            var page = Page(from, BuildingIcons.Key(d, def), d.buildings[def].name, "Building");
            if (page != null) Describe(page, d, def);
        }

        public static void Perk(VisualElement from, BoardBuild faction, BoardOption perk)
        {
            var d = Book();
            PeopleNames.Dress(d, BuildBoard.RaceOf(faction));
            var page = Page(from, FactionCards.PerkIcon(d, perk), perk.name, "Perk of " + faction.faction);
            if (page == null) return;
            MenuUi.Text(perk.text, "wp-text", page);
            bool town = faction.town.Exists(o => o.id == perk.id);
            Fact(page, "When", "One of two to pick when your Town Hall reaches level " + (town ? BuildBoard.Rules(d).townTier : BuildBoard.Rules(d).boomtownTier));
            if (perk.buildings == null) return;
            foreach (var id in perk.buildings)
            {
                int def = DefIndex.Building(d, id);
                if (def < 0) continue;
                MenuUi.Text(d.buildings[def].name, "wp-group", page);
                Describe(page, d, def);
            }
        }

        static GameDefs Book() { return book ?? (book = new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: Stream.Id).Match.Defs); }

        static void Describe(VisualElement page, GameDefs d, int def)
        {
            var b = d.buildings[def];
            var about = d.houseRules.stream.about.Find(a => a.id == b.id);
            if (about != null)
            {
                MenuUi.Text(about.does, "wp-text", page);
                MenuUi.Text(about.use, "wp-text", page);
            }
            if (b.costWood + b.costStone + b.costGold > 0)
            {
                var row = Row(page, "Costs");
                var price = new PriceTag();
                price.Set(b.costWood, b.costGold, 0, true, true, true, b.costStone);
                row.Add(price);
            }
            Fact(page, "Takes", CardInfo.Time(b.buildTicks));
            Fact(page, "Opens", b.hallTier > 1 ? "With Town Hall level " + b.hallTier : "From the start");
            if (b.workers > 0) Fact(page, "Workers", b.workers.ToString());
            int unit = string.IsNullOrEmpty(b.unlocksUnit) ? -1 : DefIndex.Unit(d, b.unlocksUnit);
            if (unit < 0) return;
            var u = d.units[unit];
            Fact(page, "Sends", u.name + ": " + u.hp + " health, " + u.damage + " damage");
            var kind = StreamKinds.Of(d, unit);
            if (kind != null && !string.IsNullOrEmpty(kind.text)) MenuUi.Text(kind.text, "wp-text", page);
        }

        static VisualElement Row(VisualElement page, string name)
        {
            var row = MenuUi.Box("wp-fact", page);
            MenuUi.Text(name, "wp-fact__name", row);
            return row;
        }

        static void Fact(VisualElement page, string name, string text) { MenuUi.Text(text, "wp-fact__text", Row(page, name)); }

        static VisualElement Page(VisualElement from, string icon, string title, string what)
        {
            Close();
            var root = from.panel != null ? from.panel.visualTree.Q("menu") : null;
            if (root == null) return null;
            if (MenuTip.Current != null) MenuTip.Current.Hide();
            shade = MenuUi.Box("wp-shade fe-modal", root);
            shade.RegisterCallback<PointerDownEvent>(e => { if (e.target == shade) Close(); });
            var window = MenuUi.Box("wp-window", shade, WindowName);
            Wood.Nail(window, false);
            WindowFrame.Attach(window);
            var head = MenuUi.Box("wp-head", window);
            var picture = new DrawnIcon(icon, HudArt.Cream);
            picture.AddToClassList("wp-head__icon");
            head.Add(picture);
            var names = MenuUi.Box("wp-head__names", head);
            MenuUi.Text(title, "wp-head__name", names, "wiki-popup-title");
            MenuUi.Text(what, "wp-head__what", names);
            head.Add(FrontendUi.Button("wiki-popup-close", "Close (Esc)", () => Close(), false));
            var scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("wp-page");
            window.Add(scroll);
            return scroll.contentContainer;
        }
    }
}
