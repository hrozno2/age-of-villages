using System.Collections;
using AgeOfVillages.Sim;
using AgeOfVillages.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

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

        [UnityTest]
        public IEnumerator PlacingAHouseThroughTheControllerBuildsIt()
        {
            yield return SceneManager.LoadSceneAsync("Match");
            yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var d = runner.Match.Defs;
            int house = DefIndex.Building(d, "house");
            TilePos spot = FindValidSpot(runner.Match, 0, house);
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = spot });
            yield return new WaitForSeconds(1f);
            // The bot (player 1) may already have placed its own first site, so count the human's buildings:
            // the town hall and the new house site.
            Assert.AreEqual(2, CountOwnedBy(runner.Match, 0));
            Assert.IsTrue(HasBuildingAt(runner.Match, 0, house, spot));
            var doc = Object.FindAnyObjectByType<UIDocument>();
            Assert.IsNotNull(doc.rootVisualElement.Q("board-panel"));
            Assert.IsNotNull(doc.rootVisualElement.Q("end-screen"));
            LogAssert.NoUnexpectedReceived();
        }

        static TilePos FindValidSpot(Match m, int player, int def)
        {
            var map = m.State.Map;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var t = new TilePos(x, y);
                    if (Placement.Validate(m.State, m.Defs, player, def, t) == PlacementResult.Ok) return t;
                }
            Assert.Fail("No valid spot for building def " + def);
            return default;
        }

        static int CountOwnedBy(Match m, int player)
        {
            int n = 0;
            foreach (var b in m.State.Buildings) if (b.Owner == player) n++;
            return n;
        }

        static bool HasBuildingAt(Match m, int player, int def, TilePos origin)
        {
            foreach (var b in m.State.Buildings)
                if (b.Owner == player && b.Def == def && b.Origin.X == origin.X && b.Origin.Y == origin.Y) return true;
            return false;
        }
    }
}
