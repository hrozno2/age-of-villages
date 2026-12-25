using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The core game's screen (owner, 23 Dec): the top middle row, the stocks in the corner, the heroes as squares over the
    // minimap with one message list over them, and one bottom bar with everything else. Pictures of the start and of a
    // busy late moment (a building chosen, warnings in the list) from the same camera at 1366x768 and 1920x1080, named
    // core-hud-<moment>-<AOV_SHOT_TAG or "after">-<size>.png in AOV_HOUSERULES_SHOTS (or ~/.cache/age-of-villages/houserules-shots).
    public class CoreHudTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();
        bool inputChanged;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        [SetUp]
        public void ForgetSetupPicks()
        {
            kept.Clear();
            foreach (var key in SetupKeys) { if (PlayerPrefs.HasKey(key)) kept[key] = PlayerPrefs.GetString(key); PlayerPrefs.DeleteKey(key); }
        }

        [TearDown]
        public void PutThingsBack()
        {
            foreach (var key in SetupKeys)
                if (kept.TryGetValue(key, out string was)) PlayerPrefs.SetString(key, was); else PlayerPrefs.DeleteKey(key);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            if (inputChanged)
            {
                InputSystem.settings.backgroundBehavior = keptBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
                inputChanged = false;
            }
        }

        // The pointer over the bottom bar's empty middle, where nothing shows a hover card (the same in every picture).
        IEnumerator PointerAside()
        {
            if (!inputChanged)
            {
                var st = InputSystem.settings;
                keptBackground = st.backgroundBehavior; keptEditor = st.editorInputBehaviorInPlayMode;
                st.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                st.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                inputChanged = true;
            }
            var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
            if (!mouse.enabled) InputSystem.EnableDevice(mouse);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * 0.62f, Screen.height * 0.03f) });
            yield return null; yield return null;
        }

        static string Folder
        {
            get
            {
                var f = System.Environment.GetEnvironmentVariable("AOV_HOUSERULES_SHOTS");
                return !string.IsNullOrEmpty(f) ? f : Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/houserules-shots");
            }
        }

        static string Tag { get { var t = System.Environment.GetEnvironmentVariable("AOV_SHOT_TAG"); return string.IsNullOrEmpty(t) ? "after" : t; } }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheCoreGameScreenHasThreePlacesForItsParts()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
            yield return SimWait.Ticks(runner, 30);
            rig.LookAt(hall, 26f);
            yield return PointerAside();
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-early-" + Tag, 1366, 768);
            yield return Shot(hudDoc, "core-hud-early-" + Tag, 1920, 1080);
            if (Tag != "before") Layout(hud, s, d);

            // Late and busy: a soldier building chosen, warnings coming in.
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(6000);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 3);
            var post = s.HouseRules.Posts.First(p => s.Buildings.Any(b => b.Id == p.Building && b.Owner == me && b.Complete));
            var home = s.Buildings.First(b => b.Id == post.Building);
            EventFeed.Post(NewsKind.Red, "test:south", "Your south tower is under attack", "Look", () => MatchNews.Look(hall), "icon-i-tower");
            EventFeed.Post(NewsKind.Red, "test:wagon", "Supply wagon lost", null, null, "icon-i-alert");
            EventFeed.Post(NewsKind.Brass, "test:gen", "A supply wagon waits at the Depot: no trail is free for it", "Depot", () => { }, "icon-i-alert");
            Click(hud.Root.Q<Button>("trail-all-0"));
            Object.FindAnyObjectByType<PlacementController>().Select(home.Id);
            rig.LookAt(hall, 26f);
            for (int f = 0; f < 30; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-late-" + Tag, 1366, 768);
            yield return Shot(hudDoc, "core-hud-late-" + Tag, 1920, 1080);
            if (Tag != "before")
            {
                Assert.GreaterOrEqual(EventFeed.Current.Count, 3, "the log keeps what was said");
                Assert.IsTrue(hud.Root.Q("event-feed").Query<Button>(className: "news__do").ToList().Any(b => !b.ClassListContains("hidden") && b.text == "Look"), "a line keeps its button");
                Assert.IsTrue(HudOverlapTest.Shown(hud.Root.Q(StreamControls.StripName)), "the trail block stays beside a building's card");
                var trail = hud.Root.Q<Button>("trail-all-0");
                Assert.IsTrue(trail.ClassListContains("current"), "the chosen trail is marked");
                Assert.Greater(trail.resolvedStyle.backgroundColor.grayscale, trail.Q<Label>("trail-count-0").resolvedStyle.color.grayscale + 0.4f, "its count can be read on it");
                var dock = hud.Root.Q("build-dock").worldBound; var team = hud.Root.Q("team-column").worldBound;
                Debug.Log("core hud late: dock " + dock + " heroes " + team + " feed " + hud.Root.Q("event-feed").worldBound);
            }
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            for (int f = 0; f < 10; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-build-" + Tag, 1366, 768);
            hud.BuildBar.SelectTab(2);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-military-" + Tag, 1920, 1080);
            hud.BuildBar.SelectTab(3);
            for (int f = 0; f < 20; f++) yield return null;
            yield return Shot(hudDoc, "core-hud-support-" + Tag, 1366, 768);
        }

        // The 16 shared buildings (owner, 25 December): every tab of the bar for the humans with a play style picked,
        // and the town board where the towers and the town wall are improved.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheBuildBarHoldsTheSixteenKindsInFourTabs()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Layout = MapLayout.Badlands, Seed = 3, HouseRules = "stream" });
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var style = BuildBoard.Rules(d).builds.First(b => string.IsNullOrEmpty(b.race) || b.race == "human");
            runner.Enqueue(new PickBuild { Player = me, Build = BuildBoard.Rules(d).builds.IndexOf(style) });
            s.Tech.Players[me].HallTier = 3;
            s.Players[me].Wood = s.Players[me].Gold = 2000000;
            yield return SimWait.Ticks(runner, 10);
            BuildBoardHud.SetOpen(false);
            yield return PointerAside();
            var shown = new List<string>();
            var tabs = new[] { "town", "economy", "military", "support" };
            for (int t = 0; t < tabs.Length; t++)
            {
                hud.BuildBar.SelectTab(t);
                for (int f = 0; f < 20; f++) yield return null;
                shown.AddRange(d.buildings.Select(b => b.id).Where(id => hud.Root.Q("build-" + id) != null && HudOverlapTest.Shown(hud.Root.Q("build-" + id))));
                yield return Shot(hudDoc, "sixteen-" + (t + 1) + "-" + tabs[t], 1366, 768);
                yield return Shot(hudDoc, "sixteen-" + (t + 1) + "-" + tabs[t], 1920, 1080);
            }
            Assert.IsNull(hud.Root.Q("build-tab-defence"), "no tab for the Watchtower alone");
            CollectionAssert.AreEquivalent(d.houseRules.stream.buildings.Concat(style.buildings), shown, "every kind stands in one tab, and nothing else");
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 12; f++) yield return null;
            var upgrades = hud.Root.Q<Button>("board-tab-upgrades");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = upgrades; upgrades.SendEvent(e); }
            for (int f = 0; f < 12; f++) yield return null;
            yield return Shot(hudDoc, "sixteen-5-upgrades", 1366, 768);
            yield return Shot(hudDoc, "sixteen-5-upgrades", 1920, 1080);
            StreamBoard.SetOpen(false);
        }

        // Three places and nothing else: the squares over the minimap, the list over them, the trails in the bottom bar.
        // Owner, 23 Dec: tips came seconds after the start and one on another. Now: none in the first minute, then one
        // every 45 s at most; warnings always; the Tips setting turns them off.
        [UnityTest, Timeout(300000)]
        public IEnumerator TipsWaitAMinuteAndSpaceOut()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            bool tipsWere = GameSettings.Tips;
            GameSettings.SetTips(true);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            yield return SimWait.Ticks(runner, 30);
            try
            {
                Assert.IsFalse(EventFeed.Post(NewsKind.Brass, "test:early", "A tip at the start"), "no tip in the first minute");
                Assert.IsTrue(EventFeed.Post(NewsKind.Red, "test:red", "Your town is under attack"), "a warning comes at once");
                runner.DebugFastForward(QuietTicks());
                bool said = false;
                for (int i = 0; i < 60 && !said; i++) { said = EventFeed.Post(NewsKind.Brass, "test:one", "A tip after the first minute"); if (!said) runner.DebugFastForward(10); }
                Assert.IsTrue(said, "a tip once the minute is over");
                Assert.IsFalse(EventFeed.Post(NewsKind.Brass, "test:two", "Another tip at once"), "the next one waits");
                Assert.IsFalse(EventFeed.Post(NewsKind.Grey, "test:three", "And a grey one"), "grey too");
                GameSettings.SetTips(false);
                runner.DebugFastForward(EventFeed.AdviceGapSeconds * 10 + 10);
                Assert.IsFalse(EventFeed.Post(NewsKind.Brass, "test:off", "A tip with tips off"), "tips off: none");
                Assert.IsTrue(EventFeed.Post(NewsKind.Red, "test:red2", "Your south tower is under attack"), "warnings still come");
            }
            finally { GameSettings.SetTips(tipsWere); }
        }

        // The build board (owner, 24 Dec: "dont open the board up yourself, just have its icon glow"): the Build button
        // glows from the start and nothing opens by itself; a click opens the board, which fits the screen and no more of
        // it than the town board; a pick sends its command and the glow goes off; the town wears its build. Pictures:
        // build-board-bar, build-board-open, build-board-town-before/after (the same camera), build-board-their-town.
        [UnityTest, Timeout(400000)]
        public IEnumerator TheBuildButtonGlowsAndOnlyAClickOpensTheBoard()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            FogOfWar.Force = false; // both towns in the pictures
            try
            {
                yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
                yield return null; yield return null;
                var menu = Object.FindAnyObjectByType<MainMenu>();
                menu.NewGame();
                yield return null;
                menu.PickMap(MapLayout.Badlands);
                yield return null; yield return null;
                menu.StartMatch();
                MatchRunner runner = null;
                float giveUp = Time.realtimeSinceStartup + 60f;
                while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
                var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer, them = 1 - me;
                var hud = Object.FindAnyObjectByType<HudController>();
                var hudDoc = hud.GetComponent<UIDocument>();
                var rig = Object.FindAnyObjectByType<RtsCamera>();
                Assert.IsTrue(BuildBoard.On(s, d), "the core game plays the build board");
                yield return SimWait.Ticks(runner, 30);
                yield return PointerAside();
                var button = hud.Root.Q<Button>(BuildBoardHud.ButtonName);
                var window = hud.Root.Q(BuildBoardHud.WindowName);
                Assert.IsTrue(HudOverlapTest.Shown(button), "the Build button is on the bottom bar");
                Assert.IsNotNull(hud.Root.Q("build-dock").Q(BuildBoardHud.ButtonName), "in the bottom bar");
                Assert.IsTrue(button.ClassListContains(BuildBoardHud.ReadyClass), "it glows: the build waits");
                runner.DebugFastForward(300);
                for (int f = 0; f < 10; f++) yield return null;
                Assert.IsFalse(BuildBoardHud.Open, "the board never opens by itself");
                Assert.IsFalse(HudOverlapTest.Shown(window));
                Assert.IsTrue(button.ClassListContains(BuildBoardHud.ReadyClass), "still glowing");
                for (int f = 0; f < 120 && !button.ClassListContains(BuildBoardHud.BrightClass); f++) yield return null;
                yield return Shot(hudDoc, "build-board-bar-" + Tag, 1366, 768);

                // The enemy's bot picks at once; ours is another, so the two towns differ.
                for (int i = 0; i < 50 && BuildBoard.BuildOf(s, them) < 0; i++) yield return SimWait.Ticks(runner, 5);
                int theirs = BuildBoard.BuildOf(s, them);
                Assert.GreaterOrEqual(theirs, 0, "the bot picked its build");
                int build = Enumerable.Range(0, BuildBoard.Rules(d).builds.Count).First(i => i != theirs && BuildBoard.Offers(s, d, me, i));
                var hall = WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me]));
                rig.LookAt(hall, 18f);
                for (int f = 0; f < 30; f++) yield return null;
                yield return Shot(hudDoc, "build-board-town-before-" + Tag, 1366, 768);

                Click(button);
                for (int f = 0; f < 4; f++) yield return null;
                Assert.IsTrue(BuildBoardHud.Open, "a click opens it");
                Assert.IsTrue(HudOverlapTest.Shown(window));
                Assert.IsFalse(HudOverlapTest.Shown(hud.Root.Q("build-board-town-" + build + "-0").Q<Label>(className: "bb-option__tag")), "no tag on what waits: the heading over it says when");
                yield return Fits(hudDoc, window, 1366, 768);
                yield return Fits(hudDoc, window, 1920, 1080);
                runner.Paused = true;
                yield return Shot(hudDoc, "build-board-open-" + Tag, 1366, 768);
                yield return Shot(hudDoc, "build-board-open-" + Tag, 1920, 1080);
                runner.Paused = false;

                Click(hud.Root.Q<Button>("build-board-build-" + build));
                yield return SimWait.Ticks(runner, 3);
                for (int f = 0; f < 3; f++) yield return null;
                Assert.AreEqual(build, BuildBoard.BuildOf(s, me), "the click sent the pick");
                Assert.AreEqual(BoardChoice.None, BuildBoard.Open(s, d, me));
                Assert.IsFalse(button.ClassListContains(BuildBoardHud.ReadyClass), "the glow is off");
                Assert.IsTrue(hud.Root.Q("build-board-col-" + build).ClassListContains("bb-col--chosen"), "the chosen build is marked");
                string name = BuildBoard.Rules(d).builds[build].name;
                Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains(name)), "the log says the pick");
                Assert.IsTrue(Enumerable.Range(0, EventFeed.Current.Count).Any(i => EventFeed.Current.TextOf(i).Contains("The enemy plays " + BuildBoard.Rules(d).builds[theirs].name)), "and theirs");
                Click(button);
                for (int f = 0; f < 3; f++) yield return null;
                Assert.IsFalse(BuildBoardHud.Open, "the button closes it again");

                // The town wears its build: every model made again in the build's look.
                var views = Object.FindAnyObjectByType<BuildingViews>();
                var hallB = s.Buildings.First(x => x.Owner == me && d.buildings[x.Def].id == AgeOfVillages.Sim.Placement.TownHallId);
                string look = BuildBoard.Look(s, d, me);
                BuildingView hv = null;
                for (int f = 0; f < 600 && !(views.TryGetAny(hallB.Id, out hv) && hv != null && hv.BoardLook == look); f++) yield return null;
                Assert.AreEqual(look, hv != null ? hv.BoardLook : null, "the hall is made again in its look");
                for (int f = 0; f < 120; f++) yield return null;
                rig.LookAt(hall, 18f);
                for (int f = 0; f < 30; f++) yield return null;
                yield return Shot(hudDoc, "build-board-town-after-" + Tag, 1366, 768);
                rig.LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[them])), 18f);
                for (int f = 0; f < 60; f++) yield return null;
                yield return Shot(hudDoc, "build-board-their-town-" + Tag, 1366, 768);
                Debug.Log("build board: ours " + name + " (" + look + "), theirs " + BuildBoard.Rules(d).builds[theirs].name + " (" + BuildBoard.Look(s, d, them) + ")");
            }
            finally { FogOfWar.Force = false; } // as FogOffForOtherTests leaves it
        }

        public static void Click(Button b)
        {
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        // The panel laid out at this size: the element inside the screen and no bigger than the town board's place.
        // A core-game match on Badlands from the menu, as a player starts one.
        public static IEnumerator StartCoreGame()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            yield return null; yield return null;
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the match started");
            Assert.IsTrue(AgeOfVillages.Sim.Stream.On(runner.Match.State), "the core game");
        }

        // Owner, 24 Dec: "lets cut morale alltogether." No morale row, no Praise or Flame in the core game, and none of the old
        // game's team comp and Town plan.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCoreGameShowsNoMorale()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            yield return SimWait.Ticks(runner, 30);
            AdvancedStats.Current.SetOpen(true);
            yield return null; yield return null;
            var strip = root.Q("chat-strip");
            if (strip != null) Assert.AreEqual(DisplayStyle.None, strip.resolvedStyle.display, "no morale row");
            foreach (var name in new[] { "chat-praise", "chat-flame", "chat-morale", "comp-panel", TownPlanPanel.ToggleName })
            {
                var e = root.Q(name);
                Assert.IsTrue(e == null || !HudOverlapTest.Shown(e), name + " is not shown");
            }
            AdvancedStats.Current.SetOpen(false);
            Assert.AreEqual(0, MoraleSystem.TeamMorale(runner.Match.State, runner.HumanPlayer));
        }

        // Owner, 24 Dec: "cut workers by hand, only keep a small system where a player marks a building as priority".
        // The selected building's card has no − + Fill Empty Auto, only Priority, which marks it and puts a star over it.
        [UnityTest, Timeout(300000)]
        public IEnumerator ABuildingsCardHasPriorityInsteadOfWorkersByHand()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement;
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            runner.DebugBotPlaysHuman = true;
            Building b = null;
            for (int i = 0; i < 60 && b == null; i++)
            {
                runner.DebugFastForward(100);
                yield return null;
                b = s.Buildings.FirstOrDefault(x => x.Owner == me && x.Complete && d.buildings[x.Def].workers > 0 && x.Id != (ShopSystem.BuildingOf(s, me) != null ? ShopSystem.BuildingOf(s, me).Id : -1));
            }
            runner.DebugBotPlaysHuman = false;
            Assert.IsNotNull(b, "a finished workplace");
            Object.FindAnyObjectByType<PlacementController>().Select(b.Id);
            yield return null; yield return null; yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("info-workers-panel")), "the workers row shows");
            foreach (var name in new[] { "workers-minus", "workers-plus", "workers-fill", "workers-empty", "workers-auto" })
                Assert.IsNull(root.Q(name), name + " is gone");
            var priority = root.Q<Button>("workers-priority");
            Assert.IsTrue(HudOverlapTest.Shown(priority), "the Priority toggle shows");
            Assert.IsFalse(b.Priority);
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = priority; priority.SendEvent(submit); }
            yield return SimWait.Ticks(runner, 3);
            yield return null; yield return null;
            Assert.IsTrue(b.Priority, "the click marks it");
            StringAssert.Contains("★", priority.text);
            Assert.GreaterOrEqual(PriorityMarks.Shown, 1, "a star over it in the world");
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = priority; priority.SendEvent(submit); }
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(b.Priority, "a second click clears it");
        }

        // A camp's card says what it brings in, and its hover how that comes about. Picture: core-camp-card.
        [UnityTest, Timeout(300000)]
        public IEnumerator ACampsCardSaysWhatItBringsIn()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hudDoc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var root = hudDoc.rootVisualElement;
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            runner.DebugBotPlaysHuman = true;
            Building camp = null;
            for (int i = 0; i < 60 && camp == null; i++)
            {
                runner.DebugFastForward(100);
                yield return null;
                camp = s.Buildings.FirstOrDefault(b => b.Owner == me && Gathering.CampResource(d, b.Def) == Resource.Wood && Gathering.PerMinute(s, d, b) > 0);
            }
            runner.DebugBotPlaysHuman = false;
            Assert.IsNotNull(camp, "a Lumber camp with people at work");
            Object.FindAnyObjectByType<PlacementController>().Select(camp.Id);
            yield return SimWait.Ticks(runner, 6);
            yield return PointerAside();
            yield return Shot(hudDoc, "core-camp-card-" + Tag, 1366, 768);
            var made = root.Q<Label>("info-output");
            Assert.IsTrue(HudOverlapTest.Shown(made), "the card says what the camp brings in");
            StringAssert.IsMatch("^[1-9][0-9]* wood/min$", made.text);
            using (var enter = PointerEnterEvent.GetPooled()) { enter.target = made.parent; made.parent.SendEvent(enter); }
            for (float until = Time.realtimeSinceStartup + 2f; !HoverCard.Open && Time.realtimeSinceStartup < until;) yield return null;
            Assert.IsTrue(HoverCard.Open, "and why, on hover");
            StringAssert.Contains("Haulers", HoverCard.Shown.AllText());
            StringAssert.Contains("of its wood is left", HoverCard.Shown.AllText());
            yield return Shot(hudDoc, "core-camp-hover-" + Tag, 1366, 768);
            HoverCard.Hide();
        }

        static IEnumerator Fits(UIDocument doc, VisualElement e, int w, int h)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            for (int f = 0; f < 6; f++) yield return null;
            var screen = e.panel.visualTree.layout;
            var r = e.worldBound;
            Debug.Log("build board at " + w + "x" + h + ": " + r + " in " + screen);
            Assert.IsTrue(r.xMin >= -0.5f && r.yMin >= -0.5f && r.xMax <= screen.width + 0.5f && r.yMax <= screen.height + 0.5f, "the board " + r + " fits the screen " + screen);
            Assert.LessOrEqual(r.yMax, e.panel.visualTree.Q("build-dock").worldBound.yMin + 1f, "over the bottom bar, not on it");
            var col = e.Q(className: "build-board__scroll").worldBound; var perks = e.Q("build-board-perks").worldBound;
            Assert.LessOrEqual(col.yMax, perks.yMin + 1f, "the builds stand over the perks, not under them");
            Assert.LessOrEqual(perks.yMax, r.yMax + 1f, "the perks inside the board");
            settings.targetTexture = null;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        // The small signs over buildings and the feast under the food, on the game's own screen (a picture taken at
        // another size than the screen's has the signs off to the side): a sign's place is where the camera shows its
        // building. A hero picked while it is down shows its own health.
        [UnityTest, Timeout(200000)]
        public IEnumerator SignsStandOverTheirBuildingsAndTheFeastUnderTheFood()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; int me = runner.HumanPlayer;
            var root = Object.FindAnyObjectByType<HudController>().Root;
            yield return SimWait.Ticks(runner, 20);
            var cam = Camera.main;
            var screen = root.panel.visualTree.layout;
            foreach (var b in s.Buildings.Where(x => x.Owner == me))
            {
                var at = WorldSpace.FromMilli(Geo.TileCenter(b.Origin));
                var sees = cam.WorldToViewportPoint(at);
                var sign = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, at, cam);
                Assert.AreEqual(sees.x * screen.width, sign.x, 2f, "across");
                Assert.AreEqual((1f - sees.y) * screen.height, sign.y, 2f, "down");
            }
            PointAt(root, root.Q("bar-trade-food").parent.worldBound.center);
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("bar-trade-food").resolvedStyle.display, "the feast opens under the food");
            PointAt(root, new Vector2(screen.width * 0.62f, screen.height * 0.97f)); // off the stocks: the next test would find the pointer resting there
            yield return PointerAside();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            var down = Teams.At(s, me, 1);
            HeroSystem.HeroUnit(s, down).Hp = 0;
            yield return SimWait.Ticks(runner, 3);
            Assert.IsNull(HeroSystem.HeroUnit(s, down));
            panel.Select(1);
            yield return null; yield return null;
            Assert.AreEqual("0 / " + runner.Match.Defs.heroes[down.Def].unit.hp, root.Q<Label>("hero-hp").text);
            Click(root.Q<Button>("roster-path-1"));
            yield return null;
            Assert.IsTrue(BuildBoardHud.Open, "the card's build row opens the build board");
            BuildBoardHud.SetOpen(false);
        }

        // Surplus pays by itself (owner's playtest, 24 Dec): no buttons to trade, repair or move people by hand, and a price
        // the gold does not cover says what pays the rest.
        [UnityTest, Timeout(300000)]
        public IEnumerator APriceTheGoldDoesNotCoverIsPaidInFood()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var doc = hud.GetComponent<UIDocument>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var p = s.Players[me];
            int marketDef = DefIndex.Building(d, MarketSystem.MarketId);
            p.Wood = p.Gold = 2000 * 1000; // direct test write: the town can pay
            Building market = null;
            yield return BuySectionTest.Build(runner, MarketSystem.MarketId, b => market = b, b => b.Complete && b.Workers > 0);
            Object.FindAnyObjectByType<PlacementController>().Select(market.Id);
            runner.Paused = true;
            int def = DefIndex.Building(d, "watchtower");
            FactionSystem.BuildingCost(s, d, me, def, out int wood, out int gold);
            Assert.AreEqual(120, gold);
            p.Wood = 1200 * 1000; p.Food = 1500 * 1000; p.Gold = (gold - 90) * 1000; // direct test write: 90 gold short
            for (int f = 0; f < 10; f++) yield return null;
            PointAt(hud.Root, hud.Root.Q<Label>("food-value").worldBound.center);
            yield return Shot(doc, "chores-market-" + Tag, 1366, 768);
            PointAt(hud.Root, new Vector2(1f, 1f));
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            for (int f = 0; f < 10; f++) yield return null;
            HoverCard.Show(hud.Root.Q("build-buttons"), () => GameCards.ForBuilding(s, d, me, marketDef));
            yield return Shot(doc, "chores-market-card-" + Tag, 1366, 768);
            HoverCard.Show(hud.Root.Q("build-buttons"), () => GameCards.ForBuilding(s, d, me, def));
            yield return Shot(doc, "chores-price-" + Tag, 1366, 768);
            Assert.IsTrue(HoverCard.Open);
            if (Tag != "before")
            {
                foreach (var gone in new[] { "bar-buy-wood", "bar-sell-wood", "info-market", "workers-minus", "workers-plus", "workers-fill", "storage-max-gold" }) Assert.IsNull(hud.Root.Q(gone), gone);
                Assert.AreEqual("90 gold short: pays 693 food", HoverCard.Card.Q<Label>("hover-card-surplus").text);
                Assert.IsNull(HoverCard.Card.Q(className: "pn-price__amount--short"), "nothing in red: it can be paid");
                Assert.AreEqual("", HoverCard.Card.Q<Label>("hover-card-blocked").text);
            }
            HoverCard.Hide();
            runner.Paused = false;
        }

        public static void PointAt(VisualElement root, Vector2 at)
        {
            using (var e = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = at })) { e.target = root; root.SendEvent(e); }
        }

        // The owner's towers fell unnoticed: the first hit on one is in the news, with the button that goes there.
        [UnityTest, Timeout(200000)]
        public IEnumerator ATowerThatIsHitIsInTheNews()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            yield return SimWait.Ticks(runner, 20);
            var tower = s.Buildings.First(b => b.Owner == runner.HumanPlayer && d.buildings[b.Def].laneTier > 0 && d.buildings[b.Def].id != Placement.TownHallId);
            tower.Hp -= 10;
            yield return SimWait.Ticks(runner, 3);
            var line = Object.FindAnyObjectByType<HudController>().Root.Query(className: "news--log").ToList().First(r => r.Q<Label>(className: "news__text").text.EndsWith("tower is under attack"));
            Assert.AreEqual("Look", line.Q<Button>(className: "news__do").text);
        }

        // A choice that worked is seen once, over the town hall, then it is gone (coordinator, 24 Dec).
        [UnityTest, Timeout(300000)]
        public IEnumerator AChoiceThatWorkedShowsOnceOverTheHall()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            yield return SimWait.Ticks(runner, 20);
            Assert.IsEmpty(StrongerMarks.Shown, "nothing at the start");
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            yield return SimWait.Ticks(runner, 4);
            CollectionAssert.Contains(StrongerMarks.Shown, BuildBoard.Rules(d).builds[0].name, "the pick, over the hall");
            var beside = WorldSpace.TileCenter(s.Map.TownHalls[me]) + Vector3.right * 6f;
            StrongerMarks.Over(beside, "first"); StrongerMarks.Over(beside, "second");
            yield return null; yield return null;
            var seen = hud.Root.Query<Label>(className: "stronger-mark").Where(l => l.style.opacity.value > 0f).ToList().Select(l => l.text).ToList();
            CollectionAssert.Contains(seen, "first", "a mark over another place does not wait for the hall's");
            CollectionAssert.DoesNotContain(seen, "second", "one over the same place waits its turn");

            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(4000);
            runner.DebugBotPlaysHuman = false;
            s.Players[me].Wood = s.Players[me].Gold = 3000000;
            if (TownTech.HallTier(s, me) < 2) runner.Enqueue(new BuyHallTier { Player = me });
            for (int i = 0; i < 3000 && TownTech.HallTier(s, me) < 2; i++) runner.DebugFastForward(1);
            yield return SimWait.Ticks(runner, 20);
            s.Players[me].Wood = s.Players[me].Gold = 3000000;
            var home = s.Buildings.First(b => StreamOrders.SoldierBuildings(s, me).Contains(b.Id) && b.Complete && TownTech.CheckLevel(s, d, me, b.Id) == TechResult.Ok);
            int level = TownTech.Level(s, home);
            int unit = DefIndex.Unit(d, d.buildings[home.Def].unlocksUnit);
            int before = AgeOfVillages.Sim.Stream.Better(s, d, home, unit, "hp");
            for (int i = 0; i < 200 && StrongerMarks.Shown.Count > 0; i++) yield return null;
            runner.Enqueue(new BuyLevel { Player = me, BuildingId = home.Id });
            for (int i = 0; i < 1500 && TownTech.Level(s, home) == level; i++) runner.DebugFastForward(1);
            Assert.AreEqual(level + 1, TownTech.Level(s, home), "the building went up a level");
            Assert.Greater(AgeOfVillages.Sim.Stream.Better(s, d, home, unit, "hp"), before);
            s.HouseRules.Upgraded.Add(me * 1000);
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.TileCenter(s.Map.TownHalls[me]), 20f);
            yield return SimWait.Ticks(runner, 12);
            string words = HudController.Plural(d.units[unit].name) + " stronger";
            CollectionAssert.Contains(StrongerMarks.Shown, words);
            Assert.AreEqual(1, StrongerMarks.Shown.Count(w => w == d.houseRules.stream.upgrades[0].name), "and the towers' upgrade, once however many towers");
            runner.Paused = true;
            yield return ScreenShot(hud, "stronger");
            runner.Paused = false;
            float until = Time.time + 6f;
            while (Time.time < until && StrongerMarks.Shown.Contains(words)) yield return null;
            CollectionAssert.DoesNotContain(StrongerMarks.Shown, words, "gone again, and not said twice");
        }

        // Double speed is twice as many of the same ticks: the match comes out as it would have at normal speed.
        [UnityTest, Timeout(200000)]
        public IEnumerator DoubleSpeedPlaysTheSameMatch()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 20);
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var button = root.Q<Button>(MatchScreen.SpeedButton);
            Assert.IsTrue(HudOverlapTest.Shown(button));
            Assert.AreEqual(1, runner.Speed);
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            Click(button);
            yield return null;
            Assert.AreEqual(2, runner.Speed, "the button doubles it");
            Assert.IsTrue(button.ClassListContains("current"));
            int from = runner.Match.State.Tick; float at = Time.time;
            while (Time.time < at + 4f) yield return null;
            Assert.AreEqual(20f, (runner.Match.State.Tick - from) / (Time.time - at), 2f, "twenty ticks a second");
            runner.Paused = true;
            int tick = runner.Match.State.Tick;
            ulong fast = runner.Match.Checksum();
            Click(button);
            Assert.IsTrue(runner.Fast, "a held match keeps its speed");
            runner.Load(SaveSlots.Quick);
            yield return null;
            while (runner.IsLoading) yield return null;
            runner.Fast = false;
            runner.Paused = true;
            runner.DebugFastForward(tick - runner.Match.State.Tick);
            Assert.AreEqual(tick, runner.Match.State.Tick);
            Assert.AreEqual(fast, runner.Match.Checksum(), "the same match");
        }

        // The game's own screen as it is: the panel's signs over buildings stand right only at the screen's own size.
        static IEnumerator ScreenShot(HudController hud, string name)
        {
            yield return Shot(hud.GetComponent<UIDocument>(), name, Screen.width, Screen.height);
        }

        static int QuietTicks() { return EventFeed.QuietSeconds * 10; }

        static void Layout(HudController hud, MatchState s, GameDefs d)
        {
            var root = hud.Root;
            Assert.IsTrue(root.Q("hud").ClassListContains(CoreScreen.ClassName), "the core screen is on");
            var map = root.Q("minimap").worldBound; var team = root.Q("team-column").worldBound; var feed = root.Q("event-feed").worldBound;
            Debug.Log("core hud: minimap " + map + " heroes " + team + " feed " + feed + " dock " + root.Q("build-dock").worldBound);
            Assert.LessOrEqual(team.yMax, map.yMin + 1f, "the heroes stand over the minimap");
            Assert.Less(map.yMin - team.yMax, 24f, "just over it");
            Assert.LessOrEqual(feed.yMax, team.yMin + 1f, "the list stands over the heroes");
            Assert.LessOrEqual(root.Q(EventFeed.LogName).layout.height, 110f, "the list is five lines tall");
            Assert.LessOrEqual(root.Q("event-feed").layout.height, 180f, "and the next step under it at most four");
            Assert.LessOrEqual(feed.width, map.width + 8f, "no wider than the minimap");
            Assert.LessOrEqual(feed.xMax, map.xMax + 1f, "and over it");
            var log = root.Q<ScrollView>(EventFeed.LogName);
            float edge = log.contentViewport.worldBound.yMin;
            foreach (var line in log.Query(className: "news--log").ToList())
                Assert.IsFalse(line.worldBound.yMin < edge - 1f && line.worldBound.yMax > edge + 1f, "no line of the log is cut at its top edge");
            var bar = root.Q("build-buttons"); var shownButtons = bar.Children().Where(b => HudOverlapTest.Shown(b)).ToList();
            foreach (var b in shownButtons) Assert.LessOrEqual(b.worldBound.width, 118f, b.name + " is not stretched to fill the row");
            Assert.LessOrEqual(shownButtons.Last().worldBound.xMax, bar.worldBound.xMax + 1f, "and a full tab still fits");
            var t0 = root.Q("roster-tile-0").worldBound; var t1 = root.Q("roster-tile-1").worldBound;
            Assert.AreEqual(t0.y, t1.y, 1f, "the heroes side by side");
            var face = root.Q("roster-tile-0").Q(className: "portrait").worldBound;
            Assert.AreEqual(face.width, face.height, 3f, "a square face");
            Assert.Less(t0.width * 4f, team.width, "five small squares in the row");
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("roster-hp")), "each with its health");
            Assert.AreEqual("event-feed", root.Q(StreamHud.RowName).parent.name, "the next step stands under the list");
            foreach (var gone in new[] { "announce", "wave-section", GuideHud.PanelName })
            {
                var e = root.Q(gone);
                Assert.IsTrue(e == null || !HudOverlapTest.Shown(e), gone + " is not on the core screen");
            }
            var strip = root.Q(StreamControls.StripName);
            Assert.IsTrue(HudOverlapTest.Shown(strip), "the trail block");
            Assert.AreEqual("build-dock", strip.parent.name, "in the bottom bar");
            Assert.IsNotNull(strip.Q(MatchScreen.ToolsName), "with the small buttons that stood under the stocks");
            for (int l = 0; l < 4; l++) Assert.IsTrue(int.TryParse(root.Q<Label>("trail-count-" + l).text, out _), "trail button " + l + " shows its count");
            Assert.AreEqual(0, root.Q("build-bar").Query(className: BuildingPictures.PictureClass).ToList().Count, "no photographs on the build buttons");
            foreach (int def in hud.BuildBar.ButtonDefs)
            {
                string key = BuildingIcons.Key(d, def);
                Assert.IsTrue(DrawnIcon.Known(key), d.buildings[def].id + " has a glyph of its own (" + key + ")");
            }
            var keys = hud.BuildBar.ButtonDefs.Select(def => BuildingIcons.Key(d, def)).ToList();
            Assert.AreEqual(keys.Count, keys.Distinct().Count(), "one glyph per building: " + string.Join(", ", keys));
            for (int i = 0; i < d.buildings.Count; i++)
                if (AgeOfVillages.Sim.Stream.Offered(s, d, i)) Assert.AreNotEqual("building", BuildingIcons.Key(d, i), d.buildings[i].id + " has a glyph");
        }

        // Owner, 24 Dec, the five cuts: the hero's card has no stance and no focus, the weather line says one thing, the town
        // has no escort and no fortify button, and a fallen hero brings no replay while a fallen tower does. Pictures:
        // cuts-hero and cuts-weather.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheFiveCutsAreGoneFromTheScreen()
        {
            yield return StartCoreGame();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var hudDoc = hud.GetComponent<UIDocument>();
            var root = hudDoc.rootVisualElement;
            var s = runner.Match.State; int me = runner.HumanPlayer;
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[me])), 26f);
            hud.State.SetHero(true);
            yield return PointerAside();
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "cuts-hero-" + Tag, 1366, 768);
            hud.State.SetHero(false);
            runner.DebugFastForward(s.Weather.startTick - s.Tick + 2);
            for (int f = 0; f < 60; f++) yield return null;
            yield return Shot(hudDoc, "cuts-weather-" + Tag, 1366, 768);
            if (Tag == "before") yield break;

            StringAssert.StartsWith("Dust Storm: guns and towers do not reach as far", WeatherHud.LastLine);
            Assert.IsFalse(WeatherHud.LastLine.Contains("%"), WeatherHud.LastLine);
            hud.State.SetHero(true);
            yield return null; yield return null;
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("hero-ability")), "the hero's card is open");
            foreach (var name in new[] { "hero-stance-steady", "hero-focus-push" }) Assert.IsFalse(HudOverlapTest.Shown(root.Q(name)), name);
            hud.State.SetHero(false);
            Assert.IsNotNull(root.Q(BuildBar.WallButton), "the Town Wall stays");
            Assert.IsNull(root.Q(BuildBar.EscortButton));
            Assert.IsNull(root.Q(BuildBar.FortifyButton));

            var chips = Cine.CineAlertChips.Current;
            HeroSystem.HeroUnit(s, Teams.At(s, Sides.Rival(s, me), 0)).Hp = 0;
            yield return SimWait.Ticks(runner, 8);
            Assert.AreEqual(0, chips.Showing, "a fallen hero: no replay (" + chips.NewestText + ")");
            s.Buildings.First(b => b.Owner != me && runner.Match.Defs.buildings[b.Def].laneTier == 1).Hp = 0;
            yield return SimWait.Ticks(runner, 8);
            Assert.AreEqual(1, chips.Showing, "a fallen tower: a replay");
        }

        // The panel over the world at this size. "look" sees it settled, before the picture is taken.
        public static IEnumerator Shot(UIDocument doc, string name, int w, int h, System.Action look = null)
        {
            var settings = doc.panelSettings;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            float settle = Time.realtimeSinceStartup + (look != null ? 0.35f : 0f);
            for (int f = 0; f < 6 || Time.realtimeSinceStartup < settle; f++) yield return null;
            look?.Invoke();
            var top = Read(rt, w, h);
            var cam = Camera.main;
            var ground = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var before = cam.targetTexture;
            cam.targetTexture = ground; cam.Render(); cam.targetTexture = before;
            var under = Read(ground, w, h);
            var a = under.GetPixels32(); var b = top.GetPixels32();
            for (int i = 0; i < a.Length; i++)
            {
                float k = 1f - b[i].a / 255f;
                b[i] = new Color32((byte)Mathf.Min(255f, b[i].r + a[i].r * k), (byte)Mathf.Min(255f, b[i].g + a[i].g * k), (byte)Mathf.Min(255f, b[i].b + a[i].b * k), 255);
            }
            top.SetPixels32(b); top.Apply();
            Object.Destroy(under); ground.Release(); Object.Destroy(ground);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Path.Combine(Folder, name + "-" + w + "x" + h + ".png"), top.EncodeToPNG());
            Object.Destroy(top);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        static Texture2D Read(RenderTexture rt, int w, int h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            return t;
        }
    }
}
