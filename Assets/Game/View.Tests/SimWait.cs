using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Waits measured in simulation ticks rather than seconds, so a slow frame rate cannot make a test flaky.</summary>
    internal static class SimWait
    {
        const float GiveUpSeconds = 10f;

        /// <summary>
        /// Yields frames until the runner's match has run this many more ticks (or has ended), then one frame more so
        /// the views show the result. Fails if the ticks do not come within 10 seconds.
        /// </summary>
        public static IEnumerator Ticks(MatchRunner runner, int ticks = 2)
        {
            var m = runner.Match;
            int target = m.State.Tick + ticks;
            float giveUp = Time.realtimeSinceStartup + GiveUpSeconds;
            while (m.State.Tick < target && m.State.Winner == Winner.None && Time.realtimeSinceStartup < giveUp)
                yield return null;
            Assert.IsTrue(m.State.Tick >= target || m.State.Winner != Winner.None,
                "the match ran " + (m.State.Tick - target + ticks) + " of " + ticks + " ticks");
            yield return null;
        }

        /// <summary>After a scene load: waits for the scene's runner to run its first ticks.</summary>
        public static IEnumerator SceneStarted(int ticks = 2)
        {
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.IsNotNull(runner, "the scene has a MatchRunner");
            yield return Ticks(runner, ticks);
        }
    }
}
