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

        [UnityTest]
        public IEnumerator ResignShowsEndScreenAndRestartWorks()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.Enqueue(new Resign { Player = 0 }); yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Winner.Player1, runner.Match.State.Winner);
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.AreEqual(DisplayStyle.Flex, root.Q("end-screen").resolvedStyle.display);
            runner.Restart(); yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(Winner.None, runner.Match.State.Winner);
            Assert.AreEqual(DisplayStyle.None, root.Q("end-screen").resolvedStyle.display);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TargetBarButtonsSetTheTarget()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            yield return null;
            var buttons = root.Q("target-bar").Query<Button>().ToList();
            int points = runner.Match.State.Points.Length;
            Assert.AreEqual(points + 1, buttons.Count, "one button per capture point and one for the enemy town");

            int before = runner.Match.State.Players[0].TargetId;
            var other = buttons[before == 1 ? 2 : 1];
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = other;
                other.SendEvent(submit);
            }
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(buttons.IndexOf(other), runner.Match.State.Players[0].TargetId);
            Assert.IsTrue(other.ClassListContains("current"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BoardPanelPlacesADeputy()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var board = Object.FindAnyObjectByType<BoardPanel>();
            var m = runner.Match;
            int sheriff = DefIndex.Building(m.Defs, "sheriff");
            int deputy = DefIndex.Unit(m.Defs, "deputy");

            // A real Sheriff's Office, through the same command the build menu sends; the debug fast-forward lets the
            // builder walk there and finish it.
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = sheriff, Origin = FindValidSpot(m, 0, sheriff) });
            for (int i = 0; i < 40 && Board.TokensOwned(m.State, m.Defs, 0, deputy) == 0; i++)
            {
                runner.DebugFastForward(50);
                yield return null;
            }
            Assert.Greater(Board.TokensOwned(m.State, m.Defs, 0, deputy), 0, "the Sheriff's Office was finished");
            yield return null;
            Assert.IsTrue(board.Open, "the board opens the first time the town can train units");

            board.Pick(deputy, -1);  // what a click on the tray's deputy stack does
            Assert.AreEqual(deputy, board.HeldUnit);
            board.DropOn(0);         // what the following click on the front-left slot does
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[0]);
            Assert.AreEqual(-1, board.HeldUnit);

            board.Pick(deputy, 0);   // move it a slot to the right
            board.DropOn(1);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(-1, m.State.Players[0].BoardSlots[0]);
            Assert.AreEqual(deputy, m.State.Players[0].BoardSlots[1]);

            board.ClearSlot(1);      // right-click
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(-1, m.State.Players[0].BoardSlots[1]);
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
