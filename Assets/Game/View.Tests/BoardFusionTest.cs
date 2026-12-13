using System.Collections;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Star fusion on the formation board (stream C): the Fuse control, the stars and the forge, and dragging a fused token.
    public class BoardFusionTest
    {
        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        [UnityTest]
        public IEnumerator FuseThreeDeputiesThroughTheBoardAndDragTheTwoStarToken()
        {
            yield return SceneManager.LoadSceneAsync("Match"); yield return null;
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var board = Object.FindAnyObjectByType<BoardPanel>();
            var m = runner.Match;
            int deputy = DefIndex.Unit(m.Defs, "deputy");
            yield return BuySectionTest.Build(runner, "sheriff", _ => { }, b => b.Complete);
            m.State.Players[0].Wood = m.State.Players[0].Gold = 1000 * 1000; // direct test write: a full purse
            yield return BuySectionTest.Build(runner, "smithy", _ => { }, b => b.Complete && b.Workers > 0);
            Assert.GreaterOrEqual(Board.TokensOwned(m.State, m.Defs, 0, deputy), 3);

            var slots = m.State.Players[0].BoardSlots;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != -1) runner.Enqueue(new SetBoardSlot { Player = 0, Slot = i, UnitDef = -1 });
            yield return SimWait.Ticks(runner);
            if (!board.Open) board.SetOpen(true);

            var root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            board.Pick(deputy, -1); board.DropOn(0);
            board.Pick(deputy, -1); board.DropOn(1);
            yield return SimWait.Ticks(runner);
            var fuse0 = root.Q<Button>("slot-fuse-0");
            Assert.IsTrue(fuse0.ClassListContains("hidden"), "two deputies cannot fuse");

            board.Pick(deputy, -1); board.DropOn(2);
            yield return SimWait.Ticks(runner);
            Assert.IsFalse(fuse0.ClassListContains("hidden"), "three deputies show the Fuse button");
            Assert.IsTrue(fuse0.enabledSelf, fuse0.tooltip);

            InfoCardControlsTest.Submit(fuse0);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(2, Board.Star(m.State, 0, 0));
            Assert.AreEqual(-1, slots[1]); Assert.AreEqual(-1, slots[2]);
            Assert.IsTrue(root.Q("slot-0").ClassListContains("forging"));
            var stars = root.Q<Label>("slot-stars-0");
            Assert.AreEqual("★★", stars.text);
            Assert.IsFalse(stars.ClassListContains("hidden"));

            runner.DebugFastForward(301);
            yield return SimWait.Ticks(runner);
            Assert.IsFalse(Fusion.Forging(m.State, 0, 0), "the forge is done");
            Assert.IsFalse(root.Q("slot-0").ClassListContains("forging"));

            // Dragging the fused token keeps its stars (one MoveBoardToken, not clear-and-set).
            board.Pick(deputy, 0); board.DropOn(5);
            yield return SimWait.Ticks(runner);
            Assert.AreEqual(-1, slots[0]);
            Assert.AreEqual(deputy, slots[5]);
            Assert.AreEqual(2, Board.Star(m.State, 0, 5));
            Assert.AreEqual(3, Board.TokensPlaced(m.State, m.Defs, 0, deputy));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
