using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The skirmish setup, one step on screen at a time: the map (its picture, a sentence, its weather), then the people
    // with the rival's people and how hard the computer plays. What a first match does not need (seed, flag, fog, LAN)
    // waits behind "More" at the foot of the last step. Owner, 23 Dec: the weather is the map's, factions are look only.
    public sealed partial class MainMenu
    {
        MapLayout layout = MapLayout.Badlands;
        int seed;
        TextField seedField;
        string bannerName = Banners.DefaultName, bannerLogo = FactionArt.Compact;
        Difficulty difficulty = Difficulty.Regular;

        readonly Dictionary<MapLayout, Texture2D> previews = new Dictionary<MapLayout, Texture2D>();
        VisualElement skirmish, mapInfo, logoBox, rivalBox, diffBox, colMap, colRace, raceBox, styleBox, rivalRaceBox, stepStrip, fogBox, moreBox;
        TextField bannerField;
        bool fogOfWar = true;
        bool peopleClicked; // since the page opened: only then it tells more about them
        Button nextButton, prevButton, moreButton;
        string playerRace = "human", rivalRace = "", weather = "";

        /// <summary>The setup's step: 0 the ground (map), 1 the people (race) and the rival.</summary>
        public int Step { get; private set; }
        public string PlayerRace { get { return playerRace; } }
        public string RivalRace { get { return rivalRace; } }
        /// <summary>The map's own weather id; empty for clear skies.</summary>
        public string Weather { get { return weather; } }
        static readonly string[] StepNames = { "Map", "People" };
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
            if (Enum.TryParse(PlayerPrefs.GetString(SkirmishSetup.MapKey, ""), out MapLayout last) && Layouts().Contains(last)) layout = last;
            weather = MapCatalog.Weather(defs, layout);
            fogOfWar = PlayerPrefs.GetInt(SkirmishSetup.FogOfWarKey, 1) != 0;
            playerRace = RaceOf(PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human")) != null ? PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human") : "human";
            rivalRace = RaceOf(PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "human")) != null ? PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "human") : "";
        }

        WeatherDef WeatherOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null) return null;
            foreach (var w in WeatherSystem.List(defs, AgeOfVillages.Sim.Stream.Id)) if (w != null && w.id == id && w.onTicks > 0) return w;
            return null;
        }

        internal RaceDef RaceOf(string id)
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
            PlayerPrefs.SetString(SkirmishSetup.MapKey, layout.ToString());
            PlayerPrefs.SetString(SkirmishSetup.RaceKey, playerRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalRaceKey, rivalRace ?? "");
            PlayerPrefs.SetInt(SkirmishSetup.FogOfWarKey, fogOfWar ? 1 : 0);
            TellLan();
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
            if (!built) BuildSkirmish();
            Step = 0;
            Front();
            nav.Reset("map-" + layout);
        }

        /// <summary>The skirmish screen on its last step, the people (Esc goes back to the map).</summary>
        public void ShowPeople()
        {
            ShowSeed();
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Team;
            if (!built) BuildSkirmish();
            Step = 1;
            peopleClicked = false;
            RefreshStyles();
            ShowMore(false);
            Front();
            nav.Reset("race-" + playerRace);
        }

        /// <summary>The setup's main button: on to the next step, and on the last one the match starts.</summary>
        public void NextStep()
        {
            if (Step == 0) ShowPeople(); else StartMatch();
        }

        /// <summary>One step back; from the first step, back to the title.</summary>
        public void PrevStep()
        {
            if (Step == 1) ShowMaps(); else ShowTitle();
        }

        void Front()
        {
            Show(colMap, Step == 0); Show(colRace, Step == 1); Show(moreButton, Step == 1);
            nextButton.text = Step == 1 ? "Ride out" : "Next";
            for (int i = 0; i < stepStrip.childCount; i++)
            {
                stepStrip[i].EnableInClassList("fe-step--on", i == Step);
                stepStrip[i].EnableInClassList("fe-step--done", i < Step);
            }
        }

        void ShowMore(bool on)
        {
            Show(moreBox, on);
            moreButton.text = on ? "Less" : "More";
            if (on) moreBox.schedule.Execute(() => colRace.Q<ScrollView>().ScrollTo(moreBox));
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
            prevButton = FrontendUi.Button("map-back", "Back", PrevStep, false);
            head.Add(prevButton);

            var body = MenuUi.Box("fe-skirmish__body", card);

            // Step 1, the map: a ticket per map on the left, beside it the picked one's picture and words.
            colMap = MenuUi.Box("sk-step sk-step--map", body);
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "map-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("sk-list");
            colMap.Add(scroll);
            var tabs = MenuUi.Box("sk-tickets", scroll, "map-row");
            foreach (var l in Layouts()) tabs.Add(MapTab(l));
            mapInfo = MenuUi.Box("sk-map", colMap, "map-info");

            // Step 2, the people: a card each, more about the one that was clicked, the rival; and what "More" unfolds.
            colRace = MenuUi.Box("sk-step", body);
            var page = new ScrollView(ScrollViewMode.Vertical) { name = "race-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            page.AddToClassList("sk-scroll");
            colRace.Add(page);
            raceBox = MenuUi.Box("sk-posters", page, "race-grid");
            styleBox = MenuUi.Box("sk-styles", page, "race-styles");
            var rivalPeople = MenuUi.Box("sk-line", page);
            MenuUi.Text("The rival's people", "fe-key-label", rivalPeople);
            rivalRaceBox = MenuUi.Box("fe-rivals sk-rivals", rivalPeople, "rival-race-row");
            var level = MenuUi.Box("sk-line", page);
            MenuUi.Text("The rival plays", "fe-key-label", level);
            diffBox = MenuUi.Box("fe-rivals sk-rivals", level, "difficulty-row");
            moreBox = MenuUi.Box("sk-more", page, "more-box");
            BuildMore();

            var foot = MenuUi.Box("fe-foot", card);
            moreButton = FrontendUi.Button("setup-more", "More", () => ShowMore(moreBox.style.display == DisplayStyle.None), false);
            foot.Add(moreButton);
            MenuUi.Box("menu-grow", foot).pickingMode = PickingMode.Ignore;
            nextButton = FrontendUi.Button("team-continue", "Next", NextStep, true, "fe-start");
            foot.Add(nextButton);

            RefreshRaces();
            RefreshFog();
            RefreshMap();
            RefreshFlags();
            FrontendArt.Skin(card);
        }

        // The flag (look only) and the rival's on the left; the seed, the fog and the network game on the right.
        void BuildMore()
        {
            var flag = Column(moreBox, "Your flag (looks only)");
            BannerField(flag);
            logoBox = MenuUi.Box("sk-flags sk-logos", flag, "logo-row");
            rivalBox = MenuUi.Box(null, flag, "rival-banner");

            var rest = Column(moreBox, "This match");
            var seedBox = MenuUi.Box("sk-line", rest);
            MenuUi.Text("Seed", "fe-key-label", seedBox);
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
            seedBox.Add(seedField);
            MenuTip.On(seedField, "Seed", "The same seed draws the same map and the same heroes. Type one, or roll.");
            var die = FrontendUi.Card("map-random", "menu-button fe-button fe-die", RollSeed);
            die.Add(new DieIcon());
            MenuUi.Text("Roll", "fe-die__text", die);
            seedBox.Add(die);
            fogBox = MenuUi.Box("sk-line", rest, "fog-row");
            var lan = MenuUi.Box("sk-line", rest);
            MenuUi.Text("With others", "fe-key-label", lan);
            lan.Add(MenuTip.On(FrontendUi.Button("lan-host", "Host on LAN", HostLan, false, "fe-lanhost"), "Host on LAN", "Opens this match to up to three others on your network. They join from the title screen."));
        }

        // The outfit's name, here and in a LAN lobby.
        void BannerField(VisualElement parent)
        {
            MenuUi.Text("Your outfit's name", "fe-key-label", parent);
            bannerField = new TextField { name = "banner-name", value = bannerName, isDelayed = false, maxLength = Banners.MaxName };
            bannerField.AddToClassList("fe-lan__field");
            // Only letters and single spaces stay, typed or pasted; left empty, the default name shows.
            bannerField.RegisterValueChangedCallback(e => PickBannerName(e.newValue));
            parent.Add(bannerField);
        }

        static VisualElement Column(VisualElement body, string title)
        {
            var col = MenuUi.Box("fe-col", body);
            MenuUi.Text(title, "fe-col__name", col);
            return col;
        }

        // A map's ticket: its picture, its name and its weather.
        VisualElement MapTab(MapLayout l)
        {
            var tab = FrontendUi.Card("map-" + l, "map-card fe-map-tab sk-ticket", () => PickMap(l));
            var pic = MenuUi.Box("fe-map-tab__pic sk-ticket__pic", tab, "map-preview-" + l);
            pic.pickingMode = PickingMode.Ignore;
            pic.style.backgroundImage = new StyleBackground(Preview(l));
            var words = MenuUi.Box("sk-ticket__words", tab);
            words.pickingMode = PickingMode.Ignore;
            MenuUi.Text(FrontendText.Title(l, text), "fe-map-tab__name", words);
            var usual = WeatherOf(MapCatalog.Weather(defs, l));
            var row = MenuUi.Box("sk-ticket__row", words);
            row.Add(new WeatherGlyph(usual));
            MenuUi.Text(usual != null ? usual.name : "Clear", "sk-ticket__line", row);
            return tab;
        }

        /// <summary>Picks a map (as clicking its tab does).</summary>
        public void PickMap(MapLayout l)
        {
            layout = l;
            weather = MapCatalog.Weather(defs, layout); // every map has its own weather; it is not picked
            SaveChoices();
            if (skirmish == null || skirmish.panel == null) return;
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
        }

        public void PickLogo(string id) { bannerLogo = Banners.Logo(id); SaveChoices(); RefreshFlags(); }

        public void PickDifficulty(Difficulty d) { difficulty = d; SaveChoices(); RefreshFlags(); }

        void RollSeed()
        {
            seed = RandomSeed();
            ShowSeed();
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
            var saved = MapPicture.Saved(l);
            if (saved != null) return saved;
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
            var frame = MenuUi.Box("fe-map-big sk-map__frame", mapInfo, "map-preview");
            frame.pickingMode = PickingMode.Ignore;
            var pic = MenuUi.Box("fe-map-big__pic", frame);
            pic.pickingMode = PickingMode.Ignore;
            MapPicture.Show(pic, layout, seed);
            var words = MenuUi.Box("sk-map__words", mapInfo);
            MenuUi.Text(FrontendText.Title(layout, text), "fe-map-title", words, "map-title");
            MenuUi.Text(fe.Map(layout, text).description, "sk-map__line", words, "map-line");
            var tags = text.Map(layout).special;
            if (tags != null) foreach (var t in tags) MenuUi.Text(t, "sk-map__tag", words);
            // The map's own weather: what it is and what it does (owner, 23 Dec: it comes with the map).
            var w = WeatherOf(weather);
            var row = MenuUi.Box("sk-weather", words, "weather-row");
            row.Add(new WeatherGlyph(w));
            MenuUi.Text(w != null ? w.name : "Clear skies", "sk-weather__name", row, "weather-name");
            if (w != null) MenuUi.Text("Now and then " + w.says + ".", "fe-body", words, "weather-line");
        }

        // ---------------- The flag ----------------

        void RefreshFlags()
        {
            if (logoBox == null) return;
            nav.Keep();
            logoBox.Clear();
            foreach (var id in Banners.Logos) logoBox.Add(LogoCard(id));

            rivalBox.Clear();
            BannerBlock(rivalBox, RivalLogo, RivalBanner, "rival", "A new rival each time.");

            diffBox.Clear();
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
            {
                var pick = d;
                var line = fe.Difficulty(d);
                var b = FrontendUi.Card("difficulty-" + d.ToString().ToLowerInvariant(), "fe-rival sk-level", () => PickDifficulty(pick));
                b.EnableInClassList("fe-rival--on", d == difficulty);
                MenuUi.Text(line.name, "fe-rival__name", b);
                MenuUi.Text(line.line, "sk-ticket__line", b);
                diffBox.Add(b);
            }
            FrontendArt.Skin(diffBox);
            FrontendArt.Skin(moreBox);
        }

        // An outfit's flag: its logo, its name and a line, here and in a LAN lobby.
        static void BannerBlock(VisualElement box, string logo, string name, string id, string line)
        {
            var top = MenuUi.Box("sk-deed__top", box);
            var emblem = new FactionEmblem(logo);
            emblem.AddToClassList("sk-deed__emblem");
            top.Add(emblem);
            var who = MenuUi.Box("sk-deed__who", top);
            MenuUi.Text(name, "sk-deed__name", who, id + "-name");
            MenuUi.Text(line, "fe-body", who, id + "-line");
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

        /// <summary>Whether the next match is played in the fog of war.</summary>
        public bool FogOfWarPick { get { return fogOfWar; } }

        public void PickFogOfWar(bool on) { fogOfWar = on; SaveChoices(); RefreshFog(); }

        // Fog of war: the enemy shows only in sight of one's own side. The picture only, so it holds on every map.
        void RefreshFog()
        {
            if (fogBox == null) return;
            nav.Keep();
            fogBox.Clear();
            MenuUi.Text("Fog of war", "fe-key-label", fogBox);
            var yes = FrontendUi.Button("fog-on", "On", () => PickFogOfWar(true), false, "fe-seg fe-seg--small");
            yes.EnableInClassList("fe-seg--on", fogOfWar);
            fogBox.Add(MenuTip.On(yes, "Fog of war", FogLine));
            var no = FrontendUi.Button("fog-off", "Off", () => PickFogOfWar(false), false, "fe-seg fe-seg--small");
            no.EnableInClassList("fe-seg--on", !fogOfWar);
            fogBox.Add(MenuTip.On(no, "Fog of war", FogLine));
        }

        const string FogLine = "You see enemies only near your own people.";

        public void PickRace(string id) { if (RaceOf(id) == null) return; playerRace = id; peopleClicked = true; SaveChoices(); RefreshRaces(); RefreshStyles(); }

        public void PickRivalRace(string id) { rivalRace = RaceOf(id) != null ? id : ""; SaveChoices(); RefreshRaces(); }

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
                    raceBox.Add(RacePoster(race));
                    rivalRaceBox.Add(PeopleChip("rival-race-" + race.id, race, race.id == rivalRace, () => PickRivalRace(race.id)));
                }
            FrontendArt.Skin(raceBox);
        }

        // A people to pick, small: a face and the name.
        static VisualElement PeopleChip(string name, RaceDef race, bool on, Action pick)
        {
            var chip = FrontendUi.Card(name, "fe-rival", pick);
            chip.EnableInClassList("fe-rival--on", on);
            chip.Add(PeoplePortraits.Face(race.id));
            MenuUi.Text(race.name, "fe-rival__name", chip);
            return chip;
        }

        // A people's card: a plate with one of their heroes and their name, one sentence, and whom they suit.
        VisualElement RacePoster(RaceDef race)
        {
            var card = FrontendUi.Card("race-" + race.id, "fe-race sk-people", () => PickRace(race.id));
            card.EnableInClassList("sk-people--on", race.id == playerRace);
            card.Add(PeoplePortraits.Plate(race.id, race.name));
            var people = fe.People(race.id);
            MenuUi.Text(people.line, "sk-people__line", card);
            MenuUi.Text(people.kind, "sk-people__kind", card);
            return card;
        }

        // Under the cards, once a people is clicked: what is special about them, and the three styles, told and not picked.
        void RefreshStyles()
        {
            if (styleBox == null) return; // a LAN lobby joined from the title
            styleBox.Clear();
            if (!peopleClicked) { MenuUi.Text("Click a people to read more about them.", "fe-body", styleBox); return; }
            var never = BuildBoard.Never(defs, playerRace).ConvertAll(id => StreamKinds.BuildingName(defs, id));
            MenuUi.Text(fe.People(playerRace).plays + (never.Count > 0 ? " Cannot build: " + string.Join(", ", never) + "." : ""), "sk-styles__rule", styleBox, "race-rule");
            MenuUi.Text("Later in the match you choose one of these", "fe-key-label", styleBox);
            var row = MenuUi.Box("sk-styles__row", styleBox);
            foreach (var b in BuildBoard.Rules(defs).builds)
            {
                if (!BuildBoard.IsOf(defs, b, playerRace)) continue;
                var style = MenuUi.Box("sk-style", row, "race-build-" + b.id);
                style.pickingMode = PickingMode.Ignore;
                MenuUi.Text(b.name, "sk-style__name", style);
                MenuUi.Text(b.text.Split('.')[0] + ".", "sk-people__line", style);
            }
        }

        /// <summary>Ride out: starts the match on the picked map and seed, the map's own weather, after the loading screen.</summary>
        public void StartMatch()
        {
            ShowSeed();
            var setup = new SkirmishSetup
            {
                Layout = layout, Seed = seed, PlayerBanner = BannerName, PlayerLogo = bannerLogo, RivalBanner = RivalBanner, RivalLogo = RivalLogo,
                Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", Weather = weather ?? "", FogOfWar = fogOfWar,
            };
            SaveChoices();
            Leave(() => MatchLaunch.StartSkirmish(setup), LoadingScreen.ForMatch(this, layout, seed, setup, null));
        }

        internal string ObjectiveOf(MapLayout l) { return fe.Map(l, text).objective; }

        internal string TitleOf(MapLayout l) { return FrontendText.Title(l, text); }

        internal GameDefs Defs { get { return defs; } }
    }
}
