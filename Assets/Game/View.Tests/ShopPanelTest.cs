using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The Hero Shop screen on Badlands: opened by selecting the shop, crafts through its buttons, the serving order.
    public class ShopPanelTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [TearDown]
        public void Unpin() { MatchRunner.PinComps = null; }

        static IEnumerator Open(System.Action<MatchRunner, VisualElement> found)
        {
            // Today's five heroes, as these tests were written for (no comp drawn).
            MatchRunner.PinComps = new[] { TeamComps.Classic, TeamComps.Classic };
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var shop = ShopSystem.BuildingOf(runner.Match.State, 0);
            Assert.IsNotNull(shop, "the town has a Hero Shop");
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.None, root.Q("shop-panel").resolvedStyle.display, "closed until the shop is selected");
            placement.Select(shop.Id);
            yield return null; yield return null;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("shop-panel").resolvedStyle.display, "selecting the shop opens it");
            var shopRect = root.Q("shop-panel").worldBound;
            foreach (var other in new[] { "hero-panel", "roster-strip", "info-card" })
            {
                var e = root.Q(other) ?? root.Q(className: other);
                if (e == null || e.resolvedStyle.display == DisplayStyle.None) continue;
                Assert.IsFalse(shopRect.Overlaps(e.worldBound), "the shop panel " + shopRect + " stays clear of " + other + " " + e.worldBound);
            }
            found(runner, root);
        }

        [UnityTest]
        public IEnumerator SelectingTheShopOpensItAndACraftLandsOnTheShelf()
        {
            MatchRunner runner = null; VisualElement root = null;
            yield return Open((r, v) => { runner = r; root = v; });
            var m = runner.Match;
            var shop = ShopSystem.BuildingOf(m.State, 0);
            m.State.Players[0].Wood = m.State.Players[0].Gold = 500 * 1000; // direct test write: stock to craft with
            runner.Enqueue(new SetWorkers { Player = 0, BuildingId = shop.Id, Count = 3 });
            yield return SimWait.Ticks(runner, 6);

            var caps = root.Q<Button>("shop-craft-blastingcaps");
            Assert.IsTrue(caps.enabledSelf, "Blasting Caps can be crafted at once");
            StringAssert.StartsWith("Blasting Caps — 20 wood, 30 gold", caps.Q<Label>(className: "trade-button__text").text);
            var knife = root.Q<Button>("shop-craft-trailknife");
            Assert.IsFalse(knife.enabledSelf);
            Assert.AreEqual("Needs a finished Smithy", knife.Q<Label>(className: "buy-reason").text);

            InfoCardControlsTest.Submit(caps);
            yield return SimWait.Ticks(runner, 6);
            StringAssert.Contains("Blasting Caps", root.Q("shop-queue").Q<Label>(className: "buy-job").text);

            runner.DebugFastForward(200);
            yield return SimWait.Ticks(runner, 6);
            StringAssert.StartsWith("Blasting Caps", root.Q<Label>("shop-shelf").text);

            InfoCardControlsTest.Submit(root.Q<Button>("shop-close"));
            yield return null; yield return null;
            Assert.AreEqual(DisplayStyle.None, root.Q("shop-panel").resolvedStyle.display, "Close shuts it");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheServingOrderMovesWithItsButtons()
        {
            MatchRunner runner = null; VisualElement root = null;
            yield return Open((r, v) => { runner = r; root = v; });
            var sp = ShopSystem.Of(runner.Match.State, 0);
            StringAssert.StartsWith("1. The Marshal", root.Q("shop-hero-0").Q<Label>(className: "info-row__value").text);
            Assert.IsFalse(root.Q<Button>("shop-up-0").enabledSelf, "the first cannot go higher");

            InfoCardControlsTest.Submit(root.Q<Button>("shop-up-2"));
            yield return SimWait.Ticks(runner, 6);
            InfoCardControlsTest.Submit(root.Q<Button>("shop-up-1"));
            yield return SimWait.Ticks(runner, 6);
            CollectionAssert.AreEqual(new[] { 2, 0, 1, 3, 4 }, sp.Serving);
            StringAssert.StartsWith("1. The Tinkerer", root.Q("shop-hero-0").Q<Label>(className: "info-row__value").text);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
