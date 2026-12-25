using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // LAN round: the menu's part of a LAN game. "Host on LAN" on the skirmish screen takes the map with its own weather, the
    // fog, the rival and the difficulty picked there and opens the lobby; "Join a LAN game" on the title lists the games on
    // the network and takes a typed address too. In the lobby each person picks a town, and whoever is first on it its people
    // and its flag; the host starts the match for everyone (see LanGame).
    public sealed partial class MainMenu
    {
        public const string LanNameKey = "lan.name", LanAddressKey = "lan.address";
        TextField lanAddress;
        string gamesShown;

        // As the camera shows them on every map for two: the first town at the bottom left, the second at the top right.
        static readonly string[] TownNames = { "South town", "North town" };

        void LanChanged()
        {
            if (Showing != Screen.Lan) return;
            if (LanGame.State == LanGame.Phase.Lobby) { if (center.Q("lan-towns") != null) RefreshLobby(); else ShowLanLobby(); }
            else if (LanGame.State == LanGame.Phase.None) { if (center.Q("lan-games") != null) LanStatus(LanGame.Status); else ShowLanJoin(); }
        }

        static string LanName() { return PlayerPrefs.GetString(LanNameKey, "Player"); }

        // What this person rides with goes to the host; outside a lobby there is nobody to tell.
        void TellLan() { LanGame.SetMine(playerRace, BannerLogo + ":" + BannerName, LanName(), playerFaction); }

        void LanStatus(string text) { center.Q<Label>("lan-status").text = text ?? ""; }

        void LeaveLan()
        {
            LanGame.Clear();
            ShowTitle();
        }

        // Their name, on the join page and in the lobby alike.
        void NameField(VisualElement parent)
        {
            MenuUi.Text("Your name", "fe-lan__label", parent);
            var field = new TextField { name = "lan-name", value = LanName(), maxLength = 16 };
            field.AddToClassList("fe-lan__field");
            field.RegisterValueChangedCallback(e => { PlayerPrefs.SetString(LanNameKey, e.newValue); TellLan(); });
            parent.Add(field);
        }

        // ---------------- Joining ----------------

        /// <summary>Title screen: the games on this network, each joined with a click, or the host's address to type.</summary>
        public void ShowLanJoin()
        {
            Showing = Screen.Lan;
            var card = OpenCenter("fe-sheet fe-lan", "lan-card");
            FrontendArt.Trim(card);
            Head(card, "Join a LAN game", "One of you opens a game: Skirmish, then Host on LAN. It shows up here by itself.");
            NameField(card);
            MenuUi.Text("Games on your network", "fe-lan__label", card);
            MenuUi.Box("fe-lan__games", card, "lan-games");
            MenuUi.Text("Not in the list? Type the address the host's screen shows", "fe-lan__label", card);
            lanAddress = new TextField { name = "lan-address", value = PlayerPrefs.GetString(LanAddressKey, ""), maxLength = 64 };
            lanAddress.AddToClassList("fe-lan__field");
            card.Add(lanAddress);
            MenuUi.Text(LanGame.Status ?? "", "menu-hint fe-lan__status", card, "lan-status");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("lan-back", "Back", LeaveLan, false));
            foot.Add(FrontendUi.Button("lan-join", "Join", JoinLan, true));
            FrontendArt.Skin(card);
            gamesShown = null;
            ShowGames();
            card.schedule.Execute(ShowGames).Every(500);
        }

        // The games heard of in the last moments, each a button that joins it; none: what to do about it.
        void ShowGames()
        {
            var games = LanGame.Look();
            var lines = games.ConvertAll(g => g.Host + "'s game: " + TitleOf(g.Map) + ", " + (g.People == 0 ? "the match is on" : g.People == 1 ? "1 person" : g.People + " people"));
            string all = string.Join("\n", lines);
            var list = center.Q("lan-games");
            if (list == null || all == gamesShown) return;
            gamesShown = all;
            nav.Keep();
            list.Clear();
            for (int i = 0; i < games.Count; i++)
            {
                var game = games[i];
                list.Add(FrontendUi.Button("lan-game-" + i, lines[i], () => LanGame.Join(game.Address, LanName()), false, "fe-slot"));
            }
            if (games.Count == 0) MenuUi.Text("None found yet. Be on the same Wi-Fi, and when a computer asks, allow the game on the network (Windows: the firewall, Mac: the local network).", "fe-body", list, "lan-nothing");
        }

        /// <summary>Joins the host at the typed address.</summary>
        public void JoinLan()
        {
            string address = lanAddress.value.Trim();
            PlayerPrefs.SetString(LanAddressKey, address);
            if (address.Length == 0) LanStatus("Pick a game from the list, or type the host's address.");
            else LanGame.Join(address, LanName());
        }

        // ---------------- The lobby ----------------

        /// <summary>Skirmish screen: host a LAN game on the map, seed, people, flags, fog and difficulty picked there.</summary>
        public void HostLan()
        {
            ShowSeed();
            SaveChoices();
            // The same picks a skirmish would start with, drawn once here so every machine plays the same ones.
            var keep = SkirmishSetup.Last;
            SkirmishSetup.Last = new SkirmishSetup
            {
                Layout = layout, Seed = seed,
                Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", PlayerFaction = playerFaction, RivalFaction = rivalFaction, Weather = weather ?? "",
            };
            var defs = DefsLoader.Load();
            var factions = MatchWiring.Factions(defs, 0, seed);
            var races = MatchWiring.Races(defs, 0, seed);
            var setup = new LanSetup
            {
                Layout = layout, Seed = seed,
                Factions = new[] { At(factions, 0), At(factions, 1) }, Races = new[] { At(races, 0), At(races, 1) },
                // The map's own weather (ash in the caldera, snow in the hollow...). The id goes out in the start line,
                // so every machine plays the same weather.
                Weather = MapCatalog.Weather(defs, layout), BotLevel = MatchWiring.BotLevel() ?? "",
                FogOff = !fogOfWar,
                Banners = new[] { BannerLogo + ":" + BannerName, RivalLogo + ":" + RivalBanner },
            };
            SkirmishSetup.Last = keep;
            LanGame.Host(LanName(), setup);
            if (LanGame.State == LanGame.Phase.Lobby) ShowLanLobby(); else ShowLanJoin();
        }

        static string At(string[] two, int i) { return two != null && i < two.Length && two[i] != null ? two[i] : ""; }

        /// <summary>The two towns with their people, flags and riders; this person's name and picks; for the host, the start.</summary>
        public void ShowLanLobby()
        {
            Showing = Screen.Lan;
            var card = OpenCenter("fe-sheet fe-lan fe-lan--lobby", "lan-card");
            FrontendArt.Trim(card);
            var at = LanLink.LocalAddresses();
            Head(card, "LAN game", !LanGame.IsHost ? "Waiting for " + LanGame.Peers[0].Name + " to start the match."
                : at.Count == 0 ? "No network found: the others cannot join yet."
                : "The others pick Join a LAN game on their title screen: this game shows up there, or they type " + string.Join(" or ", at) + ". When this computer asks, allow the game on the network.");
            MenuUi.Text("", "fe-lan__setup", card, "lan-setup");
            MenuUi.Box("fe-lan__towns", card, "lan-towns");
            // The two fields are made once: what the others do must not take the words out of one's hands.
            var fields = MenuUi.Box("fe-lan__fields", card);
            NameField(MenuUi.Box("fe-lan__fieldbox", fields));
            BannerField(MenuUi.Box("fe-lan__fieldbox", fields, "lan-outfit"));
            MenuUi.Box(null, card, "lan-picks");
            MenuUi.Text("", "menu-hint fe-lan__status", card, "lan-status");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            var leave = FrontendUi.Button("lan-leave", "Leave", LeaveLan, false);
            leave.AddToClassList("menu-button--danger"); // leaving drops the lobby: the danger variant
            foot.Add(leave);
            if (LanGame.IsHost) foot.Add(FrontendUi.Button("lan-start", "Ride out", LanGame.StartMatch, true, "fe-start"));
            FrontendArt.Skin(card);
            RefreshLobby();
            TellLan();
        }

        // Everything in the lobby that anybody can change.
        void RefreshLobby()
        {
            var setup = LanGame.Setup;
            var w = WeatherOf(setup.Weather);
            center.Q<Label>("lan-setup").text = "Map: " + TitleOf(setup.Layout) + ".  Weather: " + (w != null ? w.name : "Clear") + "." + (setup.FogOff ? "  No fog of war." : "");
            nav.Keep();
            var towns = center.Q("lan-towns");
            towns.Clear();
            for (int side = 0; side < 2; side++) LanTown(towns, side);

            var me = LanGame.Local;
            var first = LanGame.First(LanGame.LocalSide);
            var picks = center.Q("lan-picks");
            picks.Clear();
            Show(center.Q("lan-outfit"), first == me);
            if (first == me)
            {
                MenuUi.Text("Your people", "fe-lan__label", picks);
                var people = MenuUi.Box("fe-rivals sk-rivals", picks, "lan-people");
                foreach (var race in defs.races.races) people.Add(PeopleChip("lan-race-" + race.id, race, race.id == playerRace, () => PickRace(race.id)));
                MenuUi.Text("Your faction", "fe-lan__label", picks);
                var factions = MenuUi.Box("fe-rivals sk-rivals", picks, "lan-factions");
                foreach (var b in FactionCards.Of(defs, playerRace)) factions.Add(FactionCards.Chip("lan-faction-" + b.id, b, b.id == playerFaction, () => PickFaction(b.id)));
                MenuUi.Text("Your flag", "fe-lan__label", picks);
                var logos = MenuUi.Box("sk-flags sk-logos", picks, "lan-logos");
                foreach (var id in Banners.Logos) logos.Add(LogoCard(id));
                FrontendArt.Skin(picks);
            }
            else MenuUi.Text(first.Name + " was first on this town and picks its people and its flag.", "fe-body", picks, "lan-notmine");
            LanStatus(LanGame.Status ?? (LanGame.IsHost && LanGame.Peers.Count < 2 ? "You can start alone, or wait for others." : ""));
        }

        void LanTown(VisualElement towns, int side)
        {
            var setup = LanGame.Setup;
            bool mine = side == LanGame.LocalSide;
            var race = RaceOf(setup.Races[side]);
            var riders = LanGame.Peers.FindAll(p => p.Side == side);
            Banners.Parse(setup.Banners[side], out string logo, out string outfit);
            var col = MenuUi.Box("fe-lan__town" + (mine ? " fe-lan__town--mine" : ""), towns, "lan-town-" + side);
            MenuUi.Text(TownNames[side] + (mine ? " (yours)" : ""), "fe-lan__townname", col);
            BannerBlock(col, Banners.Logo(logo), outfit, "lan-flag-" + side, FactionName(setup.Factions[side]) + ", " + (race != null ? race.name : "Humans"));
            foreach (var p in riders) MenuUi.Text(p.Name + (p == LanGame.Local ? " (you)" : "") + (p == LanGame.Peers[0] ? ", host" : ""), "fe-lan__person", col, "lan-person-" + p.Id);
            if (riders.Count == 0) MenuUi.Text("The bot, " + fe.Difficulty(SkirmishSetup.LevelOf(setup.BotLevel)).name, "fe-lan__person fe-lan__person--bot", col, "lan-bot-" + side);
            if (riders.Count > 1) MenuUi.Text("These " + riders.Count + " run the town together.", "menu-hint", col);
            if (!mine) col.Add(FrontendUi.Button("lan-side-" + side, "Ride with this town", () => LanGame.SetSide(side), false));
        }

        /// <summary>The LAN match starts: the loading screen, then the match scene.</summary>
        public void RideOutLan()
        {
            var setup = LanGame.Setup;
            int me = LanGame.LocalSide;
            PlaceholderModels.SetViewer(me); // the map's picture shows this person's town in their own colour
            LanGame.SetBanners();
            var flags = new SkirmishSetup { PlayerBanner = Banners.NameOf(me), PlayerLogo = Banners.LogoOf(me), RivalBanner = Banners.NameOf(1 - me), RivalLogo = Banners.LogoOf(1 - me) };
            Leave(() => MatchLaunch.StartLan(setup), LoadingScreen.ForMatch(this, setup.Layout, setup.Seed, flags, null));
        }
    }
}
