using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The front end (MainMenu scene, the first in the build), over the dusk town of <see cref="MenuShot"/>. The title
    /// has the drawn wordmark and a short menu: Continue (the newest save that still loads), Campaign (a seam:
    /// <see cref="ICampaignScreen"/>), Skirmish, Settings and Quit, with Tutorial and Load under it. Skirmish is one
    /// screen (MainMenu.Skirmish.cs): the ground, the flags and the posse, a seed with a die, and Ride out, which shows
    /// the loading screen (<see cref="LoadingScreen"/>) and starts the match. Screens fade in; buttons tick and click
    /// (<see cref="MenuSounds"/>); arrows, Tab, Enter, Esc and a gamepad move a focus ring (<see cref="MenuNav"/>).
    /// The first Skirmish offers the tutorial once. The look is Frontend.uss.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class MainMenu : MonoBehaviour
    {
        /// <summary>Maps and Team are the skirmish screen with the ground or the posse in front.</summary>
        public enum Screen { Title, Load, Settings, Maps, Team, Offer, Leaving, Campaign, Lan }

        UIDocument document;
        VisualElement root, side, center, fader;
        Label caption;
        GameDefs defs;
        MenuText text;
        FrontendText fe;
        MenuNav nav;
        ICampaignScreen campaign;
        /// <summary>The campaign screen while it is open (tests read it).</summary>
        public ICampaignScreen Campaign { get { return campaign; } }
        int captionSeed = int.MinValue;

        public Screen Showing { get; private set; }

        /// <summary>The focus ring (tests drive it).</summary>
        public MenuNav Nav { get { return nav; } }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            GameSettings.ApplyAll();
            try { defs = DefsLoader.Load(); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
            text = MenuText.Load();
            fe = FrontendText.Load();
            seed = RandomSeed();
            LoadChoices();
            if (GetComponent<MenuAudio>() == null) gameObject.AddComponent<MenuAudio>();
        }

        void OnEnable() { Bind(); }

        void Start() { if (root == null) Bind(); }

        void OnDestroy()
        {
            ClearPreviews();
            UnhookLan();
            if (FrontendUi.Nav == nav) FrontendUi.Nav = null;
        }

        void Bind()
        {
            var r = document != null ? document.rootVisualElement : null;
            if (r == null) return;
            root = r.Q("menu") ?? r;
            root.Clear();
            root.AddToClassList("fe");
            var vignette = MenuUi.Box("fe-vignette", root, "fe-vignette");
            vignette.pickingMode = PickingMode.Ignore;
            side = MenuUi.Box("menu-side fe-title fe-shade", root, "menu-side");
            center = MenuUi.Box("menu-center hidden", root, "menu-center");
            caption = MenuUi.Text("", "menu-caption", root, "menu-caption");
            fader = MenuUi.Box("fe-fader", root, "fe-fader");
            fader.pickingMode = PickingMode.Ignore;
            FrontendArt.Skin(root);
            nav = new MenuNav(root);
            FrontendUi.Nav = nav;
            ShowTitle();
            if (CampaignBattle.ReturnToCampaign && CampaignScreens.Factory != null) ShowCampaign(); // the campaign screen takes the flag
            // The scene opens from black.
            fader.AddToClassList("fe-fader--on");
            fader.schedule.Execute(() => fader.RemoveFromClassList("fe-fader--on")).StartingIn(60);
        }

        void Update()
        {
            if (caption == null) return;
            Updates.Updater.Tick();
            if (Showing != Screen.Leaving && nav != null && nav.Tick()) Back();
            var shot = FindAnyObjectByType<MenuShot>();
            int at = shot != null ? shot.ShotSeed : int.MinValue;
            if (at != captionSeed && shot != null && shot.Heroes.Count > 0)
            {
                captionSeed = at;
                caption.text = Caption(shot);
            }
        }

        string Caption(MenuShot shot)
        {
            var names = new List<string>();
            foreach (var id in shot.Heroes) names.Add(HeroName(id));
            string when = shot.Time.ToString().ToLowerInvariant();
            string who = shot.Stance == MenuShot.Pose.Standoff && names.Count > 1 ? names[0] + " faces " + names[1] : string.Join(" and ", names);
            if (shot.Scene == MenuShot.Backdrop.Town) return who + ", " + when + " in " + shot.TownName;
            string where = shot.Scene == MenuShot.Backdrop.Street ? "on Main Street" : shot.Scene == MenuShot.Backdrop.WaterTower ? "by the water tower"
                : shot.Scene == MenuShot.Backdrop.Railway ? "at the railway" : "in the canyon";
            return who + ", " + when + " " + where;
        }

        string HeroName(string id)
        {
            if (defs != null && defs.heroes != null) foreach (var h in defs.heroes) if (h.id == id) return h.name;
            return id;
        }

        /// <summary>Esc (or the pad's east button) goes back one screen: the posse to the ground, any other screen to the title.</summary>
        public void Back()
        {
            switch (Showing)
            {
                case Screen.Team: PrevStep(); break;
                case Screen.Lan: MenuSounds.Back(); LeaveLan(); break;
                case Screen.Load: case Screen.Settings: case Screen.Maps: case Screen.Offer: case Screen.Campaign:
                    MenuSounds.Back(); ShowTitle(); break;
            }
        }

        // ---------------- Title ----------------

        public void ShowTitle()
        {
            CloseCampaign();
            Showing = Screen.Title;
            AudiologPlayer.Ensure();
            side.RemoveFromClassList("hidden");
            center.AddToClassList("hidden");
            caption.RemoveFromClassList("hidden");
            side.Clear();
            side.Add(new Wordmark("Age of", "Villages", "Build the town  -  back the posse"));

            var list = MenuUi.Box("fe-items", side, "fe-items");
            string newest = MatchLaunch.Newest(out string reason);
            var cont = FrontendUi.Button("menu-continue", "Continue", ContinueSave, newest != null, "fe-item");
            cont.SetEnabled(newest != null);
            list.Add(cont);
            MenuUi.Text(newest != null ? MatchLaunch.Describe(newest).Text : reason, "menu-hint fe-item__hint", list, "menu-continue-reason");
            // Grey until a real campaign screen is plugged in (CampaignScreens.Factory); the placeholder is not a mode to play.
            var camp = FrontendUi.Button("menu-campaign", "Campaign", ShowCampaign, false, "fe-item");
            camp.SetEnabled(CampaignScreens.Factory != null);
            list.Add(camp);
            if (CampaignScreens.Factory == null) MenuUi.Text("Not built yet", "menu-hint fe-item__hint", list, "menu-campaign-reason");
            list.Add(FrontendUi.Button("menu-new", "Skirmish", NewGame, newest == null, "fe-item"));
            list.Add(FrontendUi.Button("menu-settings", "Settings", ShowSettings, false, "fe-item"));
            list.Add(FrontendUi.Button("menu-quit", "Quit", MatchLaunch.Quit, false, "fe-item"));
            var links = MenuUi.Box("fe-links", side);
            links.Add(FrontendUi.Button("menu-tutorial", "Tutorial", StartTutorial, false, "fe-link"));
            MenuUi.Text("|", "fe-links__dot", links);
            links.Add(FrontendUi.Button("menu-load", "Load a save", ShowLoad, false, "fe-link"));
            MenuUi.Text("|", "fe-links__dot", links);
            links.Add(FrontendUi.Button("menu-lan", "Join a LAN game", ShowLanJoin, false, "fe-link"));
            MenuUi.Text("|", "fe-links__dot", links);
            links.Add(FrontendUi.Button("menu-bug", "Report a bug", () => BugReport.Open(null), false, "fe-link"));
            var gap = MenuUi.Box("menu-grow", side);
            gap.pickingMode = PickingMode.Ignore;
            MenuUi.Text("You are the town behind the heroes you do not control.", "menu-foot", side);
            UpdateLine(side);
            FrontendUi.FadeIn(side);
            nav.Reset();
        }

        // The version, or how an update is coming along, with one link when there is something to press.
        static void UpdateLine(VisualElement parent)
        {
            Updates.Updater.MenuOpened();
            var row = MenuUi.Box("fe-update", parent, "menu-update");
            var line = MenuUi.Text("", "menu-foot fe-version fe-update__line", row, "menu-update-line");
            var go = FrontendUi.Button("menu-update-go", "", Updates.Updater.Press, false, "fe-link fe-update__go");
            row.Add(go);
            System.Action show = () =>
            {
                var s = Updates.Updater.Status;
                if (line.text != s.Line) line.text = s.Line;
                string words = s.Action;
                if (words != null && go.text != words) go.text = words;
                go.EnableInClassList("hidden", words == null);
            };
            show();
            row.schedule.Execute(show).Every(250);
        }

        VisualElement OpenCenter(string cls, string name)
        {
            CloseCampaign();
            side.AddToClassList("hidden");
            caption.AddToClassList("hidden");
            center.RemoveFromClassList("hidden");
            center.RemoveFromClassList("fe-center--solid");
            center.Clear();
            var card = MenuUi.Box("menu-card " + cls, center, name);
            FadeCenter();
            nav.Reset();
            return card;
        }

        void FadeCenter() { FrontendUi.FadeIn(center); }

        // ---------------- Campaign ----------------

        public void ShowCampaign()
        {
            Showing = Screen.Campaign;
            AudiologPlayer.Ensure().Browse();
            CloseCampaign();
            side.AddToClassList("hidden");
            caption.AddToClassList("hidden");
            center.RemoveFromClassList("hidden");
            center.RemoveFromClassList("fe-center--solid");
            center.Clear();
            campaign = CampaignScreens.Make();
            campaign.Show(center, ShowTitle);
            FrontendArt.Skin(center);
            FadeCenter();
            nav.Reset();
        }

        void CloseCampaign()
        {
            if (campaign == null) return;
            var c = campaign;
            campaign = null;
            try { c.Hide(); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
        }

        // ---------------- Load ----------------

        public void ShowLoad()
        {
            Showing = Screen.Load;
            var card = OpenCenter("fe-sheet fe-leather fe-load", "menu-load-card");
            FrontendArt.Trim(card);
            Head(card, "LOAD A SAVE", "Every save keeps the whole match: pick up where you left it.");
            var list = MenuUi.Box("fe-load__list", card);
            foreach (var slot in SaveSlots.All)
            {
                var info = MatchLaunch.Describe(slot);
                string pick = slot;
                var b = FrontendUi.Button("menu-load-" + slot, info.Text, () => Leave(() => MatchLaunch.StartLoad(pick), LoadingScreen.ForSave(info.Text)),
                    false, "menu-button--slot fe-slot");
                b.SetEnabled(info.Loads);
                if (info.Exists && !info.Loads) b.AddToClassList("menu-button--broken");
                list.Add(b);
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("menu-load-back", "Back", () => { MenuSounds.Back(); ShowTitle(); }, true, null, true));
            FrontendArt.Skin(card);
        }

        // ---------------- Settings ----------------

        public void ShowSettings()
        {
            Showing = Screen.Settings;
            var card = OpenCenter("fe-sheet fe-leather fe-settings", "menu-settings-card");
            FrontendArt.Trim(card);
            Head(card, "SETTINGS", "Changes take hold at once and are kept.");
            SettingsPanel.BuildGrouped(card, () => { MenuSounds.Back(); ShowTitle(); });
            card.Query<Button>().ForEach(b => b.AddToClassList("fe-button"));
            FrontendArt.Skin(card);
        }

        static VisualElement Head(VisualElement card, string title, string sub)
        {
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text(title, "fe-heading", words);
            if (!string.IsNullOrEmpty(sub)) MenuUi.Text(sub, "fe-heading__sub", words);
            return head;
        }

        // ---------------- Tutorial offer ----------------

        public void StartTutorial()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            SkirmishSetup.Last = null;
            Leave(() => MatchLaunch.StartNew(MapLayout.Badlands, MatchLaunch.TutorialSeed, true),
                LoadingScreen.ForMatch(this, MapLayout.Badlands, MatchLaunch.TutorialSeed, "", "", "The tutorial: one guided match on the Badlands."));
        }

        /// <summary>The title's Skirmish: the tutorial offer the first time, then the skirmish screen.</summary>
        public void NewGame()
        {
            if (PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey, 0) == 0) { ShowOffer(); return; }
            ShowMaps();
        }

        void ShowOffer()
        {
            Showing = Screen.Offer;
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var card = OpenCenter("fe-sheet fe-paper menu-offer", "menu-offer");
            FrontendArt.Trim(card, false);
            MenuUi.Text("First time in town?", "menu-heading menu-heading--ink fe-offer__title", card);
            MenuUi.Text("A short guided match shows the job in " + MenuText.TutorialSteps().Count + " steps: build, staff, arm the posse. You can skip it at any point.", "menu-body", card);
            var row = MenuUi.Box("menu-row menu-row--end", card);
            row.Add(FrontendUi.Button("offer-no", "No thanks", ShowMaps, false));
            row.Add(FrontendUi.Button("offer-yes", "Take the tutorial", StartTutorial, true));
            FrontendArt.Skin(card);
        }

        /// <summary>The title's Continue: loads the newest save that still loads (nothing when there is none).</summary>
        public void ContinueSave()
        {
            string newest = MatchLaunch.Newest(out _);
            if (newest != null) Leave(() => MatchLaunch.StartLoad(newest), LoadingScreen.ForSave(MatchLaunch.Describe(newest).Text));
        }

        // ---------------- Leaving ----------------

        /// <summary>Shows the loading screen for this match without leaving (screenshots).</summary>
        public void ShowLoadingPreview()
        {
            Showing = Screen.Leaving;
            ShowLoading(LoadingScreen.ForMatch(this, layout, seed, playerFaction, rivalFaction, null));
        }

        void ShowLoading(LoadingScreen.Info info)
        {
            CloseCampaign();
            side.AddToClassList("hidden");
            caption.AddToClassList("hidden");
            center.RemoveFromClassList("hidden");
            center.Clear();
            center.AddToClassList("fe-center--solid");
            LoadingScreen.Build(center, info);
            FrontendArt.Skin(center);
            FadeCenter();
            nav.Reset();
        }

        // Shows the loading screen, lets it settle a moment, then loads the match scene.
        void Leave(System.Action go, LoadingScreen.Info info)
        {
            if (Showing == Screen.Leaving) return;
            Showing = Screen.Leaving;
            MenuSounds.Open();
            ShowLoading(info);
            StartCoroutine(After(go));
        }

        static IEnumerator After(System.Action go)
        {
            // Long enough to read the objective in a player; two frames in tests and batch runs.
            float until = Time.realtimeSinceStartup + (Application.isBatchMode ? 0f : 1.1f);
            yield return null;
            yield return null;
            while (Time.realtimeSinceStartup < until) yield return null;
            go();
        }
    }
}
