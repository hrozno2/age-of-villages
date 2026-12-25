using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The front end (MainMenu scene, the first in the build), over the dusk town of <see cref="MenuShot"/>. The title
    /// has the drawn wordmark and a short menu: Continue (the newest save that still loads), Campaign (a seam:
    /// <see cref="ICampaignScreen"/>), Skirmish, Settings and Quit, with Tutorial and Load under it. Skirmish is one
    /// screen (MainMenu.Skirmish.cs): the ground, the flags and the posse, a seed with a die, and Ride out, which shows
    /// the loading screen (<see cref="LoadingScreen"/>) and starts the match. Screens fade in; buttons tick and click
    /// (<see cref="AudioEngine"/>); arrows, Tab, Enter, Esc and a gamepad move a focus ring (<see cref="MenuNav"/>).
    /// The first Skirmish offers the tutorial once. The look is Frontend.uss.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class MainMenu : MonoBehaviour
    {
        /// <summary>Maps and Team are the skirmish screen with the ground or the posse in front.</summary>
        public enum Screen { Title, Load, Settings, Maps, Team, Offer, Leaving, Campaign, Lan, Lessons, Credits }

        UIDocument document;
        VisualElement root, side, center, fader;
        GameDefs defs;
        MenuText text;
        FrontendText fe;
        MenuNav nav;
        MenuTip tip;
        WikiPage wiki;
        ICampaignScreen campaign;
        /// <summary>The campaign screen while it is open (tests read it).</summary>
        public ICampaignScreen Campaign { get { return campaign; } }

        public Screen Showing { get; private set; }

        /// <summary>The focus ring (tests drive it).</summary>
        public MenuNav Nav { get { return nav; } }

        /// <summary>The hover card (tests and pictures open it).</summary>
        public MenuTip Tip { get { return tip; } }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            GameSettings.ApplyAll();
            SaveSlots.RemoveOldSkirmishes();
            try { defs = DefsLoader.Load(); } catch (System.Exception e) { Debug.LogWarning(e.Message); }
            text = MenuText.Load();
            fe = FrontendText.Load();
            seed = RandomSeed();
            LoadChoices();
        }

        void OnEnable() { Bind(); }

        void Start() { if (root == null) Bind(); }

        void OnDestroy()
        {
            ClearPreviews();
            UnhookLan();
            if (FrontendUi.Nav == nav) FrontendUi.Nav = null;
            if (MenuTip.Current == tip) MenuTip.Current = null;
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
            tip = new MenuTip(root);
            MenuTip.Current = tip;
            fader = MenuUi.Box("fe-fader", root, "fe-fader");
            fader.pickingMode = PickingMode.Ignore;
            FrontendArt.Skin(root);
            nav = new MenuNav(root);
            nav.Moved = tip.Follow;
            FrontendUi.Nav = nav;
            WikiPage.Open = ShowWiki;
            ShowTitle();
            if (MatchLaunch.OpenLessons) { MatchLaunch.OpenLessons = false; ShowLessons(); } // a lesson goes back to the list
            if (CampaignBattle.ReturnToCampaign && CampaignScreens.Factory != null) ShowCampaign(); // the campaign screen takes the flag
            // The scene opens from black.
            fader.AddToClassList("fe-fader--on");
            fader.schedule.Execute(() => fader.RemoveFromClassList("fe-fader--on")).StartingIn(60);
        }

        void Update()
        {
            if (root == null) return;
            Updates.Updater.Tick();
            if (GameKeys.Wiki.Pressed && !Typing) ShowWiki(null);
            if (wiki != null && !GameKeys.Listening && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { CloseWiki(); return; } // also out of the search field
            if (Showing != Screen.Leaving && nav != null && !GameKeys.Listening && nav.Tick()) Back();
        }

        /// <summary>Esc (or the pad's east button) goes back one screen: the posse to the ground, any other screen to the title.</summary>
        public void Back()
        {
            if (wiki != null) { CloseWiki(); return; }
            switch (Showing)
            {
                case Screen.Team: PrevStep(); break;
                case Screen.Lan: LeaveLan(); break;
                case Screen.Campaign when Campaign is CampaignScreen marching && marching.TakesBack(): return; // Esc skips the marches on show
                case Screen.Load: case Screen.Settings: case Screen.Maps: case Screen.Offer: case Screen.Campaign: case Screen.Lessons: case Screen.Credits:
                    ShowTitle(); break;
                default: return;
            }
            Sfx.Play(Sound.UiClose);
        }

        // ---------------- Title ----------------

        public void ShowTitle()
        {
            CloseCampaign();
            Showing = Screen.Title;
            side.RemoveFromClassList("hidden");
            center.AddToClassList("hidden");
            side.Clear();
            side.Add(new Wordmark("Age of", "Villages"));

            var board = MenuUi.Box("fe-board", side, "menu-board");
            Wood.Nail(board, false); // planks only: the buttons are the content
            var list = MenuUi.Box("fe-items", board, "fe-items");
            string newest = MatchLaunch.Newest(out string reason);
            // The one big button: the tutorial until it was played to its end once, then the last match, then a new one.
            bool learn = PlayerPrefs.GetInt(GameSettings.TutorialDoneKey, 0) == 0;
            if (learn) list.Add(FrontendUi.Button("menu-tutorial", "Learn to play", StartGuided, true, "fe-item"));
            var cont = FrontendUi.Button("menu-continue", "Continue", ContinueSave, !learn && newest != null, "fe-item");
            cont.SetEnabled(newest != null);
            list.Add(cont);
            MenuUi.Text(newest != null ? MatchLaunch.Describe(newest).Where : reason, "menu-hint fe-item__hint", list, "menu-continue-reason");
            if (SaveSlots.Failed) MenuUi.Text(SaveSlots.FailedNote, "menu-hint fe-item__hint", list, "menu-save-failed");
            if (SaveSlots.Removed) MenuUi.Text(SaveSlots.RemovedNote, "menu-hint fe-item__hint", list, "menu-saves-removed");
            // Grey until a real campaign screen is plugged in (CampaignScreens.Factory); the placeholder is not a mode to play.
            var camp = FrontendUi.Button("menu-campaign", "Campaign", ShowCampaign, false, "fe-item");
            camp.SetEnabled(CampaignScreens.Factory != null);
            list.Add(camp);
            if (CampaignScreens.Factory == null) MenuUi.Text("Not built yet", "menu-hint fe-item__hint", list, "menu-campaign-reason");
            list.Add(FrontendUi.Button("menu-new", "Play", NewGame, !learn && newest == null, "fe-item"));
            list.Add(FrontendUi.Button("menu-settings", "Settings", ShowSettings, false, "fe-item"));
            list.Add(FrontendUi.Button("menu-quit", "Quit", MatchLaunch.Quit, false, "fe-item"));
            // The smaller things, two a row under the board's rule.
            var links = MenuUi.Box("fe-links", board);
            links.Add(FrontendUi.Button("menu-tutorial", "Tutorial", StartGuided, false, "fe-link")); // the guided match; the old lessons are off the menu
            links.Add(FrontendUi.Button("menu-help", "Wiki", () => ShowWiki(null), false, "fe-link"));
            links.Add(FrontendUi.Button("menu-load", "Load a save", ShowLoad, false, "fe-link"));
            links.Add(FrontendUi.Button("menu-lan", "Join a LAN game", ShowLanJoin, false, "fe-link"));
            links.Add(FrontendUi.Button("menu-bug", "Report a bug", () => BugReport.Open(null), false, "fe-link fe-link--wide"));
            var gap = MenuUi.Box("menu-grow", side);
            gap.pickingMode = PickingMode.Ignore;
            // The foot: the version, with room beside it for one small line about updates.
            var foot = MenuUi.Box("fe-versionrow", side, "menu-version-row");
            foot.pickingMode = PickingMode.Ignore;
            UpdateLine(foot);
            foot.Add(FrontendUi.Button("menu-credits", "Credits and AI use", () => ShowCredits(), false, "fe-link fe-link--foot"));
            FrontendUi.FadeIn(side);
            nav.Reset();
        }

        // The version, or how an update is coming along, with one link when there is something to press.
        static void UpdateLine(VisualElement parent)
        {
            Updates.Updater.MenuOpened();
            var row = MenuUi.Box("fe-update", parent, "menu-update");
            var line = MenuUi.Text("", "fe-version fe-update__line", row, "menu-update-line");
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
            CloseCampaign();
            side.AddToClassList("hidden");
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
            var card = OpenCenter("fe-sheet fe-load", "menu-load-card");
            FrontendArt.Trim(card);
            Head(card, "Load a save", null);
            card.Add(new SaveList("menu-load-", (name, words, click) => FrontendUi.Button(name, words, click, false),
                save => Leave(() => MatchLaunch.StartLoad(save.Slot), LoadingScreen.ForSave(this, save.Text))));
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("menu-load-back", "Back", ShowTitle, true));
            FrontendArt.Skin(card);
        }

        // ---------------- Credits ----------------

        /// <summary>Whose work is in the game, and how AI was used to make it (Resources/Credits/*.md, the same texts the
        /// project page shows). A line starting with # is a heading.</summary>
        public void ShowCredits(bool ai = false)
        {
            Showing = Screen.Credits;
            var card = OpenCenter("fe-sheet fe-credits", "menu-credits-card");
            FrontendArt.Trim(card);
            Head(card, ai ? "How AI was used" : "Credits", null);
            var page = new ScrollView(ScrollViewMode.Vertical) { name = "menu-credits-text" };
            page.AddToClassList("fe-credits__page");
            card.Add(page);
            var text = Resources.Load<TextAsset>(ai ? "Credits/ai-use" : "Credits/credits");
            bool first = true;
            foreach (var raw in (text != null ? text.text : "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                bool head = line[0] == '#';
                if (!(head && first && ai)) MenuUi.Text(head ? line.Substring(1).Trim() : line, head ? "fe-credits__head" : "fe-credits__line", page); // the AI page's first heading is its title
                first = false;
            }
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("menu-credits-other", ai ? "Credits" : "How AI was used", () => ShowCredits(!ai), false));
            foot.Add(FrontendUi.Button("menu-credits-back", "Back", ShowTitle, true));
            FrontendArt.Skin(card);
        }

        // ---------------- Settings ----------------

        public void ShowSettings()
        {
            Showing = Screen.Settings;
            var card = OpenCenter("fe-sheet fe-settings", "menu-settings-card");
            FrontendArt.Trim(card);
            Head(card, "Settings", null);
            SettingsPanel.Build(card, ShowTitle, () => ShowWiki(WikiBook.Keys));
            card.Query<Button>().ForEach(b => b.AddToClassList("fe-button"));
            FrontendArt.Skin(card);
        }

        /// <summary>The wiki over whatever is on, open at a page (null: the first); closing it leaves that as it was.</summary>
        public void ShowWiki(string page)
        {
            if (wiki != null || Showing == Screen.Leaving) return;
            root.Add(wiki = new WikiPage(null, page, CloseWiki));
            nav.Reset("wiki-close");
        }

        void CloseWiki()
        {
            wiki.RemoveFromHierarchy();
            wiki = null;
            nav.Reset();
        }

        bool Typing { get { return root.panel != null && root.panel.focusController.focusedElement is TextField; } }

        static VisualElement Head(VisualElement card, string title, string sub)
        {
            var head = MenuUi.Box("fe-head", card);
            var words = MenuUi.Box("fe-head__words", head);
            MenuUi.Text(title, "fe-heading", words);
            if (!string.IsNullOrEmpty(sub)) MenuUi.Text(sub, "fe-heading__sub", words);
            return head;
        }

        // ---------------- Tutorial offer ----------------

        /// <summary>The title's Play: the tutorial offer the first time, then the skirmish screen.</summary>
        public void NewGame()
        {
            if (PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey, 0) == 0) { ShowOffer(); return; }
            ShowMaps();
        }

        void ShowOffer()
        {
            Showing = Screen.Offer;
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var card = OpenCenter("fe-sheet menu-offer", "menu-offer");
            FrontendArt.Trim(card);
            Head(card, "First time in town?", null);
            MenuUi.Text("Play a real match against an easy town. The deputy tells you one thing at a time, when it comes up; skip the tips whenever you like.", "fe-body", card);
            var row = MenuUi.Box("menu-row menu-row--end", card);
            row.Add(FrontendUi.Button("offer-no", "No thanks", ShowMaps, false));
            row.Add(FrontendUi.Button("offer-yes", "Learn to play", StartGuided, true));
            FrontendArt.Skin(card);
        }

        /// <summary>The title's Continue: loads the newest save that still loads (nothing when there is none).</summary>
        public void ContinueSave()
        {
            string newest = MatchLaunch.Newest(out _);
            if (newest != null) Leave(() => MatchLaunch.StartLoad(newest), LoadingScreen.ForSave(this, MatchLaunch.Describe(newest).Text));
        }

        // ---------------- Leaving ----------------

        /// <summary>Shows the loading screen for this match without leaving (screenshots).</summary>
        public void ShowLoadingPreview()
        {
            Showing = Screen.Leaving;
            ShowLoading(LoadingScreen.ForMatch(this, layout, seed, new SkirmishSetup { PlayerBanner = BannerName, PlayerLogo = bannerLogo, RivalBanner = RivalBanner, RivalLogo = RivalLogo }, null));
        }

        void ShowLoading(LoadingScreen.Info info)
        {
            CloseCampaign();
            side.AddToClassList("hidden");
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
