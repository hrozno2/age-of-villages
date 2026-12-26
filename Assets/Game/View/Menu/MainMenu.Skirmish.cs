using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The skirmish setup, one step on screen at a time: the ground (a ticket per map beside the picked map and
    // its own weather), then the faction (a card per race and faction), the rival's and how hard it plays. A strip under the heading keeps the picks so far in sight; the foot has the one button that
    // moves on, and with the ground the seed. Owner: the weather is the map's, no posse pick (23 Dec); no flag of one's own, the faction is the flag (26 Dec).
    public sealed partial class MainMenu
    {
        MapLayout layout = MapLayout.Badlands;
        int seed;
        TextField seedField;
        Difficulty difficulty = Difficulty.Regular;

        readonly Dictionary<MapLayout, Texture2D> previews = new Dictionary<MapLayout, Texture2D>();
        VisualElement skirmish, seedBox, mapInfo, diffBox, colMap, colRace, raceBox, factionBox, rivalRaceBox, rivalFactionBox, stepStrip, weatherBox, fogBox, summaryBox;
        bool fogOfWar = true;
        Label raceLine, sumMap, sumWeather, sumPeople, sumRival;
        MapDef factsMap; MapLayout factsLayout; int factsSeed = -1;
        Button nextButton, prevButton;
        string playerRace = "human", rivalRace = "", weather = "";
        string playerFaction = "", rivalFaction = ""; // faction ids; the rival's empty for any

        /// <summary>The setup's step: 0 the ground (map), 1 both sides' people and faction, and the difficulty.</summary>
        public int Step { get; private set; }
        public string PlayerRace { get { return playerRace; } }
        public string RivalRace { get { return rivalRace; } }
        public string PlayerFaction { get { return playerFaction; } }
        public string RivalFaction { get { return rivalFaction; } }
        /// <summary>The map's own weather id; empty for clear skies.</summary>
        public string Weather { get { return weather; } }
        static readonly string[] StepNames = { "Map", "Faction" };
        IVisualElementScheduledItem pendingRefresh;

        /// <summary>The map and seed picked (for tests).</summary>
        public MapLayout Layout { get { return layout; } }
        public int Seed { get { return seed; } }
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
            difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(SkirmishSetup.DifficultyKey, (int)Difficulty.Regular), 0, 2);
            weather = MapCatalog.Weather(defs, layout);
            fogOfWar = PlayerPrefs.GetInt(SkirmishSetup.FogOfWarKey, 1) != 0;
            playerRace = RaceOf(PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human")) != null ? PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human") : "human";
            rivalRace = RaceOf(PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "human")) != null ? PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "human") : "";
            playerFaction = PlayerPrefs.GetString(SkirmishSetup.FactionKey, "");
            rivalFaction = PlayerPrefs.GetString(SkirmishSetup.RivalKey, "");
            FitFactions();
        }

        WeatherDef WeatherOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null) return null;
            foreach (var w in WeatherSystem.List(defs, AgeOfVillages.Sim.Stream.Id)) if (w != null && w.id == id && w.onTicks > 0) return w;
            return null;
        }

        RaceDef RaceOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null || defs.races == null || defs.races.races == null) return null;
            foreach (var r in defs.races.races) if (r != null && r.id == id) return r;
            return null;
        }

        void SaveChoices()
        {
            PlayerPrefs.SetInt(SkirmishSetup.DifficultyKey, (int)difficulty);
            PlayerPrefs.SetString(SkirmishSetup.RaceKey, playerRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalRaceKey, rivalRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.FactionKey, playerFaction ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalKey, rivalFaction ?? "");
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
            Front(colMap);
            nav.Reset("map-" + layout);
        }

        /// <summary>The skirmish screen on its last step, the people (Esc goes back to the ground).</summary>
        public void ShowPeople()
        {
            ShowSeed();
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Team;
            if (!built) BuildSkirmish();
            Step = 1;
            Front(colRace);
            nav.Reset("faction-" + playerFaction);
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

        void Front(VisualElement col)
        {
            // One step on screen at a time: the ground, then the people.
            Show(colMap, Step == 0); Show(seedBox, Step == 0); Show(colRace, Step == 1);
            if (nextButton != null) nextButton.text = Step == 1 ? "Ride out" : "Next";
            if (prevButton != null) prevButton.text = Step == 0 ? "Back" : "Back a step";
            if (stepStrip != null)
                for (int i = 0; i < stepStrip.childCount; i++)
                {
                    stepStrip[i].EnableInClassList("fe-step--on", i == Step);
                    stepStrip[i].EnableInClassList("fe-step--done", i < Step);
                }
            // The strip's cells light for the step they belong to: ground and weather, then the two sides.
            if (summaryBox != null)
                for (int i = 0; i < summaryBox.childCount; i++)
                    summaryBox[i].EnableInClassList("sk-sum--on", (i <= 1 ? 0 : 1) == Step);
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

            // The picks so far, in sight on every step.
            summaryBox = MenuUi.Box("sk-summary", card, "skirmish-summary");
            summaryBox.pickingMode = PickingMode.Ignore;
            sumMap = SummaryCell("Map", "summary-map");
            sumWeather = SummaryCell("Weather", "summary-weather");
            sumPeople = SummaryCell("Faction", "summary-people");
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
            fogBox = MenuUi.Box("fe-weather sk-weather sk-rules", detail, "rules-row");

            // Step 2, the faction: the people in a row, that people's three factions large, and the rival's the same way, small.
            colRace = MenuUi.Box("sk-step sk-step--race", body);
            raceBox = MenuUi.Box("fe-rivals sk-rivals", colRace, "race-grid");
            raceLine = MenuUi.Text("", "sk-people__line sk-raceline", colRace, "race-mechanic");
            factionBox = MenuUi.Box("sk-posters", colRace, "faction-grid");
            var rivalPeople = MenuUi.Box("sk-rivalpeople", colRace);
            MenuUi.Text("The rival", "fe-key-label", rivalPeople);
            rivalRaceBox = MenuUi.Box("fe-rivals sk-rivals", rivalPeople, "rival-race-row");
            rivalFactionBox = MenuUi.Box("fe-rivals sk-rivals sk-rivals--under", rivalPeople, "rival-faction-row");

            var level = MenuUi.Box("sk-level", rivalPeople);
            MenuUi.Text("Difficulty", "fe-key-label", level);
            diffBox = MenuUi.Box("fe-difficulty", level, "difficulty-row");

            var foot = MenuUi.Box("fe-foot", card);
            seedBox = MenuUi.Box("fe-foot__seed", foot);
            MenuUi.Text("Seed", "fe-key-label fe-foot__key", seedBox);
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
            MenuUi.Box("menu-grow", foot).pickingMode = PickingMode.Ignore;
            foot.Add(MenuTip.On(FrontendUi.Button("lan-host", "Host on LAN", HostLan, false, "fe-lanhost"), "Host on LAN", "Opens this match to up to three others on your network. They join from the title screen."));
            nextButton = FrontendUi.Button("team-continue", "Next", NextStep, true, "fe-start");
            foot.Add(nextButton);

            RefreshRaces();
            RefreshWeather();
            RefreshFog();
            RefreshMap();
            RefreshLevel();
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
        const string Experimental = "Still being tested";
        // A map on the offered list (defs.json maps.offered) is one of the finished ones: no such mark.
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
                var t = new TipText(FrontendText.Title(l, text), fe.Map(l, text).description + (!Offered(l) ? "\n\n" + Experimental + ": playable, but not finished or balanced yet." : ""));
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
            RefreshMap();
        }

        public void PickDifficulty(Difficulty d) { difficulty = d; SaveChoices(); RefreshLevel(); }

        void RollSeed()
        {
            seed = RandomSeed();
            if (seedField != null) seedField.SetValueWithoutNotify(seed.ToString());
            var die = center.Q("map-random");
            var icon = die != null ? die.Q<DieIcon>() : null;
            if (icon != null) icon.Roll(seed);
            SeedChanged();
        }

        // A new seed redraws the previews, a moment after the last keystroke.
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

        // ---------------- How hard the rival plays ----------------

        void RefreshLevel()
        {
            if (diffBox == null) return;
            nav.Keep();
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
            FrontendArt.Skin(diffBox);
            UpdateSummary();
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
            if (w != null) MenuTip.On(head, () => new TipText(w.name, char.ToUpperInvariant(w.says[0]) + w.says.Substring(1) + ".").Fact(WeatherWhen(w)));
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

        /// <summary>Whether the next match is played in the fog of war.</summary>
        public bool FogOfWarPick { get { return fogOfWar; } }

        public void PickFogOfWar(bool on) { fogOfWar = on; SaveChoices(); RefreshFog(); }

        // Fog of war: the enemy shows only in sight of one's own side. The picture only, so it holds on every map.
        void RefreshFog()
        {
            if (fogBox == null) return;
            nav.Keep();
            fogBox.Clear();
            var head = MenuUi.Box("sk-weather__head", fogBox, "fog-row");
            MenuUi.Text("Fog of war", "fe-key-label", head);
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var yes = FrontendUi.Button("fog-on", "On", () => PickFogOfWar(true), false, "fe-seg fe-seg--small");
            yes.EnableInClassList("fe-seg--on", fogOfWar);
            row.Add(yes);
            var no = FrontendUi.Button("fog-off", "Off", () => PickFogOfWar(false), false, "fe-seg fe-seg--small");
            no.EnableInClassList("fe-seg--on", !fogOfWar);
            row.Add(no);
        }

        public void PickRace(string id) { if (RaceOf(id) == null) return; playerRace = id; FitFactions(); SaveChoices(); RefreshRaces(); }

        public void PickRivalRace(string id) { rivalRace = RaceOf(id) != null ? id : ""; FitFactions(); SaveChoices(); RefreshRaces(); }

        public void PickFaction(string id) { playerFaction = id; FitFactions(); SaveChoices(); RefreshRaces(); }

        /// <summary>The rival's faction; empty for any of its people's three.</summary>
        public void PickRivalFaction(string id) { rivalFaction = id; FitFactions(); SaveChoices(); RefreshRaces(); }

        // A faction always belongs to the people picked: another people brings its own.
        void FitFactions()
        {
            if (defs == null) return;
            playerFaction = FactionCards.FindOrFirst(defs, playerRace, playerFaction).id;
            var rival = rivalRace == "" ? null : FactionCards.Find(defs, rivalRace, rivalFaction);
            rivalFaction = rival != null ? rival.id : "";
        }

        /// <summary>A faction's name by its id; "" for none.</summary>
        internal string FactionName(string id) { int i = defs == null ? -1 : BuildBoard.OfFaction(defs, id); return i < 0 ? "" : BuildBoard.Rules(defs).builds[i].faction; }

        void RefreshRaces()
        {
            if (raceBox == null) return;
            nav.Keep();
            raceBox.Clear();
            rivalRaceBox.Clear();
            var any = FrontendUi.Card("rival-race-any", "fe-rival", () => PickRivalRace(""));
            any.EnableInClassList("fe-rival--on", rivalRace == "");
            MenuUi.Text("Any", "fe-rival__name", any);
            rivalRaceBox.Add(any);
            if (defs != null && defs.races != null && defs.races.races != null)
                foreach (var r in defs.races.races)
                {
                    var race = r;
                    raceBox.Add(PeopleChip("race-" + race.id, race, race.id == playerRace, () => PickRace(race.id)));
                    rivalRaceBox.Add(PeopleChip("rival-race-" + race.id, race, race.id == rivalRace, () => PickRivalRace(race.id)));
                }
            factionBox.Clear();
            rivalFactionBox.Clear();
            Show(rivalFactionBox, rivalRace != "");
            if (defs != null)
            {
                var mechanic = SetupFacts.Mechanics(playerRace);
                raceLine.text = RaceOf(playerRace).name + (playerRace != "human" ? " (" + Experimental.ToLowerInvariant() + ")" : "") + ": " + (mechanic.Count > 0 ? mechanic[0].text : fe.Plays(playerRace)) + " " + fe.Story(playerRace);
                foreach (var b in FactionCards.Of(defs, playerRace)) factionBox.Add(FactionCards.Card("faction-" + b.id, defs, b, b.id == playerFaction, () => PickFaction(b.id)));
                var anyFaction = FrontendUi.Card("rival-faction-any", "fe-rival", () => PickRivalFaction(""));
                anyFaction.EnableInClassList("fe-rival--on", rivalFaction == "");
                MenuUi.Text("Any of the three", "fe-rival__name", anyFaction);
                rivalFactionBox.Add(anyFaction);
                if (rivalRace != "") foreach (var b in FactionCards.Of(defs, rivalRace)) rivalFactionBox.Add(FactionCards.Chip("rival-faction-" + b.id, b, b.id == rivalFaction, () => PickRivalFaction(b.id)));
            }
            FrontendArt.Skin(colRace);
            UpdateSummary();
        }

        // A people to pick, small: a face and the name.
        internal static VisualElement PeopleChip(string name, RaceDef race, bool on, Action pick)
        {
            var chip = FrontendUi.Card(name, "fe-rival", pick);
            chip.EnableInClassList("fe-rival--on", on);
            chip.Add(PeoplePortraits.Face(race.id));
            MenuUi.Text(race.name, "fe-rival__name", chip);
            return MenuTip.On(chip, race.name, race.blurb);
        }

        void UpdateSummary()
        {
            if (sumMap == null) return;
            var pr = RaceOf(playerRace);
            var rr = RaceOf(rivalRace);
            var w = WeatherOf(weather);
            sumMap.text = FrontendText.Title(layout, text);
            sumWeather.text = w != null ? w.name : "Clear";
            sumPeople.text = FactionName(playerFaction) + ", " + (pr != null ? pr.name : "Humans");
            sumRival.text = (rivalFaction != "" ? FactionName(rivalFaction) : rr != null ? rr.name : "Anyone") + ", " + fe.Difficulty(difficulty).name;
        }

        /// <summary>Ride out: starts the match on the picked map and seed, the map's own weather, after the loading screen.</summary>
        public void StartMatch()
        {
            ShowSeed();
            var setup = new SkirmishSetup
            {
                Layout = layout, Seed = seed,
                Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", PlayerFaction = playerFaction, RivalFaction = rivalFaction, Weather = weather ?? "", FogOfWar = fogOfWar,
            };
            SaveChoices();
            Leave(() => MatchLaunch.StartSkirmish(setup), LoadingScreen.ForMatch(this, layout, seed, setup, null));
        }

        internal string ObjectiveOf(MapLayout l) { return fe.Map(l, text).objective; }

        internal string TitleOf(MapLayout l) { return FrontendText.Title(l, text); }
    }
}
