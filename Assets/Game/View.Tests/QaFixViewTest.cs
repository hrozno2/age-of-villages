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

        // M1: a save over an existing slot replaces it and leaves no temporary file.
        [Test]
        public void ASaveReplacesTheSlot()
        {
            var defs = DefsLoader.Load();
            var session = new MatchSession(MapLayout.OneLane, 1, 1, 0, defs, oldGame: true);
            SaveSlots.Write("qa-replace", SaveFile.From(session));
            session.Step();
            SaveSlots.Write("qa-replace", SaveFile.From(session));
            Assert.AreEqual(1, SaveFile.Parse(File.ReadAllText(SaveSlots.PathOf("qa-replace"))).Tick);
            Assert.IsFalse(File.Exists(SaveSlots.PathOf("qa-replace") + ".tmp"));
            File.Delete(SaveSlots.PathOf("qa-replace"));
        }

        // M5: an order given while a load is in progress was dropped without a word.
        [UnityTest]
        public IEnumerator AnOrderDuringALoadSaysItWasDropped()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 5);
            Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
            runner.Load(SaveSlots.Quick);
            Assert.IsTrue(runner.IsLoading);
            string notice = null;
            runner.Notice += n => notice = n;
            runner.Enqueue(new SetTarget { Player = 0, TargetId = 0 });
            Assert.AreEqual(MatchRunner.DroppedWhileLoading, notice);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
        }
    }
}
