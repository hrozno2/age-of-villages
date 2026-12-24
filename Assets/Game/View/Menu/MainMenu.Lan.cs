using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // LAN round: the menu's part of a LAN game. "Host on LAN" on the skirmish screen takes the map, seed, flags, races,
    // the map's weather and difficulty picked there and opens the lobby; "Join a LAN game" on the title asks for the host's
    // address. In the lobby each person picks a town; the host starts the match for everyone (see LanGame).
    public sealed partial class MainMenu
    {
        public const string LanNameKey = "lan.name", LanAddressKey = "lan.address";
        TextField lanName, lanAddress;
        bool lanHooked;

        static readonly string[] TownNames = { "Red town", "Blue town" };

        void HookLan()
        {
            if (lanHooked) return;
            lanHooked = true;
            LanGame.Changed += LanChanged;
        }

        void UnhookLan()
        {
            if (!lanHooked) return;
            lanHooked = false;
            LanGame.Changed -= LanChanged;
        }

        void LanChanged()
        {
            if (this == null || center == null) return;
            if (Showing != Screen.Lan) return;
            if (LanGame.State == LanGame.Phase.Lobby) ShowLanLobby();
            else if (LanGame.State == LanGame.Phase.None) ShowLanJoin();
        }

        static string LanName() { return PlayerPrefs.GetString(LanNameKey, "Player"); }

        /// <summary>Skirmish screen: host a LAN game on the map, seed, flags, races, the map's weather and difficulty picked there.</summary>
        public void HostLan()
        {
            ShowSeed();
            SaveChoices();
            // The same picks a skirmish would start with, drawn once here so every machine plays the same ones.
            var keep = SkirmishSetup.Last;
            SkirmishSetup.Last = new SkirmishSetup
            {
                Layout = layout, Seed = seed,
                Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", Weather = weather ?? "", HouseRules = houseRules ?? "",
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
                HouseRules = houseRules ?? "", BigFights = bigFights && !SkirmishSetup.CoreFirst, FogOff = !fogOfWar,
                // Look only: the host's outfit flies over the red town, the rival's over the blue.
                Banners = new[] { BannerLogo + ":" + BannerName, RivalLogo + ":" + RivalBanner },
            };
            SkirmishSetup.Last = keep;
            HookLan();
            LanGame.Host(LanName(), setup);
            Showing = Screen.Lan;
            if (LanGame.State == LanGame.Phase.Lobby) ShowLanLobby(); else ShowLanJoin();
        }

        static string At(string[] two, int i) { return two != null && i < two.Length && two[i] != null ? two[i] : ""; }

        /// <summary>Title screen: type a name and the host's address.</summary>
        public void ShowLanJoin()
        {
            HookLan();
            Showing = Screen.Lan;
            var card = OpenCenter("fe-sheet fe-lan", "lan-card");
            FrontendArt.Trim(card);
            Head(card, "Join a LAN game", "One of you hosts from the Skirmish screen; the rest join here.");
            var form = MenuUi.Box("fe-lan__form", card);
            MenuUi.Text("Your name", "fe-lan__label", form);
            lanName = new TextField { name = "lan-name", value = LanName(), maxLength = 16 };
            lanName.AddToClassList("fe-lan__field");
            form.Add(lanName);
            MenuUi.Text("The host's address, as their screen shows it", "fe-lan__label", form);
            lanAddress = new TextField { name = "lan-address", value = PlayerPrefs.GetString(LanAddressKey, ""), maxLength = 64 };
            lanAddress.AddToClassList("fe-lan__field");
            form.Add(lanAddress);
            MenuUi.Text(LanGame.Status ?? "", "menu-hint fe-lan__status", card, "lan-status");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("lan-back", "Back", () => { MenuSounds.Back(); LeaveLan(); }, false, null, true));
            foot.Add(FrontendUi.Button("lan-join", "Join", JoinLan, true));
            FrontendArt.Skin(card);
        }

        public void JoinLan()
        {
            string name = lanName != null ? lanName.value : LanName();
            string address = lanAddress != null ? lanAddress.value.Trim() : "";
            PlayerPrefs.SetString(LanNameKey, name);
            PlayerPrefs.SetString(LanAddressKey, address);
            if (address.Length == 0) { SetLanStatus("Type the host's address first."); return; }
            LanGame.Join(address, name);
            if (LanGame.State == LanGame.Phase.Lobby) ShowLanLobby();
            else ShowLanJoin();
        }

        void SetLanStatus(string text)
        {
            var l = center.Q<Label>("lan-status");
            if (l != null) l.text = text ?? "";
        }

        public void ShowLanLobby()
        {
            Showing = Screen.Lan;
            var card = OpenCenter("fe-sheet fe-lan", "lan-card");
            FrontendArt.Trim(card);
            bool host = LanGame.IsHost;
            var setup = LanGame.Setup;
            string sub;
            if (host)
            {
                var at = LanLink.LocalAddresses();
                sub = at.Count > 0 ? "The others join at " + string.Join(" or ", at) + "." : "No network found: the others cannot join yet.";
            }
            else sub = "Waiting for the host to start.";
            Head(card, "LAN game", sub);
            if (setup != null)
                MenuUi.Text(LanSummary(setup), "fe-lan__setup", card, "lan-setup");

            var towns = MenuUi.Box("fe-lan__towns", card);
            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                int pick = sideIndex;
                var col = MenuUi.Box("fe-lan__town fe-lan__town--" + sideIndex, towns, "lan-town-" + sideIndex);
                MenuUi.Text(TownNames[sideIndex], "fe-lan__townname", col);
                if (setup != null)
                {
                    var f = FactionCatalog.Find(setup.Factions[sideIndex]);
                    var race = RaceOf(setup.Races[sideIndex]);
                    string banner = setup.Banners != null && sideIndex < setup.Banners.Length && setup.Banners[sideIndex].IndexOf(':') >= 0 ? setup.Banners[sideIndex].Substring(setup.Banners[sideIndex].IndexOf(':') + 1) : f != null ? f.name : "";
                    string who = (race != null ? race.name : "") + (race != null && banner.Length > 0 ? " of " : "") + banner;
                    if (who.Length > 0) MenuUi.Text(who, "fe-lan__who", col, "lan-who-" + sideIndex);
                }
                int n = 0;
                foreach (var p in LanGame.Peers)
                {
                    if (p.Side != sideIndex) continue;
                    n++;
                    MenuUi.Text(p.Name + (p.Id == LanGame.LocalId ? " (you)" : "") + (p.Id == 0 ? ", host" : ""), "fe-lan__person", col, "lan-person-" + p.Id);
                }
                if (n == 0) MenuUi.Text("The bot", "fe-lan__person fe-lan__person--bot", col, "lan-bot-" + sideIndex);
                if (n > 1) MenuUi.Text("These " + n + " run the town together.", "menu-hint", col);
                var me = LanGame.Local;
                var join = FrontendUi.Button("lan-side-" + sideIndex, "Ride with this town", () => LanGame.SetSide(pick), false);
                join.SetEnabled(me != null && me.Side != sideIndex);
                col.Add(join);
            }
            MenuUi.Text(LanGame.Status ?? (LanGame.Peers.Count < 2 && host ? "You can start alone, or wait for others." : ""), "menu-hint fe-lan__status", card, "lan-status");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            var leave = FrontendUi.Button("lan-leave", "Leave", () => { MenuSounds.Back(); LeaveLan(); }, false, null, true);
            leave.AddToClassList("menu-button--danger"); // leaving drops the lobby: the danger variant
            foot.Add(leave);
            if (host) foot.Add(FrontendUi.Button("lan-start", "Ride out", LanGame.StartMatch, true, "fe-start"));
            FrontendArt.Skin(card);
        }

        string LanSummary(LanSetup s)
        {
            var parts = new List<string> { "Map: " + FrontendText.Title(s.Layout, null), "seed " + s.Seed };
            if (!string.IsNullOrEmpty(s.Weather)) parts.Add("weather: " + s.Weather);
            if (!string.IsNullOrEmpty(s.HouseRules)) parts.Add("house rules: " + AgeOfVillages.Sim.HouseRules.Names(defs, s.HouseRules));
            if (s.FogOff) parts.Add("no fog of war");
            if (!string.IsNullOrEmpty(s.BotLevel)) parts.Add("bot: " + s.BotLevel);
            return string.Join(", ", parts);
        }

        void LeaveLan()
        {
            LanGame.Clear();
            ShowTitle();
        }
    }
}
