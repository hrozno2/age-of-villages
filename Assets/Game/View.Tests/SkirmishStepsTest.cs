using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Races round: the skirmish setup goes map, people, flags; one step shows at a time; the race reaches the match.</summary>
    public class SkirmishStepsTest
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator TheSetupGoesGroundPeopleFlagsAndTheRaceReachesTheMatch()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            bool had = RaceUnlocks.Unlocked("glacian");
            RaceUnlocks.Forget("glacian");
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.NewGame();
            yield return null;
            Assert.AreEqual(0, menu.Step);
            Assert.IsTrue(Shown(root, "map-row") && !Shown(root, "race-grid") && !Shown(root, "faction-grid"), "step 1 shows only the ground");
            Assert.AreEqual("Next", root.Q<Button>("team-continue").text);
            Assert.AreEqual("", menu.Weather, "clear skies until picked");
            Assert.IsNotNull(root.Q<Button>("weather-clear"));
            // Weather mechanics round: a map with a climate starts on it; the player's pick for that map holds, Clear included.
            menu.PickMap(MapLayout.BitterFlats);
            yield return null;
            Assert.AreEqual("heat", menu.Weather, "Bitter Flats starts on its own weather");
            Assert.IsTrue(root.Q<Button>("weather-heat").ClassListContains("fe-seg--on"));
            StringAssert.StartsWith("This map's own weather.", root.Q<Label>("weather-line").text);
            menu.PickWeather("");
            Assert.AreEqual("", menu.Weather, "Clear stays available");
            menu.PickMap(MapLayout.Badlands);
            Assert.AreEqual("", menu.Weather);
            menu.PickMap(MapLayout.BitterFlats);
            Assert.AreEqual("", menu.Weather, "the pick made for this map holds");
            menu.PickMap(MapLayout.Badlands);
            yield return null;
            menu.PickWeather("dust");
            yield return null;
            Assert.IsTrue(root.Q<Button>("weather-dust").ClassListContains("fe-seg--on"));
            StringAssert.Contains("new fighters -6% health", root.Q<Label>("weather-line").text);

            menu.NextStep();
            yield return null;
            Assert.AreEqual(1, menu.Step);
            Assert.IsTrue(!Shown(root, "map-row") && Shown(root, "race-grid") && !Shown(root, "faction-grid"), "step 2 shows only the people");
            Assert.AreEqual(4, root.Q("race-grid").childCount, "four races");
            // The Glacians sleep until the campaign wakes them: the card is there, locked, and cannot be picked.
            Assert.IsNotNull(root.Q("race-locked-glacian"), "the locked race says so on its card");
            Assert.IsNull(root.Q("rival-race-glacian"), "and is not offered as the rival");
            menu.PickRace("glacian");
            Assert.AreNotEqual("glacian", menu.PlayerRace);
            Assert.AreEqual("glacian", CampaignText.Load().Discovery("t31").UnlocksRace, "the Sleepers' Vault wakes them");
            Assert.IsTrue(RaceUnlocks.Unlock("glacian"));
            menu.PickRace("glacian");
            yield return null;
            Assert.IsNull(root.Q("race-locked-glacian"));
            menu.PickRivalRace("orc");
            yield return null;

            menu.NextStep();
            yield return null;
            Assert.AreEqual(2, menu.Step);
            Assert.IsTrue(!Shown(root, "race-grid") && Shown(root, "faction-grid") && Shown(root, "posse"), "step 3 shows the flags and the posse");
            Assert.AreEqual("Ride out", root.Q<Button>("team-continue").text);
            menu.PrevStep();
            Assert.AreEqual(1, menu.Step);
            Assert.AreEqual("glacian", menu.PlayerRace, "going back keeps the choice");
            menu.NextStep();

            menu.NextStep();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 40f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner);
            CollectionAssert.AreEqual(new[] { "glacian", "orc" }, runner.Session.Races);
            Assert.AreEqual("glacian", RaceSystem.Def(runner.Match.State, runner.Match.Defs, 0).id);
            Assert.AreEqual("dust", runner.Match.State.Weather.id, "the picked weather reaches the match");
            yield return null;
            StringAssert.StartsWith("Dust Storm in ", WeatherHud.LastLine);

            // A quick save of the race match loads back from its snapshot, races and all.
            runner.DebugFastForward(300);
            runner.Paused = true;
            int tick = runner.Match.State.Tick;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            runner.Load(SaveSlots.Quick);
            float until = Time.realtimeSinceStartup + 60f;
            yield return null;
            while (runner.IsLoading && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsFalse(runner.IsLoading, "the load finished");
            Assert.AreEqual(SaveFile.LoadPath.None, runner.ReplayPath, "loaded from the snapshot, not by replaying");
            Assert.AreEqual(tick, runner.Match.State.Tick);
            CollectionAssert.AreEqual(new[] { "glacian", "orc" }, runner.Session.Races);
            Assert.AreEqual("dust", runner.Match.State.Weather.id, "and its weather");

            if (!had) RaceUnlocks.Forget("glacian");
            PlayerPrefs.DeleteKey(SkirmishSetup.WeatherKey); PlayerPrefs.DeleteKey(SkirmishSetup.WeatherForKey);
            PlayerPrefs.DeleteKey(SkirmishSetup.RaceKey); PlayerPrefs.DeleteKey(SkirmishSetup.RivalRaceKey);
            // Leave no setup behind for the tests that start matches directly.
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static bool Shown(VisualElement root, string name)
        {
            for (var e = root.Q(name); e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None) return false;
            return root.Q(name) != null;
        }
    }
}
