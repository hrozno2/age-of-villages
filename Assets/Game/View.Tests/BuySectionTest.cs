using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The Buy section on the building card (stream C): purchases go through its buttons, and the card shows the result.
    public class BuySectionTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [UnityTest]
        public IEnumerator BuySectionBuysALevelAndThePipsShowIt()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            m.State.Tech.Players[0].HallTier = 2; // direct test write: the town is already a Town
            Building house = null;
            yield return Build(runner, "house", b => house = b, b => b.Complete);

            placement.Select(house.Id);
            yield return null; yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("buy-section").resolvedStyle.display, "the card shows the Buy section");
            var level = root.Q<Button>("buy-level");
            Assert.AreEqual("Buy level 2 — 30 wood · 10 s", level.Q<Label>(className: "trade-button__text").text);
            Assert.IsTrue(level.enabledSelf);

            InfoCardControlsTest.Submit(level);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("buy-job").parent.resolvedStyle.display, "the job shows its progress");
            StringAssert.StartsWith("Building level 2", root.Q<Label>("buy-job").text);

            runner.DebugFastForward(101);
            yield return null; yield return null;
            Assert.AreEqual(2, TownTech.Level(m.State, house));
            Assert.AreEqual("520 / 520", root.Q<Label>("info-hp").text);
            Assert.AreEqual("7 people", root.Q<Label>("info-output").text);
            bool pips = false;
            foreach (var l in root.Query<Label>(className: "level-pips").ToList())
                if (!l.ClassListContains("hidden") && l.text == "◆◆◇") pips = true;
            Assert.IsTrue(pips, "a level-pips label shows over the house");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ResearchRowsShowCostAndReason()
        {
            yield return MatchScene.Load(); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;
            Building smithy = null;
            yield return Build(runner, "smithy", b => smithy = b, b => b.Complete && b.Workers > 0);
            m.State.Players[0].Wood = m.State.Players[0].Gold = 1000 * 1000; // direct test write: a full purse
            m.State.Tech.Players[0].HallTier = 3; // direct test write: every act is open (pace: Weapons I from the second)

            placement.Select(smithy.Id);
            yield return null; yield return null;
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var w1 = root.Q<Button>("buy-research-weapons1");
            var w2 = root.Q<Button>("buy-research-weapons2");
            Assert.IsTrue(w1.enabledSelf);
            StringAssert.Contains("60 wood, 80 gold", w1.Q<Label>(className: "trade-button__text").text);
            Assert.IsFalse(w2.enabledSelf);
            Assert.AreEqual("Needs Weapons I", w2.Q<Label>(className: "buy-reason").text);

            InfoCardControlsTest.Submit(w1);
            yield return SimWait.Ticks(runner);
            StringAssert.Contains("Weapons I", root.Q<Label>("buy-job").text);
            Assert.IsFalse(w1.enabledSelf, "the Smithy is busy");

            runner.DebugFastForward(301);
            yield return null; yield return null;
            Assert.IsTrue(TownTech.Done(m.State, 0, TownTech.ResearchIndex(m.Defs, "weapons1")));
            Assert.AreEqual("Done", w1.Q<Label>(className: "buy-reason").text);
            Assert.AreEqual(DisplayStyle.None, root.Q<Label>("buy-job").parent.resolvedStyle.display, "no job runs");
            LogAssert.NoUnexpectedReceived();
        }

        // Places a building of this def for player 0 and fast-forwards until `done` holds for it.
        internal static IEnumerator Build(MatchRunner runner, string id, System.Action<Building> found, System.Func<Building, bool> done)
        {
            var m = runner.Match;
            int def = DefIndex.Building(m.Defs, id);
            // Direct test write: the pace's acts are not what these tests are about, so the hall is as far as the building needs.
            m.State.Tech.Players[0].HallTier = System.Math.Max(m.State.Tech.Players[0].HallTier, m.Defs.buildings[def].hallTier);
            var spot = MatchSceneSmokeTest.FindValidSpot(m, 0, def);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = def, Origin = spot });
            Building b = null;
            for (int i = 0; i < 60 && (b == null || !done(b)); i++)
            {
                runner.DebugFastForward(50);
                yield return null;
                b = InfoCardControlsTest.BuildingAt(m, spot);
            }
            Assert.IsNotNull(b, id + " was placed");
            Assert.IsTrue(done(b), id + " is ready");
            found(b);
        }
    }
}
