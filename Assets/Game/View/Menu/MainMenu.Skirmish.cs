using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The skirmish setup, one step on screen at a time: the ground (a ticket per map beside the picked map's poster and
    // its weather), the people (a poster per race), the flags (the faction's deed, the rival, the posse). A strip under
    // the heading keeps the picks so far in sight; the foot has the seed and the one button that moves on.
    public sealed partial class MainMenu
    {
        MapLayout layout = MapLayout.Badlands;
        int seed;
        TextField seedField;
        string playerFaction = FactionArt.Compact, rivalFaction = "";
        string comp; // null: drawn from the seed
        Difficulty difficulty = Difficulty.Regular;

        readonly Dictionary<MapLayout, Texture2D> previews = new Dictionary<MapLayout, Texture2D>();
        Texture2D bigPreview;
        VisualElement skirmish, mapInfo, factionBox, factionDetail, rivalBox, diffBox, compBox, posseBox, colMap, colPosse, colRace, colFlags, raceBox, rivalRaceBox, stepStrip, weatherBox, rulesBox, summaryBox;
        bool bigFights = true;
        Label sumMap, sumWeather, sumRules, sumPeople, sumFlag, sumRival;
        MapDef factsMap; MapLayout factsLayout; int factsSeed = -1;
        Button nextButton, prevButton;
        string playerRace = "human", rivalRace = "", weather = "";
        // Weather mechanics round: the player's own weather pick and the map it was made for; any other map starts on its own weather.
        string pickedWeather = "", pickedWeatherFor = "";
        string houseRules = ""; // house rules: ids joined by "+", empty for none
        string toldRule = ""; // the rule switched on last: the line under the switches tells what it does

        /// <summary>The setup's step: 0 the ground (map), 1 the people (race), 2 the flags (faction, rival, posse).</summary>
        public int Step { get; private set; }
        public string PlayerRace { get { return playerRace; } }
        public string RivalRace { get { return rivalRace; } }
        /// <summary>The picked weather id; empty for clear skies.</summary>
        public string Weather { get { return weather; } }
        static readonly string[] StepNames = { "THE GROUND", "THE PEOPLE", "THE FLAGS" };
        IVisualElementScheduledItem pendingRefresh;

        /// <summary>The map and seed picked (for tests).</summary>
        public MapLayout Layout { get { return layout; } }
        public int Seed { get { return seed; } }
        public string PlayerFaction { get { return playerFaction; } }
        public string RivalFaction { get { return rivalFaction; } }
        public string Comp { get { return comp; } }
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
            string f = PlayerPrefs.GetString(SkirmishSetup.FactionKey, FactionArt.Compact);
            playerFaction = FactionCatalog.Find(f) != null ? f : FactionArt.Compact;
            string r = PlayerPrefs.GetString(SkirmishSetup.RivalKey, "");
            rivalFaction = FactionCatalog.Find(r) != null ? r : "";
            difficulty = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(SkirmishSetup.DifficultyKey, (int)Difficulty.Regular), 0, 2);
            string pr = PlayerPrefs.GetString(SkirmishSetup.RaceKey, "human");
            playerRace = RaceUnlocks.Playable(RaceOf(pr)) ? pr : "human";
            string rr = PlayerPrefs.GetString(SkirmishSetup.RivalRaceKey, "");
            rivalRace = RaceUnlocks.Playable(RaceOf(rr)) ? rr : "";
            pickedWeather = PlayerPrefs.GetString(SkirmishSetup.WeatherKey, "");
            pickedWeatherFor = PlayerPrefs.GetString(SkirmishSetup.WeatherForKey, "");
            weather = MapCatalog.StartWeather(defs, layout, pickedWeather, pickedWeatherFor);
            bigFights = ObjectiveChoice.Setting != ObjectiveChoice.Off;
            houseRules = HouseRules.Canonical(defs, PlayerPrefs.GetString(SkirmishSetup.HouseRulesKey, "")) ?? "";
        }

        WeatherDef WeatherOf(string id)
        {
            if (string.IsNullOrEmpty(id) || defs == null || defs.weather == null || defs.weather.weather == null) return null;
            foreach (var w in defs.weather.weather) if (w != null && w.id == id && w.onTicks > 0) return w;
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
            PlayerPrefs.SetString(SkirmishSetup.FactionKey, playerFaction ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalKey, rivalFaction ?? "");
            PlayerPrefs.SetInt(SkirmishSetup.DifficultyKey, (int)difficulty);
            PlayerPrefs.SetString(SkirmishSetup.RaceKey, playerRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.RivalRaceKey, rivalRace ?? "");
            PlayerPrefs.SetString(SkirmishSetup.WeatherKey, pickedWeather ?? "");
            PlayerPrefs.SetString(SkirmishSetup.WeatherForKey, pickedWeatherFor ?? "");
            PlayerPrefs.SetString(SkirmishSetup.HouseRulesKey, houseRules ?? "");
            ObjectiveChoice.Setting = bigFights ? ObjectiveSystem.Fights : ObjectiveChoice.Off;
        }

        /// <summary>Every map layout the game has, Badlands first (layouts added later show up on their own).</summary>
        public static List<MapLayout> Layouts()
        {
            // The maps lane's menu order: Badlands, its family, then the two old maps.
            var list = new List<MapLayout>(MapCatalog.Menu);
            return list;
        }

        bool CompsApply { get { return MatchSession.DefaultTeamSize(layout) == 5 && defs != null && defs.comps != null && defs.comps.comps != null && defs.comps.comps.Count > 0; } }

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

        /// <summary>The skirmish screen with the posse in front (Esc goes back to the ground).</summary>
        public void ShowTeam()
        {
            ShowSeed();
            bool built = skirmish != null && skirmish.panel != null && (Showing == Screen.Maps || Showing == Screen.Team);
            Showing = Screen.Team;
            if (!built) BuildSkirmish(); else RefreshPosse();
            Step = 2;
            Front(colPosse);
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
            // One step on screen at a time: the ground, then the people, then the flags with the posse beside them.
            Show(colMap, Step == 0); Show(colRace, Step == 1); Show(colFlags, Step == 2); Show(colPosse, Step == 2);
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
            var card = OpenCenter("fe-sheet fe-leather fe-skirmish menu-maps", "menu-maps");
            skirmish = card;
            FrontendArt.Trim(card);
            var head = Head(card, "SKIRMISH", "One battle on Kade, the New World of Vitroseau: choose the ground, your people and your flag.");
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
            sumMap = SummaryCell("GROUND", "summary-map");
            sumWeather = SummaryCell("WEATHER", "summary-weather");
            sumRules = SummaryCell("RULES", "summary-rules");
            sumPeople = SummaryCell("PEOPLE", "summary-people");
            sumFlag = SummaryCell("FLAG", "summary-flag");
            sumRival = SummaryCell("AGAINST", "summary-rival");

            var body = MenuUi.Box("fe-skirmish__body", card);

            // Step 1, the ground: a ticket per map on the left, the picked map's poster and its weather on the right.
            colMap = MenuUi.Box("sk-step sk-step--map", body);
            var list = Column(colMap, "THE GROUND", "sk-list");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "map-scroll" };
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.AddToClassList("sk-scroll");
            list.Add(scroll);
            var tabs = MenuUi.Box("sk-tickets", scroll, "map-row");
            foreach (var l in Layouts()) tabs.Add(MapTab(l));
            var detail = Column(colMap, "THE LIE OF THE LAND", "sk-detail");
            mapInfo = MenuUi.Box("fe-map-info sk-map", detail, "map-info");
            weatherBox = MenuUi.Box("fe-weather sk-weather", detail, "weather-row");
            rulesBox = MenuUi.Box("fe-weather sk-weather sk-rules", detail, "rules-row");

            // Step 2, the people: a poster per race, and who the rival is.
            colRace = MenuUi.Box("sk-step sk-step--race", body);
            raceBox = MenuUi.Box("sk-posters", colRace, "race-grid");
            var rivalPeople = MenuUi.Box("sk-rivalpeople", colRace);
            MenuUi.Text("THE RIVAL'S PEOPLE", "fe-key-label", rivalPeople);
            rivalRaceBox = MenuUi.Box("fe-rivals sk-rivals", rivalPeople, "rival-race-row");

            // Step 3, the flags: the factions, the picked one's deed, the rival and how hard it plays; the posse beside.
            colFlags = Column(body, "THE FLAGS", "fe-col--flags");
            factionBox = MenuUi.Box("sk-flags", colFlags, "faction-grid");
            factionDetail = MenuUi.Box("sk-deed", colFlags, "faction-detail");
            var versus = MenuUi.Box("sk-versus", colFlags);
            var rivalCol = MenuUi.Box("sk-versus__col sk-versus__col--rival", versus);
            MenuUi.Text("THE RIVAL", "fe-key-label", rivalCol);
            rivalBox = MenuUi.Box("fe-rivals", rivalCol, "rival-row");
            var diffCol = MenuUi.Box("sk-versus__col", versus);
            MenuUi.Text("DIFFICULTY", "fe-key-label", diffCol);
            diffBox = MenuUi.Box("fe-difficulty", diffCol, "difficulty-row");

            colPosse = Column(body, "THE POSSE", "fe-col--posse");
            compBox = MenuUi.Box("fe-comps", colPosse, "comp-row");
            posseBox = MenuUi.Box("fe-posse", colPosse, "posse");

            var foot = MenuUi.Box("fe-foot", card);
            MenuUi.Text("SEED", "fe-key-label fe-foot__key", foot);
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
            var die = FrontendUi.Card("map-random", "menu-button fe-button fe-die", RollSeed);
            die.Add(new DieIcon());
            MenuUi.Text("Roll", "fe-die__text", die);
            foot.Add(die);
            foot.Add(AudiologStrip.Slot());
            foot.Add(FrontendUi.Button("lan-host", "Host on LAN", HostLan, false, "fe-lanhost"));
            nextButton = FrontendUi.Button("team-continue", "Next", NextStep, true, "fe-start");
            foot.Add(nextButton);

            RefreshRaces();
            RefreshWeather();
            RefreshRules();
            RefreshMap();
            RefreshFlags();
            RefreshPosse();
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
            var t = MenuUi.Box("fe-col__title", col);
            MenuUi.Text(title, "fe-col__name", t);
            var rule = MenuUi.Box("fe-col__rule", t);
            rule.pickingMode = PickingMode.Ignore;
            return col;
        }

        // A map's ticket: its picture, its name, and under it the lanes and the weather it starts on.
        VisualElement MapTab(MapLayout l)
        {
            var tab = FrontendUi.Card("map-" + l, "map-card fe-map-tab sk-ticket", () => PickMap(l));
            var pic = MenuUi.Box("fe-map-tab__pic sk-ticket__pic", tab, "map-preview-" + l);
            pic.pickingMode = PickingMode.Ignore;
            pic.style.backgroundImage = new StyleBackground(Preview(l));
            var words = MenuUi.Box("sk-ticket__words", tab);
            words.pickingMode = PickingMode.Ignore;
            MenuUi.Text(FrontendText.Title(l, text), "fe-map-tab__name", words);
            var blurb = text.Map(l);
            string first = blurb.special != null && blurb.special.Count > 0 ? blurb.special[0] : "";
            var usual = WeatherOf(MapCatalog.DefaultWeather(l));
            if (first.Length > 0) MenuUi.Text(first, "sk-ticket__line", words);
            var row = MenuUi.Box("sk-ticket__row", words);
            row.Add(new WeatherGlyph(usual));
            MenuUi.Text(usual != null ? usual.name : "Clear", "sk-ticket__line", row);
            return tab;
        }

        /// <summary>Picks a map (as clicking its tab does).</summary>
        public void PickMap(MapLayout l)
        {
            layout = l;
            weather = MapCatalog.StartWeather(defs, layout, pickedWeather, pickedWeatherFor); // the map's own weather, unless the player picked one for it
            if (skirmish == null || skirmish.panel == null) return;
            RefreshWeather();
            RefreshRules(); // whether the map can hold big fights
            RefreshMap();
            RefreshPosse();
        }

        public void PickFaction(string id) { playerFaction = id; SaveChoices(); RefreshFlags(); RefreshPosse(); }

        public void PickRival(string id) { rivalFaction = id ?? ""; SaveChoices(); RefreshFlags(); }

        public void PickDifficulty(Difficulty d) { difficulty = d; SaveChoices(); RefreshFlags(); }

        /// <summary>Pins the posse's comp (null: drawn from the seed).</summary>
        public void PickComp(string id) { comp = id; RefreshPosse(); }

        void RollSeed()
        {
            seed = RandomSeed();
            if (seedField != null) seedField.SetValueWithoutNotify(seed.ToString());
            var die = center.Q("map-random");
            var icon = die != null ? die.Q<DieIcon>() : null;
            if (icon != null) icon.Roll(seed);
            SeedChanged();
        }

        // A new seed redraws the previews and the posse, a moment after the last keystroke.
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
                RefreshPosse();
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
            MenuUi.Text(FrontendText.Title(layout, text).ToUpperInvariant(), "fe-map-title sk-stamp", words, "map-title");
            MenuUi.Text(brief.description, "fe-body", words, "map-description");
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
            var obj = MenuUi.Box("fe-objective", words);
            MenuUi.Text("OBJECTIVE", "fe-key-label", obj);
            MenuUi.Text(brief.objective, "fe-body fe-objective__line", obj, "map-objective");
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

        // ---------------- The flags ----------------

        void RefreshFlags()
        {
            nav.Keep();
            factionBox.Clear();
            foreach (var f in FactionCatalog.All) factionBox.Add(FactionCard(f));
            FactionDeed(FactionCatalog.Find(playerFaction));

            rivalBox.Clear();
            rivalBox.Add(RivalChip("", "Any"));
            foreach (var f in FactionCatalog.All) rivalBox.Add(RivalChip(f.id, ShortName(f.name)));

            diffBox.Clear();
            var row = MenuUi.Box("fe-segment", diffBox);
            foreach (Difficulty d in Enum.GetValues(typeof(Difficulty)))
            {
                var pick = d;
                var line = fe.Difficulty(d);
                var b = FrontendUi.Button("difficulty-" + d.ToString().ToLowerInvariant(), line.name, () => PickDifficulty(pick), false, "fe-seg");
                b.EnableInClassList("fe-seg--on", d == difficulty);
                row.Add(b);
            }
            MenuUi.Text(fe.Difficulty(difficulty).line, "fe-body fe-body--small", diffBox, "difficulty-line");
            FrontendArt.Skin(colFlags);
            UpdateSummary();
        }

        FactionDef RulesOf(string id)
        {
            var rules = defs != null ? defs.factions : null;
            int i = FactionDefs.Index(rules, id);
            return i >= 0 ? rules.factions[i] : null;
        }

        // The picked faction's deed: who they are, how they play and how hard that is, the numbers as chips, their
        // own building and passive, and the heroes they favour.
        void FactionDeed(FactionInfo f)
        {
            factionDetail.Clear();
            if (f == null) return;
            var rules = RulesOf(f.id);
            var top = MenuUi.Box("sk-deed__top", factionDetail);
            var emblem = new FactionEmblem(f.id);
            emblem.AddToClassList("sk-deed__emblem");
            top.Add(emblem);
            var who = MenuUi.Box("sk-deed__who", top);
            MenuUi.Text(f.name.ToUpperInvariant(), "sk-deed__name sk-stamp", who, "faction-name");
            MenuUi.Text(f.idea, "fe-body fe-body--small fe-faction-idea", who, "faction-idea");

            string style = !string.IsNullOrEmpty(f.style) ? f.style : f.bonus;
            if (!string.IsNullOrEmpty(style))
            {
                var play = MenuUi.Box("sk-deed__play", factionDetail);
                var head = MenuUi.Box("sk-deed__playhead", play);
                MenuUi.Text("PLAY STYLE", "fe-key-label", head);
                string level = fe.Level(f.level);
                if (level.Length > 0)
                {
                    var pips = MenuUi.Box("sk-pips", head, "faction-level");
                    for (int i = 1; i <= 3; i++) MenuUi.Box(i <= f.level ? "sk-pip sk-pip--on" : "sk-pip", pips);
                    MenuUi.Text(level, "sk-pips__text", pips);
                }
                MenuUi.Text(style, "fe-body sk-deed__style", play, "faction-style");
            }

            var chips = MenuUi.Box("fe-chips sk-deed__chips", factionDetail, "faction-chips");
            var list = SetupFacts.FactionChips(rules, defs);
            if (list.Count == 0 && !string.IsNullOrEmpty(f.bonus)) list.Add(new SetupChip(f.bonus, 0));
            foreach (var c in list) SetupFacts.Chip(c, chips);

            if (rules != null)
            {
                if (rules.unique != null && !string.IsNullOrEmpty(rules.uniqueText)) Ledger("ONLY THEIRS", rules.unique.name, rules.uniqueText, "faction-unique");
                if (!string.IsNullOrEmpty(rules.passiveName)) Ledger("ALWAYS ON", rules.passiveName, rules.passiveText, "faction-passive");
            }

            var favoured = rules != null && rules.favoured != null && rules.favoured.Count > 0 ? rules.favoured : f.favoured;
            if (favoured != null && favoured.Count > 0)
            {
                var names = new List<string>();
                foreach (var id in favoured) names.Add(HudArt.ShortName(HeroName(id)));
                var perks = new List<string>();
                if (rules != null && rules.favouredXpPercent != 0) perks.Add((rules.favouredXpPercent > 0 ? "+" : "") + rules.favouredXpPercent + "% experience");
                if (rules != null && rules.favouredPurse != 0) perks.Add(rules.favouredPurse + " gold in the purse at the start");
                Ledger("FAVOURED HEROES", string.Join(" and ", names), perks.Count > 0 ? string.Join(", ", perks) + "." : "", "faction-favoured");
            }
        }

        // One line of the deed: a brass key, the thing's name, and what it does.
        void Ledger(string key, string name, string what, string id)
        {
            var row = MenuUi.Box("sk-ledger", factionDetail, id);
            MenuUi.Text(key, "sk-ledger__key", row);
            MenuUi.Text(name + (string.IsNullOrEmpty(what) ? "" : ":  " + what), "sk-ledger__line", row);
        }

        public void PickWeather(string id)
        {
            weather = pickedWeather = WeatherOf(id) != null ? id : "";
            pickedWeatherFor = layout.ToString();
            SaveChoices();
            RefreshWeather();
        }

        void RefreshWeather()
        {
            if (weatherBox == null) return;
            nav.Keep();
            weatherBox.Clear();
            var picked = WeatherOf(weather);
            string usual = MapCatalog.StartWeather(defs, layout, "", "");
            var usualDef = WeatherOf(usual);

            var head = MenuUi.Box("sk-weather__head", weatherBox);
            MenuUi.Text("THE WEATHER", "fe-key-label", head);
            head.Add(new WeatherGlyph(picked));
            MenuUi.Text(picked != null ? picked.name : "Clear skies", "sk-weather__name", head, "weather-name");
            MenuUi.Text(weather == usual ? "this map's own" : "your pick", "sk-weather__tag", head, "weather-tag");

            var row = MenuUi.Box("fe-segment fe-segment--wrap", weatherBox);
            var clear = FrontendUi.Button("weather-clear", "Clear", () => PickWeather(""), false, "fe-seg fe-seg--small");
            clear.EnableInClassList("fe-seg--on", weather == "");
            clear.EnableInClassList("sk-seg--usual", usual == "");
            row.Add(clear);
            if (defs != null && defs.weather != null && defs.weather.weather != null)
                foreach (var w in defs.weather.weather)
                {
                    if (w == null || w.onTicks <= 0) continue;
                    string id = w.id;
                    var b = FrontendUi.Button("weather-" + id, w.name, () => PickWeather(id), false, "fe-seg fe-seg--small");
                    b.EnableInClassList("fe-seg--on", id == weather);
                    b.EnableInClassList("sk-seg--usual", id == usual);
                    row.Add(b);
                }

            string note = weather == usual && usual != "" ? "This map's own weather. " : "";
            string other = weather != usual ? "  This map's own weather is " + (usualDef != null ? usualDef.name : "clear skies") + "." : "";
            MenuUi.Text(picked == null ? "Fine weather all match." + other : note + picked.blurb + other, "fe-body fe-body--small", weatherBox, "weather-line");

            // What it does while it is on, in the rules' own words and numbers, a chip a change; then when it comes.
            var chips = MenuUi.Box("fe-chips sk-weather__chips", weatherBox, "weather-effects");
            if (picked != null)
            {
                foreach (var part in WeatherHud.Effects(picked, defs).Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                    SetupFacts.Chip(new SetupChip(part, 0), chips).AddToClassList("sk-chip--effect");
                string when = "Comes at " + SetupFacts.Clock(picked.startTick) + " for " + SetupFacts.Clock(picked.onTicks)
                    + (picked.offTicks > 0 ? ", then every " + SetupFacts.Clock(picked.offTicks) : "") + ", on both towns";
                SetupFacts.Chip(new SetupChip(when, 0), chips).AddToClassList("sk-chip--when");
            }
            UpdateSummary();
        }

        /// <summary>The picked house rules' ids joined by "+"; empty for none.</summary>
        public string HouseRulePick { get { return houseRules; } }

        /// <summary>House rules: puts a rule on or takes it off; an empty id takes them all off.</summary>
        public void ToggleHouseRule(string id)
        {
            var on = string.IsNullOrEmpty(id) ? HouseRule.None : HouseRules.Read(defs, houseRules) ^ HouseRules.Parse(id);
            houseRules = HouseRules.Canonical(defs, HouseRules.Write(on)) ?? "";
            toldRule = id ?? "";
            SaveChoices();
            RefreshRules();
        }

        // House rules: a switch per rule, any mix of them, none to start with; under them what one of those that are on does.
        void RefreshRules()
        {
            if (rulesBox == null) return;
            nav.Keep();
            rulesBox.Clear();
            bool any = defs != null && defs.houseRules != null && defs.houseRules.rules != null && defs.houseRules.rules.Count > 0;
            rulesBox.style.display = DisplayStyle.Flex;
            FightsSwitch();
            if (!any) return;
            var head = MenuUi.Box("sk-weather__head", rulesBox);
            MenuUi.Text("HOUSE RULES", "fe-key-label", head);
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var none = FrontendUi.Button("rule-none", "None", () => ToggleHouseRule(""), false, "fe-seg fe-seg--small");
            none.EnableInClassList("fe-seg--on", houseRules == "");
            row.Add(none);
            var on = HouseRules.Read(defs, houseRules);
            foreach (var r in defs.houseRules.rules)
            {
                string id = r.id;
                var b = FrontendUi.Button("rule-" + id, r.name, () => ToggleHouseRule(id), false, "fe-seg fe-seg--small");
                b.EnableInClassList("fe-seg--on", (on & HouseRules.Parse(id)) != 0);
                row.Add(b);
            }
            // One line, so the column holds at any window: the rule switched on last, or the first that is on.
            var told = (on & HouseRules.Parse(toldRule)) != 0 ? HouseRules.Parse(toldRule) : HouseRule.None;
            foreach (var r in defs.houseRules.rules) if (told == HouseRule.None) told = on & HouseRules.Parse(r.id);
            MenuUi.Text(told == HouseRule.None ? "The plain game. Switch on any mix; they hold for both towns."
                : HouseRules.Def(defs, told).shortName + ": " + HouseRules.Effects(defs, told) + ".", "fe-body fe-body--small", rulesBox, "rules-line");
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
            MenuUi.Text("BIG FIGHTS", "fe-key-label", head);
            if (!can) { MenuUi.Text("None on this map", "fe-body fe-body--small", head, "fights-none"); return; }
            var row = MenuUi.Box("fe-segment fe-segment--wrap sk-rules__row", head);
            var yes = FrontendUi.Button("fights-on", "Every 3 minutes", () => PickBigFights(true), false, "fe-seg fe-seg--small");
            yes.EnableInClassList("fe-seg--on", bigFights);
            row.Add(yes);
            var no = FrontendUi.Button("fights-off", "Off", () => PickBigFights(false), false, "fe-seg fe-seg--small");
            no.EnableInClassList("fe-seg--on", !bigFights);
            row.Add(no);
        }

        public void PickRace(string id) { if (!RaceUnlocks.Playable(RaceOf(id))) return; playerRace = id; SaveChoices(); RefreshRaces(); }

        public void PickRivalRace(string id) { rivalRace = RaceUnlocks.Playable(RaceOf(id)) ? id : ""; SaveChoices(); RefreshRaces(); }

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
                    bool playable = RaceUnlocks.Playable(race);
                    raceBox.Add(RacePoster(race, playable));
                    if (!playable) continue; // a people still asleep cannot be the rival either
                    var chip = FrontendUi.Card("rival-race-" + race.id, "fe-rival", () => PickRivalRace(race.id));
                    chip.EnableInClassList("fe-rival--on", race.id == rivalRace);
                    MenuUi.Text(race.name, "fe-rival__name", chip);
                    rivalRaceBox.Add(chip);
                }
            FrontendArt.Skin(raceBox);
            UpdateSummary();
        }

        // A people's poster: the bust and the name, who they are, the trait and any mechanic the data gives them, how
        // they play, and the numbers as chips. A locked people is stamped and says how to wake it.
        VisualElement RacePoster(RaceDef race, bool playable)
        {
            bool on = race.id == playerRace;
            var card = FrontendUi.Card("race-" + race.id, "fe-race sk-poster fe-paper", () => PickRace(race.id));
            card.EnableInClassList("sk-poster--on", on);
            card.EnableInClassList("fe-race--locked", !playable);
            var nail = MenuUi.Box("sk-nail", card);
            nail.pickingMode = PickingMode.Ignore;
            var top = MenuUi.Box("sk-poster__top", card);
            top.pickingMode = PickingMode.Ignore;
            top.Add(new RaceBust(race.id));
            var names = MenuUi.Box("sk-poster__names", top);
            MenuUi.Text(race.name.ToUpperInvariant(), "sk-poster__name", names);
            MenuUi.Text(playable ? (on ? "YOUR PEOPLE" : "RIDE WITH THEM") : "LOCKED", "sk-poster__state" + (on ? " sk-poster__state--on" : ""), names);
            MenuUi.Text(race.blurb, "sk-poster__blurb", card);

            if (!playable) MenuUi.Text(string.IsNullOrEmpty(race.lockedText) ? "Locked." : race.lockedText, "sk-poster__locked", card, "race-locked-" + race.id);
            if (!string.IsNullOrEmpty(race.traitName)) PosterLine(card, "TRAIT  -  " + race.traitName.ToUpperInvariant(), race.traitText);
            foreach (var m in SetupFacts.Mechanics(race.id))
                PosterLine(card, m.name.ToUpperInvariant(), m.text, "race-mechanic-" + race.id);
            string plays = fe.Plays(race.id);
            if (plays.Length > 0) PosterLine(card, "PLAYS LIKE", plays);
            var grow = MenuUi.Box("menu-grow", card);
            grow.pickingMode = PickingMode.Ignore;
            var chips = MenuUi.Box("fe-chips sk-poster__chips", card);
            chips.pickingMode = PickingMode.Ignore;
            foreach (var c in SetupFacts.RaceChips(race)) SetupFacts.Chip(c, chips);
            if (on) MenuUi.Text("CHOSEN", "sk-rubber", card); // a rubber stamp across the corner of the picked poster
            return card;
        }

        static void PosterLine(VisualElement card, string key, string line, string name = null)
        {
            MenuUi.Text(key, "sk-poster__key", card);
            if (!string.IsNullOrEmpty(line)) MenuUi.Text(line, "sk-poster__line", card, name);
        }

        static string ShortName(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            var words = full.Split(' ');
            return words[words.Length - 1];
        }

        // A faction's flag: its colours, its mark and its name. What it does is on the deed below.
        VisualElement FactionCard(FactionInfo f)
        {
            var colours = FactionArt.Of(f.id);
            var card = FrontendUi.Card("faction-" + f.id, "fe-faction sk-flag", () => PickFaction(f.id));
            card.EnableInClassList("fe-faction--on", f.id == playerFaction);
            var stripe = MenuUi.Box("fe-faction__stripe", card);
            var a = MenuUi.Box("fe-faction__band", stripe); a.style.backgroundColor = colours.Primary;
            var b = MenuUi.Box("fe-faction__band", stripe); b.style.backgroundColor = colours.Secondary;
            var emblem = new FactionEmblem(f.id) { Alpha = f.id == playerFaction ? 1f : 0.85f };
            emblem.AddToClassList("fe-faction__emblem");
            card.Add(emblem);
            MenuUi.Text(f.name, "fe-faction__name", card);
            return card;
        }

        VisualElement RivalChip(string id, string label)
        {
            var chip = FrontendUi.Card(id.Length > 0 ? "rival-" + id : "rival-any", "fe-rival", () => PickRival(id));
            chip.EnableInClassList("fe-rival--on", id == rivalFaction);
            var emblem = new FactionEmblem(id.Length > 0 ? id : "any");
            emblem.AddToClassList("fe-rival__emblem");
            chip.Add(emblem);
            MenuUi.Text(label, "fe-rival__name", chip);
            return chip;
        }

        // ---------------- The posse ----------------

        void RefreshPosse()
        {
            if (posseBox == null) return;
            nav.Keep();
            compBox.Clear();
            if (CompsApply)
            {
                var row = MenuUi.Box("fe-segment fe-segment--wrap", compBox);
                row.Add(CompChip(null, "Drawn"));
                foreach (var c in defs.comps.comps) row.Add(CompChip(c.id, c.name.StartsWith("The ") ? c.name.Substring(4) : c.name));
                row.Add(CompChip(TeamComps.Classic, "Classic"));
            }
            posseBox.Clear();
            string sub = FrontendText.Title(layout, text) + "  -  seed " + seed + "  -  the heroes fight on their own; the town is your job.";
            if (layout == MapLayout.Badlands) sub += "  Mind the train on the arroyo.";

            List<int> ours = new List<int>(), theirs = new List<int>();
            CompDef ourComp, theirComp;
            Draw(ours, theirs, out ourComp, out theirComp);
            if (ourComp != null) CompBlock(posseBox, ourComp);
            else if (comp == TeamComps.Classic && CompsApply)
            {
                var box = MenuUi.Box("team-comp", posseBox, "team-comp");
                MenuUi.Text("The classic five: today's roster, no comp bonuses.", "team-comp__line", box, "team-comp-line");
            }
            var grid = MenuUi.Box("team-grid fe-heroes", posseBox, "team-grid");
            var fav = FactionCatalog.Find(playerFaction);
            for (int i = 0; i < ours.Count; i++) grid.Add(HeroCard(ours[i], i, fav));

            if (theirs.Count > 0 && defs != null)
            {
                var names = new List<string>();
                foreach (var d in theirs) names.Add(HudArt.ShortName(defs.heroes[d].name));
                var enemy = MenuUi.Box("team-enemy", posseBox);
                MenuUi.Text("FACING YOU", "team-enemy__key", enemy);
                var tip = text.Tip(defs.heroes[theirs[0]].id, defs.heroes[theirs[0]].role);
                string who = theirComp != null ? theirComp.name + ": " + string.Join(", ", names) + ".  Weak at " + theirComp.lacks + "."
                    : string.Join(", ", names) + ".  " + tip.enemy;
                MenuUi.Text(who, "team-enemy__line", enemy, "team-enemy-line");
            }
            MenuUi.Text(sub, "menu-sub fe-sub", posseBox, "team-sub");
            UpdateSummary();
        }

        VisualElement CompChip(string id, string label)
        {
            var b = FrontendUi.Button("comp-" + (id ?? "drawn"), label, () => PickComp(id), false, "fe-seg fe-seg--small");
            b.EnableInClassList("fe-seg--on", id == comp);
            return b;
        }

        static string A(string word, bool capital)
        {
            bool vowel = !string.IsNullOrEmpty(word) && "AEIOUaeiou".IndexOf(word[0]) >= 0;
            return (vowel ? (capital ? "An " : "an ") : (capital ? "A " : "a ")) + word;
        }

        // The comp: its name and identity, and the town focus it wants (and the one that lets it down).
        void CompBlock(VisualElement parent, CompDef c)
        {
            var box = MenuUi.Box("team-comp", parent, "team-comp");
            var left = MenuUi.Box("team-comp__who", box);
            MenuUi.Text(comp == null ? "DRAWN COMP" : "YOUR COMP", "team-enemy__key team-comp__key", left);
            MenuUi.Text(c.name, "team-comp__name", left, "team-comp-name");
            MenuUi.Text(c.line + "  Good at " + c.good + "; lacks " + c.lacks + ".", "team-comp__line", box, "team-comp-line");
            var best = Focus(c.best);
            var worst = Focus(c.worst);
            string wants = best != null ? "Build " + A(best.name, false) + " town: " + Parts(best) + "." : "";
            if (worst != null) wants += "  " + A(worst.name, true) + " town lets it down.";
            if (wants.Length > 0) MenuUi.Text(wants, "team-comp__wants", box, "team-comp-wants");
        }

        FocusDef Focus(string id)
        {
            if (defs == null || defs.comps == null || defs.comps.focuses == null) return null;
            foreach (var f in defs.comps.focuses) if (f.id == id) return f;
            return null;
        }

        static string Parts(FocusDef f)
        {
            var list = new List<string>();
            if (f.parts != null) foreach (var p in f.parts) if (!string.IsNullOrEmpty(p.text)) list.Add(p.text.ToLowerInvariant());
            return list.Count > 0 ? string.Join(", ", list) : f.line;
        }

        string[] Pins() { return CompsApply && comp != null ? new[] { comp, null } : null; }

        // The heroes and comp each side fields for this map, seed and pick, read from a match created the way the game creates it.
        void Draw(List<int> ours, List<int> theirs, out CompDef ourComp, out CompDef theirComp)
        {
            ourComp = theirComp = null;
            if (defs == null || defs.heroes == null || defs.heroes.Count == 0) return;
            try
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = MatchSession.DefaultTeamSize(layout), Comps = Pins() }, defs);
                var s = m.State;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var a = Teams.At(s, 0, slot); if (a != null) ours.Add(a.Def);
                    var b = Teams.At(s, 1, slot); if (b != null) theirs.Add(b.Def);
                }
                ourComp = TeamComps.CompOf(s, defs, 0);
                theirComp = TeamComps.CompOf(s, defs, 1);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Team draw failed: " + e.Message);
                for (int i = 0; i < MatchSession.DefaultTeamSize(layout); i++) ours.Add(i % defs.heroes.Count);
            }
        }

        VisualElement HeroCard(int def, int index, FactionInfo faction)
        {
            var h = defs.heroes[def];
            var tip = text.Tip(h.id, h.role);
            var card = MenuUi.Box("hero-card fe-hero", null, "hero-card-" + index);
            var portrait = MenuUi.Box("portrait portrait--menu portrait--ally fe-hero__portrait", card);
            portrait.Add(HudArt.Icon(HudArt.Portrait(defs, def), "portrait__face"));
            var words = MenuUi.Box("fe-hero__words", card);
            var names = MenuUi.Box("fe-hero__names", words);
            MenuUi.Text(h.name, "hero-card__name fe-hero__name", names);
            MenuUi.Text(tip.role, "hero-card__role fe-hero__role", names);
            if (faction != null && faction.favoured != null && faction.favoured.Contains(h.id)) MenuUi.Text("★ Favoured", "fe-hero__fav", names);
            MenuUi.Text(tip.town, "hero-card__tip fe-hero__tip", words, "hero-tip-" + index);
            return card;
        }

        void UpdateSummary()
        {
            if (sumMap == null) return;
            var f = FactionCatalog.Find(playerFaction);
            var r = FactionCatalog.Find(rivalFaction);
            var pr = RaceOf(playerRace);
            var rr = RaceOf(rivalRace);
            var w = WeatherOf(weather);
            sumMap.text = FrontendText.Title(layout, text);
            sumWeather.text = w != null ? w.name : "Clear";
            sumRules.text = HouseRules.Read(defs, houseRules) == (HouseRule.GoldRush | HouseRule.BountyBoard | HouseRule.Eclipse) ? "All three" : HouseRules.Names(defs, houseRules);
            if (!bigFights && BadlandsFamily.IsFamily(layout)) sumRules.text += ", no big fights";
            sumPeople.text = pr != null ? pr.name : "Humans";
            sumFlag.text = f != null ? f.name : "No faction";
            sumRival.text = (rr != null ? rr.name + " of " : "") + (r != null ? r.name : rr != null ? "any flag" : "Any rival") + "  -  " + fe.Difficulty(difficulty).name;
        }

        /// <summary>Ride out: starts the match on the picked map, seed and comp, after the loading screen.</summary>
        public void StartMatch()
        {
            ShowSeed();
            var setup = new SkirmishSetup
            {
                Layout = layout, Seed = seed, PlayerFaction = playerFaction ?? "", RivalFaction = rivalFaction ?? "",
                Comp = CompsApply ? comp : null, Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", Weather = weather ?? "", HouseRules = houseRules ?? "", BigFights = bigFights,
            };
            SaveChoices();
            Leave(() => MatchLaunch.StartSkirmish(setup), LoadingScreen.ForMatch(this, layout, seed, setup.PlayerFaction, setup.RivalFaction, null));
        }

        internal string ObjectiveOf(MapLayout l) { return fe.Map(l, text).objective; }

        internal string TitleOf(MapLayout l) { return FrontendText.Title(l, text); }
    }
}
