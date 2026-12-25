using System.Collections;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Support round on screen, Meeting House round: the Support tab holds the one Meeting House; its panel offers the
    // boons as a pick-one group (BuildingAction.Group); picking one closes the group.
    public class SupportViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            yield return null;
        }

        [UnityTest]
        public IEnumerator PickingABoonClosesTheGroupAndShowsItInThePanel()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner, 3);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var m = runner.Match;

            Assert.IsNotNull(root.Q("roster-grit"), "grit bars on the roster");
            Assert.IsNotNull(root.Q("build-tab-support"), "a Support tab on Badlands");
            Assert.IsNotNull(root.Q("build-meetinghouse"), "the Meeting House on the build bar");
            Assert.IsNull(root.Q("build-docsoffice"), "the old support buildings are gone from Badlands");

            TestWorldGive(m, 0);
            Building house = null;
            yield return BuySectionTest.Build(runner, "meetinghouse", b => house = b, b => b.Complete && b.Workers > 0);
            placement.Select(house.Id);
            yield return null; yield return null;

            // The pick-one set: six boons in one boxed group with its caption, each its own support icon.
            var box = root.Q(className: "action-group");
            Assert.IsNotNull(box, "a pick is open: the boons show as a group");
            StringAssert.Contains("Pick a boon", box.Q<Label>(className: "action-group__caption").text);
            var picks = box.Query<Button>(className: "action-button").ToList();
            Assert.AreEqual(6, picks.Count, "all six boons are offered");
            var icons = new HashSet<string>();
            foreach (var p in picks) icons.Add(p.Q<DrawnIcon>().Key);
            Assert.AreEqual(6, icons.Count, "each boon has its own icon");
            Assert.IsNotNull(root.Q<Button>("buy-level"), "the upgrade action sits beside the boons");
            var card = BoonActions.Card(m.State, m.Defs, 0, house, (int)Boon.DocsOffice, false);
            StringAssert.Contains(m.Defs.support.docRespawnSpeedPercent[0] + "% faster", card.AllText(), "the hover card names the numbers");

            var tele = root.Q<Button>("pick-boon-telegraph");
            Assert.IsTrue(tele.enabledSelf);
            InfoCardControlsTest.Submit(tele);
            yield return SimWait.Ticks(runner, 8);
            yield return null;
            CollectionAssert.AreEqual(new[] { (int)Boon.Telegraph }, SupportSystem.Picks(m.State, 0));
            Assert.IsNull(root.Q(className: "action-group"), "the pick is spent: the group closes");
            Assert.IsNotNull(root.Q<Button>("boon-telegraph"), "the taken boon shows in the panel");

            LogAssert.NoUnexpectedReceived();
        }

        static void TestWorldGive(Match m, int player)
        {
            var p = m.State.Players[player];
            p.Wood += 2000 * 1000; p.Gold += 2000 * 1000; p.Food += 2000 * 1000;
        }
    }
}
