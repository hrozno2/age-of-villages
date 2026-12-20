using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // The skirmish screen: three columns (the ground, the flags, the posse) and a foot with the seed and Ride out.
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
        VisualElement skirmish, mapInfo, factionBox, rivalBox, diffBox, compBox, posseBox, colMap, colPosse, colRace, colFlags, raceBox, rivalRaceBox, stepStrip, weatherBox;
        Button nextButton, prevButton;
        string playerRace = "human", rivalRace = "", weather = "";
        // Weather mechanics round: the player's own weather pick and the map it was made for; any other map starts on its own weather.
        string pickedWeather = "", pickedWeatherFor = "";

        /// <summary>The setup's step: 0 the ground (map), 1 the people (race), 2 the flags (faction, rival, posse).</summary>
        public int Step { get; private set; }
        public string PlayerRace { get { return playerRace; } }
        public string RivalRace { get { return rivalRace; } }
        /// <summary>The picked weather id; empty for clear skies.</summary>
        public string Weather { get { return weather; } }
        static readonly string[] StepNames = { "1  The ground", "2  The people", "3  The flags" };
        Label summary;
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
            foreach (var c in new[] { colMap, colPosse }) if (c != null) c.EnableInClassList("fe-col--front", c == col);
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
            foreach (var n in StepNames) MenuUi.Text(n, "fe-step", stepStrip);
            prevButton = FrontendUi.Button("map-back", "Back", PrevStep, false, null, true);
            head.Add(prevButton);

            var body = MenuUi.Box("fe-skirmish__body", card);
            colMap = Column(body, "THE GROUND", "fe-col--map");
            var tabs = MenuUi.Box("fe-map-tabs", colMap, "map-row");
            foreach (var l in Layouts()) tabs.Add(MapTab(l));
            mapInfo = MenuUi.Box("fe-map-info", colMap, "map-info");
            MenuUi.Text("THE WEATHER", "fe-key-label", colMap);
            weatherBox = MenuUi.Box("fe-weather", colMap, "weather-row");

            colRace = Column(body, "THE PEOPLE", "fe-col--race");
            MenuUi.Text("YOUR PEOPLE", "fe-key-label", colRace);
            raceBox = MenuUi.Box("fe-factions", colRace, "race-grid");
            MenuUi.Text("THE RIVAL'S PEOPLE", "fe-key-label", colRace);
            rivalRaceBox = MenuUi.Box("fe-rivals", colRace, "rival-race-row");

            colFlags = Column(body, "THE FLAGS", "fe-col--flags");
            MenuUi.Text("YOUR FACTION", "fe-key-label", colFlags);
            factionBox = MenuUi.Box("fe-factions", colFlags, "faction-grid");
            MenuUi.Text("THE RIVAL", "fe-key-label", colFlags);
            rivalBox = MenuUi.Box("fe-rivals", colFlags, "rival-row");
            MenuUi.Text("DIFFICULTY", "fe-key-label", colFlags);
            diffBox = MenuUi.Box("fe-difficulty", colFlags, "difficulty-row");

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
            summary = MenuUi.Text("", "fe-summary", foot, "skirmish-summary");
            foot.Add(FrontendUi.Button("lan-host", "Host on LAN", HostLan, false, "fe-lanhost"));
            nextButton = FrontendUi.Button("team-continue", "Next", NextStep, true, "fe-start");
            foot.Add(nextButton);

            RefreshRaces();
            RefreshWeather();
            RefreshMap();
            RefreshFlags();
            RefreshPosse();
            FrontendArt.Skin(card);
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

        VisualElement MapTab(MapLayout l)
        {
            var tab = FrontendUi.Card("map-" + l, "map-card fe-map-tab", () => PickMap(l));
            var pic = MenuUi.Box("fe-map-tab__pic", tab, "map-preview-" + l);
            pic.pickingMode = PickingMode.Ignore;
            pic.style.backgroundImage = new StyleBackground(Preview(l));
            MenuUi.Text(FrontendText.Title(l, text), "fe-map-tab__name", tab);
            return tab;
        }

        /// <summary>Picks a map (as clicking its tab does).</summary>
        public void PickMap(MapLayout l)
        {
            layout = l;
            weather = MapCatalog.StartWeather(defs, layout, pickedWeather, pickedWeatherFor); // the map's own weather, unless the player picked one for it
            if (skirmish == null || skirmish.panel == null) return;
            RefreshWeather();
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
            var frame = MenuUi.Box("fe-map-big", mapInfo, "map-preview");
            frame.pickingMode = PickingMode.Ignore;
            var pic = MenuUi.Box("fe-map-big__pic", frame);
            pic.pickingMode = PickingMode.Ignore;
            if (bigPreview != null) pic.style.backgroundImage = new StyleBackground(bigPreview);
            var blurb = text.Map(layout);
            var brief = fe.Map(layout, text);
            MenuUi.Text(FrontendText.Title(layout, text), "fe-map-title", mapInfo, "map-title");
            MenuUi.Text(brief.description, "fe-body", mapInfo, "map-description");
            var obj = MenuUi.Box("fe-objective", mapInfo);
            MenuUi.Text("OBJECTIVE", "fe-key-label", obj);
            MenuUi.Text(brief.objective, "fe-body fe-objective__line", obj, "map-objective");
            var chips = MenuUi.Box("map-card__chips fe-chips", mapInfo);
            chips.pickingMode = PickingMode.Ignore;
            if (blurb.special != null) foreach (var s in blurb.special) MenuUi.Text(s, "map-chip fe-tag", chips);
            UpdateSummary();
        }

        // ---------------- The flags ----------------

        void RefreshFlags()
        {
            nav.Keep();
            factionBox.Clear();
            foreach (var f in FactionCatalog.All) factionBox.Add(FactionCard(f));
            var picked = FactionCatalog.Find(playerFaction);
            if (picked != null) MenuUi.Text(picked.idea, "fe-body fe-body--small fe-faction-idea", factionBox, "faction-idea");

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
            FrontendArt.Skin(factionBox);
            UpdateSummary();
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
            weatherBox.Clear();
            var row = MenuUi.Box("fe-segment fe-segment--wrap", weatherBox);
            var clear = FrontendUi.Button("weather-clear", "Clear", () => PickWeather(""), false, "fe-seg fe-seg--small");
            clear.EnableInClassList("fe-seg--on", weather == "");
            row.Add(clear);
            if (defs != null && defs.weather != null && defs.weather.weather != null)
                foreach (var w in defs.weather.weather)
                {
                    if (w == null || w.onTicks <= 0) continue;
                    string id = w.id;
                    var b = FrontendUi.Button("weather-" + id, w.name, () => PickWeather(id), false, "fe-seg fe-seg--small");
                    b.EnableInClassList("fe-seg--on", id == weather);
                    row.Add(b);
                }
            var picked = WeatherOf(weather);
            string usual = MapCatalog.StartWeather(defs, layout, "", "");
            string note = weather == usual && usual != "" ? "This map's own weather. " : "";
            MenuUi.Text(picked == null ? "Fine weather all match." : note + picked.blurb + " It comes and goes: " + WeatherHud.Effects(picked, defs) + " while it lasts, for both towns.",
                "fe-body fe-body--small", weatherBox, "weather-line");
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
                    var card = FrontendUi.Card("race-" + race.id, "fe-faction fe-race", () => PickRace(race.id));
                    card.EnableInClassList("fe-faction--on", race.id == playerRace);
                    card.EnableInClassList("fe-race--locked", !playable);
                    MenuUi.Text(race.name, "fe-faction__name", card);
                    MenuUi.Text(race.blurb, "fe-body fe-body--small", card);
                    MenuUi.Text(playable ? race.traitName + ": " + race.traitText : "Locked. " + (race.lockedText ?? ""), "fe-faction__bonus", card, playable ? null : "race-locked-" + race.id);
                    // Peoples round: the people's own mechanic, in the rules' words and numbers.
                    if (playable && PeoplesSystem.Describe(defs, race.id, out string mechanic, out string mechanicText))
                        MenuUi.Text(mechanic + ": " + mechanicText, "fe-faction__bonus", card, "race-mechanic-" + race.id).style.fontSize = 13;
                    raceBox.Add(card);
                    if (!playable) continue; // a people still asleep cannot be the rival either
                    var chip = FrontendUi.Card("rival-race-" + race.id, "fe-rival", () => PickRivalRace(race.id));
                    chip.EnableInClassList("fe-rival--on", race.id == rivalRace);
                    MenuUi.Text(race.name, "fe-rival__name", chip);
                    rivalRaceBox.Add(chip);
                }
            FrontendArt.Skin(raceBox);
            UpdateSummary();
        }

        static string ShortName(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            var words = full.Split(' ');
            return words[words.Length - 1];
        }

        VisualElement FactionCard(FactionInfo f)
        {
            var colours = FactionArt.Of(f.id);
            var card = FrontendUi.Card("faction-" + f.id, "fe-faction", () => PickFaction(f.id));
            card.EnableInClassList("fe-faction--on", f.id == playerFaction);
            var stripe = MenuUi.Box("fe-faction__stripe", card);
            var a = MenuUi.Box("fe-faction__band", stripe); a.style.backgroundColor = colours.Primary;
            var b = MenuUi.Box("fe-faction__band", stripe); b.style.backgroundColor = colours.Secondary;
            var top = MenuUi.Box("fe-faction__top", card);
            var emblem = new FactionEmblem(f.id) { Alpha = f.id == playerFaction ? 1f : 0.85f };
            emblem.AddToClassList("fe-faction__emblem");
            top.Add(emblem);
            MenuUi.Text(f.name, "fe-faction__name", top);
            MenuUi.Text(f.bonus, "fe-faction__bonus", card);
            var fav = new List<string>();
            if (f.favoured != null) foreach (var id in f.favoured) fav.Add(HudArt.ShortName(HeroName(id)));
            if (fav.Count > 0) MenuUi.Text("Favours " + string.Join(" and ", fav), "fe-faction__fav", card);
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
            if (summary == null) return;
            var f = FactionCatalog.Find(playerFaction);
            var r = FactionCatalog.Find(rivalFaction);
            var pr = RaceOf(playerRace);
            summary.text = FrontendText.Title(layout, text) + "  -  " + (pr != null ? pr.name + " of " : "") + (f != null ? f.name : "No faction") + " against " + (r != null ? r.name : "any rival")
                + "  -  " + fe.Difficulty(difficulty).name;
        }

        /// <summary>Ride out: starts the match on the picked map, seed and comp, after the loading screen.</summary>
        public void StartMatch()
        {
            ShowSeed();
            var setup = new SkirmishSetup
            {
                Layout = layout, Seed = seed, PlayerFaction = playerFaction ?? "", RivalFaction = rivalFaction ?? "",
                Comp = CompsApply ? comp : null, Difficulty = difficulty, PlayerRace = playerRace ?? "", RivalRace = rivalRace ?? "", Weather = weather ?? "",
            };
            SaveChoices();
            Leave(() => MatchLaunch.StartSkirmish(setup), LoadingScreen.ForMatch(this, layout, seed, setup.PlayerFaction, setup.RivalFaction, null));
        }

        internal string ObjectiveOf(MapLayout l) { return fe.Map(l, text).objective; }

        internal string TitleOf(MapLayout l) { return FrontendText.Title(l, text); }
    }
}
