using System.Collections;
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
    public class HeroPanelTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void Click(Button b)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = b;
                b.SendEvent(submit);
            }
        }

        [UnityTest]
        public IEnumerator PanelShowsTheHero()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var panel = root.Q("hero-panel");
            Assert.IsNotNull(panel, "the HUD has a hero panel");
            Assert.AreNotEqual(DisplayStyle.None, panel.resolvedStyle.display);
            Assert.AreEqual("The Marshal", root.Q<Label>("hero-name").text);
            Assert.AreEqual("Level 1", root.Q<Label>("hero-level").text);
            Assert.AreEqual("900 / 900", root.Q<Label>("hero-hp").text);
            Assert.AreEqual("0", root.Q<Label>("hero-purse").text);
            Assert.IsFalse(string.IsNullOrEmpty(root.Q<Label>("hero-intent").text), "an intent in words");

            // The intent for each mode, and the respawn count in whole seconds, rounded up.
            Assert.AreEqual("Pushing the lane", HeroPanel.Intent(new HeroState { Mode = HeroMode.Lane }));
            Assert.AreEqual("Fighting", HeroPanel.Intent(new HeroState { Mode = HeroMode.Fight }));
            Assert.AreEqual("Heading home to heal", HeroPanel.Intent(new HeroState { Mode = HeroMode.Retreat }));
            Assert.AreEqual("Guarding the town", HeroPanel.Intent(new HeroState { Mode = HeroMode.Defend }));
            Assert.AreEqual("Respawning in 13 s", HeroPanel.Intent(new HeroState { Mode = HeroMode.Dead, RespawnTicks = 121 }));
            Assert.AreEqual("Respawning in 12 s", HeroPanel.Intent(new HeroState { Mode = HeroMode.Dead, RespawnTicks = 120 }));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator StanceAndFocusButtonsSendCommands()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var careful = root.Q<Button>("hero-stance-careful");
            var hunt = root.Q<Button>("hero-focus-hunt");
            Assert.IsNotNull(careful); Assert.IsNotNull(hunt);
            Assert.IsTrue(root.Q<Button>("hero-stance-steady").ClassListContains("current"), "Steady is the default stance");
            Assert.IsTrue(root.Q<Button>("hero-focus-push").ClassListContains("current"), "Push is the default focus");

            Click(careful); Click(hunt);
            yield return SimWait.Ticks(runner, 3);
            var hero = Teams.At(runner.Match.State, runner.HumanPlayer, 0);
            Assert.AreEqual(HeroStance.Careful, hero.Stance);
            Assert.AreEqual(HeroFocus.Hunt, hero.Focus);
            Assert.IsTrue(careful.ClassListContains("current"));
            Assert.IsTrue(hunt.ClassListContains("current"));
            Assert.IsFalse(root.Q<Button>("hero-stance-steady").ClassListContains("current"));
            Assert.IsFalse(root.Q<Button>("hero-focus-push").ClassListContains("current"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TakePointsFollowsThePointsOnTheMap()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            // The one-lane map has lane towers and no points since the lane-tower merge: play the three-lane map.
            runner.Layout = MapLayout.ThreeLanes; runner.Restart(); yield return SimWait.Ticks(runner);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var points = root.Q<Button>("hero-focus-points");
            var s = runner.Match.State;
            Assert.IsTrue(HeroPanel.TakePointsVisible(s));
            Assert.IsFalse(points.ClassListContains("hidden"), "this map has points");
            Assert.IsFalse(HeroPanel.TakePointsVisible(new MatchState { Points = new CapturePoint[0] }), "no points, no Take points");

            // Test-only write: the map loses its points for one frame.
            var kept = s.Points;
            s.Points = new CapturePoint[0];
            yield return null;
            bool hidden = points.ClassListContains("hidden");
            s.Points = kept;
            Assert.IsTrue(hidden, "Take points hides when the map has no points");
            yield return null;
            Assert.IsFalse(points.ClassListContains("hidden"));
        }

        [UnityTest]
        public IEnumerator SpaceJumpsToTheHero()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var views = Object.FindAnyObjectByType<UnitViews>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var cam = Camera.main;
            var s = runner.Match.State;
            var hero = HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, 0));
            Assert.IsNotNull(hero, "the human's hero is alive at the start");
            Assert.IsTrue(views.TryGet(hero.Id, out var view));

            rts.LookAt(new Vector3(70f, 0f, 20f), 24f);
            yield return null;
            var away = cam.WorldToViewportPoint(view.Current);
            Assert.IsFalse(away.x > 1f / 3f && away.x < 2f / 3f && away.y > 1f / 3f && away.y < 2f / 3f, "the hero starts out of the middle");

            // A batch-mode run has no focused game view; let the keyboard through anyway.
            var settings = InputSystem.settings;
            var keptBackground = settings.backgroundBehavior;
            var keptEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
            settings.backgroundBehavior = keptBackground;
            settings.editorInputBehaviorInPlayMode = keptEditor;
            var seen = cam.WorldToViewportPoint(view.Current);
            Assert.Greater(seen.x, 1f / 3f); Assert.Less(seen.x, 2f / 3f);
            Assert.Greater(seen.y, 1f / 3f); Assert.Less(seen.y, 2f / 3f);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator HeroHasALevelAndHealthBar()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var views = Object.FindAnyObjectByType<UnitViews>();
            var s = runner.Match.State;
            var hero = HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, 0));
            Assert.IsNotNull(hero);
            Assert.IsTrue(views.TryGet(hero.Id, out var view));
            Assert.IsNotNull(view.Bars, "the hero's view has bars");
            StringAssert.Contains("1", view.Bars.LevelText);
            Assert.AreEqual(1f, view.Bars.Fill, 0.02f, "full health, full bar");

            hero.Hp = hero.MaxHp / 2;
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(hero.Hp / (float)hero.MaxHp, view.Bars.Fill, 0.02f, "the bar follows Hp / MaxHp");

            // Other units get no bars.
            for (int i = 0; i < s.Units.Count; i++)
                if (!s.Units[i].IsHero && views.TryGet(s.Units[i].Id, out var other)) Assert.IsNull(other.Bars);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator DeathAndLevelUpAlert()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var toast = root.Q<Label>("hero-toast");
            Assert.IsNotNull(toast);
            Assert.IsTrue(toast.ClassListContains("hidden"), "no toast at the start");
            var s = runner.Match.State;
            var state = Teams.At(s, runner.HumanPlayer, 0);

            state.Level = 2;
            yield return null; yield return null;
            Assert.IsFalse(toast.ClassListContains("hidden"));
            Assert.AreEqual("The Marshal reached level 2", toast.text);

            HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, 0)).Hp = 0;
            yield return SimWait.Ticks(runner, 3);
            Assert.IsFalse(toast.ClassListContains("hidden"));
            Assert.AreEqual("Your hero died", toast.text);
            StringAssert.StartsWith("Respawning in", root.Q<Label>("hero-intent").text);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
