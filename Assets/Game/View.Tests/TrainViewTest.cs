using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // The Badlands railway on screen: the crossing lights flash through the warning and the locomotive shows on the
    // track while the train runs.
    public class TrainViewTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator TheTrainWarnsAndRunsOnScreen()
        {
            yield return MatchScene.Load(MapLayout.Badlands); yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugSpeed = 8;
            var view = runner.GetComponent<TrainView>();
            Assert.IsNotNull(view, "the runner has a train view");
            var s = runner.Match.State;
            s.Lane.Train.NextRun = s.Tick + runner.Match.Defs.train.warningTicks;
            yield return SimWait.Ticks(runner, 5);
            Assert.AreEqual(TrainPhase.Warning, s.Lane.Train.Phase);
            Assert.IsTrue(view.SignalsOn);
            yield return SimWait.Ticks(runner, runner.Match.Defs.train.warningTicks + 20);
            Assert.AreEqual(TrainPhase.Running, s.Lane.Train.Phase);
            Assert.IsNotNull(view.Locomotive);
            Assert.IsTrue(view.Locomotive.gameObject.activeInHierarchy, "the locomotive is on the track");
            runner.DebugSpeed = 1;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
