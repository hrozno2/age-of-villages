using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The main menu (MainMenu scene, the first in the build), over the <see cref="MenuShot"/>: Continue (the newest
    /// save that still loads), New game (map picker, then the team screen "Your posse" with a tip per hero, then the
    /// match), Tutorial, Load (the save slots, broken ones shown as such), Settings and Quit. The first New game offers
    /// the tutorial once.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        public enum Screen { Title, Load, Settings, Maps, Team, Offer, Leaving }

        UIDocument document;
        VisualElement root, side, center;
        Label caption;
        GameDefs defs;
        MenuText text;
        MapLayout layout = MapLayout.Badlands;
        int seed;
        TextField seedField;
        readonly Dictionary<MapLayout, Texture2D> previews = new Dictionary<MapLayout, Texture2D>();

        public Screen Showing { get; private set; }

        /// <summary>The map and seed picked (for tests).</summary>
        public MapLayout Layout { get { return layout; } }
        public int Seed { get { return seed; } }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            GameSettings.ApplyAll();
            try { defs = DefsLoader.Load(); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
            text = MenuText.Load();
            seed = RandomSeed();
        }

        void OnEnable() { Bind(); }

        void Start() { if (root == null) Bind(); }

        void OnDestroy()
        {
            foreach (var t in previews.Values) if (t != null) Destroy(t);
            previews.Clear();
        }

        void Bind()
        {
            var r = document != null ? document.rootVisualElement : null;
            if (r == null) return;
            root = r.Q("menu") ?? r;
            root.Clear();
            side = MenuUi.Box("menu-side panel-wood", root, "menu-side");
            center = MenuUi.Box("menu-center hidden", root, "menu-center");
            caption = MenuUi.Text("", "menu-caption", root, "menu-caption");
            ShowTitle();
        }

        void Update()
        {
            if (caption == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Back();
            var shot = FindAnyObjectByType<MenuShot>();
            string c = shot != null && shot.Heroes.Count > 0 ? Caption(shot) : "";
            if (caption.text != c) caption.text = c;
        }

        string Caption(MenuShot shot)
        {
            var names = new List<string>();
            foreach (var id in shot.Heroes) names.Add(HeroName(id));
            string where = shot.Scene == MenuShot.Backdrop.Street ? "on Main Street" : shot.Scene == MenuShot.Backdrop.WaterTower ? "by the water tower"
                : shot.Scene == MenuShot.Backdrop.Railway ? "at the railway" : "in the canyon";
            string when = shot.Time.ToString().ToLowerInvariant();
            string who = shot.Stance == MenuShot.Pose.Standoff && names.Count > 1 ? names[0] + " faces " + names[1] : string.Join(" and ", names);
            return who + ", " + when + " " + where;
        }

        string HeroName(string id)
        {
            if (defs != null && defs.heroes != null) foreach (var h in defs.heroes) if (h.id == id) return h.name;
            return id;
        }

        static int RandomSeed() { return 1 + (int)((uint)System.Environment.TickCount % 99999u); }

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

        // The seed field back to the seed in use (after it was left empty).
        void ShowSeed()
        {
            if (seedField != null && seedField.value != seed.ToString()) seedField.SetValueWithoutNotify(seed.ToString());
        }

        /// <summary>QA 2 I4: Esc goes back one screen: the posse to the map picker, any other screen to the title.</summary>
        public void Back()
        {
            switch (Showing)
            {
                case Screen.Team: ShowMaps(); break;
                case Screen.Load: case Screen.Settings: case Screen.Maps: case Screen.Offer: ShowTitle(); break;
            }
        }

        // ---------------- Title ----------------

        public void ShowTitle()
        {
            Showing = Screen.Title;
            side.RemoveFromClassList("hidden");
            center.AddToClassList("hidden");
            caption.RemoveFromClassList("hidden");
            side.Clear();
            MenuUi.Text("AGE OF VILLAGES", "menu-title", side, "menu-title");
            MenuUi.Text("Build the town. Back the posse.", "menu-tagline", side);
            MenuUi.Rule(side);

            string newest = MatchLaunch.Newest(out string reason);
            var cont = MenuUi.Button("menu-continue", "Continue", ContinueSave, newest != null);
            cont.SetEnabled(newest != null);
            side.Add(cont);
            MenuUi.Text(newest != null ? MatchLaunch.Describe(newest).Text : reason, "menu-hint", side, "menu-continue-reason");
            side.Add(MenuUi.Button("menu-new", "New game", NewGame, newest == null));
            side.Add(MenuUi.Button("menu-tutorial", "Tutorial", StartTutorial, false));
            side.Add(MenuUi.Button("menu-load", "Load", ShowLoad, false));
            side.Add(MenuUi.Button("menu-settings", "Settings", ShowSettings, false));
            side.Add(MenuUi.Button("menu-quit", "Quit", MatchLaunch.Quit, false));
            var gap = MenuUi.Box("menu-grow", side);
            gap.pickingMode = PickingMode.Ignore;
            MenuUi.Text("You are the town behind five heroes you do not control.", "menu-foot", side);
        }

        public void ShowLoad()
        {
            Showing = Screen.Load;
            side.Clear();
            MenuUi.Text("LOAD", "menu-heading", side);
            MenuUi.Rule(side);
            foreach (var slot in SaveSlots.All)
            {
                var info = MatchLaunch.Describe(slot);
                string pick = slot;
                var b = MenuUi.Button("menu-load-" + slot, info.Text, () => Leave(() => MatchLaunch.StartLoad(pick)), false, "menu-button--slot");
                b.SetEnabled(info.Loads);
                if (info.Exists && !info.Loads) b.AddToClassList("menu-button--broken");
                side.Add(b);
            }
            side.Add(MenuUi.Button("menu-load-back", "Back", ShowTitle, true));
        }

        public void ShowSettings()
        {
            Showing = Screen.Settings;
            side.Clear();
            MenuUi.Text("SETTINGS", "menu-heading", side);
            MenuUi.Rule(side);
            SettingsPanel.Build(side, ShowTitle);
        }

        public void StartTutorial()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            Leave(() => MatchLaunch.StartNew(MapLayout.Badlands, MatchLaunch.TutorialSeed, true));
        }

        public void NewGame()
        {
            if (PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey, 0) == 0) { ShowOffer(); return; }
            ShowMaps();
        }

        void ShowOffer()
        {
            Showing = Screen.Offer;
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var card = OpenCenter("menu-offer");
            MenuUi.Text("First time in town?", "menu-heading menu-heading--ink", card);
            MenuUi.Text("A short guided match shows the job in " + MenuText.TutorialSteps().Count + " steps: build, staff, arm the posse. You can skip it at any point.", "menu-body", card);
            var row = MenuUi.Box("menu-row menu-row--end", card);
            row.Add(MenuUi.Button("offer-no", "No thanks", ShowMaps, false));
            row.Add(MenuUi.Button("offer-yes", "Take the tutorial", StartTutorial, true));
        }

        VisualElement OpenCenter(string cls)
        {
            side.AddToClassList("hidden");
            caption.AddToClassList("hidden");
            center.RemoveFromClassList("hidden");
            center.Clear();
            return MenuUi.Box("menu-card panel-paper " + cls, center, cls);
        }

        // ---------------- Map picker ----------------

        public void ShowMaps()
        {
            Showing = Screen.Maps;
            var card = OpenCenter("menu-maps");
            MenuUi.Text("PICK A MAP", "menu-heading menu-heading--ink", card);
            var row = MenuUi.Box("map-row", card);
            foreach (var l in new[] { MapLayout.Badlands, MapLayout.OneLane, MapLayout.ThreeLanes })
                row.Add(MapCard(l));

            var foot = MenuUi.Box("menu-row", card);
            MenuUi.Text("Seed", "menu-label", foot);
            seedField = new TextField { name = "map-seed", value = seed.ToString(), isDelayed = false, maxLength = SeedDigits };
            seedField.AddToClassList("menu-seed");
            // The field shows the seed the match will use: only digits stay (typed or pasted), without leading zeros;
            // left empty, it shows the seed in use again when it loses focus.
            seedField.RegisterValueChangedCallback(e =>
            {
                string digits = SeedDigitsOf(e.newValue);
                if (digits != e.newValue) seedField.SetValueWithoutNotify(digits);
                if (digits.Length > 0 && int.TryParse(digits, out int v) && v > 0 && v != seed) { seed = v; RefreshPreviews(); }
            });
            seedField.RegisterCallback<FocusOutEvent>(_ => ShowSeed());
            foot.Add(seedField);
            foot.Add(MenuUi.Button("map-random", "Random", () => { seed = RandomSeed(); seedField.SetValueWithoutNotify(seed.ToString()); RefreshPreviews(); }, false));
            var gap = MenuUi.Box("menu-grow", foot);
            gap.pickingMode = PickingMode.Ignore;
            foot.Add(MenuUi.Button("map-back", "Back", ShowTitle, false));
            foot.Add(MenuUi.Button("map-next", "Your posse", ShowTeam, true));
            Highlight();
        }

        VisualElement MapCard(MapLayout l)
        {
            var blurb = text.Map(l);
            var card = new Button(() => { layout = l; Highlight(); }) { name = "map-" + l, focusable = false };
            card.ClearClassList();
            card.AddToClassList("map-card");
            if (l == MapLayout.Badlands)
            {
                card.AddToClassList("map-card--featured");
                MenuUi.Text("FEATURED", "map-card__ribbon", card);
            }
            var pic = MenuUi.Box("map-card__preview", card, "map-preview-" + l);
            pic.pickingMode = PickingMode.Ignore;
            pic.style.backgroundImage = new StyleBackground(Preview(l));
            MenuUi.Text(blurb.title, "map-card__title", card);
            MenuUi.Text(blurb.line, "map-card__line", card);
            var chips = MenuUi.Box("map-card__chips", card);
            chips.pickingMode = PickingMode.Ignore;
            if (blurb.special != null) foreach (var s in blurb.special) MenuUi.Text(s, "map-chip", chips);
            return card;
        }

        Texture2D Preview(MapLayout l)
        {
            if (previews.TryGetValue(l, out var t) && t != null) return t;
            t = MapPreview.Make(l, seed, 160);
            previews[l] = t;
            return t;
        }

        void RefreshPreviews()
        {
            foreach (var t in previews.Values) if (t != null) Destroy(t);
            previews.Clear();
            foreach (var l in new[] { MapLayout.Badlands, MapLayout.OneLane, MapLayout.ThreeLanes })
            {
                var pic = center.Q("map-preview-" + l);
                if (pic != null) pic.style.backgroundImage = new StyleBackground(Preview(l));
            }
        }

        void Highlight()
        {
            foreach (var l in new[] { MapLayout.Badlands, MapLayout.OneLane, MapLayout.ThreeLanes })
            {
                var c = center.Q("map-" + l);
                if (c != null) c.EnableInClassList("map-card--picked", l == layout);
            }
        }

        /// <summary>Picks a map (as clicking its card does).</summary>
        public void PickMap(MapLayout l) { layout = l; Highlight(); }

        // ---------------- Team screen ----------------

        public void ShowTeam()
        {
            ShowSeed();
            Showing = Screen.Team;
            var card = OpenCenter("menu-team");
            MenuUi.Text("YOUR POSSE", "menu-heading menu-heading--ink", card);
            string sub = text.Map(layout).title + "  -  seed " + seed + "  -  the heroes fight on their own; the town is your job.";
            if (layout == MapLayout.Badlands) sub += "  Mind the train on the arroyo; walls slow a push on your town.";
            MenuUi.Text(sub, "menu-sub", card, "team-sub");

            List<int> ours = new List<int>(), theirs = new List<int>();
            CompDef ourComp, theirComp;
            Draw(ours, theirs, out ourComp, out theirComp);
            if (ourComp != null) CompBlock(card, ourComp);
            var grid = MenuUi.Box("team-grid", card, "team-grid");
            for (int i = 0; i < ours.Count; i++) grid.Add(HeroCard(ours[i], i));

            if (theirs.Count > 0)
            {
                var names = new List<string>();
                foreach (var d in theirs) names.Add(HudArt.ShortName(defs.heroes[d].name));
                var enemy = MenuUi.Box("team-enemy", card);
                MenuUi.Text("FACING YOU", "team-enemy__key", enemy);
                var tip = text.Tip(defs.heroes[theirs[0]].id, defs.heroes[theirs[0]].role);
                string who = theirComp != null ? theirComp.name + ": " + string.Join(", ", names) + ".  " + theirComp.line + " Weak at " + theirComp.lacks + "."
                    : string.Join(", ", names) + ".  " + tip.enemy;
                MenuUi.Text(who, "team-enemy__line", enemy, "team-enemy-line");
            }

            FactionPicker.Add(card, defs); // factions round
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(MenuUi.Button("team-back", "Back", ShowMaps, false));
            foot.Add(MenuUi.Button("team-continue", "Continue", StartMatch, true));
        }

        static string A(string word, bool capital)
        {
            bool vowel = !string.IsNullOrEmpty(word) && "AEIOUaeiou".IndexOf(word[0]) >= 0;
            return (vowel ? (capital ? "An " : "an ") : (capital ? "A " : "a ")) + word;
        }

        // The drawn comp: its name and identity, and the town focus it wants (and the one that lets it down).
        void CompBlock(VisualElement card, CompDef comp)
        {
            var box = MenuUi.Box("team-comp", card, "team-comp");
            var left = MenuUi.Box("team-comp__who", box);
            MenuUi.Text("YOUR COMP", "team-enemy__key team-comp__key", left);
            MenuUi.Text(comp.name, "team-comp__name", left, "team-comp-name");
            MenuUi.Text(comp.line + "  Good at " + comp.good + "; lacks " + comp.lacks + ".", "team-comp__line", box, "team-comp-line");
            var best = Focus(comp.best);
            var worst = Focus(comp.worst);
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

        /// <summary>The team screen's Continue: starts the match on the picked map and seed.</summary>
        public void StartMatch() { Leave(() => MatchLaunch.StartNew(layout, seed)); }

        /// <summary>The title's Continue: loads the newest save that still loads (nothing when there is none).</summary>
        public void ContinueSave()
        {
            string newest = MatchLaunch.Newest(out _);
            if (newest != null) Leave(() => MatchLaunch.StartLoad(newest));
        }

        // The heroes and comp each side fields for this map and seed, read from a match created the way the game creates it.
        void Draw(List<int> ours, List<int> theirs, out CompDef ourComp, out CompDef theirComp)
        {
            ourComp = theirComp = null;
            if (defs == null || defs.heroes == null || defs.heroes.Count == 0) return;
            try
            {
                var m = new Match(new MatchSetup { Map = MapGenerator.Create(layout, seed), Seed = seed, TeamSize = MatchSession.DefaultTeamSize(layout) }, defs);
                var s = m.State;
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var a = Teams.At(s, 0, slot); if (a != null) ours.Add(a.Def);
                    var b = Teams.At(s, 1, slot); if (b != null) theirs.Add(b.Def);
                }
                ourComp = TeamComps.CompOf(s, defs, 0);
                theirComp = TeamComps.CompOf(s, defs, 1);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Team draw failed: " + e.Message);
                for (int i = 0; i < MatchSession.DefaultTeamSize(layout); i++) ours.Add(i % defs.heroes.Count);
            }
        }

        VisualElement HeroCard(int def, int index)
        {
            var h = defs.heroes[def];
            var tip = text.Tip(h.id, h.role);
            var card = MenuUi.Box("hero-card", null, "hero-card-" + index);
            var head = MenuUi.Box("hero-card__head", card);
            var portrait = MenuUi.Box("portrait portrait--menu portrait--ally", head);
            portrait.Add(HudArt.Icon(HudArt.Portrait(defs, def), "portrait__face"));
            var names = MenuUi.Box("hero-card__names", head);
            MenuUi.Text(h.name, "hero-card__name", names);
            MenuUi.Text(tip.role, "hero-card__role", names);
            MenuUi.Text(tip.fights, "hero-card__fights", card);
            var town = MenuUi.Box("hero-card__town", card);
            MenuUi.Text("THE TOWN HELPS", "hero-card__key", town);
            MenuUi.Text(tip.town, "hero-card__tip", town, "hero-tip-" + index);
            return card;
        }

        // ---------------- Leaving ----------------

        // Shows the loading card for a frame, then loads the match scene.
        void Leave(System.Action go)
        {
            if (Showing == Screen.Leaving) return;
            Showing = Screen.Leaving;
            var card = OpenCenter("menu-loading");
            MenuUi.Text("RIDING OUT", "menu-heading menu-heading--ink", card);
            MenuUi.Text("Saddling the posse...", "menu-body", card);
            StartCoroutine(After(go));
        }

        static IEnumerator After(System.Action go)
        {
            yield return null;
            yield return null;
            go();
        }
    }
}
