using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Terrain = AgeOfVillages.Sim.Terrain;

namespace AgeOfVillages.View.Tests
{
    // The Badlands map on screen: its size, lanes, minimap, the ending clock and the Sundown end screen.
    public class BadlandsViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static IEnumerator LoadBadlands()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
        }

        [UnityTest]
        public IEnumerator TargetBarOnBadlandsIsPushAndDefend()
        {
            yield return LoadBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var buttons = root.Q("target-bar").Query<Button>().ToList();
            Assert.AreEqual(2, buttons.Count);
            Assert.AreEqual("Defend", buttons[0].Q<Label>(className: "target-button__name").text);
            Assert.AreEqual("Push", buttons[1].Q<Label>(className: "target-button__name").text);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheMapCoversAllOfBadlands()
        {
            yield return LoadBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var view = Object.FindAnyObjectByType<MapView>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var rts = Object.FindAnyObjectByType<RtsCamera>();
            var map = runner.Match.State.Map;

            Assert.AreEqual(new Vector3(128, 1, 128), view.MapBounds.size);
            Assert.AreEqual(10, view.Roads.Length);
            int forest = 0;
            for (int i = 0; i < map.Tiles.Length; i++) if (map.Tiles[i] == Terrain.Forest) forest++;
            Assert.Greater(forest, 0);
            Assert.GreaterOrEqual(view.TreeCount, forest);

            var mm = hud.Root.Q("minimap-map");
            var corner = hud.Minimap.ToMinimap(new Vector3(128, 0, 0));
            // Inside the map's brass rim.
            Assert.AreEqual(mm.contentRect.width, corner.x, 1.5f);
            Assert.AreEqual(mm.contentRect.height, corner.y, 1.5f);

            rts.LookAt(new Vector3(200, 0, -50), 24);
            Assert.AreEqual(128f, rts.Focus.x, 0.01f);
            Assert.AreEqual(0f, rts.Focus.z, 0.01f);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator MinimapShowsBothBadlandsHalls()
        {
            yield return LoadBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var s = runner.Match.State;
            var hallDef = runner.Match.Defs.buildings[DefIndex.Building(runner.Match.Defs, Placement.TownHallId)];
            for (int i = 0; i < 2; i++)
            {
                var mark = root.Q("minimap-hall-" + i);
                Assert.IsNotNull(mark, "hall " + i);
                Assert.AreEqual(DisplayStyle.Flex, mark.resolvedStyle.display, "hall " + i + " shown");
                var expected = hud.Minimap.ToMinimap(WorldSpace.FootprintCenter(s.Map.TownHalls[i], hallDef.width, hallDef.height));
                var centre = mark.layout.center - root.Q("minimap-map").contentRect.position; // inside the brass rim
                Assert.AreEqual(expected.x, centre.x, 1.5f, "hall " + i + " x");
                Assert.AreEqual(expected.y, centre.y, 1.5f, "hall " + i + " y");
            }
            Assert.Less(root.Q("minimap-hall-0").layout.x, root.Q("minimap-hall-1").layout.x);
            Assert.Greater(root.Q("minimap-hall-0").layout.y, root.Q("minimap-hall-1").layout.y);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheEndingClockCountsDownToHighNoon()
        {
            yield return LoadBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var clock = root.Q<Label>("ending-clock");
            Assert.IsNotNull(clock);
            Assert.AreNotEqual(DisplayStyle.None, clock.resolvedStyle.display);
            StringAssert.StartsWith("High noon in ", clock.text);

            runner.Match.Defs.lane.highNoonStartTicks = runner.Match.State.Tick;
            yield return SimWait.Ticks(runner);
            StringAssert.StartsWith("HIGH NOON +25%", clock.text); // integration pass: creep damage step tuned from 10 to 25
            Assert.IsTrue(clock.ClassListContains("ending-clock--noon"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TheEndingClockIsHiddenOnOneLane()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var clock = root.Q<Label>("ending-clock");
            Assert.IsNotNull(clock);
            Assert.AreEqual(DisplayStyle.None, clock.resolvedStyle.display);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SundownEndsTheMatchWithItsOwnWords()
        {
            yield return LoadBadlands();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            runner.Match.Defs.lane.sundownTicks = runner.Match.State.Tick + 3;
            float giveUp = Time.realtimeSinceStartup + 10f;
            while (runner.Match.State.Winner == Winner.None && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner);
            yield return null; yield return null;
            var title = root.Q<Label>("end-title").text;
            Assert.IsTrue(title == "Draw" || title == "Victory" || title == "Defeat", title);
            StringAssert.StartsWith("Sundown: ", root.Q<Label>("end-subtitle").text);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
