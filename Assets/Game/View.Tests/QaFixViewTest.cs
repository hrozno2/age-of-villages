using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    // Regression tests for the view findings of the QA pass of 2026-12-13 (docs/superpowers/qa-2026-12-13.md).
    public class QaFixViewTest
    {
        // I8: quitting after the match ended overwrote the autosave with the ended match.
        [UnityTest]
        public IEnumerator QuittingAfterTheEndKeepsTheAutosave()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 5);
            runner.Paused = true;
            Assert.IsTrue(runner.Save(SaveSlots.Auto, false));
            string before = File.ReadAllText(SaveSlots.PathOf(SaveSlots.Auto));
            runner.Match.State.Winner = Winner.Player0;
            runner.SendMessage("OnApplicationQuit");
            Assert.AreEqual(before, File.ReadAllText(SaveSlots.PathOf(SaveSlots.Auto)), "autosave untouched");
            runner.Match.State.Winner = Winner.None;
        }
    }
}
