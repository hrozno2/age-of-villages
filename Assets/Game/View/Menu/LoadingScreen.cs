using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The screen between the menu and the match: the map's picture, its name and objective, the two factions face to
    /// face, a tip from frontend.json and a moving bar. For a save, the save's line instead of the map.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class LoadingScreen
    {
        public sealed class Info
        {
            public string Heading = "Riding out", Title, Objective, Tip, Line;
            public bool HasMap;
            public MapLayout Layout;
            public int Seed;
            public string PlayerFaction = "", RivalFaction = "";
            /// <summary>Look only: the outfits' own names and logos; empty falls back to the factions.</summary>
            public string PlayerBanner = "", PlayerLogo = "", RivalBanner = "", RivalLogo = "";
            /// <summary>The two peoples, by name; empty: not said.</summary>
            public string PlayerPeople = "", RivalPeople = "";
        }

        static int tipCounter = System.Environment.TickCount & 0xffff;

        static string NextTip() { return FrontendText.Load().Tip(tipCounter++); }

        public static Info ForMatch(MainMenu menu, MapLayout layout, int seed, string player, string rival, string line)
        {
            return new Info
            {
                HasMap = true, Layout = layout, Seed = seed, PlayerFaction = player ?? "", RivalFaction = rival ?? "",
                Title = menu.TitleOf(layout), Objective = menu.ObjectiveOf(layout), Tip = NextTip(),
                Line = line ?? "Seed " + seed + ".  Saddling the posse...",
            };
        }

        /// <summary>A skirmish: its map, the two outfits' own names and logos, and their peoples ("Any" is drawn by now).</summary>
        public static Info ForMatch(MainMenu menu, MapLayout layout, int seed, SkirmishSetup setup, string line)
        {
            var info = ForMatch(menu, layout, seed, setup.PlayerFaction, setup.RivalFaction, line);
            info.PlayerBanner = setup.PlayerBanner ?? ""; info.PlayerLogo = setup.PlayerLogo ?? "";
            info.RivalBanner = setup.RivalBanner ?? ""; info.RivalLogo = setup.RivalLogo ?? "";
            var races = MatchWiring.Races(setup, menu.Defs, 0, seed); // null: Humans both
            info.PlayerPeople = MatchWiring.People(menu.Defs, races != null ? races[0] : StreamRaces.Human);
            info.RivalPeople = MatchWiring.People(menu.Defs, races != null ? races[1] : StreamRaces.Human);
            return info;
        }

        public static Info ForSave(string line)
        {
            return new Info { Heading = "Back in the saddle", Title = "The saved match", Line = line, Tip = NextTip(), Objective = "Pick up where you left off." };
        }

        const float MapWide = 380f;

        public static VisualElement Build(VisualElement host, Info info)
        {
            var card = MenuUi.Box("menu-card fe-sheet fe-loading", host, "menu-loading");
            FrontendArt.Trim(card);
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text(info.Heading, "fe-heading", words, "loading-heading");
            MenuUi.Text(info.Line ?? "", "fe-heading__sub", words, "loading-line");

            var body = MenuUi.Box("fe-loading__body", card);
            var frame = MenuUi.Box("fe-map-big fe-loading__map", body);
            var pic = MenuUi.Box("fe-map-big__pic", frame);
            if (info.HasMap)
            {
                Texture2D tex = null;
                try { tex = MapPreview.Make(info.Layout, info.Seed, 360); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
                if (tex != null)
                {
                    pic.style.backgroundImage = new StyleBackground(tex);
                    frame.style.height = MapWide * tex.height / Mathf.Max(1, tex.width); // the frame fits the picture
                    card.RegisterCallback<DetachFromPanelEvent>(_ => Object.Destroy(tex));
                }
            }
            else
            {
                var seal = new FactionEmblem("any");
                seal.AddToClassList("fe-loading__seal");
                pic.Add(seal);
            }

            var side = MenuUi.Box("fe-loading__side", body);
            MenuUi.Text(info.Title ?? "", "fe-map-title fe-loading__title", side, "loading-title");
            MenuUi.Text(info.Objective ?? "", "fe-body fe-objective__line", side, "loading-objective");
            if (info.HasMap)
            {
                var vs = MenuUi.Box("fe-versus", side, "loading-versus");
                Side(vs, info.PlayerFaction, "You", info.PlayerLogo, info.PlayerBanner, info.PlayerPeople);
                MenuUi.Text("against", "fe-versus__vs", vs);
                Side(vs, info.RivalFaction, "The rival", info.RivalLogo, info.RivalBanner, info.RivalPeople);
            }

            var tip = MenuUi.Box("fe-tip", card, "loading-tip");
            MenuUi.Text("Tip", "fe-tip__key", tip);
            MenuUi.Text(info.Tip ?? "", "fe-tip__line", tip, "loading-tip-line");

            var bar = MenuUi.Box("fe-bar", card);
            var run = MenuUi.Box("fe-bar__run fe-bleed", bar);
            float t = 0f;
            run.schedule.Execute(() =>
            {
                t = (t + 0.018f) % 1.3f;
                run.style.left = Length.Percent(Mathf.Lerp(-30f, 100f, t / 1.3f));
            }).Every(16);
            FrontendArt.Skin(card);
            return card;
        }

        static void Side(VisualElement row, string id, string who, string logo, string banner, string people)
        {
            var f = FactionCatalog.Find(id);
            var box = MenuUi.Box("fe-versus__side", row);
            bool own = !string.IsNullOrEmpty(logo);
            var emblem = new FactionEmblem(own ? logo : f != null ? f.id : "any");
            emblem.AddToClassList("fe-versus__emblem");
            box.Add(emblem);
            MenuUi.Text(who, "fe-key-label fe-versus__who", box);
            MenuUi.Text(own ? banner : f != null ? f.name : (who == "You" ? "No faction" : "Drawn at the table"), "fe-versus__name", box);
            if (people.Length > 0) MenuUi.Text(people, "fe-versus__people", box);
        }
    }
}
