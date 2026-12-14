using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Support round on screen: the Support tab, grit bars, and a team call made from its button once a Telegraph
    // Office stands; the call panel overlaps no other visible top-level panel.
    public class SupportViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator ATelegraphOfficeLetsThePlayerCallTheTeam()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner, 3);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;

            var calls = root.Q("team-calls");
            Assert.IsNotNull(calls, "the team call panel exists");
            Assert.IsFalse(calls.ClassListContains("hidden"), "shown on Badlands");
            var group = root.Q<Button>("team-call-0");
            Assert.IsFalse(group.enabledSelf, "no Telegraph Office yet");
            Assert.IsNotNull(root.Q("roster-grit"), "grit bars on the roster");
            Assert.IsNotNull(root.Q("build-tab-support"), "a Support tab on Badlands");
            Assert.IsNotNull(root.Q("build-docsoffice"), "the Doc's Office on the build bar");

            foreach (var other in root.Children())
            {
                if (other == calls || other.ClassListContains("hidden") || other.resolvedStyle.display == DisplayStyle.None) continue;
                if (other.pickingMode == PickingMode.Ignore || other.worldBound.width <= 0 || other.worldBound.width >= root.worldBound.width * 0.9f) continue;
                Assert.IsFalse(calls.worldBound.Overlaps(other.worldBound), "team calls overlap " + other.name);
            }

            TestWorldGive(m, 0);
            Building tele = null;
            yield return BuySectionTest.Build(runner, SupportSystem.Telegraph, b => tele = b, b => b.Complete && b.Workers > 0);
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(group.enabledSelf, "Group up is ready");
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = group;
                group.SendEvent(submit);
            }
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(1, SupportSystem.Side(m.State, 0).CallsIssued, "the button made the call");
            Assert.IsTrue(group.ClassListContains("running"));
            LogAssert.NoUnexpectedReceived();
        }

        static void TestWorldGive(Match m, int player)
        {
            var p = m.State.Players[player];
            p.Wood += 2000 * 1000; p.Gold += 2000 * 1000; p.Food += 2000 * 1000;
        }
    }
}
