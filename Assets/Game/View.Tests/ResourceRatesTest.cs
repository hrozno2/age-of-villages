using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    public class ResourceRatesTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator BuyingABuildingDoesNotChangeTheRate()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var m = runner.Match;
            var wood = root.Q<Label>("wood-rate");
            var gold = root.Q<Label>("gold-rate");
            Assert.AreEqual(DisplayStyle.Flex, wood.resolvedStyle.display, "the rate shows from the start");
            int woodBefore = hud.Rates.Shown("Wood"), goldBefore = hud.Rates.Shown("Gold");
            string woodText = wood.text, goldText = gold.text;
            int stockBefore = m.State.Players[0].Wood;

            // A house: its cost comes off the stock at once, which a sampled rate showed as a dip.
            int house = DefIndex.Building(m.Defs, "house");
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = MatchSceneSmokeTest.FindValidSpot(m, 0, house) });
            yield return SimWait.Ticks(runner, 5);
            Assert.Less(m.State.Players[0].Wood, stockBefore, "the house was paid for");
            Assert.AreEqual(woodBefore, hud.Rates.Shown("Wood"));
            Assert.AreEqual(goldBefore, hud.Rates.Shown("Gold"));
            Assert.AreEqual(woodText, wood.text);
            Assert.AreEqual(goldText, gold.text);
            Assert.AreEqual(EconomySystem.RatePerMinute(m.State, m.Defs, 0, "Wood") / 1000, hud.Rates.Shown("Wood"));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
