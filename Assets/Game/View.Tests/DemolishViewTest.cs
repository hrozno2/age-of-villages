using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Demolish: the building panel offers Cancel on a planned building of ours, Demolish (asking "Sure?" first) on a
    // finished one, and neither on the town hall or another town's building.
    public class DemolishViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static Button Q(VisualElement root, string name) { return root.Q<Button>(name); }

        [UnityTest]
        public IEnumerator CancelAndDemolishShowOnTheRightBuildings()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var m = runner.Match;
            var s = m.State;
            int me = runner.HumanPlayer;

            // The town hall stays: neither button.
            placement.Select(s.Occupancy.BuildingAt(s.Map.TownHalls[me]));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsNull(Q(root, DemolishActions.DemolishName), "no Demolish on the hall");
            Assert.IsNull(Q(root, DemolishActions.CancelName), "no Cancel on the hall");

            // Another town's building: neither.
            placement.Select(s.Occupancy.BuildingAt(s.Map.TownHalls[1 - me]));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsNull(Q(root, DemolishActions.DemolishName));
            Assert.IsNull(Q(root, DemolishActions.CancelName));

            // A planned house: Cancel only, and it goes.
            s.Players[me].Wood = s.Players[me].Gold = 900000;
            int house = DefIndex.Building(m.Defs, "house");
            var spot = MatchSceneSmokeTest.FindValidSpot(m, me, house);
            runner.Enqueue(new PlaceBuilding { Player = me, Def = house, Origin = spot });
            yield return SimWait.Ticks(runner, 2);
            var site = InfoCardControlsTest.BuildingAt(m, spot);
            Assert.IsNotNull(site, "the house was placed");
            Assert.IsFalse(site.Complete);
            placement.Select(site.Id);
            yield return SimWait.Ticks(runner, 3);
            var cancel = Q(root, DemolishActions.CancelName);
            Assert.IsNotNull(cancel, "a planned house has Cancel");
            Assert.IsNull(Q(root, DemolishActions.DemolishName), "and no Demolish");
            InfoCardControlsTest.Submit(cancel);
            yield return SimWait.Ticks(runner, 3);
            Assert.IsNull(InfoCardControlsTest.BuildingAt(m, spot), "cancelled: the ground is free");

            // A finished house: Demolish, which asks first.
            Building mill = null;
            yield return BuySectionTest.Build(runner, "house", b => mill = b, b => b.Complete);
            placement.Select(mill.Id);
            yield return SimWait.Ticks(runner, 6);
            var demolish = Q(root, DemolishActions.DemolishName);
            Assert.IsNotNull(demolish, "a finished house has Demolish");
            Assert.IsNull(Q(root, DemolishActions.CancelName), "and no Cancel");
            InfoCardControlsTest.Submit(demolish);
            yield return SimWait.Ticks(runner, 6);
            Assert.IsTrue(DemolishActions.Armed(mill.Id), "the first click asks");
            Assert.IsFalse(Demolition.TearingDown(s, mill.Id), "and sends nothing yet");
            InfoCardControlsTest.Submit(Q(root, DemolishActions.DemolishName));
            yield return SimWait.Ticks(runner, 3);
            Assert.IsTrue(Demolition.TearingDown(s, mill.Id), "the second click tears it down");
            placement.Select(0);
        }
    }
}
