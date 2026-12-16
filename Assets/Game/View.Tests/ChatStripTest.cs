using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The heroes' chat on Badlands (morale round), in HUD v2: the lines are hero-speech tapes in the event feed, the
    // morale row sits under the roster tiles clear of the other panels, and the Praise button lifts the team's morale.
    public class ChatStripTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator ChatShowsLinesStaysClearAndPraiseLiftsMorale()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var strip = root.Q("chat-strip");
            Assert.IsNotNull(strip);
            // UI declutter round: the morale row moved from under the roster tiles to the Advanced stats board.
            Assert.AreEqual("stats-morale", strip.parent.name, "the morale row is on the Advanced stats board");
            Assert.AreEqual(DisplayStyle.Flex, strip.resolvedStyle.display);

            foreach (var h in runner.Match.State.Heroes) h.Purse = 900 * 1000; // direct test write: purses to ask with
            yield return SimWait.Ticks(runner, 60);
            int said = 0;
            root.Q("event-feed").Query(className: "tape--chat").ForEach(_ => said++);
            Assert.Greater(said, 0, "heroes have said something in the feed");

            AdvancedStats.Current.SetOpen(true); // where the morale row shows now
            yield return null; yield return null;
            var rect = strip.worldBound;
            foreach (var other in new[] { "minimap", "resource-bar", "top-row", "board-panel", "hero-panel", "roster-strip", "ending-clock", "event-feed" })
            {
                var e = root.Q(other);
                if (e == null || e.resolvedStyle.display == DisplayStyle.None) continue;
                Assert.IsFalse(rect.Overlaps(e.worldBound), "the chat strip " + rect + " stays clear of " + other + " " + e.worldBound);
            }

            int before = MoraleSystem.TeamMorale(runner.Match.State, runner.HumanPlayer);
            var praise = root.Q<Button>("chat-praise");
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = praise; praise.SendEvent(submit); }
            yield return SimWait.Ticks(runner, 3);
            Assert.Greater(MoraleSystem.TeamMorale(runner.Match.State, runner.HumanPlayer), before);
            AdvancedStats.Current.SetOpen(false);

            runner.Layout = MapLayout.OneLane; runner.Restart();
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(DisplayStyle.None, root.Q("chat-strip").resolvedStyle.display, "no chat off Badlands");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
