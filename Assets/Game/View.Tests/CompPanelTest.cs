using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The comp read-out (team comps round): it names the human's comp and ticks a want when the town gets it.
    public class CompPanelTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; }

        [UnityTest]
        public IEnumerator TheReadOutShowsTheCompAndTicksAWant()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            MatchRunner.PinComps = new[] { "revival", "powdergang" };
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var panel = root.Q("comp-panel");
            Assert.IsNotNull(panel);
            Assert.AreEqual(DisplayStyle.Flex, panel.resolvedStyle.display);
            StringAssert.Contains("THE REVIVAL", root.Q<Label>("comp-name").text);
            StringAssert.Contains("The Powder Gang", root.Q<Label>("comp-enemy").text);
            var want = root.Q<Label>("comp-want-2");
            StringAssert.StartsWith("[ ] Tin stars", want.text);

            var d = runner.Match.Defs;
            runner.Match.State.Tech.Players[runner.HumanPlayer].Done[TownTech.ResearchIndex(d, "tinstars")] = true;
            yield return SimWait.Ticks(runner, 3);
            StringAssert.StartsWith("[x] Tin stars", want.text);

            // Collapsible: the header hides the body.
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                var toggle = root.Q<Button>("comp-toggle");
                submit.target = toggle;
                toggle.SendEvent(submit);
            }
            yield return null; yield return null;
            Assert.AreEqual(DisplayStyle.None, root.Q("comp-body").resolvedStyle.display);

            runner.Layout = MapLayout.OneLane;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(DisplayStyle.None, root.Q("comp-panel").resolvedStyle.display, "no comps off Badlands");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
