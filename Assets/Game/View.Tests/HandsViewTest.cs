using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The computer's levels as the player meets them: what is preselected, what an older save plays, and the one offer after a loss on Regular.</summary>
    public class HandsViewTest
    {
        KeptPrefs kept;

        [SetUp]
        public void Keep() { kept = new KeptPrefs(EndScreen.EasierKey); PlayerPrefs.DeleteKey(EndScreen.EasierKey); }

        [TearDown]
        public void PutBack() { kept.Dispose(); }

        static IEnumerator Lose()
        {
            yield return null; yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            float giveUp = Time.realtimeSinceStartup + 20f;
            while (Easier().parent.parent.parent.ClassListContains("hidden") && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static Button Easier() { return Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>().rootVisualElement.Q<Button>("end-easier"); }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheFirstLossOnRegularOffersTenderfootAndNoLaterOneDoes()
        {
            MatchLaunch.StartSkirmish(new SkirmishSetup { Difficulty = Difficulty.Regular });
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(BotLevels.Normal, runner.Session.BotLevel);
            yield return Lose();
            Assert.IsFalse(Easier().ClassListContains("hidden"), "offered");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = Easier(); Easier().SendEvent(e); }
            yield return null;
            Assert.AreEqual(BotLevels.Easy, runner.Session.BotLevel, "pressed: the next match is on Tenderfoot");
            yield return Lose();
            Assert.IsTrue(Easier().ClassListContains("hidden"), "nothing is easier to offer");
            SkirmishSetup.Last.Difficulty = Difficulty.Regular;
            runner.Restart();
            yield return Lose();
            Assert.IsTrue(Easier().ClassListContains("hidden"), "once is enough");
        }

        [Test]
        public void AnOlderSaveOfARegularMatchPlaysOnAsRegular()
        {
            Assert.AreEqual(Difficulty.Tenderfoot, new SkirmishSetup().Difficulty, "the easiest is picked to begin with");
            foreach (Difficulty d in System.Enum.GetValues(typeof(Difficulty)))
                Assert.AreEqual(d, SkirmishSetup.Of(new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), botLevel: SkirmishSetup.Levels[(int)d], houseRules: Stream.Id), 0, true).Difficulty);
            var old = new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: Stream.Id);
            SkirmishSetup.Read(SaveFile.From(old), old);
            Assert.AreEqual(BotLevels.Normal, old.EnemyBot.Level);
            Assert.AreEqual(Difficulty.Regular, SkirmishSetup.Last.Difficulty);
        }
    }
}
