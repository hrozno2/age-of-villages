using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Gathering on screen (gathering round): on Badlands the resource points and haulers show in the world, and a
    // selected camp's info card names its haulers, trip time and income.
    public class GatheringViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator AMineOnAPointShowsHaulersAndItsInfoLine()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var m = runner.Match;
            Assert.IsNotNull(m.State.Map.ResourcePoints);
            var view = runner.GetComponent<GatherView>();
            Assert.IsNotNull(view, "the HUD adds the gathering view");
            yield return null;
            Assert.IsTrue(view.ShowsPoints, "resource points are drawn");
            var bar = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.IsNotNull(bar.Q<Button>("build-mine"), "the camps are on the build bar");
            Assert.IsNull(bar.Q<Button>("build-farm"), "the replaced producers are not");

            int mineDef = DefIndex.Building(m.Defs, "mine");
            m.State.Players[0].Wood += 200000;
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = mineDef, Origin = new TilePos(21, 17) });
            Building mine = null;
            for (int i = 0; i < 40 && (mine == null || !mine.Complete || mine.Workers == 0); i++)
            {
                runner.DebugFastForward(50);
                yield return null;
                mine = null;
                foreach (var b in m.State.Buildings) if (b.Def == mineDef && b.Owner == 0) mine = b;
            }
            Assert.IsNotNull(mine, "the mine was built");
            Assert.Greater(mine.Workers, 0);
            yield return null; yield return null;
            Assert.Greater(view.ShownHaulers, 0, "haulers are on screen");

            Object.FindAnyObjectByType<PlacementController>().Select(mine.Id);
            yield return SimWait.Ticks(runner, 3);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            var line = root.Q<Label>("info-gather");
            Assert.IsNotNull(line);
            Assert.IsFalse(line.ClassListContains("hidden"));
            StringAssert.Contains("Haulers", line.text);
            StringAssert.Contains("gold/min", line.text);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
