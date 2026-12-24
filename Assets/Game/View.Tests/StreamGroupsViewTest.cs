using System.Collections;
using System.Collections.Generic;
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
    // Groups or Nonstop beside the trail buttons: a new match starts in Groups, a click and the N key switch. Pictures at
    // 1366x768 of both states, of a group waiting at its tower and of the same group setting off (see CoreHudTest.Shot).
    public class StreamGroupsViewTest
    {
        static readonly string[] SetupKeys = { SkirmishSetup.WeatherKey, SkirmishSetup.WeatherForKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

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
        }

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        // The real key, as GuideViewTest presses it.
        static IEnumerator PressN()
        {
            var set = InputSystem.settings;
            var editor = set.editorInputBehaviorInPlayMode; var background = set.backgroundBehavior;
            set.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            set.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keys = InputSystem.AddDevice<Keyboard>("Test keyboard");
            if (!keys.enabled) InputSystem.EnableDevice(keys);
            keys.MakeCurrent();
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.N));
            for (int f = 0; f < 3; f++) yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            for (int f = 0; f < 3; f++) yield return null;
            InputSystem.RemoveDevice(keys);
            set.editorInputBehaviorInPlayMode = editor; set.backgroundBehavior = background;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator TheSwitchStandsByTheTrailButtonsAndAGroupWaitsAtItsTower()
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
            var root = Object.FindAnyObjectByType<HudController>().Root;
            var doc = Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var rig = Object.FindAnyObjectByType<RtsCamera>();
            yield return SimWait.Ticks(runner, 10);
            var groups = root.Q<Button>("soldiers-groups"); var nonstop = root.Q<Button>("soldiers-nonstop");
            Assert.IsTrue(StreamGroups.On(s, me), "a new match starts in Groups");
            Assert.IsFalse(StreamGroups.On(s, 1 - me), "for the person only");
            Assert.IsTrue(groups.ClassListContains("current") && !nonstop.ClassListContains("current"));
            StringAssert.Contains(" s", groups.Q<Label>().text, "with the seconds to the next group");

            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(1800);
            for (int i = 0; i < 6000 && !(s.Units.Count(u => u.Owner == me && u.TargetEntityId == 0 && StreamGroups.Waits(s, d, u)) >= 5 && StreamGroups.SecondsLeft(s, d) == 3); i++) runner.DebugFastForward(1);
            runner.DebugBotPlaysHuman = false;
            int lane = s.Units.Where(u => u.Owner == me && StreamGroups.Waits(s, d, u)).GroupBy(u => u.Lane).OrderByDescending(g => g.Count()).First().Key;
            var there = s.Units.Where(u => u.Owner == me && u.Lane == lane && StreamGroups.Waits(s, d, u)).ToList();
            Debug.Log("groups: " + there.Count + " wait on trail " + lane + " at tick " + s.Tick);
            rig.LookAt(WorldSpace.FromMilli(StreamGroups.Front(s, d, me, lane)), 20f);
            yield return SimWait.Ticks(runner, 6);
            yield return CoreHudTest.Shot(doc, "groups-waiting", 1366, 768);
            var strip = root.Q(StreamControls.StripName).worldBound;
            foreach (var b in new[] { groups, nonstop })
            {
                Assert.Greater(b.worldBound.width, 80f);
                Assert.LessOrEqual(b.worldBound.xMax, strip.xMax, "inside the block");
                Assert.LessOrEqual(b.worldBound.yMax, strip.yMax);
            }
            while (s.Tick % d.houseRules.stream.groupTicks > 100 || s.Tick % d.houseRules.stream.groupTicks < 40) yield return null;
            Assert.IsFalse(there.Any(u => u.Waits), "they set off on the clock");
            yield return CoreHudTest.Shot(doc, "groups-setting-off", 1366, 768);

            Click(nonstop);
            yield return SimWait.Ticks(runner, 8);
            Assert.IsFalse(StreamGroups.On(s, me));
            Assert.IsFalse(s.Units.Any(u => u.Owner == me && u.Waits), "nobody waits any more");
            Assert.IsTrue(nonstop.ClassListContains("current") && !groups.ClassListContains("current"));
            yield return CoreHudTest.Shot(doc, "groups-nonstop", 1366, 768);
            yield return PressN();
            yield return SimWait.Ticks(runner, 8);
            Assert.IsTrue(StreamGroups.On(s, me), "N switches");
        }
    }
}
