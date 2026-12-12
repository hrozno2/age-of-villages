using System.Collections;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    public class MatchSceneSmokeTest
    {
        // The project's startup services (Assets/PlayerAuthentication) sign in when Play mode starts and log the
        // result. Waiting for that here keeps its log out of the test's own log scope, so NoUnexpectedReceived
        // judges only what the match scene logs.
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator MatchSceneRunsWithoutErrors()
        {
            yield return SceneManager.LoadSceneAsync("Match");
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner);
            yield return new WaitForSeconds(3f);
            Assert.Greater(runner.Match.State.Tick, 20);
            LogAssert.NoUnexpectedReceived();
            Assert.IsNotNull(Object.FindAnyObjectByType<MapView>());
            Assert.GreaterOrEqual(Object.FindObjectsByType<BuildingView>().Length, 2);
        }
    }
}
