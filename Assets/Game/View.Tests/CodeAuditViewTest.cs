using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Stream = AgeOfVillages.Sim.Stream;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The view's faults found by the code audit of 24 December 2026 (docs/superpowers/audits), one test each.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class CodeAuditViewTest
    {
        string rootBefore, folder;

        [SetUp]
        public void OwnFolder()
        {
            rootBefore = SaveSlots.RootOverride;
            folder = Path.Combine(Application.temporaryCachePath, "code-audit");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            SaveSlots.RootOverride = folder;
        }

        [TearDown]
        public void PutBack()
        {
            SaveSlots.RootOverride = rootBefore;
            MatchLaunch.PendingLoad = null;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); // the next test opens its own kind of match
        }

        static MatchSession Core()
        {
            return new MatchSession(MapLayout.Badlands, 5, 5, 0, DefsLoader.Load(), races: new[] { "human", "orc" }, botLevel: BotLevels.Hard, weather: "dust", houseRules: Stream.Id);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PlayAgainAfterALoadedSaveIsTheSameKindOfMatchWithItsOwnPrices()
        {
            var saved = Core();
            for (int i = 0; i < 30; i++) saved.Step();
            SaveSlots.Write(SaveSlots.Quick, SaveFile.From(saved));
            MatchLaunch.StartLoad(SaveSlots.Quick); // as the menu's Continue
            yield return null; yield return null;
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            for (int i = 0; i < 600 && runner.IsLoading; i++) yield return null;
            Assert.IsTrue(Stream.On(runner.Match.State), "the core match is loaded");
            Assert.AreEqual(Snapshot.Fingerprint(Core().Match.Defs), Snapshot.Fingerprint(runner.Match.Defs), "loaded with the data a new core match has");
            var loadedDefs = runner.Match.Defs;
            runner.Restart();
            Assert.IsTrue(Stream.On(runner.Match.State), "Play again is the core game");
            Assert.AreEqual("orc", runner.Session.Races[1]);
            Assert.AreEqual(BotLevels.Hard, runner.Session.BotLevel);
            Assert.AreEqual("dust", runner.Session.Weather);
            Assert.AreNotSame(loadedDefs, runner.Match.Defs, "each match has its own data");
        }

        [Test]
        public void ALogThatCannotBeWrittenDoesNotStopTheMatch()
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "taken.jsonl");
            File.WriteAllText(path, "");
            File.SetAttributes(path, FileAttributes.ReadOnly);
            try
            {
                var log = new MatchLogFile();
                log.Add("{}");
                Assert.DoesNotThrow(() => log.Open(path));
                Assert.DoesNotThrow(() => log.Flush());
            }
            finally { File.SetAttributes(path, FileAttributes.Normal); }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheWheelOverTheHudAndKeysBehindTheMenuLeaveTheMapAlone()
        {
            var input = InputSystem.settings;
            var background = input.backgroundBehavior; var editor = input.editorInputBehaviorInPlayMode;
            input.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            input.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try
            {
                MatchLaunch.StartSkirmish(new SkirmishSetup { HouseRules = Stream.Id });
                yield return null; yield return null;
                yield return SimWait.SceneStarted();
                var camera = Object.FindAnyObjectByType<RtsCamera>();
                var placement = Object.FindAnyObjectByType<PlacementController>();
                var root = Object.FindAnyObjectByType<HudController>().Root;
                var mouse = Mouse.current ?? InputSystem.AddDevice<Mouse>();
                if (!mouse.enabled) InputSystem.EnableDevice(mouse);

                var button = root.Query<Button>().Where(b => b.resolvedStyle.display != DisplayStyle.None && b.worldBound.width > 8f && b.worldBound.height > 8f && b.enabledInHierarchy).First();
                Assert.IsNotNull(button, "a button on the HUD");
                var at = button.worldBound.center;
                var panel = root.panel.visualTree.worldBound;
                var pixel = new Vector2(at.x / panel.width * Screen.width, Screen.height - at.y / panel.height * Screen.height);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel });
                yield return null; yield return null; yield return null;
                Assert.IsTrue(placement.PointerOverUi, "the pointer is on " + button.name);
                float before = camera.Height;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = pixel, scroll = new Vector2(0f, -120f) });
                for (int i = 0; i < 20; i++) yield return null;
                Assert.AreEqual(before, camera.Height, 0.01f, "the wheel over the HUD does not zoom");

                Assert.IsFalse(placement.InputBlocked);
                Object.FindAnyObjectByType<EndScreen>().OpenMenu();
                Object.FindAnyObjectByType<MatchRunner>().Paused = false; // as in a LAN match, which is never held
                Assert.IsTrue(placement.InputBlocked, "no orders from behind the open menu");
            }
            finally { input.backgroundBehavior = background; input.editorInputBehaviorInPlayMode = editor; }
        }
    }
}
