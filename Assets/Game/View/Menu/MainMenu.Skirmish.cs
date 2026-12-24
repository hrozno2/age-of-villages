using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The skirmish setup, one step on screen at a time: the ground (a ticket per map beside the picked map and
    // its own weather), the people (a card per race), the flag (the player's own outfit name and logo, the rival and
    // how hard it plays). A strip under the heading keeps the picks so far in sight; the foot has the seed and the one
    // button that moves on. Owner, 23 Dec: the weather is the map's, factions are look only, no posse pick.
    public sealed partial class MainMenu
    {
        MapLayout layout = MapLayout.Badlands;
        int seed;
        TextField seedField;
        string bannerName = Banners.DefaultName, bannerLogo = FactionArt.Compact;
        Difficulty difficulty = Difficulty.Regular;

        readonly Dictionary<MapLayout, Texture2D> previews = new Dictionary<MapLayout, Texture2D>();
        Texture2D bigPreview;
        VisualElement skirmish, mapInfo, logoBox, bannerPreview, rivalBox, diffBox, colMap, colRival, colRace, colFlags, raceBox, rivalRaceBox, stepStrip, weatherBox, rulesBox, summaryBox;
        TextField bannerField;
        bool bigFights = true, fogOfWar = true;
        Label sumMap, sumWeather, sumRules, sumPeople, sumFlag, sumRival;
        MapDef factsMap; MapLayout factsLayout; int factsSeed = -1;
        Button nextButton, prevButton;
        string playerRace = "human", rivalRace = "", weather = "";
        string houseRules = ""; // house rules: ids joined by "+", empty for none

        /// <summary>The setup's step: 0 the ground (map), 1 the people (race), 2 the flag (name, logo, rival).</summary>
        public int Step { get; private set; }
        public string PlayerRace { get { return playerRace; } }
        public string RivalRace { get { return rivalRace; } }
        /// <summary>The map's own weather id; empty for clear skies.</summary>
        public string Weather { get { return weather; } }
        static readonly string[] StepNames = { "Map", "People", "Flag" };
        IVisualElementScheduledItem pendingRefresh;

        /// <summary>The map and seed picked (for tests).</summary>
        public MapLayout Layout { get { return layout; } }
        public int Seed { get { return seed; } }
        /// <summary>The player's outfit name as it will show (the default when left empty), and its logo.</summary>
        public string BannerName { get { return Banners.NameOr(bannerName); } }
        public string BannerLogo { get { return bannerLogo; } }
        /// <summary>The rival's name and logo, drawn from the seed.</summary>
        public string RivalBanner { get { Banners.Rival(seed, bannerLogo, out string n, out _); return n; } }
        public string RivalLogo { get { Banners.Rival(seed, bannerLogo, out _, out string l); return l; } }
        public Difficulty Level { get { return difficulty; } }

        static int RandomSeed() { return 1 + (int)((uint)Environment.TickCount % 99999u); }

        /// <summary>The most digits a seed may have (any 9-digit number fits an int).</summary>
        public const int SeedDigits = 9;

        /// <summary>The digits of a typed or pasted seed: everything else and leading zeros dropped, at most <see cref="SeedDigits"/>.</summary>
        public static string SeedDigitsOf(string text)
        {
            var sb = new System.Text.StringBuilder();
            if (text != null)
                foreach (char c in text)
                {
                    if (c < '0' || c > '9') continue;
                    if (c == '0' && sb.Length == 0) continue;
                    if (sb.Length < SeedDigits) sb.Append(c);
                }
            return sb.ToString();
        }

        void LoadChoices()
        {
            bannerName = Banners.Clean(PlayerPrefs.GetString(Banners.NameKey, Banners.DefaultName));
            if (bannerName.Length == 0) bannerName = Banners.DefaultName;
            bannerLogo = Banners.Logo(PlayerPrefs.GetString(Banners.LogoKey, FactionArt.Compact));
            difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(SkirmishSetup.DifficultyKey, (int)Difficulty.Regular), 0, 2);
            weather = MapCatalog.Weather(defs, layout);
            bigFights = ObjectiveChoice.Setting != ObjectiveChoice.Off;
            fogOfWar = PlayerPrefs.GetInt(SkirmishSetup.FogOfWarKey, 1) != 0;
            houseRules = HouseRules.Canonical(defs, PlayerPrefs.GetString(SkirmishSetup.HouseRulesKey, "")) ?? "";
            if (SkirmishSetup.CoreFirst) houseRules = Stream.Id; // the test game always opens on the core game
            string pr = PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human");
            playerRace = Playable(RaceOf(pr)) ? pr : "human";
            string rr = PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "human");
            rivalRace = Playable(RaceOf(rr)) ? rr : "";
        }

        WeatherDef WeatherOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null || defs.weather == null || defs.weather.weather == null) return null;
            foreach (var w in defs.weather.weather) if (w != null && w.id == id && w.onTicks > 0) return w;
            return null;
        }

        // The core game opens every people (owner, 24 Dec); the campaign and the old rules keep their locks.
        bool Playable(RaceDef race) { return race != null && (houseRules == Stream.Id || RaceUnlocks.Playable(race)); }

        RaceDef RaceOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null || defs.races == null || defs.races.races == null) return null;
            foreach (var r in defs.races.races) if (r != null && r.id == id) return r;
            return null;
        }

        void SaveChoices()
        {
            PlayerPrefs.SetString(Banners.NameKey, bannerName ?? "");
            PlayerPrefs.SetString(Banners.LogoKey, bannerLogo ?? "");
            PlayerPrefs.SetInt(SkirmishSetup.DifficultyKey, (int)difficulty);
            PlayerPrefs.SetString(SkirmishSetup.RaceKey, playerRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalRaceKey, rivalRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.HouseRulesKey, houseRules ?? "");
            PlayerPrefs.SetInt(SkirmishSetup.FogOfWarKey, fogOfWar ? 1 : 0);
            ObjectiveChoice.Setting = bigFights ? ObjectiveSystem.Fights : ObjectiveChoice.Off;
        }

        /// <summary>The maps the setup offers (defs.json maps.offered: the strongest; the rest are saved for later).</summary>
        public static List<MapLayout> Layouts()
        {
            GameDefs d = null;
            try { d = DefsLoader.Load(); } catch (Exception e) { Debug.LogWarning(e.Message); }
            return MapCatalog.Picker(d);
        }

        // The seed field back to the seed in use (after it was left empty).
        void ShowSeed()
        {
            if (seedField != null && seedField.value != seed.ToString()) seedField.SetValueWithoutNotify(seed.ToString());
        }

        // ---------------- Screen ----------------

        public void ShowMaps()
        {
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Maps;
            AudiologPlayer.Ensure().Browse();
            if (!built) BuildSkirmish();
            Step = 0;
            Front(colMap);
            nav.Reset("map-" + layout);
        }

        /// <summary>The skirmish screen on its last step, the flag (Esc goes back a step).</summary>
        public void ShowTeam()
        {
            ShowSeed();
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Team;
            if (!built) BuildSkirmish(); else RefreshFlags();
            Step = 2;
            Front(colFlags);
            nav.Reset("team-continue");
        }

        /// <summary>The skirmish screen on its second step, the people (Esc goes back to the ground).</summary>
        public void ShowPeople()
        {
            ShowSeed();
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Team;
            if (!built) BuildSkirmish();
            Step = 1;
            Front(colRace);
            nav.Reset("race-" + playerRace);
        }

        /// <summary>The setup's main button: on to the next step, and on the last one the match starts.</summary>
        public void NextStep()
        {
            if (Step == 0) { MenuSounds.Press(); ShowPeople(); }
            else if (Step == 1) { MenuSounds.Press(); ShowTeam(); }
            else StartMatch();
        }

        /// <summary>One step back; from the first step, back to the title.</summary>
        public void PrevStep()
        {
            MenuSounds.Back();
            if (Step == 2) ShowPeople(); else if (Step == 1) ShowMaps(); else ShowTitle();
        }

        void Front(VisualElement col)
        {
            // One step on screen at a time: the ground, then the people, then the flag with the rival beside it.
            Show(colMap, Step == 0); Show(colRace, Step == 1); Show(colFlags, Step == 2); Show(colRival, Step == 2);
            if (nextButton != null) nextButton.text = Step == 2 ? "Ride out" : "Next";
            if (prevButton != null) prevButton.text = Step == 0 ? "Back" : "Back a step";
            if (stepStrip != null)
                for (int i = 0; i < stepStrip.childCount; i++)
                {
                    stepStrip[i].EnableInClassList("fe-step--on", i == Step);
                    stepStrip[i].EnableInClassList("fe-step--done", i < Step);
                }
            // The strip's cells light for the step they belong to: ground, weather and house rules, people, flag and rival.
            if (summaryBox != null)
                for (int i = 0; i < summaryBox.childCount; i++)
                    summaryBox[i].EnableInClassList("sk-sum--on", (i <= 2 ? 0 : i == 3 ? 1 : 2) == Step);
        }

        static void Show(VisualElement e, bool on) { if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        void BuildSkirmish()
        {
            var card = OpenCenter("fe-sheet fe-skirmish menu-maps", "menu-maps");
            skirmish = card;
            FrontendArt.Trim(card);
            var head = Head(card, "Skirmish", null);
            var grow = MenuUi.Box("menu-grow", head);
            grow.pickingMode = PickingMode.Ignore;
            stepStrip = MenuUi.Box("fe-steps", head, "skirmish-steps");
            stepStrip.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < StepNames.Length; i++)
            {
                var st = MenuUi.Box("fe-step", stepStrip);
                MenuUi.Text((i + 1).ToString(), "fe-step__n", st);
                MenuUi.Text(StepNames[i], "fe-step__name", st);
            }
            prevButton = FrontendUi.Button("map-back", "Back", PrevStep, false, null, true);
            head.Add(prevButton);

            // The picks so far, in sight on every step.
            summaryBox = MenuUi.Box("sk-summary", card, "skirmish-summary");
            summaryBox.pickingMode = PickingMode.Ignore;
            sumMap = SummaryCell("Map", "summary-map");
            sumWeather = SummaryCell("Weather", "summary-weather");
            sumRules = SummaryCell("Rules", "summary-rules");
            sumPeople = SummaryCell("People", "summary-people");
            sumFlag = SummaryCell("Flag", "summary-flag");
            sumRival = SummaryCell("Against", "summary-rival");

            var body = MenuUi.Box("fe-skirmish__body", card);

            // Step 1, the ground: a ticket per map on the left, the picked map and its weather on the right.
            colMap = MenuUi.Box("sk-step sk-step--map", body);
            var list = Column(colMap, null, "sk-list");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "map-scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.AddToClassList("sk-scroll");
            list.Add(scroll);
            var tabs = MenuUi.Box("sk-tickets", scroll, "map-row");
            foreach (var l in Layouts()) tabs.Add(MapTab(l));
            var detail = Column(colMap, null, "sk-detail");
            mapInfo = MenuUi.Box("fe-map-info sk-map", detail, "map-info");
            weatherBox = MenuUi.Box("fe-weather sk-weather", detail, "weather-row");
            rulesBox = MenuUi.Box("fe-weather sk-weather sk-rules", detail, "rules-row");

            // Step 2, the people: a card per race, and who the rival is.
            colRace = MenuUi.Box("sk-step sk-step--race", body);
            raceBox = MenuUi.Box("sk-posters", colRace, "race-grid");
            var rivalPeople = MenuUi.Box("sk-rivalpeople", colRace);
            MenuUi.Text("The rival's people", "fe-key-label", rivalPeople);
            rivalRaceBox = MenuUi.Box("fe-rivals sk-rivals", rivalPeople, "rival-race-row");

            // Step 3, the flag: the outfit's own name and logo (look only: no effect on play); the rival and how hard it plays beside.
            colFlags = Column(body, "Your flag", "fe-col--flags");
            MenuUi.Text("Your outfit's name", "fe-key-label", colFlags);
            bannerField = new TextField { name = "banner-name", value = bannerName, isDelayed = false, maxLength = Banners.MaxName };
            bannerField.AddToClassList("fe-lan__field");
            bannerField.AddToClassList("sk-banner__field");
            // Only letters and single spaces stay, typed or pasted; left empty, the default name shows.
            bannerField.RegisterValueChangedCallback(e => PickBannerName(e.newValue));
            colFlags.Add(bannerField);
            MenuUi.Text("Its logo", "fe-key-label sk-banner__key", colFlags);
            logoBox = MenuUi.Box("sk-flags sk-logos", colFlags, "logo-row");
            bannerPreview = MenuUi.Box("sk-deed sk-banner", colFlags, "banner-preview");
            MenuUi.Text("Your flag is your own: it flies over your town and shows on the scoreboard and the loading screen. It changes nothing in play.", "fe-body sk-banner__note", colFlags, "banner-note");

            colRival = Column(body, "Against", "fe-col--posse");
            rivalBox = MenuUi.Box("sk-deed sk-banner sk-banner--rival", colRival, "rival-banner");
            MenuUi.Text("Difficulty", "fe-key-label sk-banner__key", colRival);
            diffBox = MenuUi.Box("fe-difficulty", colRival, "difficulty-row");

            var foot = MenuUi.Box("fe-foot", card);
            MenuUi.Text("Seed", "fe-key-label fe-foot__key", foot);
            seedField = new TextField { name = "map-seed", value = seed.ToString(), isDelayed = false, maxLength = SeedDigits };
            seedField.AddToClassList("menu-seed");
            seedField.AddToClassList("fe-seed");
            // The field shows the seed the match will use: only digits stay (typed or pasted), without leading zeros;
            // left empty, it shows the seed in use again when it loses focus.
            seedField.RegisterValueChangedCallback(e =>
            {
                string digits = SeedDigitsOf(e.newValue);
                if (digits != e.newValue) seedField.SetValueWithoutNotify(digits);
                if (digits.Length > 0 && int.TryParse(digits, out int v) && v > 0 && v != seed) { seed = v; SeedChanged(); }
            });
            seedField.RegisterCallback<FocusOutEvent>(_ => ShowSeed());
            foot.Add(seedField);
            MenuTip.On(seedField, "Seed", "The same seed draws the same map and the same heroes. Type one, or roll.");
            var die = FrontendUi.Card("map-random", "menu-button fe-button fe-die", RollSeed);
            die.Add(new DieIcon());
            MenuUi.Text("Roll", "fe-die__text", die);
            foot.Add(die);
            foot.Add(AudiologStrip.Slot());
            foot.Add(MenuTip.On(FrontendUi.Button("lan-host", "Host on LAN", HostLan, false, "fe-lanhost"), "Host on LAN", "Opens this match to up to three others on your network. They join from the title screen."));
            nextButton = FrontendUi.Button("team-continue", "Next", NextStep, true, "fe-start");
            foot.Add(nextButton);

            RefreshRaces();
            RefreshWeather();
            RefreshRules();
            RefreshMap();
            RefreshFlags();
            FrontendArt.Skin(card);
        }

        Label SummaryCell(string key, string name)
        {
            var cell = MenuUi.Box("sk-sum", summaryBox);
            MenuUi.Text(key, "sk-sum__key", cell);
            return MenuUi.Text("", "sk-sum__value", cell, name);
        }

        static VisualElement Column(VisualElement body, string title, string cls)
        {
            var col = MenuUi.Box("fe-col " + cls, body);
            if (title != null) MenuUi.Text(title, "fe-col__name", col);
            return col;
        }

        // A map's ticket: its picture, its name, and under it the lanes and the weather it starts on.
        // One people on one map is what gets finished first (owner, 21 Dec 2026); the rest can be played and says so.
        const string Experimental = "Experimental";
        // A map on the offered list (defs.json maps.offered) is one of the finished ones: no "Experimental" mark.
        bool Offered(MapLayout l) { return defs != null && defs.maps != null && defs.maps.offered != null && defs.maps.offered.Contains(l.ToString()); }

        VisualElement MapTab(MapLayout l)
        {
            var tab = FrontendUi.Card("map-" + l, "map-card fe-map-tab sk-ticket", () => PickMap(l));
            var pic = MenuUi.Box("fe-map-tab__pic sk-ticket__pic", tab, "map-preview-" + l);
            pic.pickingMode = PickingMode.Ignore;
            pic.style.backgroundImage = new StyleBackground(Preview(l));
            var words = MenuUi.Box("sk-ticket__words", tab);
            words.pickingMode = PickingMode.Ignore;
            MenuUi.Text(FrontendText.Title(l, text), "fe-map-tab__name", words);
            if (!Offered(l)) MenuUi.Text(Experimental, "sk-experimental", words);
            var blurb = text.Map(l);
            string first = blurb.special != null && blurb.special.Count > 0 ? blurb.special[0] : "";
            var usual = WeatherOf(MapCatalog.Weather(defs, l));
            if (first.Length > 0) MenuUi.Text(first, "sk-ticket__line", words);
            var row = MenuUi.Box("sk-ticket__row", words);
            row.Add(new WeatherGlyph(usual));
            MenuUi.Text(usual != null ? usual.name : "Clear", "sk-ticket__line", row);
            MenuTip.On(tab, () =>
            {
                var t = new TipText(FrontendText.Title(l, text), fe.Map(l, text).description + (!Offered(l) ? "\n\nExperimental: playable, but not finished or balanced yet." : ""));
                if (blurb.special != null) foreach (var c in blurb.special) t.Fact(c, SetupFacts.Hazard(c) ? -1 : 0);
                return t;
            });
            return tab;
        }

        /// <summary>Picks a map (as clicking its tab does).</summary>
        public void PickMap(MapLayout l)
        {
            layout = l;
            weather = MapCatalog.Weather(defs, layout); // every map has its own weather; it is not picked
            if (skirmish == null || skirmish.panel == null) return;
            RefreshWeather();
            RefreshRules(); // whether the map can hold big fights
            RefreshMap();
        }

        /// <summary>The outfit's name as typed: only letters and single spaces stay (empty shows the default name).</summary>
        public void PickBannerName(string typed)
        {
            string clean = Banners.Clean(typed);
            // A space typed after a word stays in the field, so two words can be typed.
            string shown = clean + (typed != null && typed.EndsWith(" ") && clean.Length > 0 && clean.Length < Banners.MaxName ? " " : "");
            if (bannerField != null && bannerField.value != shown) bannerField.SetValueWithoutNotify(shown);
            if (clean == bannerName) return;
            bannerName = clean;
            SaveChoices();
            RefreshBanner();
            UpdateSummary();
        }

        public void PickLogo(string id) { bannerLogo = Banners.Logo(id); SaveChoices(); RefreshFlags(); }

        public void PickDifficulty(Difficulty d) { difficulty = d; SaveChoices(); RefreshFlags(); }

        void RollSeed()
        {
            seed = RandomSeed();
            if (seedField != null) seedField.SetValueWithoutNotify(seed.ToString());
            var die = center.Q("map-random");
            var icon = die != null ? die.Q<DieIcon>() : null;
            if (icon != null) icon.Roll(seed);
            SeedChanged();
        }

        // A new seed redraws the previews and the rival, a moment after the last keystroke.
        void SeedChanged()
        {
            ClearPreviews();
            foreach (var l in Layouts())
            {
                var pic = center.Q("map-preview-" + l);
                if (pic != null) pic.style.backgroundImage = new StyleBackground(Preview(l));
            }
            if (pendingRefresh != null) pendingRefresh.Pause();
            if (skirmish == null) return;
            pendingRefresh = skirmish.schedule.Execute(() =>
            {
                if (Showing != Screen.Maps && Showing != Screen.Team) return;
                RefreshMap();
                RefreshFlags(); // the rival is drawn from the seed
            });
            pendingRefresh.ExecuteLater(120);
        }

        Texture2D Preview(MapLayout l)
        {
            if (previews.TryGetValue(l, out var t) && t != null) return t;
            try { t = MapPreview.Make(l, seed, 160); }
            catch (Exception e) { Debug.LogWarning("No preview for " + l + ": " + e.Message); t = null; }
            previews[l] = t;
            return t;
        }

        void ClearPreviews()
        {
            foreach (var t in previews.Values) if (t != null) Destroy(t);
            previews.Clear();
            if (bigPreview != null) Destroy(bigPreview);
            bigPreview = null;
        }

        // ---------------- The ground ----------------

        void RefreshMap()
        {
            foreach (var l in Layouts())
            {
                var c = center.Q("map-" + l);
                if (c != null) c.EnableInClassList("map-card--picked", l == layout);
            }
            nav.Keep();
            mapInfo.Clear();
            if (bigPreview != null) Destroy(bigPreview);
            bigPreview = null;
            try { bigPreview = MapPreview.Make(layout, seed, 300); } catch (Exception e) { Debug.LogWarning(e.Message); }
            var frame = MenuUi.Box("fe-map-big sk-map__frame", mapInfo, "map-preview");
            frame.pickingMode = PickingMode.Ignore;
            var pic = MenuUi.Box("fe-map-big__pic", frame);
            pic.pickingMode = PickingMode.Ignore;
            if (bigPreview != null) pic.style.backgroundImage = new StyleBackground(bigPreview);
            var blurb = text.Map(layout);
            var brief = fe.Map(layout, text);
            var words = MenuUi.Box("sk-map__words", mapInfo);
            MenuUi.Text(FrontendText.Title(layout, text), "fe-map-title", words, "map-title");
            MenuUi.Text(brief.objective, "fe-body fe-objective__line", words, "map-objective");
            var chips = MenuUi.Box("map-card__chips fe-chips", words, "map-chips");
            chips.pickingMode = PickingMode.Ignore;
            var said = new List<string>();
            if (blurb.special != null) said.AddRange(blurb.special);
            foreach (var c in said) SetupFacts.Chip(new SetupChip(c, SetupFacts.Hazard(c) ? -1 : 0), chips).AddToClassList("sk-chip--map");
            foreach (var c in SetupFacts.MapChips(FactsMap(), said)) SetupFacts.Chip(c, chips).AddToClassList("sk-chip--map");
            int team = MatchSession.DefaultTeamSize(layout);
            bool heroesSaid = false;
            foreach (var c in said) if (c.IndexOf("hero", StringComparison.OrdinalIgnoreCase) >= 0) heroesSaid = true;
            if (!heroesSaid) SetupFacts.Chip(new SetupChip(team == 1 ? "1 hero a side" : team + " heroes a side", 0), chips).AddToClassList("sk-chip--map");
            UpdateSummary();
        }

        // The picked map as the generator makes it for this seed (for the facts on its poster), made once per pick.
        MapDef FactsMap()
        {
            if (factsMap != null && factsLayout == layout && factsSeed == seed) return factsMap;
            try { factsMap = MapGenerator.Create(layout, seed); } catch (Exception e) { Debug.LogWarning(e.Message); factsMap = null; }
            factsLayout = layout; factsSeed = seed;
            return factsMap;
        }

        // ---------------- The flag ----------------

        void RefreshFlags()
        {
            if (logoBox == null) return;
            nav.Keep();
            logoBox.Clear();
            foreach (var id in Banners.Logos) logoBox.Add(LogoCard(id));
            RefreshBanner();

            rivalBox.Clear();
            BannerBlock(rivalBox, RivalLogo, RivalBanner, "rival", "Drawn from the seed. A new seed, a new rival.");

            diffBox.Clear();
            var row = MenuUi.Box("fe-segment", diffBox);
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
            {
                var pick = d;
                var line = fe.Difficulty(d);
                var b = FrontendUi.Button("difficulty-" + d.ToString().ToLowerInvariant(), line.name, () => PickDifficulty(pick), false, "fe-seg");
                b.EnableInClassList("fe-seg--on", d == difficulty);
                row.Add(MenuTip.On(b, line.name, line.line));
            }
            FrontendArt.Skin(colFlags);
            FrontendArt.Skin(colRival);
            UpdateSummary();
        }

        // The flag as it will fly: the picked logo, large, and the name.
        void RefreshBanner()
        {
            if (bannerPreview == null) return;
            bannerPreview.Clear();
            BannerBlock(bannerPreview, bannerLogo, BannerName, "flag", Banners.LogoName(bannerLogo) + " on " + (MapCatalog.Info(layout) != null ? MapCatalog.Info(layout).Name : FrontendText.Title(layout, text)) + ".");
        }

        static void BannerBlock(VisualElement box, string logo, string name, string id, string line)
        {
            var top = MenuUi.Box("sk-deed__top", box);
            var emblem = new FactionEmblem(logo);
            emblem.AddToClassList("sk-deed__emblem");
            emblem.AddToClassList("sk-banner__emblem");
            top.Add(emblem);
            var who = MenuUi.Box("sk-deed__who", top);
            MenuUi.Text(name, "sk-deed__name", who, id + "-name");
            MenuUi.Text(line, "fe-body sk-deed__style", who, id + "-line");
        }

        // A logo to pick: the mark in its colours and its name.
        VisualElement LogoCard(string id)
        {
            var colours = FactionArt.Of(id);
            var card = FrontendUi.Card("logo-" + id, "fe-faction sk-flag sk-logo", () => PickLogo(id));
            card.EnableInClassList("fe-faction--on", id == bannerLogo);
            var stripe = MenuUi.Box("fe-faction__stripe", card);
            var a = MenuUi.Box("fe-faction__band", stripe); a.style.backgroundColor = colours.Primary;
            var b = MenuUi.Box("fe-faction__band", stripe); b.style.backgroundColor = colours.Secondary;
            var emblem = new FactionEmblem(id) { Alpha = id == bannerLogo ? 1f : 0.85f };
            emblem.AddToClassList("fe-faction__emblem");
            card.Add(emblem);
            MenuUi.Text(Banners.LogoName(id), "fe-faction__name", card);
            return card;
        }

        // The map's own weather: what it is and what it does. It comes with the map and is not picked (owner, 23 Dec).
        void RefreshWeather()
        {
            if (weatherBox == null) return;
            nav.Keep();
            weatherBox.Clear();
            var w = WeatherOf(weather);
            var head = MenuUi.Box("sk-weather__head", weatherBox);
            MenuUi.Text("Weather", "fe-key-label", head);
            head.Add(new WeatherGlyph(w));
            MenuUi.Text(w != null ? w.name : "Clear skies", "sk-weather__name", head, "weather-name");
            MenuUi.Text("This map's own weather.", "sk-weather__tag", head, "weather-line");
            if (w != null) MenuTip.On(head, () => new TipText(w.name, w.blurb).Fact(WeatherWhen(w)));
            // What it does while it is on, in the rules' own words and numbers, a chip a change.
            var chips = MenuUi.Box("fe-chips sk-weather__chips", weatherBox, "weather-effects");
            if (w != null)
                foreach (var part in WeatherHud.Effects(w, defs).Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                    SetupFacts.Chip(new SetupChip(part, 0), chips).AddToClassList("sk-chip--effect");
            UpdateSummary();
        }

        static string WeatherWhen(WeatherDef w)
        {
            return "Comes at " + SetupFacts.Clock(w.startTick) + " for " + SetupFacts.Clock(w.onTicks)
                + (w.offTicks > 0 ? ", then every " + SetupFacts.Clock(w.offTicks) : "") + ", on both towns";
        }

        /// <summary>The picked house rules' ids joined by "+"; empty for none.</summary>
        public string HouseRulePick { get { return houseRules; } }

        /// <summary>House rules: puts a rule on or takes it off; an empty id takes them all off.</summary>
        public void ToggleHouseRule(string id)
        {
            var on = string.IsNullOrEmpty(id) ? HouseRule.None : HouseRules.Read(defs, houseRules) ^ HouseRules.Parse(id);
            houseRules = HouseRules.Canonical(defs, HouseRules.Write(on)) ?? "";
            if (!Playable(RaceOf(playerRace))) playerRace = "human";
            if (!Playable(RaceOf(rivalRace))) rivalRace = "";
            SaveChoices();
            RefreshRules();
            RefreshRaces(); // what each people can do, and which are open, depends on the rules
        }

        // House rules: a switch per rule, any mix of them, none to start with; what each does is in its hover text.
        void RefreshRules()
        {
            if (rulesBox == null) return;
            nav.Keep();
            rulesBox.Clear();
            bool any = defs != null && defs.houseRules != null && defs.houseRules.rules != null && defs.houseRules.rules.Count > 0;
            rulesBox.style.display = DisplayStyle.Flex;
            // While the core game is the default, the house rules and big fights stay out of sight (the code stays).
            bool core = SkirmishSetup.CoreFirst;
            if (!core) FightsSwitch();
            FogSwitch();
            if (!any || core) { UpdateSummary(); return; }
            var head = MenuUi.Box("sk-weather__head", rulesBox);
            MenuUi.Text("House rules", "fe-key-label", head);
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var none = FrontendUi.Button("rule-none", "None", () => ToggleHouseRule(""), false, "fe-seg fe-seg--small");
            none.EnableInClassList("fe-seg--on", houseRules == "");
            row.Add(MenuTip.On(none, "No house rules", "The plain game."));
            var on = HouseRules.Read(defs, houseRules);
            foreach (var r in defs.houseRules.rules)
            {
                string id = r.id;
                var b = FrontendUi.Button("rule-" + id, r.name, () => ToggleHouseRule(id), false, "fe-seg fe-seg--small");
                b.EnableInClassList("fe-seg--on", (on & HouseRules.Parse(id)) != 0);
                string ruleName = r.name;
                MenuTip.On(b, () => new TipText(ruleName, HouseRules.Effects(defs, HouseRules.Parse(id)) + ".").Fact("Holds for both towns"));
                row.Add(b);
            }
            UpdateSummary();
        }

        /// <summary>Whether the next match has big fights.</summary>
        public bool BigFightsPick { get { return bigFights; } }

        public void PickBigFights(bool on) { bigFights = on; SaveChoices(); RefreshRules(); }

        // Big fights: on to start with, or Off. The two old practice maps have nowhere to hold them.
        void FightsSwitch()
        {
            bool can = BadlandsFamily.IsFamily(layout);
            var head = MenuUi.Box("sk-weather__head", rulesBox, "fights-row");
            MenuUi.Text("Big fights", "fe-key-label", head);
            if (!can) { MenuUi.Text("None on this map", "fe-body fe-body--small", head, "fights-none"); return; }
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var yes = FrontendUi.Button("fights-on", "Every 3 minutes", () => PickBigFights(true), false, "fe-seg fe-seg--small");
            yes.EnableInClassList("fe-seg--on", bigFights);
            row.Add(yes);
            var no = FrontendUi.Button("fights-off", "Off", () => PickBigFights(false), false, "fe-seg fe-seg--small");
            no.EnableInClassList("fe-seg--on", !bigFights);
            row.Add(no);
        }

        /// <summary>Whether the next match is played in the fog of war.</summary>
        public bool FogOfWarPick { get { return fogOfWar; } }

        public void PickFogOfWar(bool on) { fogOfWar = on; SaveChoices(); RefreshRules(); }

        // Fog of war: the enemy shows only in sight of one's own side. The picture only, so it holds on every map.
        void FogSwitch()
        {
            var head = MenuUi.Box("sk-weather__head", rulesBox, "fog-row");
            MenuUi.Text("Fog of war", "fe-key-label", head);
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var yes = FrontendUi.Button("fog-on", "On", () => PickFogOfWar(true), false, "fe-seg fe-seg--small");
            yes.EnableInClassList("fe-seg--on", fogOfWar);
            row.Add(yes);
            var no = FrontendUi.Button("fog-off", "Off", () => PickFogOfWar(false), false, "fe-seg fe-seg--small");
            no.EnableInClassList("fe-seg--on", !fogOfWar);
            row.Add(no);
        }

        public void PickRace(string id) { if (!Playable(RaceOf(id))) return; playerRace = id; SaveChoices(); RefreshRaces(); }

        public void PickRivalRace(string id) { rivalRace = Playable(RaceOf(id)) ? id : ""; SaveChoices(); RefreshRaces(); }

        void RefreshRaces()
        {
            if (raceBox == null) return;
            nav.Keep();
            raceBox.Clear();
            raceBox.EnableInClassList("sk-posters--many", defs != null && defs.races != null && defs.races.races != null && defs.races.races.Count > 4);
            rivalRaceBox.Clear();
            var any = FrontendUi.Card("rival-race-any", "fe-rival", () => PickRivalRace(""));
            any.EnableInClassList("fe-rival--on", rivalRace == "");
            MenuUi.Text("Any", "fe-rival__name", any);
            rivalRaceBox.Add(any);
            if (defs != null && defs.races != null && defs.races.races != null)
                foreach (var r in defs.races.races)
                {
                    var race = r;
                    bool playable = Playable(race);
                    raceBox.Add(RacePoster(race, playable));
                    if (!playable) continue; // a people still asleep cannot be the rival either
                    var chip = FrontendUi.Card("rival-race-" + race.id, "fe-rival", () => PickRivalRace(race.id));
                    chip.EnableInClassList("fe-rival--on", race.id == rivalRace);
                    chip.Add(PeoplePortraits.Face(race.id));
                    MenuUi.Text(race.name, "fe-rival__name", chip);
                    rivalRaceBox.Add(chip);
                }
            FrontendArt.Skin(raceBox);
            UpdateSummary();
        }

        // A people's card: a plate with one of their heroes photographed against their homeland and their name as its
        // title, the numbers as chips, their own mechanic, and along the foot their eight heroes as that people. Who they
        // are, their trait and how they play are in the hover text. A locked people says how to wake it.
        VisualElement RacePoster(RaceDef race, bool playable)
        {
            bool on = race.id == playerRace;
            var card = FrontendUi.Card("race-" + race.id, "fe-race sk-people", () => PickRace(race.id));
            card.EnableInClassList("sk-people--on", on);
            card.EnableInClassList("fe-race--locked", !playable);
            card.Add(PeoplePortraits.Plate(race.id, race.name));
            if (race.id != "human") MenuUi.Text(Experimental, "sk-experimental", card);
            if (!playable) MenuUi.Text(string.IsNullOrEmpty(race.lockedText) ? "Locked." : race.lockedText, "sk-people__locked", card, "race-locked-" + race.id);
            if (houseRules == Stream.Id) CoreFacts(card, race.id); else OldFacts(card, race);
            MenuUi.Box("menu-grow", card).pickingMode = PickingMode.Ignore; // the heroes stand at the foot
            var foot = MenuUi.Box("sk-people__foot", card);
            foot.pickingMode = PickingMode.Ignore;
            MenuUi.Text("Their heroes", "sk-people__riders", foot);
            foot.Add(PeoplePortraits.Riders(race.id));
            MenuTip.On(card, () =>
            {
                string body = race.blurb + (race.id != "human" ? "\n\nExperimental: playable, but not finished or balanced yet." : "");
                bool core = houseRules == Stream.Id; // the old rules' traits do not play there
                if (!core && !string.IsNullOrEmpty(race.traitName)) body += "\n\n" + race.traitName + ": " + race.traitText;
                string plays = fe.People(race.id).plays;
                if (!core && plays.Length > 0) body += "\n\n" + plays;
                return new TipText(race.name, body);
            });
            return card;
        }

        // The core game: the people's one mechanic in a line, and its three builds with their colours.
        void CoreFacts(VisualElement card, string race)
        {
            var words = fe.People(race);
            MenuUi.Text(words.mechanic, "sk-people__key", card);
            MenuUi.Text(words.line, "sk-people__line", card, "race-mechanic-" + race);
            MenuUi.Text("Builds", "sk-people__key", card);
            foreach (var b in BuildBoard.Rules(defs).builds)
            {
                if ((string.IsNullOrEmpty(b.race) ? StreamRaces.Human : b.race) != race) continue;
                var row = MenuUi.Box("sk-build", card, "race-build-" + b.id);
                row.pickingMode = PickingMode.Ignore;
                foreach (var c in BuildBoardHud.LookColours(b.look)) MenuUi.Box("sk-build__colour", row).style.backgroundColor = c;
                MenuUi.Text(b.name, "sk-people__line", row);
            }
        }

        static void OldFacts(VisualElement card, RaceDef race)
        {
            var chips = MenuUi.Box("fe-chips sk-people__chips", card);
            chips.pickingMode = PickingMode.Ignore;
            var mechanics = SetupFacts.Mechanics(race.id);
            foreach (var c in SetupFacts.RaceChips(race)) if (!mechanics.Exists(m => m.name == c.Text)) SetupFacts.Chip(c, chips);
            foreach (var m in mechanics)
            {
                MenuUi.Text(m.name, "sk-people__key", card);
                if (!string.IsNullOrEmpty(m.text)) MenuUi.Text(m.text, "sk-people__line", card, "race-mechanic-" + race.id);
            }
        }

        void UpdateSummary()
        {
            if (sumMap == null) return;
            var pr = RaceOf(playerRace);
            var rr = RaceOf(rivalRace);
            var w = WeatherOf(weather);
            sumMap.text = FrontendText.Title(layout, text);
            sumWeather.text = w != null ? w.name : "Clear";
            sumRules.text = HouseRules.Read(defs, houseRules) == (HouseRule.GoldRush | HouseRule.BountyBoard | HouseRule.Eclipse) ? "All three" : HouseRules.Names(defs, houseRules);
            if (!bigFights && BadlandsFamily.IsFamily(layout) && !SkirmishSetup.CoreFirst) sumRules.text += ", no big fights";
            sumPeople.text = pr != null ? pr.name : "Humans";
            sumFlag.text = BannerName;
            sumRival.text = (rr != null ? rr.name + ", " : "") + RivalBanner + ", " + fe.Difficulty(difficulty).name;
        }

        /// <summary>Ride out: starts the match on the picked map and seed, the map's own weather, after the loading screen.</summary>
        public void StartMatch()
        {
            ShowSeed();
            var setup = new SkirmishSetup
            {
                Layout = layout, Seed = seed, PlayerBanner = BannerName, PlayerLogo = bannerLogo, RivalBanner = RivalBanner, RivalLogo = RivalLogo,
                Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", Weather = weather ?? "", HouseRules = houseRules ?? "", BigFights = bigFights, FogOfWar = fogOfWar,
            };
            SaveChoices();
            Leave(() => MatchLaunch.StartSkirmish(setup), LoadingScreen.ForMatch(this, layout, seed, setup, null));
        }

        internal string ObjectiveOf(MapLayout l) { return fe.Map(l, text).objective; }

        internal string TitleOf(MapLayout l) { return FrontendText.Title(l, text); }
    }
}
