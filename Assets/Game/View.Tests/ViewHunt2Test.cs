using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The second view-side bug hunt: the Settings screen, the menu's seed field, a save whose snapshot cannot be read,
    /// the autosave when a match ends, the tutorial over Play again, and what a new match or play leaves behind. Each
    /// test pins one bug that was found and fixed.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ViewHunt2Test
    {
        bool inputChanged;
        InputSettings.BackgroundBehavior keptBackground;
        InputSettings.EditorInputBehaviorInPlayMode keptEditor;

        // Every player setting a test may change, put back afterwards (they live in the owner's PlayerPrefs).
        static readonly string[] SettingKeys =
        {
            MatchAudio.MasterKey, MatchAudio.MutedKey, GameSettings.FullscreenKey, GameSettings.WidthKey, GameSettings.HeightKey,
            GameSettings.EdgePanKey, GraphicsQuality.Key, GameSettings.TutorialOfferedKey,
        };
        readonly Dictionary<string, object> kept = new Dictionary<string, object>();

        [UnitySetUp]
        public IEnumerator WaitForStartupSignIn()
        {
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!PlayerAuthentication.SignedIn.IsCompleted && Time.realtimeSinceStartup < giveUp) yield return null;
            kept.Clear();
            foreach (var k in SettingKeys)
            {
                if (!PlayerPrefs.HasKey(k)) { kept[k] = null; continue; }
                if (k == MatchAudio.MasterKey) kept[k] = PlayerPrefs.GetFloat(k);
                else kept[k] = PlayerPrefs.GetInt(k);
            }
        }

        [TearDown]
        public void PutThingsBack()
        {
            if (inputChanged)
            {
                InputSystem.settings.backgroundBehavior = keptBackground;
                InputSystem.settings.editorInputBehaviorInPlayMode = keptEditor;
                inputChanged = false;
            }
            foreach (var kv in kept)
            {
                if (kv.Value == null) PlayerPrefs.DeleteKey(kv.Key);
                else if (kv.Value is float f) PlayerPrefs.SetFloat(kv.Key, f);
                else PlayerPrefs.SetInt(kv.Key, (int)kv.Value);
            }
            AudioListener.volume = GameSettings.Muted ? 0f : GameSettings.Master;
            // Test runs keep the authored look.
            GraphicsQuality.Apply(GraphicsQuality.Level.High);
        }

        // ---------------- Helpers ----------------

        IEnumerator Press(Key key)
        {
            AllowKeys();
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null; yield return null;
        }

        void AllowKeys()
        {
            if (inputChanged) return;
            // A batch-mode run has no focused game view; let the keyboard through anyway.
            var s = InputSystem.settings;
            keptBackground = s.backgroundBehavior; keptEditor = s.editorInputBehaviorInPlayMode;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            inputChanged = true;
        }

        static void ClearSaves()
        {
            foreach (var s in SaveSlots.All) if (File.Exists(SaveSlots.PathOf(s))) File.Delete(SaveSlots.PathOf(s));
        }

        static IEnumerator OpenMenu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
        }

        static IEnumerator WaitForMatch(float seconds = 30f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            MatchRunner runner = null;
            while (Time.realtimeSinceStartup < giveUp)
            {
                runner = Object.FindAnyObjectByType<MatchRunner>();
                if (runner != null && SceneManager.GetActiveScene().name == MatchLaunch.MatchSceneName) break;
                yield return null;
            }
            Assert.IsNotNull(runner, "the match scene opened");
            yield return null;
        }

        static IEnumerator WaitForMenu(float seconds = 30f)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < giveUp && (SceneManager.GetActiveScene().name != MatchLaunch.MenuScene || Object.FindAnyObjectByType<MainMenu>() == null))
                yield return null;
            Assert.AreEqual(MatchLaunch.MenuScene, SceneManager.GetActiveScene().name, "the menu opened");
            yield return null; yield return null;
        }

        static IEnumerator WaitLoaded(MatchRunner runner)
        {
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsFalse(runner.IsLoading, "the load finished");
            yield return null; yield return null;
        }

        static void Click(Button b)
        {
            Assert.IsNotNull(b, "the button is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static bool Shown(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            for (var p = e; p != null; p = p.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return e.worldBound.width >= 1f && e.worldBound.height >= 1f;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        // Real time, for what the panel refreshes on its own clock.
        static IEnumerator Seconds(float t) { float until = Time.realtimeSinceStartup + t; while (Time.realtimeSinceStartup < until) yield return null; }

        static string Text(VisualElement root, string name)
        {
            var e = root.Q(name);
            Assert.IsNotNull(e, name + " is there");
            return e is Button b ? b.text : e is Label l ? l.text : e is TextField t ? t.value : "";
        }

        // ---------------- Settings ----------------

        [UnityTest]
        public IEnumerator ThePauseSettingsFollowTheVolumeAndMuteKeys()
        {
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            screen.OpenMenu();
            screen.ShowSettings();
            yield return Frames(2);
            var root = hud.Root;
            bool muted = GameSettings.Muted;
            yield return Press(Key.M);
            yield return Seconds(0.3f);
            Assert.AreNotEqual(muted, GameSettings.Muted, "M toggled the sound");
            Assert.AreEqual(GameSettings.Muted ? "Muted" : "On", Text(root, "settings-mute-toggle"), "the Sound row follows M");
            yield return Press(Key.M);
            yield return Seconds(0.3f);
            Assert.AreEqual(GameSettings.Muted ? "Muted" : "On", Text(root, "settings-mute-toggle"));
            if (GameSettings.Master < 0.5f) GameSettings.SetMaster(0.8f);
            yield return Seconds(0.3f);
            yield return Press(Key.Minus);
            yield return Seconds(0.3f);
            Assert.AreEqual(Mathf.RoundToInt(GameSettings.Master * 100f) + "%", Text(root, "settings-volume-value"), "the volume row follows -");
            yield return Press(Key.Equals);
            yield return Press(Key.Equals);
            yield return Seconds(0.3f);
            Assert.AreEqual(Mathf.RoundToInt(GameSettings.Master * 100f) + "%", Text(root, "settings-volume-value"), "the volume row follows =");
            LogAssert.NoUnexpectedReceived();
        }

        // Each control applies at once, is stored, and shows its stored value when the screen opens again (on the
        // title, after the scene restarts, and from the pause menu).
        [UnityTest]
        public IEnumerator EverySettingAppliesAtOnceAndShowsWhatIsStoredWhenReopened()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            GameSettings.SetMaster(0.5f);
            GameSettings.SetMuted(false);
            GameSettings.SetEdgePan(true);
            GameSettings.SetFullscreen(false);
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.ShowSettings();
            yield return null;
            Click(root.Q<Button>("settings-volume-up"));
            Assert.AreEqual(0.6f, GameSettings.Master, 0.001f, "volume up stored");
            Assert.AreEqual(0.6f, AudioListener.volume, 0.001f, "and applied");
            Assert.AreEqual("60%", Text(root, "settings-volume-value"));
            Click(root.Q<Button>("settings-mute-toggle"));
            Assert.IsTrue(GameSettings.Muted);
            Assert.AreEqual(0f, AudioListener.volume, "muting applies at once");
            Assert.AreEqual("Muted", Text(root, "settings-mute-toggle"));
            Click(root.Q<Button>("settings-edgepan-toggle"));
            Assert.IsFalse(GameSettings.EdgePan);
            Assert.AreEqual("Off", Text(root, "settings-edgepan-toggle"));
            Click(root.Q<Button>("settings-fullscreen-toggle"));
            Assert.IsTrue(GameSettings.Fullscreen);
            Assert.AreEqual("Fullscreen", Text(root, "settings-fullscreen-toggle"));
            string res = Text(root, "settings-resolution-value");
            Click(root.Q<Button>("settings-resolution-down"));
            var r = GameSettings.Resolution;
            Assert.AreEqual(r.x + " x " + r.y, Text(root, "settings-resolution-value"), "the resolution row shows what is stored (was " + res + ")");
            Click(root.Q<Button>("settings-quality-down"));
            Click(root.Q<Button>("settings-quality-down"));
            Click(root.Q<Button>("settings-quality-down"));
            Assert.AreEqual(GraphicsQuality.Level.Low, GraphicsQuality.Current);
            Assert.AreEqual("Low", Text(root, "settings-quality-value"));

            // Back to the title and in again.
            Click(root.Q<Button>("settings-back"));
            menu.ShowSettings();
            yield return null;
            Expect(root, "reopened on the title");

            // The scene restarts (as a new launch does): the same values.
            yield return OpenMenu();
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.AreEqual(0f, AudioListener.volume, "the mute is applied again on launch");
            menu.ShowSettings();
            yield return null;
            Expect(root, "after a restart");

            // In the match: the pause menu's settings, and the camera took edge-scroll off.
            menu.NewGame(); menu.PickMap(MapLayout.OneLane); menu.ShowTeam(); menu.StartMatch();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(Object.FindAnyObjectByType<RtsCamera>().EdgePan, "the camera reads edge-scroll off");
            var screen = Object.FindAnyObjectByType<EndScreen>();
            screen.OpenMenu();
            screen.ShowSettings();
            yield return null;
            var hudRoot = Object.FindAnyObjectByType<HudController>().Root;
            Expect(hudRoot, "from the pause menu");
            Click(hudRoot.Q<Button>("settings-edgepan-toggle"));
            Assert.IsTrue(Object.FindAnyObjectByType<RtsCamera>().EdgePan, "edge-scroll on applies to the camera at once");
            LogAssert.NoUnexpectedReceived();
        }

        static void Expect(VisualElement root, string when)
        {
            var r = GameSettings.Resolution;
            Assert.AreEqual("60%", Text(root, "settings-volume-value"), "volume " + when);
            Assert.AreEqual("Muted", Text(root, "settings-mute-toggle"), "mute " + when);
            Assert.AreEqual("Off", Text(root, "settings-edgepan-toggle"), "edge-scroll " + when);
            Assert.AreEqual("Fullscreen", Text(root, "settings-fullscreen-toggle"), "window " + when);
            Assert.AreEqual(r.x + " x " + r.y, Text(root, "settings-resolution-value"), "resolution " + when);
            Assert.AreEqual("Low", Text(root, "settings-quality-value"), "graphics " + when);
        }

        // The Graphics level switches in a match without errors, keeps one runtime copy of the pipeline asset however
        // often it is switched, never changes the asset on disk, and when Play stops leaves the authored asset in place
        // with nothing of its own behind.
        [UnityTest]
        public IEnumerator GraphicsLevelsSwitchLiveWithoutLeaksAndPutTheAuthoredPipelineBack()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var authored = QualitySettings.renderPipeline;
            Assert.IsNotNull(authored, "the project renders with a URP asset");
            string before = JsonUtility.ToJson(authored);
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.shadows == LightShadows.Soft) sun = l;
            int assets0 = Resources.FindObjectsOfTypeAll<RenderPipelineAsset>().Length;
            for (int round = 0; round < 6; round++)
            {
                foreach (var level in new[] { GraphicsQuality.Level.Low, GraphicsQuality.Level.Medium, GraphicsQuality.Level.High, GraphicsQuality.Level.Medium, GraphicsQuality.Level.Low })
                {
                    GraphicsQuality.Set(level);
                    yield return null;
                    if (level == GraphicsQuality.Level.High) Assert.AreSame(authored, QualitySettings.renderPipeline, "High is the authored asset");
                    else
                    {
                        Assert.AreNotSame(authored, QualitySettings.renderPipeline, level + " is a runtime copy");
                        Assert.LessOrEqual(GraphicsQuality.RenderScale, 1f);
                    }
                    if (sun != null) Assert.AreEqual(level == GraphicsQuality.Level.Low ? LightShadows.Hard : LightShadows.Soft, sun.shadows, "the sun's shadows on " + level);
                }
            }
            Assert.LessOrEqual(Resources.FindObjectsOfTypeAll<RenderPipelineAsset>().Length, assets0 + 1, "one runtime copy however often the level switches");
            Assert.AreEqual(before, JsonUtility.ToJson(authored), "the authored asset's values are untouched");

            // Play stops (the editor's quitting hook): the authored asset goes back and nothing of the setting stays.
            var endPlay = typeof(GraphicsQuality).GetMethod("EndPlay", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(endPlay, "the Graphics setting cleans up when Play stops");
            GraphicsQuality.Set(GraphicsQuality.Level.Low);
            yield return null;
            endPlay.Invoke(null, null);
            Assert.AreSame(authored, QualitySettings.renderPipeline, "the authored pipeline asset is back when Play stops");
            if (sun != null) Assert.AreEqual(LightShadows.Soft, sun.shadows, "and Low's hardened sun is soft again");
            foreach (var a in Resources.FindObjectsOfTypeAll<RenderPipelineAsset>())
                StringAssert.DoesNotEndWith("(runtime)", a.name, "no runtime copy is left in the editor");
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                Assert.AreNotEqual("Graphics quality", go.name, "no hidden watcher is left in the editor");
            Assert.AreEqual(before, JsonUtility.ToJson(authored));
            // And it works again after (the next play).
            GraphicsQuality.Set(GraphicsQuality.Level.Medium);
            yield return null;
            Assert.AreNotSame(authored, QualitySettings.renderPipeline);
            GraphicsQuality.Set(GraphicsQuality.Level.High);
            yield return null;
            Assert.AreSame(authored, QualitySettings.renderPipeline);
            int watchers = 0;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go.name == "Graphics quality") watchers++;
            Assert.AreEqual(1, watchers, "one watcher");
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- The seed field ----------------

        [UnityTest]
        public IEnumerator TheSeedFieldShowsTheSeedTheMatchUses()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            menu.ShowMaps();
            yield return null;
            var field = root.Q<TextField>("map-seed");
            Assert.IsNotNull(field);
            Assert.AreEqual(menu.Seed.ToString(), field.value, "it starts on the seed in use");

            var cases = new[]
            {
                new[] { "12ab3", "123" }, new[] { "-77", "77" }, new[] { "seed: 4 2", "42" }, new[] { "abc", "" },
                new[] { "0", "" }, new[] { "0007", "7" }, new[] { "99999999999", "999999999" }, new[] { "  31\n", "31" },
            };
            foreach (var c in cases)
            {
                int seedBefore = menu.Seed;
                field.value = c[0];
                yield return null;
                Assert.AreEqual(c[1], field.value, "typing or pasting \"" + c[0] + "\" shows");
                if (c[1].Length > 0) Assert.AreEqual(c[1], menu.Seed.ToString(), "and the seed used is what is shown");
                else Assert.AreEqual(seedBefore, menu.Seed, "an empty or zero field keeps the seed in use");
            }
            // Left empty, the field shows the seed in use again when it is left (and the posse screen says it).
            field.value = "";
            yield return null;
            int used = menu.Seed;
            menu.ShowTeam();
            yield return null;
            StringAssert.Contains("seed " + used, Text(root, "team-sub"));
            menu.ShowMaps();
            yield return null;
            field = root.Q<TextField>("map-seed");
            Assert.AreEqual(used.ToString(), field.value);
            field.value = "";
            field.Focus();
            yield return null;
            field.Blur();
            yield return null;
            Assert.AreEqual(used.ToString(), field.value, "an emptied field shows the seed in use when focus leaves it");

            field.value = "4711";
            yield return null;
            Assert.AreEqual("4711", field.value);
            menu.ShowTeam();
            menu.StartMatch();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(4711, runner.Seed, "the match plays the seed the field showed");
            Assert.AreEqual(4711, runner.Session.Seed);
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- Saves ----------------

        // A save whose snapshot cannot be read is replayed from its orders over many frames behind the loading card's
        // bar (it used to freeze the game in one frame), and Esc calls it off: back to the menu when the menu asked
        // for the load, back to the match shown before when the load started in the match.
        [UnityTest]
        public IEnumerator ASaveWithABrokenSnapshotReplaysInSlicesAndEscCallsItOff()
        {
            ClearSaves();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(2400);
            runner.Paused = true;
            int savedTick = runner.Match.State.Tick;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            string path = SaveSlots.PathOf(SaveSlots.Quick);
            string text = File.ReadAllText(path);
            int at = text.IndexOf("\nsnapshot=", System.StringComparison.Ordinal);
            Assert.Greater(at, 0, "the save has a snapshot");
            int lineEnd = text.IndexOf('\n', at + 1);
            // Sealed anew, so the file is whole and only its snapshot is bad.
            File.WriteAllText(path, SaveFile.Reseal(text.Substring(0, lineEnd + 1) + "this is not a snapshot {[(\n"));
            Assert.AreEqual(SaveFile.Seal.Whole, SaveSlots.Read(SaveSlots.Quick, out _).Integrity);

            // From the menu: the bar moves over several frames, then the match is there.
            yield return OpenMenu();
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var card = Object.FindAnyObjectByType<LoadingCard>();
            int replayFrames = 0;
            bool cardWithBar = false;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (runner.IsLoading && Time.realtimeSinceStartup < giveUp)
            {
                if (runner.IsReplaying) replayFrames++;
                yield return null;
                if (runner.IsReplaying && card.Shown && Text(hud.Root, "loading-line").Contains("%"))
                {
                    cardWithBar = true;
                    StringAssert.StartsWith("Rebuilding the save from its orders", Text(hud.Root, "loading-line"));
                }
            }
            Assert.Greater(replayFrames, 2, "the broken snapshot's replay runs over several frames, not in one");
            Assert.IsTrue(cardWithBar, "the loading card shows the replay's progress");
            yield return Frames(3);
            Assert.That(runner.Match.State.Tick, Is.InRange(savedTick, savedTick + 20), "the replay lands on the saved tick (and plays on)");
            Assert.IsFalse(card.Shown, "the card goes when the match is there");
            StringAssert.StartsWith("Loaded", Object.FindAnyObjectByType<EndScreen>().NoticeText);
            StringAssert.Contains(MatchRunner.RecoveredUnreadable, Object.FindAnyObjectByType<EndScreen>().NoticeText, "the player is told the save was rebuilt");

            // In the match (as F9 does): the card shows, Esc calls it off and the match shown before stays.
            int tickBefore = runner.Match.State.Tick;
            runner.Load(SaveSlots.Quick);
            for (int i = 0; i < 40 && !runner.IsReplaying; i++) yield return null;
            Assert.IsTrue(runner.IsReplaying);
            yield return null;
            Assert.IsTrue(card.Shown, "a replay started in the match shows the card");
            yield return Press(Key.Escape);
            yield return null;
            Assert.IsFalse(runner.IsLoading, "Esc called the replay off");
            Assert.IsFalse(card.Shown);
            Assert.IsFalse(Object.FindAnyObjectByType<EndScreen>().MenuOpen, "the same Esc did not also open the pause menu");
            Assert.That(runner.Match.State.Tick, Is.InRange(tickBefore, tickBefore + 10), "the match shown before stays");
            Assert.IsFalse(runner.Paused, "and runs");
            yield return SimWait.Ticks(runner, 3);

            // From the menu again: Esc goes back to the menu.
            yield return OpenMenu();
            MatchLaunch.StartLoad(SaveSlots.Quick);
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            for (int i = 0; i < 60 && !runner.IsReplaying; i++) yield return null;
            Assert.IsTrue(runner.IsReplaying);
            yield return null; yield return null;
            yield return Press(Key.Escape);
            yield return WaitForMenu();
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // When a match ends the autosave becomes the ended match: Continue opens its end screen, not an older autosave
        // of a match that is over.
        [UnityTest]
        public IEnumerator TheAutosaveIsTheEndedMatchAndContinueOpensItsEndScreen()
        {
            ClearSaves();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return MatchScene.Load();
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            runner.DebugFastForward(MatchRunner.AutosaveTicks + 50); // an autosave of the running match
            var mid = SaveSlots.Read(SaveSlots.Auto, out _);
            Assert.IsNotNull(mid, "the two-minute autosave");
            Assert.AreEqual(Winner.None, mid.Winner);
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 3);
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner);
            var auto = SaveSlots.Read(SaveSlots.Auto, out _);
            Assert.IsNotNull(auto);
            Assert.AreNotEqual(Winner.None, auto.Winner, "the autosave is the ended match");
            Assert.AreEqual(runner.Match.State.Tick, auto.Tick);

            MatchLaunch.ToMenu();
            yield return WaitForMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            Assert.IsTrue(root.Q<Button>("menu-continue").enabledSelf);
            StringAssert.Contains("(ended)", Text(root, "menu-continue-reason"), "Continue says the match ended");
            menu.ContinueSave();
            yield return WaitForMatch();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return WaitLoaded(runner);
            yield return Frames(4);
            var hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(Shown(hud.Root.Q("end-screen")), "Continue opens the ended match's end screen");
            Click(hud.Root.Q<Button>("end-play-again"));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(Winner.None, runner.Match.State.Winner, "Play again starts a match");
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- The tutorial ----------------

        // Play again (and a load) mid-tutorial made a new match whose wave clock starts high again; the wave step read
        // that as "the wave went" and ended by itself. The hero step likewise ended when the hero panel went back to
        // the first hero.
        [UnityTest]
        public IEnumerator PlayAgainMidTutorialDoesNotEndTheWaveOrHeroStep()
        {
            ClearSaves();
            yield return OpenMenu();
            Object.FindAnyObjectByType<MainMenu>().StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            foreach (var step in new[] { "wave", "hero" })
            {
                tut.Begin();
                for (int guard = 0; guard < 20 && tut.Active && tut.StepId != step; guard++) tut.Advance();
                Assert.AreEqual(step, tut.StepId);
                yield return Frames(3);
                if (step == "hero") { panel.Select(2); yield return Frames(3); tut.Begin(); for (int g = 0; g < 20 && tut.StepId != step; g++) tut.Advance(); yield return Frames(3); }
                runner.DebugFastForward(10); // the clock runs down a little
                yield return Frames(3);
                Assert.AreEqual(step, tut.StepId, "the " + step + " step waits for the player");
                runner.Restart(); // Play again
                yield return Frames(6);
                Assert.AreEqual(step, tut.StepId, "Play again does not end the " + step + " step");
                Assert.IsTrue(tut.Active);
            }
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // The whole tutorial twice in one run (finish, Play again, the Tutorial again from the menu): every step
        // starts clean, waits for the player, and ends on its own action.
        [UnityTest]
        public IEnumerator TheWholeTutorialTwiceEveryStepWaitsForItsOwnAction()
        {
            ClearSaves();
            for (int pass = 0; pass < 2; pass++)
            {
                yield return OpenMenu();
                Object.FindAnyObjectByType<MainMenu>().StartTutorial();
                yield return WaitForMatch();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                yield return SimWait.Ticks(runner, 2);
                var tut = Object.FindAnyObjectByType<TutorialOverlay>();
                var hud = Object.FindAnyObjectByType<HudController>();
                var panel = Object.FindAnyObjectByType<HeroPanel>();
                Assert.IsTrue(tut.Active, "pass " + pass + ": the tutorial runs");
                yield return Frames(2);
                StringAssert.StartsWith("Step 1 of", Text(hud.Root, "tutorial-counter"), "pass " + pass + " starts at step 1");
                var seen = new List<string>();
                for (int guard = 0; guard < 30 && tut.Active; guard++)
                {
                    string id = tut.StepId;
                    seen.Add(id);
                    runner.Paused = true;
                    yield return Frames(6);
                    Assert.AreEqual(id, tut.StepId, "pass " + pass + ": the " + id + " step waits for the player");
                    StringAssert.StartsWith("Step " + seen.Count + " of", Text(hud.Root, "tutorial-counter"));
                    var next = hud.Root.Q<Button>("tutorial-next");
                    var s = runner.Match.State;
                    switch (id)
                    {
                        case "build": runner.Enqueue(new PlaceBuilding { Def = 0, Origin = new TilePos(-50, -50) }); break;
                        case "staff": runner.Enqueue(new SetWorkers { BuildingId = -1, Count = 1 }); break;
                        case "wave":
                            runner.Paused = false;
                            runner.DebugFastForward(s.Players[runner.HumanPlayer].WaveCountdown + 1);
                            break;
                        case "hero": panel.Select(panel.Slot == 1 ? 2 : 1); break;
                        case "shop": runner.Enqueue(new QueueCraft { Item = 0 }); break;
                        case "keys": AdvancedStats.Current.SetOpen(true); break;
                        default:
                            Assert.IsTrue(next != null && !next.ClassListContains("hidden"), "pass " + pass + ": the " + id + " step has Next");
                            Click(next);
                            break;
                    }
                    for (int f = 0; f < 30 && tut.Active && tut.StepId == id; f++) yield return null;
                    Assert.AreNotEqual(id, tut.StepId, "pass " + pass + ": the " + id + " step ends on its action");
                }
                Assert.IsFalse(tut.Active, "pass " + pass + ": the tutorial ends");
                Assert.IsTrue(tut.Finished);
                CollectionAssert.Contains(seen, "wave");
                if (AdvancedStats.Current != null) AdvancedStats.Current.SetOpen(false);
                runner.Paused = false;
                // Finish, then the match ends and Play again: no tutorial in the new match.
                runner.Enqueue(new Resign { Player = runner.HumanPlayer });
                yield return SimWait.Ticks(runner, 2);
                yield return Frames(3);
                Click(hud.Root.Q<Button>("end-play-again"));
                yield return SimWait.Ticks(runner, 3);
                Assert.IsFalse(tut.Active, "Play again after the tutorial plays no tutorial");
                Assert.IsNull(hud.Root.Q("tutorial-layer"));
                MatchLaunch.ToMenu();
                yield return WaitForMenu();
            }
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }

        // ---------------- What a new match or play leaves ----------------

        [UnityTest]
        public IEnumerator ANewMatchStartsOnTheFirstHeroAndWithItsOwnWagons()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var panel = Object.FindAnyObjectByType<HeroPanel>();
            panel.Select(3);
            Assert.AreEqual(3, panel.Slot);
            runner.Restart();
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual(0, panel.Slot, "Play again shows the first hero, not the last match's pick");

            // A wagon the last match showed (ids repeat across matches) is not eased over into the new one.
            var wagons = runner.GetComponent<WagonView>();
            Assert.IsNotNull(wagons);
            var carts = (Dictionary<int, Transform>)typeof(WagonView).GetField("carts", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(wagons);
            var old = new GameObject("old wagon").transform;
            old.position = new Vector3(1f, 0f, 1f);
            carts[987654] = old;
            runner.Restart();
            Assert.IsFalse(carts.ContainsKey(987654), "a new match drops the last match's wagons at once");
            yield return null;
            Assert.IsTrue(old == null, "and their objects");
            LogAssert.NoUnexpectedReceived();
        }

        // The font keeper (a hidden object that outlives Play mode in the editor) is made once per play: a new play
        // does not add one more.
        [UnityTest]
        public IEnumerator ANewPlayLeavesOneFontKeeper()
        {
            yield return MatchScene.Load();
            yield return null;
            var first = typeof(GameFont).GetMethod("First", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(first);
            first.Invoke(null, null); // as the next play does
            first.Invoke(null, null);
            yield return null;
            int keepers = 0;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>()) if (go != null && go.name == "Game font keeper") keepers++;
            Assert.AreEqual(1, keepers, "one font keeper after three plays");
            LogAssert.NoUnexpectedReceived();
        }
            // ---------------- Every control in every state ----------------

        // Buttons that leave the match or the editor; the rest are all clicked.
        static readonly HashSet<string> Leaves = new HashSet<string> { "pause-quit", "end-quit", "end-menu", "pause-resign", "loading-menu", "pause-load", "pause-save" };

        static int ClickAllShown(VisualElement root, List<string> where, string state)
        {
            int n = 0;
            foreach (var b in root.Query<Button>().ToList())
            {
                if (!Shown(b) || (b.name != null && Leaves.Contains(b.name))) continue;
                if (b.name != null && b.name.StartsWith("load-")) continue;
                if (b.focusable) where.Add(state + ": " + b.name + " \"" + b.text + "\" takes the keyboard focus");
                try { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } n++; }
                catch (System.Exception ex) { where.Add(state + ": " + b.name + " \"" + b.text + "\": " + ex.Message); }
            }
            return n;
        }

        // Every HUD control with every building selected, rich, broke, with the heroes dead, the building destroyed
        // while its card is open, and the match ended: nothing throws or logs an error.
        [UnityTest]
        public IEnumerator EveryControlInEveryStateNeverThrows()
        {
            MatchRunner.PinComps = null;
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var root = hud.Root;
            runner.DebugFastForward(1200);
            HudOverlapTest.LateMatch(runner);
            var m = runner.Match; var s = m.State; var d = m.Defs;
            var mine = new List<Building>();
            for (int def = 0; def < d.buildings.Count; def++)
            {
                var bd = d.buildings[def];
                if (bd.id == Placement.TownHallId || Walls.IsPieceDef(s, def) || bd.laneTier > 0) continue;
                if (s.Buildings.Exists(b => b.Owner == 0 && b.Def == def && b.Hp > 0)) continue;
                try { mine.Add(HudOverlapTest.Put(m, bd.id)); } catch (AssertionException) { } // no room left for it
            }
            yield return SimWait.Ticks(runner, 2);
            var problems = new List<string>();
            int clicks = 0;
            string[] states = { "rich", "broke", "heroes dead" };
            for (int st = 0; st < states.Length; st++)
            {
                if (st == 1) { s.Players[0].Wood = s.Players[0].Gold = s.Players[0].Food = 0; for (int i = 0; i < s.TeamSize; i++) Teams.At(s, 0, i).Purse = 0; } // direct test writes
                if (st == 2) for (int i = 0; i < s.TeamSize; i++) { var u = HeroSystem.HeroUnit(s, Teams.At(s, 0, i)); if (u != null) u.Hp = 0; } // direct test write
                yield return SimWait.Ticks(runner, 3);
                foreach (var b in s.Buildings.FindAll(x => x.Owner == 0 && x.Hp > 0))
                {
                    placement.Select(b.Id);
                    yield return SimWait.Ticks(runner, 2);
                    clicks += ClickAllShown(root, problems, states[st] + ", " + d.buildings[b.Def].id + " picked");
                    placement.Cancel();
                    yield return null;
                }
                placement.Select(0);
                foreach (var key in new[] { Key.G, Key.B, Key.I, Key.P })
                {
                    yield return Press(key);
                    yield return Frames(2);
                    clicks += ClickAllShown(root, problems, states[st] + ", " + key + " open");
                    placement.Cancel();
                    yield return Press(key);
                }
                if (AdvancedStats.Current != null) AdvancedStats.Current.SetOpen(false);
                if (TownPlanPanel.Current != null) TownPlanPanel.Current.SetOpen(false);
                Object.FindAnyObjectByType<BoardPanel>().SetOpen(false);
            }
            // A building destroyed while its card is open: its buttons are clicked before the card catches up.
            foreach (var b in mine)
            {
                if (b.Hp <= 0) continue;
                placement.Select(b.Id);
                yield return SimWait.Ticks(runner, 2);
                b.Hp = 0; // direct test write
                clicks += ClickAllShown(root, problems, d.buildings[b.Def].id + " just destroyed");
                yield return SimWait.Ticks(runner, 2);
                clicks += ClickAllShown(root, problems, d.buildings[b.Def].id + " destroyed");
                placement.Cancel();
            }
            // The match ended.
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return SimWait.Ticks(runner, 2);
            yield return Frames(3);
            foreach (var b in root.Query<Button>().ToList())
                if (Shown(b) && b.name != "end-play-again" && (b.name == null || !Leaves.Contains(b.name)))
                    try { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } clicks++; }
                    catch (System.Exception ex) { problems.Add("ended: " + b.name + ": " + ex.Message); }
            Assert.Greater(clicks, 100, "the test clicked the controls");
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // A whole Badlands match with a bot on both sides, played to its end through the scene with the views running:
        // nothing of ours logs a warning, error or exception. On the way, a save and load of a 40-minute match through
        // the pause menu, a quick load on the end screen, and the end screen and stats board at the end.
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator AWholeBotMatchLogsNothingAndSavesAndLoadsLateThroughThePauseMenu()
        {
            ClearSaves();
            var logged = new List<string>();
            Application.LogCallback listen = (text, stack, type) =>
            {
                if (type == LogType.Log) return;
                logged.Add(type + ": " + text + " @ " + (stack ?? "").Split('\n')[0]);
            };
            Application.logMessageReceived += listen;
            try
            {
                yield return MatchScene.Load(MapLayout.Badlands);
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                var hud = Object.FindAnyObjectByType<HudController>();
                var screen = Object.FindAnyObjectByType<EndScreen>();
                runner.DebugBotPlaysHuman = true;
                var s = runner.Match.State;
                int lateTick = 40 * 600 - 300; // minute 39:30
                while (s.Winner == Winner.None && s.Tick < lateTick)
                {
                    runner.DebugFastForward(60);
                    yield return null;
                }
                if (s.Winner == Winner.None)
                {
                    // Save and load through the pause menu.
                    screen.OpenMenu();
                    yield return null;
                    Click(hud.Root.Q<Button>("pause-save"));
                    yield return null;
                    int saved = s.Tick;
                    Assert.AreEqual(Winner.None, SaveSlots.Read(SaveSlots.Quick, out _).Winner);
                    Click(hud.Root.Q<Button>("pause-load"));
                    yield return null;
                    Click(hud.Root.Q<Button>("load-" + SaveSlots.Quick));
                    yield return WaitLoaded(runner);
                    // The loaded match runs on during WaitLoaded's two settling frames, so a few ticks past the save.
                    Assert.That(runner.Match.State.Tick, Is.InRange(saved, saved + 10), "the 40-minute save loads where it was made");
                    Assert.IsFalse(screen.MenuOpen);
                    runner.DebugBotPlaysHuman = true;
                    s = runner.Match.State;
                    for (int guard = 0; guard < 400 && s.Winner == Winner.None; guard++) { runner.DebugFastForward(30); yield return null; }
                }
                Assert.AreNotEqual(Winner.None, s.Winner, "the match ended (by minute 40 at the latest)");
                yield return Frames(4);
                Assert.IsTrue(Shown(hud.Root.Q("end-screen")), "the end screen shows");
                StringAssert.IsMatch("^(Victory|Defeat|Draw)$", hud.Root.Q<Label>("end-title").text);
                AdvancedStats.Current.SetOpen(true);
                yield return Frames(3);
                AdvancedStats.Current.SetOpen(false);
                // A quick load on the end screen: the match from before the end runs again.
                if (File.Exists(SaveSlots.PathOf(SaveSlots.Quick)))
                {
                    yield return Press(Key.F9);
                    yield return WaitLoaded(runner);
                    yield return Frames(3);
                    Assert.AreEqual(Winner.None, runner.Match.State.Winner, "F9 on the end screen loads the save");
                    Assert.IsFalse(Shown(hud.Root.Q("end-screen")), "and the end screen goes");
                    yield return SimWait.Ticks(runner, 3);
                }
            }
            finally { Application.logMessageReceived -= listen; }
            ClearSaves();
            Assert.IsEmpty(logged, "a whole match logs no warning or error:\n" + string.Join("\n", logged));
            LogAssert.NoUnexpectedReceived();
        }

        // Space jumps to the hero and Enter is free: no button may hold the keyboard focus, or a key would press a
        // button the pointer left (the comp panel's toggle took focus and Space flipped it).
        [UnityTest]
        public IEnumerator NoButtonInTheHudOrMenusTakesTheKeyboardFocus()
        {
            yield return OpenMenu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var problems = new List<string>();
            void Scan(VisualElement root, string where)
            {
                foreach (var b in root.Query<Button>().ToList()) if (b.focusable) problems.Add(where + ": " + b.name + " \"" + b.text + "\"");
            }
            var mroot = menu.GetComponent<UIDocument>().rootVisualElement;
            Scan(mroot, "title");
            menu.ShowSettings(); Scan(mroot, "settings");
            menu.ShowLoad(); Scan(mroot, "load");
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            menu.ShowTitle(); menu.ShowMaps(); Scan(mroot, "maps");
            menu.ShowTeam(); Scan(mroot, "team");
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            HudOverlapTest.LateMatch(runner);
            yield return SimWait.Ticks(runner, 3);
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            Scan(hud.Root, "hud");
            screen.OpenMenu(); Scan(hud.Root, "pause");
            screen.ShowSettings(); Scan(hud.Root, "pause settings");
            screen.Resume();
            yield return null;
            Assert.IsNull(hud.Root.panel.focusController.focusedElement as Button, "no button keeps the focus after the pause menu closes");
            Assert.IsEmpty(problems, "buttons that take the keyboard focus:\n" + string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }
    
        // The stats board, the compare strip and the hero panel with numbers far past a normal match: no text runs out
        // of its panel and nothing throws, at the smallest common size.
        [UnityTest]
        public IEnumerator TheStatsBoardAndHudHoldExtremeNumbers()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            var into = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = into;
            try
            {
                var s = runner.Match.State;
                runner.Paused = true;
                for (int p = 0; p < 2; p++)
                {
                    s.Players[p].Wood = s.Players[p].Gold = s.Players[p].Food = 999999 * 1000; // direct test writes
                    for (int i = 0; i < s.TeamSize; i++)
                    {
                        var h = Teams.At(s, p, i);
                        h.Level = 99; h.Purse = 999999 * 1000; h.RespawnTicks = 99999;
                        var u = HeroSystem.HeroUnit(s, h);
                        if (u != null) { u.MaxHp = 999999; u.Hp = 999999; u.Damage = 99999; }
                    }
                }
                runner.DebugFastForward(1);
                AdvancedStats.Current.SetOpen(true);
                yield return Frames(6);
                var board = hud.Root.Q(AdvancedStats.BoardName);
                var problems = new List<string>();
                var bb = board.worldBound;
                foreach (var l in board.Query<Label>().ToList())
                {
                    if (!Shown(l) || string.IsNullOrEmpty(l.text)) continue;
                    var r = l.worldBound;
                    if (r.xMin < bb.xMin - 1f || r.xMax > bb.xMax + 1f) problems.Add("\"" + l.text + "\" runs out of the board: " + r + " in " + bb);
                }
                var screen = hud.Root.panel.visualTree.layout;
                if (bb.yMax > screen.height + 1f) problems.Add("the board runs off the screen: " + bb);
                Assert.IsEmpty(problems, string.Join("\n", problems));
                AdvancedStats.Current.SetOpen(false);
            }
            finally { settings.targetTexture = null; into.Release(); Object.Destroy(into); }
            LogAssert.NoUnexpectedReceived();
        }

        // Every panel open while the window goes down to 640x480 and back: nothing throws, the pause menu's buttons can
        // still be clicked in the tiny window, and the HUD comes back as it was.
        [UnityTest]
        public IEnumerator ResizingToATinyWindowAndBackWithPanelsOpen()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            HudOverlapTest.LateMatch(runner);
            if (ShopSystem.BuildingOf(runner.Match.State, 0) == null) HudOverlapTest.Put(runner.Match, ShopSystem.ShopId);
            yield return SimWait.Ticks(runner, 3);
            var hud = Object.FindAnyObjectByType<HudController>();
            var screen = Object.FindAnyObjectByType<EndScreen>();
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            var big = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var tiny = new RenderTexture(640, 480, 24, RenderTextureFormat.ARGB32);
            var problems = new List<string>();
            try
            {
                settings.targetTexture = big;
                foreach (var key in new[] { Key.G, Key.B, Key.I, Key.P }) yield return Press(key);
                yield return Frames(4);
                var before = new Dictionary<string, Rect>();
                foreach (var b in hud.Root.Query<Button>().ToList()) if (Shown(b) && !string.IsNullOrEmpty(b.name)) before[b.name] = b.worldBound;
                settings.targetTexture = tiny;
                yield return Frames(4);
                screen.OpenMenu();
                yield return Frames(3);
                foreach (var name in new[] { "pause-resume", "pause-save", "pause-load", "pause-settings", "pause-resign", "pause-quit" })
                {
                    var b = hud.Root.Q<Button>(name);
                    var r = b.worldBound;
                    var tinyScreen = b.panel.visualTree.layout;
                    if (r.xMin < 0 || r.yMin < 0 || r.xMax > tinyScreen.width + 1f || r.yMax > tinyScreen.height + 1f) problems.Add(name + " is off the 640x480 window " + tinyScreen.size + ": " + r);
                    else if (b.panel.Pick(r.center) != b && !(b.panel.Pick(r.center)?.parent == b)) problems.Add(name + " is covered at 640x480 by " + b.panel.Pick(r.center)?.name);
                }
                screen.Resume();
                settings.targetTexture = big;
                yield return Frames(4);
                foreach (var b in hud.Root.Query<Button>().ToList())
                {
                    if (!Shown(b) || string.IsNullOrEmpty(b.name) || !before.TryGetValue(b.name, out var was)) continue;
                    var now = b.worldBound;
                    if (Mathf.Abs(now.x - was.x) > 1f || Mathf.Abs(now.y - was.y) > 1f || Mathf.Abs(now.width - was.width) > 1f)
                        problems.Add(b.name + " moved from " + was + " to " + now + " after the window came back");
                }
            }
            finally
            {
                settings.targetTexture = null;
                big.Release(); tiny.Release(); Object.Destroy(big); Object.Destroy(tiny);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }
    
        // ---------------- Hints ----------------

        // The hint line under the score keeps quiet while the tutorial runs (its cards are the help then), comes up
        // once the tutorial is skipped, and stays on screen and off the other regions at every size.
        [UnityTest]
        public IEnumerator TheHintLineIsQuietInTheTutorialAndStaysClearAtEverySize()
        {
            yield return OpenMenu();
            Object.FindAnyObjectByType<MainMenu>().StartTutorial();
            yield return WaitForMatch();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            yield return SimWait.Ticks(runner, 2);
            runner.Paused = false;
            var tut = Object.FindAnyObjectByType<TutorialOverlay>();
            var hud = Object.FindAnyObjectByType<HudController>();
            Assert.IsTrue(tut.Active);
            var s = runner.Match.State;
            // The enemy heroes far ahead: the line would say what would help.
            for (int i = 0; i < s.TeamSize; i++) Teams.At(s, 1, i).Level = 12; // direct test write
            yield return SimWait.Ticks(runner, 12);
            Assert.AreEqual("", CompareStrip.Hint, "no hint line while the tutorial shows its steps");
            Assert.IsFalse(Shown(hud.Root.Q("compare-hint")));
            Click(hud.Root.Q<Button>("tutorial-skip-all"));
            for (int i = 0; i < 6 && CompareStrip.Hint.Length == 0; i++) { for (int k = 0; k < 3; k++) Teams.At(s, 1, k).Level = 12; yield return SimWait.Ticks(runner, 6); }
            Assert.IsNotEmpty(CompareStrip.Hint, "the hint line comes once the tutorial is gone");
            var settings = hud.GetComponent<UIDocument>().panelSettings;
            var problems = new List<string>();
            foreach (var size in HudOverlapTest.Sizes)
            {
                var into = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = into;
                runner.Paused = true;
                yield return Frames(4);
                var hint = hud.Root.Q("compare-hint");
                var screen = hud.Root.panel.visualTree.layout;
                var r = hint.worldBound;
                string at = " at " + size.x + "x" + size.y;
                if (!Shown(hint)) problems.Add("the hint is not shown" + at);
                if (r.xMin < 0 || r.yMin < 0 || r.xMax > screen.width + 0.5f || r.yMax > screen.height + 0.5f) problems.Add("the hint " + r + " leaves the screen" + at);
                foreach (var other in hud.Root.Query(className: "region").ToList())
                {
                    if (!Shown(other) || other.name == "compare-strip" || Contains(other, hint) || Contains(hint, other)) continue;
                    var o = other.worldBound;
                    if (o.Overlaps(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4))) problems.Add("the hint " + r + " overlaps " + other.name + " " + o + at);
                }
                settings.targetTexture = null;
                yield return null;
                into.Release(); Object.Destroy(into);
            }
            runner.Paused = false;
            Assert.IsEmpty(problems, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        static bool Contains(VisualElement outer, VisualElement inner)
        {
            for (var p = inner; p != null; p = p.parent) if (p == outer) return true;
            return false;
        }

        // ---------------- Loads across maps ----------------

        // A save from each map loads into a match on each other map: the HUD is rebuilt for the loaded map and the
        // match runs, with nothing logged.
        [UnityTest]
        [Timeout(600000)]
        public IEnumerator ASaveFromEachMapLoadsIntoAMatchOnEachOtherMap()
        {
            ClearSaves();
            var maps = new[] { MapLayout.Badlands, MapLayout.OneLane, MapLayout.ThreeLanes };
            var texts = new Dictionary<MapLayout, string>();
            foreach (var map in maps)
            {
                yield return MatchScene.Load(map);
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                runner.DebugFastForward(400);
                runner.Paused = true;
                Assert.IsTrue(runner.Save(SaveSlots.Quick));
                texts[map] = File.ReadAllText(SaveSlots.PathOf(SaveSlots.Quick));
            }
            foreach (var into in maps)
            {
                yield return MatchScene.Load(into);
                yield return SimWait.SceneStarted();
                var runner = Object.FindAnyObjectByType<MatchRunner>();
                var hud = Object.FindAnyObjectByType<HudController>();
                foreach (var from in maps)
                {
                    if (from == into) continue;
                    File.WriteAllText(SaveSlots.PathOf(SaveSlots.Quick), texts[from]);
                    yield return Press(Key.F9);
                    yield return WaitLoaded(runner);
                    Assert.AreEqual(from, runner.Layout, from + " into " + into + ": the loaded map plays");
                    Assert.That(runner.Match.State.Tick, Is.InRange(400, 420), from + " into " + into + ": the save's tick (and a few run since)");
                    Assert.AreEqual(from == MapLayout.Badlands ? 5 : 1, runner.Match.State.TeamSize);
                    runner.Paused = false;
                    yield return SimWait.Ticks(runner, 5);
                    var screen = Object.FindAnyObjectByType<EndScreen>();
                    screen.OpenMenu(); yield return null; screen.Resume(); yield return null;
                    Assert.IsFalse(runner.Paused, from + " into " + into + ": the match runs after the pause menu");
                }
            }
            ClearSaves();
            LogAssert.NoUnexpectedReceived();
        }
    
        // ---------------- Placing ----------------

        // Hand-placing a wall or gate piece on Badlands is refused by the sim (TownWallOnly): the Town Wall is bought and
        // upgraded whole. The build bar offers no pieces there, and a piece asked for anyway (a stale hotkey, another
        // panel) does not start placing.
        [UnityTest]
        public IEnumerator BadlandsOffersNoHandPlacedWallPieces()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var placement = Object.FindAnyObjectByType<PlacementController>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var s = runner.Match.State; var d = runner.Match.Defs;
            var pieces = new List<int>();
            for (int i = 0; i < d.buildings.Count; i++) if (Walls.IsPieceDef(s, i)) pieces.Add(i);
            Assert.IsNotEmpty(pieces, "Badlands has the wall and gate defs");
            foreach (int def in hud.BuildBar.ButtonDefs) CollectionAssert.DoesNotContain(pieces, def, "no build button places a wall piece");
            foreach (int def in pieces)
            {
                placement.Begin(def);
                Assert.IsFalse(placement.Active, "asking for a piece does not start placing it");
            }
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    
        // ---------------- Disabled things say why ----------------

        static void MoveOver(VisualElement target, Vector2 at)
        {
            var ev = new Event { type = EventType.MouseMove, mousePosition = at };
            using (var e = PointerMoveEvent.GetPooled(ev)) target.SendEvent(e);
        }

        // A greyed Town Wall button or team-call button says why on its hover card (a disabled button gets no pointer
        // events itself, and a tooltip shows only in the editor; the wall's said "CannotAfford").
        [UnityTest]
        public IEnumerator GreyedTownWallAndCallButtonsSayWhyOnHover()
        {
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            var runner = Object.FindAnyObjectByType<MatchRunner>();
            var hud = Object.FindAnyObjectByType<HudController>();
            var s = runner.Match.State;
            s.Players[0].Wood = s.Players[0].Gold = 0; // direct test write: broke
            yield return SimWait.Ticks(runner, 3);
            int defence = -1;
            for (int c = 0; c < DefIndex.Categories.Count; c++) if (DefIndex.Categories[c] == "Defence") defence = c;
            hud.BuildBar.SelectTab(defence);
            yield return Frames(3);
            var wall = hud.Root.Q<Button>(BuildBar.WallButton);
            Assert.IsNotNull(wall, "Badlands has the Town Wall button");
            Assert.IsTrue(Shown(wall));
            Assert.IsFalse(wall.enabledSelf, "broke: the Town Wall cannot be bought");
            MoveOver(hud.Root.panel.Pick(wall.worldBound.center) ?? wall, wall.worldBound.center);
            yield return null;
            Assert.IsTrue(HoverCard.Open, "the greyed Town Wall shows its card");
            string blocked = hud.Root.Q<Label>("hover-card-blocked").text;
            StringAssert.StartsWith("Needs", blocked, "and says what it needs");
            StringAssert.DoesNotContain("CannotAfford", wall.tooltip);

            var call = hud.Root.Q<Button>("call-push");
            Assert.IsNotNull(call);
            yield return SimWait.Ticks(runner, 2);
            Assert.IsFalse(call.enabledSelf, "no Telegraph Desk yet: Push here is greyed");
            var picked = hud.Root.panel.Pick(call.worldBound.center);
            Assert.IsNotNull(picked, "something is under the pointer at the call button");
            // Straight from the build bar's card to the call: the build bar's leave (which comes after) keeps the call's card.
            MoveOver(picked, call.worldBound.center);
            Assert.IsTrue(HoverCard.Open, "the greyed call shows its card");
            yield return null;
            Assert.IsTrue(HoverCard.Open, "and keeps it a frame on");
            StringAssert.Contains("Telegraph", hud.Root.Q<Label>("hover-card-blocked").text);
            HoverCard.Hide();
            LogAssert.NoUnexpectedReceived();
        }
    }
}
