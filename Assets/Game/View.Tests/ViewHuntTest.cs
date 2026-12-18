using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The view-side bug hunt before outside testers: the menu paths, save and load through the HUD, the tutorial over
    /// the pause menu and end screen, going back to the menu many times in one run, and the keys. Each test pins one bug
    /// that was found and fixed.
    /// </summary>
    public class ViewHuntTest
    {
        bool inputChanged;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;
        int keptTutorialOffered = -1;

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            keptTutorialOffered = PlayerPrefs.HasKey(GameSettings.TutorialOfferedKey) ? PlayerPrefs.GetInt(GameSettings.TutorialOfferedKey) : -1;
        }

        [TearDown]
        public void PutThingsBack()
        {
            if (inputChanged)
            {
                InputSystem.settings.backgroundBehavior = keptBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
                inputChanged = false;
            }
            MenuShot.ForcedSeed = null;
            if (keptTutorialOffered < 0) PlayerPrefs.DeleteKey(GameSettings.TutorialOfferedKey);
            else PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, keptTutorialOffered);
        }

        // ---------------- Helpers ----------------

        IEnumerator Press(Key key)
        {
            if (!inputChanged)
            {
                // A batch-mode run has no focused game view; let the keyboard through anyway.
                var s = InputSystem.settings;
                keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
                s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                inputChanged = true;
            }
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        static void ClearSaves()
        {
            foreach (var s in SaveSlots.All) if (File.Exists(SaveSlots.PathOf(s))) File.Delete(SaveSlots.PathOf(s));
        }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForMatch(float seconds = 30f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            MatchRunner runner = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                runner = Object.FindAnyObjectByType<MatchRunner>();
                if (runner != null && SceneManager.GetActiveScene().name == MatchLaunch.MatchSceneName) break;
                yield return null;
            }
            Assert.IsNotNull(runner, "the match scene opened");
            yield return null;
        }

        static IEnumerator WaitForMenu(float seconds = 30f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < giveUp && (SceneManager.GetActiveScene().name != MatchLaunch.MenuScene || Object.FindAnyObjectByType<MainMenu>() == null))
                yield return null;
            Assert.AreEqual(MatchLaunch.MenuScene, SceneManager.GetActiveScene().name, "the menu opened");
            yield return null; yield return null;
        }

        static IEnumerator WaitLoaded(MatchRunner runner)
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsFalse(runner.IsLoading, "the load finished");
            yield return null; yield return null;
        }

        static void Click(Button b)
        {
            Assert.IsNotNull(b, "the button is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        // The element the pointer would hit at the centre of e (the topmost pickable one), on e's panel.
        static VisualElement TopAt(VisualElement e)
        {
            return e.panel.Pick(e.worldBound.center);
        }

        static bool Within(VisualElement picked, VisualElement e)
        {
            for (var p = picked; p != null; p = p.parent) if (p == e) return true;
            return false;
        }

        static bool Shown(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        static int CountGameObjects()
        {
            return Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include).Length;
        }

        // ---------------- The tutorial and the overlays ----------------

        [UnityTest]
        public IEnumerator TheTutorialCardNeverCoversThePauseMenuOrTheEndScreen()
        {
            yield return OpenMenu();
            Object.FindAnyObjectByType<MainMenu>().StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            Assert.IsTrue(tut.Active);
            var hud = Object.FindAnyObjectByType<HudController>();
            for (int i = 0; i < 4; i++) yield return null;
            var card = hud.Root.Q("tutorial-card");
            Assert.IsTrue(Shown(card), "the tutorial card is up");

            var screen = Object.FindAnyObjectByType<EndScreen>();
            screen.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            foreach (var name in new[] { "pause-resume", "pause-save", "pause-load", "pause-settings", "pause-resign", "pause-quit" })
            {
                var b = hud.Root.Q<Button>(name);
                Assert.IsTrue(Within(TopAt(b), b), name + " is not covered by the tutorial card (top there: " + TopAt(b)?.name + ")");
            }
            Assert.IsFalse(Shown(card), "the tutorial card waits while the pause menu is up");
            screen.Resume();
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsTrue(Shown(card), "the tutorial card comes back on resume");

            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            for (int i = 0; i < 3; i++) yield return null;
            foreach (var name in new[] { "end-play-again", "end-menu", "end-quit" })
            {
                var b = hud.Root.Q<Button>(name);
                Assert.IsTrue(Within(TopAt(b), b), name + " is not covered by the tutorial card (top there: " + TopAt(b)?.name + ")");
            }
            Assert.IsFalse(Shown(card), "the tutorial card is not over the end screen");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheTutorialOfferCountsTheStepsTheTutorialHas()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            Assert.AreEqual(MainMenu.Screen.Offer, menu.Showing);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            string all = "";
            root.Q("menu-offer").Query<Label>().ForEach(l => all += l.text + " ");
            int steps = MenuText.TutorialSteps().Count;
            var words = new[] { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen" };
            for (int n = 0; n < words.Length; n++)
            {
                if (n == steps) continue;
                StringAssert.DoesNotContain(" " + words[n] + " steps", all, "the offer promises " + words[n] + " steps; the tutorial has " + steps);
                StringAssert.DoesNotContain(" " + n + " steps", all, "the offer promises " + n + " steps; the tutorial has " + steps);
            }
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- Keys ----------------

        [UnityTest]
        public IEnumerator F5QuickSavesWithoutFlippingTheBuildTab()
        {
            ClearSaves();
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            hud.BuildBar.SelectTab(0);
            yield return null;
            yield return Press(Key.F5);
            Assert.IsTrue(File.Exists(SaveSlots.PathOf(SaveSlots.Quick)), "F5 quick saved");
            Assert.AreEqual(0, hud.BuildBar.Tab, "F5 (quick save) leaves the build bar on its tab");
            hud.Root.Query<Label>(className: "build-tab__key").ForEach(l =>
                Assert.IsFalse(Shown(l) && (l.text == "F5" || l.text == "F9"), "a build tab says it opens with " + l.text + ", the quick save key"));
            runner.Paused = true;
            yield return Press(Key.F9);
            yield return WaitLoaded(runner);
            Assert.AreEqual(0, hud.BuildBar.Tab, "F9 (quick load) does not pick a build tab");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- Lifecycle ----------------

        [UnityTest]
        public IEnumerator GoingBackToTheMenuManyTimesLeavesNothingBehind()
        {
            ClearSaves();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var counts = new List<int>();
            var layouts = new[] { MapLayout.OneLane, MapLayout.Badlands, MapLayout.ThreeLanes, MapLayout.OneLane, MapLayout.Badlands };
            for (int round = 0; round < layouts.Length; round++)
            {
                yield return OpenMenu();
                var menu = Object.FindAnyObjectByType<MainMenu>();
                menu.NewGame();
                menu.PickMap(layouts[round]);
                menu.ShowTeam();
                // A double click on Continue starts one match, not two.
                menu.StartMatch(); menu.StartMatch();
                yield return WaitForMatch();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                Assert.AreEqual(layouts[round], runner.Layout);
                yield return SimWait.Ticks(runner, 3);
                Assert.AreEqual(1, Object.FindObjectsByType<MatchRunner>().Length, "one runner");
                Assert.AreEqual(1, Object.FindObjectsByType<LoadingCard>().Length, "one loading card");
                Assert.AreEqual(1, Object.FindObjectsByType<TutorialOverlay>(FindObjectsInactive.Include).Length, "one tutorial overlay");
                Assert.IsFalse(Object.FindAnyObjectByType<TutorialOverlay>().Active, "no tutorial in a plain match");
                var screen = Object.FindAnyObjectByType<EndScreen>();
                screen.OpenMenu();
                yield return null;
                var hud = Object.FindAnyObjectByType<HudController>();
                var quit = hud.Root.Q<Button>("pause-quit");
                MenuShot.ForcedSeed = 4242; // the same backdrop each time, so the counts compare
                Click(quit); Click(quit);
                yield return WaitForMenu();
                Assert.AreEqual(1, Object.FindObjectsByType<MainMenu>().Length);
                yield return null;
                counts.Add(CountGameObjects());
            }
            // The menu holds the same objects each time it opens.
            for (int i = 2; i < counts.Count; i++)
                Assert.LessOrEqual(counts[i], counts[1] + 2, "objects in the menu after round " + i + ": " + string.Join(", ", counts));
            yield return TextPixels.AssertDraws(Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>(), "in the menu after five matches");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator QuickSaveAndLoadOverAndOverLeavesNoStaleViews()
        {
            ClearSaves();
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(600);
            yield return SimWait.Ticks(runner, 2);
            var counts = new List<int>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            for (int round = 0; round < 6; round++)
            {
                runner.Paused = true;
                // Save with a build ghost up and a building picked, then load.
                int house = DefIndex.Building(runner.Match.Defs, "house");
                placement.Begin(house);
                Assert.IsTrue(runner.Save(SaveSlots.Quick));
                int tick = runner.Match.State.Tick;
                ulong sum = runner.Match.Checksum();
                runner.Paused = false;
                yield return SimWait.Ticks(runner, 20);
                runner.Load(SaveSlots.Quick);
                runner.Load(SaveSlots.Quick); // a second load while the first runs is ignored
                float giveUp = Time.realtimeSinceStartup + 30f;
                while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
                // The frame the load finishes runs no tick.
                Assert.AreEqual(tick, runner.Match.State.Tick, "round " + round);
                Assert.AreEqual(sum, runner.Match.Checksum(), "round " + round);
                Assert.IsFalse(placement.Active, "the load drops the build ghost");
                var p = runner.Match.State.Players[runner.HumanPlayer];
                for (int f = 0; f < 3; f++) yield return null;
                Assert.AreEqual((p.Food / 1000).ToString(), hud.Root.Q<Label>("food-value").text, "the bar shows the loaded food");
                Assert.AreEqual((p.Wood / 1000).ToString(), hud.Root.Q<Label>("wood-value").text, "the bar shows the loaded wood");
                Assert.AreEqual((p.Gold / 1000).ToString(), hud.Root.Q<Label>("gold-value").text, "the bar shows the loaded gold");
                yield return SimWait.Ticks(runner, 5);
                counts.Add(CountGameObjects());
            }
            for (int i = 2; i < counts.Count; i++)
                Assert.LessOrEqual(counts[i], counts[1] + 40, "objects after load " + i + ": " + string.Join(", ", counts));
            yield return TextPixels.AssertDraws(Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(), "in the HUD after six loads");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator QuickLoadingAOneLaneSaveIntoABadlandsMatchRebuildsTheHud()
        {
            ClearSaves();
            // A one-lane save, made the way the game makes one.
            var defs = DefsLoader.Load();
            var other = new MatchSession(MapLayout.OneLane, 77, MatchSession.DefaultTeamSize(MapLayout.OneLane), 0, defs);
            for (int i = 0; i < 300; i++) other.Step();
            SaveSlots.Write(SaveSlots.Quick, SaveFile.From(other));

            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            panel.Select(4);
            Assert.AreEqual(4, panel.Slot);
            yield return SimWait.Ticks(runner, 2);
            runner.Load(SaveSlots.Quick);
            yield return WaitLoaded(runner);
            Assert.AreEqual(MapLayout.OneLane, runner.Layout);
            yield return SimWait.Ticks(runner, 5);
            Assert.Less(panel.Slot, runner.Match.State.TeamSize, "the hero panel picks a hero the loaded match has");
            var hud = Object.FindAnyObjectByType<HudController>();
            var h = Teams.At(runner.Match.State, 0, panel.Slot);
            StringAssert.AreEqualIgnoringCase(runner.Match.Defs.heroes[h.Def].name, hud.Root.Q<Label>("hero-name").text, "the hero panel shows the loaded hero");
            int cards = hud.Root.Q("roster-mount").Query(className: "roster-tile").ToList().FindAll(e => Shown(e)).Count;
            Assert.LessOrEqual(cards, 1, "the roster shows the loaded team, not the old five");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator EscUndoesOneThingAtATimeInTheMatch()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var hud = Object.FindAnyObjectByType<HudController>();
            int house = DefIndex.Building(runner.Match.Defs, "house");

            // Placing: Esc drops the ghost, and only that.
            placement.Begin(house);
            yield return Press(Key.Escape);
            Assert.IsFalse(placement.Active, "Esc drops the build ghost");
            Assert.IsFalse(screen.MenuOpen, "the same Esc does not open the pause menu");
            // A selected building: Esc clears it, and only that.
            int hall = runner.Match.State.Occupancy.BuildingAt(runner.Match.State.Map.TownHalls[0]);
            placement.Select(hall);
            yield return Press(Key.Escape);
            Assert.AreEqual(0, placement.SelectedBuildingId, "Esc clears the selection");
            Assert.IsFalse(screen.MenuOpen);
            // The stats board: Esc closes it.
            AdvancedStats.Current.SetOpen(true);
            yield return null;
            yield return Press(Key.Escape);
            Assert.IsFalse(AdvancedStats.IsOpen, "Esc closes the stats board");
            Assert.IsFalse(screen.MenuOpen);
            // Nothing up: Esc pauses, Esc again resumes.
            yield return Press(Key.Escape);
            Assert.IsTrue(screen.MenuOpen, "Esc opens the pause menu");
            Assert.IsTrue(runner.Paused);
            int tick = runner.Match.State.Tick;
            // Keys under the pause menu do nothing to the match.
            yield return Press(Key.Digit1);
            yield return Press(Key.G);
            yield return Press(Key.B);
            yield return Press(Key.I);
            Assert.IsFalse(placement.Active, "no build ghost under the pause menu");
            Assert.IsFalse(AdvancedStats.IsOpen, "no stats board over the pause menu");
            Assert.IsFalse(Object.FindAnyObjectByType<BoardPanel>().Open, "no wave board over the pause menu");
            Assert.AreEqual(tick, runner.Match.State.Tick, "paused");
            // Settings, then Esc: back to the match.
            Click(hud.Root.Q<Button>("pause-settings"));
            yield return null;
            yield return Press(Key.Escape);
            Assert.IsFalse(screen.MenuOpen, "Esc on the pause menu's settings resumes");
            Assert.IsFalse(runner.Paused);
            yield return Press(Key.Escape);
            Assert.IsTrue(screen.MenuOpen);
            Assert.IsNotNull(hud.Root.Q<Button>("pause-resume"), "the pause menu opens on its main buttons again");
            yield return Press(Key.Escape);
            Assert.IsFalse(screen.MenuOpen);

            // The end screen: Esc does nothing.
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            yield return Press(Key.Escape);
            Assert.IsFalse(screen.MenuOpen, "no pause menu over the end screen");
            Assert.IsTrue(Shown(hud.Root.Q("end-screen")));
            yield return TextPixels.AssertDraws(hud.GetComponent<UIDocument>(), "on the end screen");
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- Round 2 ----------------

        [UnityTest]
        public IEnumerator AHoverCardGoesWhenThePauseMenuOrTheEndScreenOpens()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var button = hud.Root.Q("build-bar").Query<Button>().ToList().Find(b => Shown(b) && !b.ClassListContains("build-tab"));
            Assert.IsNotNull(button, "a build button");
            HoverCard.Show(button, () => new CardInfo { Title = "House", Hint = "Hovered" });
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsTrue(HoverCard.Open, "the build button's card is up");
            screen.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(HoverCard.Open, "the hover card is not left over the pause menu");
            screen.Resume();
            HoverCard.Show(button, () => new CardInfo { Title = "House", Hint = "Hovered" });
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsTrue(HoverCard.Open);
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsFalse(HoverCard.Open, "the hover card is not left over the end screen");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SkipTutorialWorksAtEveryStepAndTheMatchGoesOn()
        {
            yield return OpenMenu();
            Object.FindAnyObjectByType<MainMenu>().StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            var hud = Object.FindAnyObjectByType<HudController>();
            int count = tut.StepCount;
            Assert.Greater(count, 3);
            for (int k = 0; k < count; k++)
            {
                if (k > 0) { tut.Begin(); yield return null; }
                for (int a = 0; a < k && tut.Active; a++) tut.Advance();
                if (!tut.Active) break;
                yield return null; yield return null;
                var skip = hud.Root.Q<Button>("tutorial-skip-all");
                Click(skip); Click(skip); // a double click
                yield return null;
                Assert.IsFalse(tut.Active, "Skip tutorial at step " + k);
                Assert.IsNull(hud.Root.Q("tutorial-layer"), "the overlay is gone after skipping at step " + k);
                Assert.IsFalse(MatchLaunch.Tutorial);
            }
            // Skip step on every step ends it too.
            tut.Begin();
            for (int guard = 0; guard < 40 && tut.Active; guard++)
            {
                yield return null;
                var step = hud.Root.Q<Button>("tutorial-skip-step");
                var next = hud.Root.Q<Button>("tutorial-next");
                Click(step != null && !step.ClassListContains("hidden") ? step : next);
            }
            Assert.IsFalse(tut.Active, "Skip step through every step ends the tutorial");
            int t0 = runner.Match.State.Tick;
            yield return SimWait.Ticks(runner, 3);
            Assert.Greater(runner.Match.State.Tick, t0);
            // Quit to the menu and a new game: no tutorial.
            MatchLaunch.ToMenu();
            yield return WaitForMenu();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame(); menu.PickMap(MapLayout.OneLane); menu.ShowTeam(); menu.StartMatch();
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(Object.FindAnyObjectByType<TutorialOverlay>().Active, "no tutorial after one was skipped");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ContinueOntoAnEndedMatchShowsTheEndAndPlayAgainWorks()
        {
            ClearSaves();
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(100);
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner);
            yield return Press(Key.F5); // a quick save on the end screen
            MatchLaunch.ToMenu();
            yield return WaitForMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            if (root.Q<Button>("menu-continue").enabledSelf)
            {
                menu.ContinueSave();
                yield return WaitForMatch();
                runner = Object.FindAnyObjectByType<MatchRunner>();
                yield return WaitLoaded(runner);
                for (int i = 0; i < 4; i++) yield return null;
                var hud = Object.FindAnyObjectByType<HudController>();
                Assert.IsTrue(Shown(hud.Root.Q("end-screen")), "an ended save opens on its end screen");
                Assert.IsFalse(Object.FindAnyObjectByType<LoadingCard>().Shown);
                Click(hud.Root.Q<Button>("end-play-again"));
                yield return SimWait.Ticks(runner, 3);
                Assert.AreEqual(Winner.None, runner.Match.State.Winner);
                Assert.IsFalse(Shown(hud.Root.Q("end-screen")));
            }
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ABuildingOrHeroThatDiesWhileSelectedLeavesNoStaleCard()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var b = HudOverlapTest.Put(runner.Match, "smithy");
            yield return SimWait.Ticks(runner, 2);
            placement.Select(b.Id);
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(Shown(hud.Root.Q("info-card")) || Shown(hud.Root.Q("action-row")), "the smithy's card is up");
            b.Hp = 0; // direct test write: the building falls
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, placement.SelectedBuildingId, "a fallen building is no longer selected");
            Assert.IsFalse(Shown(hud.Root.Q("info-card")), "its card goes");
            // The selected hero dies.
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            var hero = HeroSystem.HeroUnit(runner.Match.State, Teams.At(runner.Match.State, 0, panel.Slot));
            if (hero != null) hero.Hp = 0; // direct test write
            yield return SimWait.Ticks(runner, 10);
            StringAssert.StartsWith("Respawning", hud.Root.Q<Label>("hero-intent").text);
            LogAssert.NoUnexpectedReceived();
        }

        // Every character the game can write (view strings, defs names and lines, the tutorial and menu texts) is on
        // the font sheets from the start.
        [Test]
        public void EveryCharacterTheGameWritesIsOnTheFontSheet()
        {
            var have = new HashSet<char>(GameFont.Prefill + GameFont.Symbols);
            var missing = new Dictionary<char, string>();
            void Scan(string text, string where)
            {
                foreach (char c in text)
                    if (c >= 0x7f && !have.Contains(c) && !missing.ContainsKey(c)) missing[c] = where;
            }
            var game = Path.Combine(Application.dataPath, "Game");
            foreach (var f in Directory.GetFiles(Path.Combine(game, "View"), "*.cs", SearchOption.AllDirectories))
            {
                foreach (var line in File.ReadAllLines(f))
                {
                    var t = line.Trim();
                    if (t.StartsWith("//")) continue;
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, "\"((?:[^\"\\\\]|\\\\.)*)\""))
                    {
                        string v = m.Groups[1].Value;
                        try { v = System.Text.RegularExpressions.Regex.Unescape(v); } catch (System.ArgumentException) { }
                        Scan(v, Path.GetFileName(f));
                    }
                }
            }
            foreach (var f in Directory.GetFiles(game, "*.json", SearchOption.AllDirectories)) Scan(File.ReadAllText(f), Path.GetFileName(f));
            var parts = new List<string>();
            foreach (var kv in missing) parts.Add("'" + kv.Key + "' U+" + ((int)kv.Key).ToString("X4") + " in " + kv.Value);
            Assert.IsEmpty(parts, string.Join("\n", parts));
        }

        // ---------------- Round 3 ----------------

        [UnityTest]
        public IEnumerator ASaveAtTickZeroLoadsAndAFailedLoadOffersAFreshMatchThatPlays()
        {
            ClearSaves();
            yield return MatchScene.Load();
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Paused = true;
            Assert.AreEqual(0, runner.Match.State.Tick);
            Assert.IsTrue(runner.Save(SaveSlots.Quick), "a save at tick 0");
            runner.Paused = false;
            yield return SimWait.Ticks(runner, 10);
            runner.Load(SaveSlots.Quick);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(0, runner.Match.State.Tick, "the tick-0 save loads at tick 0");
            StringAssert.StartsWith("Loaded", Object.FindAnyObjectByType<EndScreen>().NoticeText);

            // A broken save picked from the menu: the card, then "Play a new match" gives a match that runs and takes Esc.
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), "version=" + SaveFile.CurrentVersion + "\nlayout=OneLane\nseed=5\nteamSize=1\nhuman=0\ntick=50\nsnapshot\n{");
            yield return OpenMenu();
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return WaitLoaded(runner);
            for (int i = 0; i < 3; i++) yield return null;
            var card = Object.FindAnyObjectByType<LoadingCard>();
            Assert.IsTrue(card.Shown && card.Failed, "the card says the broken save no longer loads");
            var hud = Object.FindAnyObjectByType<HudController>();
            yield return TextPixels.AssertDraws(hud.GetComponent<UIDocument>(), "on the failed load card");
            Click(hud.Root.Q<Button>("loading-play"));
            yield return null;
            Assert.IsFalse(card.Shown);
            Assert.IsFalse(runner.Paused, "the fresh match runs");
            yield return SimWait.Ticks(runner, 3);
            yield return Press(Key.Escape);
            Assert.IsTrue(Object.FindAnyObjectByType<EndScreen>().MenuOpen, "Esc pauses the fresh match");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PanelsOpenedInAnyOrderDoNotHideEachOthersButtonsAndEscClosesThem()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(1500);
            yield return SimWait.Ticks(runner, 2);
            HudOverlapTest.LateMatch(runner);
            if (ShopSystem.BuildingOf(runner.Match.State, 0) == null) HudOverlapTest.Put(runner.Match, ShopSystem.ShopId);
            yield return SimWait.Ticks(runner, 2);
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var panels = new[] { "shop-panel", "board-panel", AdvancedStats.BoardName, TownPlanPanel.PanelName };
            var keys = new[] { Key.G, Key.B, Key.I, Key.P };
            var orders = new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 1, 0 }, new[] { 1, 3, 0, 2 }, new[] { 2, 0, 3, 1 } };
            var problems = new List<string>();
            foreach (var order in orders)
            {
                string what = "order " + string.Join("", System.Array.ConvertAll(order, i => keys[i].ToString()));
                foreach (int i in order) yield return Press(keys[i]);
                for (int f = 0; f < 3; f++) yield return null;
                var open = new List<string>();
                foreach (var n in panels) if (Shown(hud.Root.Q(n))) open.Add(n);
                foreach (var n in open)
                {
                    var panel = hud.Root.Q(n);
                    foreach (var b in panel.Query<Button>().ToList())
                    {
                        if (!Shown(b)) continue;
                        var top = TopAt(b);
                        if (top == null || Within(top, panel)) continue;
                        foreach (var o in open)
                            if (o != n && Within(top, hud.Root.Q(o))) { problems.Add(what + ": " + o + " covers " + n + "'s " + (b.name ?? "") + " \"" + b.text + "\""); break; }
                    }
                }
                // Esc closes them one by one, then pauses.
                int presses = 0;
                while (!screen.MenuOpen && presses < 8) { yield return Press(Key.Escape); presses++; }
                Assert.IsTrue(screen.MenuOpen, what + ": Esc ends up pausing");
                Assert.LessOrEqual(presses, open.Count + 2, what + ": Esc needed " + presses + " presses for " + string.Join(", ", open));
                yield return Press(Key.Escape);
                Assert.IsFalse(screen.MenuOpen);
                foreach (var n in panels)
                    if (n != "shop-panel" && Shown(hud.Root.Q(n))) problems.Add(what + ": " + n + " is still open after Esc paused the match");
                if (hud.State.ShopOpen) Object.FindAnyObjectByType<PlacementController>().Select(0);
                if (TownPlanPanel.Current != null) TownPlanPanel.Current.SetOpen(false);
                if (AdvancedStats.Current != null) AdvancedStats.Current.SetOpen(false);
                Object.FindAnyObjectByType<BoardPanel>().SetOpen(false);
                yield return null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // The editor enters play mode without a domain reload: what the last play left in statics (a tutorial running
        // when play stopped, a map or load the menu asked for) must be cleared when the next play starts. This runs the
        // view's start-of-play resets as entering play mode does, over stale values, and opens the Match scene.
        [UnityTest]
        public IEnumerator ANewPlayStartsCleanAfterAPlayThatStoppedMidTutorial()
        {
            var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            typeof(MatchLaunch).GetProperty("Tutorial", flags).SetValue(null, true); // stale: play stopped in the tutorial
            MatchLaunch.PendingLoad = "quicksave";
            MatchRunner.StartLayout = MapLayout.ThreeLanes;
            var reset = new List<string>();
            foreach (var t in typeof(MatchRunner).Assembly.GetTypes())
                foreach (var m in t.GetMethods(flags))
                    foreach (var a in m.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false))
                        if (((RuntimeInitializeOnLoadMethodAttribute)a).loadType == RuntimeInitializeLoadType.SubsystemRegistration
                            && t != typeof(GameFont)) { m.Invoke(null, null); reset.Add(t.Name + "." + m.Name); }
            Assert.IsFalse(MatchLaunch.Tutorial, "entering play clears a stale tutorial (resets run: " + string.Join(", ", reset) + ")");
            Assert.IsNull(MatchLaunch.PendingLoad, "and a stale load");
            Assert.IsNull(MatchRunner.StartLayout, "and a stale map");
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MatchSceneName);
            yield return SimWait.SceneStarted();
            Assert.IsFalse(Object.FindAnyObjectByType<TutorialOverlay>().Active, "a plain Match scene plays no tutorial");
            Assert.AreEqual(MapLayout.Badlands, Object.FindAnyObjectByType<MatchRunner>().Layout);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator F5AndF9DoNothingUnderTheSaveNoLongerLoadsCard()
        {
            ClearSaves();
            // A good quick save, and an autosave that no longer loads.
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(300);
            runner.Paused = true;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            string quick = File.ReadAllText(SaveSlots.PathOf(SaveSlots.Quick));
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Auto), "version=" + SaveFile.CurrentVersion + "\nlayout=OneLane\nseed=5\nteamSize=1\nhuman=0\ntick=50\nsnapshot\n{");
            yield return OpenMenu();
            MatchLaunch.StartLoad(SaveSlots.Auto);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return WaitLoaded(runner);
            for (int i = 0; i < 3; i++) yield return null;
            var card = Object.FindAnyObjectByType<LoadingCard>();
            Assert.IsTrue(card.Shown && card.Failed);
            yield return Press(Key.F5);
            Assert.AreEqual(quick, File.ReadAllText(SaveSlots.PathOf(SaveSlots.Quick)), "F5 under the card does not overwrite the quick save with the empty match behind it");
            yield return Press(Key.F9);
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsTrue(card.Shown && card.Failed, "F9 under the card does not load behind it; the card's buttons decide");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheEndScreenAndPauseMenuDrawOverTheStatsBoardAndTownPlan()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            AdvancedStats.Current.SetOpen(true);
            yield return null;
            screen.OpenMenu();
            for (int i = 0; i < 3; i++) yield return null;
            foreach (var name in new[] { "pause-resume", "pause-save", "pause-load", "pause-settings", "pause-resign", "pause-quit" })
            {
                var b = hud.Root.Q<Button>(name);
                Assert.IsTrue(Within(TopAt(b), b), name + " is under " + TopAt(b)?.name);
            }
            screen.Resume();
            yield return null;
            AdvancedStats.Current.SetOpen(true);
            if (TownPlanPanel.Current != null) TownPlanPanel.Current.SetOpen(true);
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            for (int i = 0; i < 3; i++) yield return null;
            foreach (var name in new[] { "end-play-again", "end-menu", "end-quit" })
            {
                var b = hud.Root.Q<Button>(name);
                Assert.IsTrue(Within(TopAt(b), b), name + " is under " + TopAt(b)?.name + " (" + TopAt(b)?.parent?.name + ")");
            }
            AdvancedStats.Current.SetOpen(false);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ALoadPutsTheCameraBackWhereTheSaveLeftIt()
        {
            ClearSaves();
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var cam = Object.FindAnyObjectByType<RtsCamera>();
            cam.SetWatching(false);
            cam.LookAt(new Vector3(30f, 0f, 40f), 30f);
            yield return null;
            var at = cam.Focus; float h = cam.Height;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            cam.LookAt(new Vector3(5f, 0f, 5f), 50f);
            yield return null;
            runner.Load(SaveSlots.Quick);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            yield return null;
            Assert.AreEqual(at.x, cam.Focus.x, 0.6f, "camera x after the load");
            Assert.AreEqual(at.z, cam.Focus.z, 0.6f, "camera z after the load");
            Assert.AreEqual(h, cam.Height, 1f, "camera height after the load");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheTutorialCardNeverCoversTheControlItPointsAtAtAnySize()
        {
            yield return OpenMenu();
            Object.FindAnyObjectByType<MainMenu>().StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            runner.Paused = false;
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            var hud = Object.FindAnyObjectByType<HudController>();
            shotSettings = hud.GetComponent<UIDocument>().panelSettings;
            var problems = new List<string>();
            var sizes = new List<Vector2Int>(HudOverlapTest.Sizes);
            sizes.AddRange(HudOverlapTest.OddSizes);
            foreach (var size in sizes)
            {
                shotInto = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                shotSettings.targetTexture = shotInto;
                tut.Begin();
                for (int guard = 0; guard < 20 && tut.Active; guard++)
                {
                    for (int f = 0; f < 4; f++) yield return null;
                    if (!tut.Active) break;
                    var card = hud.Root.Q("tutorial-card");
                    var glow = hud.Root.Q("tutorial-glow");
                    var screen = hud.Root.panel.visualTree.layout;
                    var c = card.worldBound;
                    if (c.xMin < -0.5f || c.yMin < -0.5f || c.xMax > screen.width + 0.5f || c.yMax > screen.height + 0.5f)
                        problems.Add(tut.StepId + " at " + size.x + "x" + size.y + ": the card " + c + " leaves the screen " + screen.size);
                    if (glow != null && Shown(glow))
                    {
                        var g = glow.worldBound;
                        var inner = new Rect(g.x + 6f, g.y + 6f, g.width - 12f, g.height - 12f);
                        var overlap = Rect.MinMaxRect(Mathf.Max(c.xMin, inner.xMin), Mathf.Max(c.yMin, inner.yMin), Mathf.Min(c.xMax, inner.xMax), Mathf.Min(c.yMax, inner.yMax));
                        if (overlap.width > 0 && overlap.height > 0 && overlap.width * overlap.height > 0.25f * inner.width * inner.height)
                            problems.Add(tut.StepId + " at " + size.x + "x" + size.y + ": the card " + c + " covers " + (int)(100 * overlap.width * overlap.height / (inner.width * inner.height)) + "% of what it points at " + g);
                    }
                    tut.Advance();
                }
                shotSettings.targetTexture = null;
                yield return null;
                shotInto.Release(); Object.Destroy(shotInto); shotInto = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- The menu ----------------

        [UnityTest]
        public IEnumerator EscGoesBackOneScreenOnEveryMenuScreen()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 0);
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowLoad();
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Esc on Load");
            menu.ShowSettings();
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Esc on Settings");
            menu.NewGame();
            Assert.AreEqual(MainMenu.Screen.Offer, menu.Showing);
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Esc on the tutorial offer");
            menu.NewGame();
            Assert.AreEqual(MainMenu.Screen.Maps, menu.Showing, "the offer comes once");
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Esc on Maps");
            menu.ShowMaps(); menu.ShowTeam();
            yield return Press(Key.Escape);
            Assert.AreEqual(1, menu.Step, "Esc on the posse goes back to the people");
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Maps, menu.Showing, "Esc on the people");
            yield return Press(Key.Escape);
            yield return Press(Key.Escape);
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Esc on the title stays");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BrokenFutureAndTruncatedSavesAreListedAndNeverCrash()
        {
            ClearSaves();
            // A real save to break.
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(300);
            runner.Paused = true;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            string good = File.ReadAllText(SaveSlots.PathOf(SaveSlots.Quick));

            // A save from a newer game: listed, not loadable, and Continue skips it.
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), good.Replace("version=" + SaveFile.CurrentVersion, "version=" + (SaveFile.CurrentVersion + 1)));
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsFalse(root.Q<Button>("menu-continue").enabledSelf, "a save from a newer game is not continued");
            menu.ShowLoad();
            Assert.IsFalse(root.Q<Button>("menu-load-" + SaveSlots.Quick).enabledSelf);

            // F9 on a newer-version quick save in a match says so instead of trying it.
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            int tick = runner.Match.State.Tick;
            runner.Load(SaveSlots.Quick);
            yield return WaitLoaded(runner);
            Assert.AreNotEqual(SaveFile.CurrentVersion + 1, 0);
            Assert.IsFalse(screen.NoticeText.StartsWith("Loaded"), "a newer save does not load: " + screen.NoticeText);
            Assert.AreEqual(MatchRunner.NewerSaveMessage, screen.NoticeText);

            // A file cut off in its snapshot: the seal says it is damaged, so it is not restored from (a cut snapshot
            // would come back as a half-fresh match at minute 0); its orders are replayed instead, and the match comes
            // back at the saved tick with a line saying the save was damaged and rebuilt.
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), good.Substring(0, good.Length * 2 / 3));
            Assert.AreEqual(SaveFile.Seal.Damaged, SaveSlots.Read(SaveSlots.Quick, out _).Integrity);
            yield return OpenMenu();
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.ShowLoad();
            var slot = root.Q<Button>("menu-load-" + SaveSlots.Quick);
            StringAssert.Contains("(damaged)", slot.text, "the load list says the file is damaged");
            Assert.IsTrue(slot.enabledSelf, "a damaged save may still be rebuilt from its orders");
            Click(slot); Click(slot);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return WaitLoaded(runner);
            yield return null; yield return null;
            var card = Object.FindAnyObjectByType<LoadingCard>();
            Assert.IsFalse(card.Shown, "the rebuilt match is shown");
            Assert.That(runner.Match.State.Tick, Is.InRange(300, 320), "at the saved tick, not minute 0");
            StringAssert.Contains(MatchRunner.RecoveredDamaged, Object.FindAnyObjectByType<EndScreen>().NoticeText);

            // A file changed so its orders no longer land on its checksum: refused, the card says why, and the menu
            // takes the player back.
            // (The checksum is changed by one, not by a digit put in front: a 20-digit checksum would then no longer be
            // a number at all, and the file would fail to parse instead of failing its seal.)
            string changed = System.Text.RegularExpressions.Regex.Replace(good, "\nchecksum=(\\d+)",
                x => "\nchecksum=" + unchecked(ulong.Parse(x.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 1UL).ToString(System.Globalization.CultureInfo.InvariantCulture));
            Assert.AreNotEqual(good, changed);
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), changed);
            yield return OpenMenu();
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return WaitLoaded(runner);
            yield return null; yield return null;
            card = Object.FindAnyObjectByType<LoadingCard>();
            Assert.IsTrue(card.Shown && card.Failed, "the card says the changed save no longer loads (the match is at tick " + runner.Match.State.Tick + ")");
            var hud = Object.FindAnyObjectByType<HudController>();
            StringAssert.Contains("damaged", hud.Root.Q<Label>("loading-line").text, "and that it is damaged");
            yield return Press(Key.Escape);
            Assert.IsFalse(Object.FindAnyObjectByType<EndScreen>().MenuOpen, "Esc does not open the pause menu under the card");
            Click(hud.Root.Q<Button>("loading-menu"));
            yield return WaitForMenu();

            // An empty file and garbage.
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), "");
            File.WriteAllBytes(SaveSlots.PathOf(SaveSlots.Auto), new byte[] { 0, 1, 2, 255, 254, 10, 61, 61 });
            yield return OpenMenu();
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsFalse(root.Q<Button>("menu-continue").enabledSelf);
            menu.ShowLoad();
            Assert.IsFalse(root.Q<Button>("menu-load-" + SaveSlots.Quick).enabledSelf);
            Assert.IsFalse(root.Q<Button>("menu-load-" + SaveSlots.Auto).enabledSelf);
            yield return TextPixels.AssertDraws(menu.GetComponent<UIDocument>(), "on the load screen with broken saves");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }
        // ---------------- Text that does not fit ----------------

        PanelSettings shotSettings;
        RenderTexture shotInto;

        [TearDown]
        public void PutTheHudPanelBack()
        {
            if (shotSettings != null) shotSettings.targetTexture = null;
            if (shotInto != null) { shotInto.Release(); Object.Destroy(shotInto); }
            shotSettings = null; shotInto = null;
        }

        // Every shown label under the region whose text is wider (one line) or taller (wrapped) than the label.
        static void Clipped(VisualElement root, string region, string where, List<string> problems)
        {
            var r = root.Q(region);
            if (r == null || !Shown(r)) return;
            foreach (var l in r.Query<Label>().ToList())
            {
                if (!Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                var box = l.contentRect;
                bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal || l.resolvedStyle.whiteSpace == WhiteSpace.PreWrap;
                var need = wraps
                    ? l.MeasureTextSize(l.text, box.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined)
                    : l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                bool bad = wraps ? need.y > box.height + 2f : need.x > box.width + 2f;
                if (bad && l.resolvedStyle.overflow == Overflow.Hidden && l.resolvedStyle.textOverflow == TextOverflow.Ellipsis) bad = false; // cut on purpose
                if (bad) problems.Add(where + ": " + (string.IsNullOrEmpty(l.name) ? string.Join(".", l.GetClasses()) : l.name) + " \"" + l.text + "\" needs " + need + " in " + box.size);
            }
        }

        [UnityTest]
        public IEnumerator FiveDigitStocksAndLongLinesFitTheirLabelsAtEverySize()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            runner.DebugFastForward(1500);
            yield return SimWait.Ticks(runner, 2);
            var buildings = HudOverlapTest.LateMatch(runner);
            runner.Paused = true;
            var p = runner.Match.State.Players[0];
            p.Food = p.Wood = p.Gold = 99999 * 1000; // direct test write: five-digit stocks
            p.Population = 888; p.PopulationCap = 999; p.Enlisted = 777;
            for (int f = 0; f < 3; f++) yield return null;
            shotSettings = hud.GetComponent<UIDocument>().panelSettings;
            var problems = new List<string>();
            var sizes = new List<Vector2Int>(HudOverlapTest.Sizes);
            sizes.AddRange(HudOverlapTest.OddSizes);
            foreach (var size in sizes)
            {
                shotInto = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                shotSettings.targetTexture = shotInto;
                string at = " at " + size.x + "x" + size.y;
                placement.Select(0);
                for (int f = 0; f < 3; f++) yield return null;
                foreach (var region in new[] { "resource-strip", "score-header", "hero-panel", "army-header", "build-bar" })
                    Clipped(hud.Root, region, region + at, problems);
                foreach (var b in buildings)
                {
                    placement.Select(b.Id);
                    for (int f = 0; f < 3; f++) yield return null;
                    Clipped(hud.Root, "selection-slot", runner.Match.Defs.buildings[b.Def].id + at, problems);
                }
                placement.Select(0);
                shotSettings.targetTexture = null;
                yield return null;
                shotInto.Release(); Object.Destroy(shotInto); shotInto = null;
            }
            Assert.IsEmpty(problems, string.Join("\n", problems.GetRange(0, System.Math.Min(60, problems.Count))));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
