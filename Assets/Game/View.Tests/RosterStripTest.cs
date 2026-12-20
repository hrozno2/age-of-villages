using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The roster strip and the per-hero panel (stream B, task 6).
    public class RosterStripTest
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

        static IEnumerator OnBadlands()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            // Today's five heroes, as these tests were written for (no comp drawn).
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            runner.Layout = MapLayout.Badlands; runner.Restart();
            yield return SimWait.Ticks(runner);
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; }

        static RosterStrip Strip()
        {
            var hud = Object.FindAnyObjectByType<HudController>();
            var parts = (IHudPart[])typeof(HudController).GetField("parts", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(hud);
            foreach (var p in parts) if (p is RosterStrip r) return r;
            return null;
        }

        static VisualElement Root() { return Object.FindAnyObjectByType<UIDocument>().rootVisualElement; }

        [UnityTest]
        public IEnumerator RosterShowsOneTilePerHero()
        {
            yield return OnBadlands();
            var root = Root();
            var strip = root.Q("roster-strip");
            Assert.IsNotNull(strip);
            Assert.AreEqual(5, strip.childCount);
            var names = new[] { "The Marshal", "The Preacher", "The Tinkerer", "The Prospector", "The Outlaw" };
            var lanes = new[] { "South trail", "South trail", "Middle trail", "North trail", "Roaming" };
            for (int slot = 0; slot < 5; slot++)
            {
                var tile = root.Q("roster-tile-" + slot);
                Assert.IsNotNull(tile, "tile " + slot);
                // Match screen redesign: the face alone; the card beside it, on hover, says the rest.
                var card = Strip().FaceCard(slot);
                Assert.AreEqual(names[slot], card.Title);
                StringAssert.StartsWith(lanes[slot] + ", level 1", card.Effects[0]);
                Assert.Greater(card.Effects.Count, 2, "what it does, what it has");
            }
            // Under each face, what the hero is doing now.
            for (int slot = 0; slot < 5; slot++) Assert.IsNotEmpty(root.Q<Label>("roster-doing-" + slot).text, "what hero " + slot + " is doing");
            Assert.AreEqual("Lane", root.Q<Button>("hero-focus-push").text);
            Assert.IsTrue(root.Q<Button>("hero-focus-points").ClassListContains("hidden"));

            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.OneLane; runner.Restart();
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(1, root.Q("roster-strip").childCount);
            StringAssert.StartsWith("Lane, level 1", Strip().FaceCard(0).Effects[0]);
            Assert.AreEqual("Push", root.Q<Button>("hero-focus-push").text);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ClickingATileSelectsThatHero()
        {
            yield return OnBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Root();
            Click(root.Q<Button>("roster-tile-3"));
            yield return null; yield return null;
            Assert.AreEqual("The Prospector", root.Q<Label>("hero-name").text);
            Assert.IsTrue(root.Q("roster-tile-3").ClassListContains("selected"));
            Assert.AreEqual(DisplayStyle.Flex, root.Q("selection-slot").resolvedStyle.display, "the click opens the full card");
            Assert.IsFalse(root.Q("roster-tile-0").ClassListContains("selected"));

            Click(root.Q<Button>("hero-stance-careful"));
            yield return SimWait.Ticks(runner, 2);
            var s = runner.Match.State;
            for (int slot = 0; slot < 5; slot++)
                Assert.AreEqual(slot == 3 ? HeroStance.Careful : HeroStance.Steady, Teams.At(s, runner.HumanPlayer, slot).Stance, "slot " + slot);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SpaceCyclesAndCopesWithTheWholeTeamDead()
        {
            yield return OnBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            var cam = Camera.main;
            var s = runner.Match.State;
            Assert.AreEqual(0, panel.Slot);
            panel.CycleNext();
            Assert.AreEqual(1, panel.Slot);

            for (int slot = 0; slot < 5; slot++) HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, slot)).Hp = 0;
            yield return SimWait.Ticks(runner, 2);
            var root = Root();
            StringAssert.StartsWith("Down 0:", root.Q<Label>("roster-doing-0").text);
            for (int slot = 0; slot < 5; slot++)
                Assert.IsTrue(root.Q("roster-tile-" + slot).ClassListContains("dead"), "tile " + slot);
            var before = cam.transform.position;
            Assert.DoesNotThrow(() => panel.CycleNext());
            Assert.AreEqual(2, panel.Slot);
            yield return null;
            Assert.AreEqual(before, cam.transform.position, "the camera stays");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
