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
            Assert.AreNotEqual("DefaultCompany", Application.companyName, "these tests would write over the player's own settings: start them with Tools/unity-test.sh");
            folder = Path.Combine(Path.GetTempPath(), "age-of-villages-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.RootOverride = folder;
            MatchRunner.PauseLoaded = false; // a loaded match goes on at once: the tests time it (ClearScreenTest looks at the pause)
            TrainingProgress.Prefix = "test.training."; // lessons done and the story's first notes, apart from the player's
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
            yield return TextPixels.AssertDrawsOnScreen("at the end of SaveRestartLoadEndsOnTheSameTickAndChecksum");
            LogAssert.NoUnexpectedReceived();
        }

        // A save keeps the match itself, so loading takes a frame or two instead of a replay; an old-format save that
        // no longer replays says it is an old-format save.
        [UnityTest]
        public IEnumerator ASnapshotLoadsAtOnceAndAnOldFormatSaveSaysWhatItIs()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(600);
            runner.Paused = true;
            Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
            int tick = runner.Match.State.Tick;
            ulong sum = runner.Match.Checksum();
            runner.Restart();
            yield return null;

            runner.Load(SaveSlots.Quick);
            Assert.IsTrue(runner.IsLoading);
            Assert.IsFalse(runner.IsReplaying, "a save with its snapshot is not replayed");
            int frames = 0;
            while (runner.IsLoading && frames < 10) { frames++; yield return null; }
            Assert.IsFalse(runner.IsLoading, "loaded within a few frames");
            Assert.AreEqual(tick, runner.Match.State.Tick);
            Assert.AreEqual(sum, runner.Match.Checksum());

            // The same match as an old-format save from a build whose rules have since changed.
            var old = SaveFile.From(runner.Session);
            old.Snapshot = null;
            old.Version = 1;
            old.Checksum ^= 1;
            SaveSlots.Write(SaveSlots.Quick, old);
            StringAssert.Contains("old format", MatchLaunch.Describe(SaveSlots.Quick).Text);
            runner.Load(SaveSlots.Quick);
            Assert.IsTrue(runner.IsReplaying);
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.AreEqual(tick, runner.Match.State.Tick, "the shown match stays");
            StringAssert.Contains("old-format", Object.FindAnyObjectByType<EndScreen>().NoticeText);
            yield return TextPixels.AssertDrawsOnScreen("at the end of ASnapshotLoadsAtOnceAndAnOldFormatSaveSaysWhatItIs");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
