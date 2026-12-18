using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Regression tests for the view findings of the second QA pass (docs/superpowers/qa-2026-12-15.md).
    public class Qa2FixViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void Submit(VisualElement target)
        {
            using (var e = NavigationSubmitEvent.GetPooled())
            {
                e.target = target;
                target.SendEvent(e);
            }
        }

        // I3: while the load card is up, Esc does not open the pause menu (nor unpause the match under it).
        [UnityTest]
        public IEnumerator EscDoesNothingWhileTheLoadCardIsUp()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(6000);
            yield return SimWait.Ticks(runner, 2);
            runner.Save(SaveSlots.Quick);
            MatchLaunch.StartLoad(SaveSlots.Quick);
            float giveUp = Time.realtimeSinceStartup + 30f;
            LoadingCard card = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                runner = Object.FindAnyObjectByType<MatchRunner>();
                card = Object.FindAnyObjectByType<LoadingCard>();
                if (runner != null && card != null && card.Shown && SceneManager.GetActiveScene().name == MatchLaunch.MatchSceneName) break;
                yield return null;
            }
            Assert.IsTrue(card != null && card.Shown, "the load card is up");
            var screen = Object.FindAnyObjectByType<EndScreen>();
            screen.Escape(Time.frameCount);
            Assert.IsFalse(screen.MenuOpen, "Esc does not open the pause menu over the card");
            screen.OpenMenu();
            Assert.IsFalse(screen.MenuOpen, "nor does anything else");
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            File.Delete(SaveSlots.PathOf(SaveSlots.Quick));
        }

        // I4: Esc on the main menu goes back one screen.
        [UnityTest]
        public IEnumerator EscOnTheMainMenuGoesBackAScreen()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowLoad();
            menu.Back();
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Load -> title");
            menu.ShowSettings();
            menu.Back();
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "Settings -> title");
            menu.ShowMaps();
            menu.ShowTeam();
            menu.Back();
            Assert.AreEqual(1, menu.Step, "posse -> the people (races round: the setup goes back a step at a time)");
            menu.Back();
            Assert.AreEqual(MainMenu.Screen.Maps, menu.Showing, "the people -> map picker");
            menu.Back();
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "map picker -> title");
            menu.Back();
            Assert.AreEqual(MainMenu.Screen.Title, menu.Showing, "the title stays");
        }

        // M3: the pause menu's Load list shows a save that no longer loads as such and does not offer it.
        [UnityTest]
        public IEnumerator ThePauseMenuLoadListGreysOutABrokenSave()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            Directory.CreateDirectory(SaveSlots.Folder);
            File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), "not a save");
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var root = screen.GetComponent<UIDocument>().rootVisualElement;
            screen.OpenMenu();
            Submit(root.Q<Button>("pause-load"));
            var broken = root.Q<Button>("load-" + SaveSlots.Quick);
            Assert.IsNotNull(broken);
            Assert.IsFalse(broken.enabledSelf, "not clickable");
            StringAssert.Contains("no longer loads", broken.text);
            screen.Resume();
            File.Delete(SaveSlots.PathOf(SaveSlots.Quick));
        }

        // M4: after Play again the tutorial overlay listens to the new session.
        [UnityTest]
        public IEnumerator TheTutorialListensToTheNewSessionAfterPlayAgain()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var overlay = Object.FindAnyObjectByType<TutorialOverlay>();
            Assert.IsNotNull(overlay);
            overlay.Begin();
            Assert.AreSame(runner.Session, overlay.ListeningTo);
            runner.Restart();
            yield return SimWait.Ticks(runner, 2);
            yield return null;
            Assert.AreSame(runner.Session, overlay.ListeningTo, "moved to the new session");
            overlay.Finish();
        }

        // M5: the scoreboard's deaths and kill totals come back after a load.
        [UnityTest]
        public IEnumerator ScoreboardDeathsSurviveALoad()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(20);
            yield return SimWait.Ticks(runner, 2);
            runner.Paused = true;
            var s = runner.Match.State;
            var h = Teams.At(s, 1, 0);
            var t = TeamSystem.Of(s, h);
            Assert.IsNotNull(t);
            t.Deaths = 2; // direct test write: the sim's count, as a load rebuilds it
            var live = MatchEvents.Current;
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var fresh = new MatchEvents(); // as the HUD sees a loaded match: counts start from the sim
            fresh.Build(root, runner);
            fresh.Refresh();
            Assert.AreEqual(2, fresh.Deaths(h.Index), "deaths from the sim");
            Assert.AreEqual(2, fresh.Kills(0), "the other side's kills from them");
            live.Build(root, runner);
            runner.Paused = false;
        }

        // M6: the Wrangler, Sapper and Sawbones have their own portraits and ability icons.
        [Test]
        public void EveryHeroHasItsOwnPortraitAndAbilityIcon()
        {
            var defs = DefsLoader.Load();
            for (int i = 0; i < defs.heroes.Count; i++)
            {
                Assert.AreNotEqual("icon-i-people", HudArt.Portrait(defs, i), defs.heroes[i].id + " portrait");
                Assert.AreNotEqual("icon-i-sun", HudArt.Ability(defs, i), defs.heroes[i].id + " ability");
            }
        }
    }
}
