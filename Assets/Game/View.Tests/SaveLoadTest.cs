using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AgeOfVillages.View.Tests
{
    /// <summary>Every PlayMode test saves and logs into a temporary folder, never the player's real saves.</summary>
    [SetUpFixture]
    public class TemporarySaveFolder
    {
        string folder;

        [OneTimeSetUp]
        public void PointSavesAtTemp()
        {
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.RootOverride = folder;
        }

        [OneTimeTearDown]
        public void Remove()
        {
            // The override stays on: the autosave when Play mode stops after the tests must not reach the real folder.
            try { Directory.Delete(folder, true); } catch (IOException) { }
        }
    }

    public class SaveLoadTest
    {
        [UnityTest]
        public IEnumerator SaveRestartLoadEndsOnTheSameTickAndChecksum()
        {
            StringAssert.StartsWith(Path.GetTempPath().TrimEnd('/'), SaveSlots.Folder, "tests save to a temporary folder");
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var m = runner.Match;
            int house = DefIndex.Building(m.Defs, "house");
            runner.Enqueue(new PlaceBuilding { Player = 0, Def = house, Origin = MatchSceneSmokeTest.FindValidSpot(m, 0, house) });
            yield return SimWait.Ticks(runner, 5);
            runner.DebugFastForward(300);
            runner.Paused = true;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            int tick = runner.Match.State.Tick;
            ulong sum = runner.Match.Checksum();
            Assert.IsTrue(File.Exists(SaveSlots.PathOf(SaveSlots.Quick)));

            runner.Restart();
            yield return SimWait.Ticks(runner, 5);
            Assert.AreNotEqual(sum, runner.Match.Checksum());

            runner.Load(SaveSlots.Quick);
            Assert.IsTrue(runner.IsLoading);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            // The frame the load finishes runs no tick.
            Assert.IsFalse(runner.IsLoading);
            Assert.AreEqual(tick, runner.Match.State.Tick);
            Assert.AreEqual(sum, runner.Match.Checksum());
            var screen = Object.FindAnyObjectByType<EndScreen>();
            StringAssert.StartsWith("Loaded: minute", screen.NoticeText);
            yield return SimWait.Ticks(runner, 3);
            // The loaded match logs to its own file in the temporary folder: the regenerated events, then the load.
            runner.Save(SaveSlots.Quick);
            StringAssert.StartsWith(SaveSlots.Root, runner.LogPath);
            string logText = File.ReadAllText(runner.LogPath);
            StringAssert.Contains("\"e\":\"start\"", logText);
            StringAssert.Contains("\"e\":\"load\"", logText);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
