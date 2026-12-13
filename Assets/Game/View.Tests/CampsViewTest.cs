using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Neutral camps and the Thunderbird on screen (camps round): once they spawn, each monster has a model in the world.
    public class CampsViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator CampsAndTheThunderbirdAppearInTheWorld()
        {
            yield return MatchScene.Load(); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Layout = MapLayout.Badlands;
            runner.Restart();
            yield return SimWait.Ticks(runner);
            var s = runner.Match.State;
            Assert.AreEqual(13, s.Lane.Camps.Length);
            foreach (var c in s.Lane.Camps) c.RespawnTicks = 1;
            yield return SimWait.Ticks(runner, 3);

            var views = Object.FindAnyObjectByType<UnitViews>();
            int monsters = 0, birds = 0;
            foreach (var u in s.Units)
            {
                if (u.Owner != Camps.Neutral) continue;
                monsters++;
                Assert.IsTrue(views.TryGet(u.Id, out var v), "monster " + u.Id + " has a view");
                if (Camps.IsBossUnit(s, runner.Match.Defs, u)) { birds++; StringAssert.StartsWith("thunderbird", v.gameObject.name); }
            }
            Assert.AreEqual(1, birds);
            Assert.Greater(monsters, 12);
            yield return SimWait.Ticks(runner);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
