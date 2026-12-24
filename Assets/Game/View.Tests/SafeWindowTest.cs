using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// What may interrupt a match: an error in the rules, a pause, another program in front, a second display. Pictures at
    /// 1366x768 in ~/.cache/age-of-villages/safe-window.
    /// </summary>
    public class SafeWindowTest
    {
        KeptPrefs prefs;
        MatchRunner runner;

        [SetUp]
        public void KeepSettings()
        {
            prefs = new KeptPrefs(SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey, GameSettings.TutorialOfferedKey, GameSettings.FullscreenKey,
                GameSettings.WidthKey, GameSettings.HeightKey, GameSettings.SoundAwayKey, MatchAudio.MasterKey, MatchAudio.MutedKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
        }

        [TearDown]
        public void PutBack()
        {
            prefs.Dispose();
            GameWindow.SetAway(false);
            LanGame.Clear();
            LanGame.Port = LanLink.Port;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        static IEnumerator Menu()
        {
            yield return SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
        }

        // A core match, as the menu starts it.
        IEnumerator Match()
        {
            yield return Menu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            menu.PickRace("human"); menu.PickRivalRace("human");
            menu.StartMatch();
            yield return Started();
        }

        IEnumerator Started()
        {
            var old = runner;
            runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner == old || runner.Match == null || runner.IsLoading)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            yield return SimWait.Ticks(runner, 5);
        }

        static IEnumerator Until(Func<bool> done, float seconds)
        {
            float giveUp = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
        }

        static void Press(VisualElement root, string name)
        {
            var b = root.Q<Button>(name);
            Assert.IsNotNull(b, name);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static VisualElement Hud { get { return Object.FindAnyObjectByType<HudController>().Root; } }

        // Every save on the disk, as one text.
        static string Saves()
        {
            return string.Join("\n", Directory.GetFiles(SaveSlots.Folder, "*.sav").OrderBy(f => f).Select(f => Path.GetFileName(f) + " " + Convert.ToBase64String(File.ReadAllBytes(f))));
        }

        // The rules fail in the middle of the next tick.
        IEnumerator BreakTheRules()
        {
            LogAssert.Expect(LogType.Exception, new Regex("the rules failed"));
            runner.Session.Ticked += () => throw new InvalidOperationException("the rules failed (this test did it)");
            var card = Object.FindAnyObjectByType<LoadingCard>();
            yield return Until(() => card.Shown, 5f);
            Assert.IsTrue(card.Shown, "the player is told");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AnErrorInTheRulesStopsTheMatchOnceAndNoSaveHoldsIt()
        {
            yield return Match();
            Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
            int saved = runner.Match.State.Tick;
            string before = Saves();
            yield return SimWait.Ticks(runner, 5);

            yield return BreakTheRules();
            int stopped = runner.Match.State.Tick;
            for (int f = 0; f < 30; f++) yield return null; // a second error would fail the test
            Assert.AreEqual(stopped, runner.Match.State.Tick);
            StringAssert.Contains("unity_exception", File.ReadAllText(runner.LogPath), "the match log has the error");
            var card = Hud.Q("loading-card");
            CollectionAssert.AreEqual(new[] { "Main menu", "Load your last save" }, card.Query<Button>().ToList().Where(b => HudOverlapTest.Shown(b)).Select(b => b.text));
            StringAssert.Contains("Your last save is safe", card.Q<Label>("loading-line").text);
            yield return Shot(Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>(), "broken");
            Object.FindAnyObjectByType<EndScreen>().Escape(Time.frameCount);
            Assert.IsFalse(Object.FindAnyObjectByType<EndScreen>().MenuOpen, "Esc opens nothing over the card");
            runner.SendMessage("OnApplicationQuit");
            Assert.IsTrue(before == Saves(), "closing the game leaves the saves alone");

            Press(Hud, "loading-last");
            yield return Started();
            Assert.That(runner.Match.State.Tick, Is.InRange(saved, saved + 40), "the save goes on from where it was made");
            Assert.IsFalse(runner.Paused);

            yield return BreakTheRules();
            Press(Hud, "loading-menu");
            yield return Until(() => Object.FindAnyObjectByType<MainMenu>() != null, 20f);
            Assert.IsNotNull(Object.FindAnyObjectByType<MainMenu>());
            Assert.IsTrue(before == Saves(), "and so does leaving for the menu");
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator ASaveKeepsTheDoubleSpeed()
        {
            yield return Match();
            foreach (bool fast in new[] { true, false })
            {
                runner.Fast = fast;
                Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
                runner.Fast = !fast;
                runner.Load(SaveSlots.Quick);
                yield return Until(() => !runner.IsLoading, 20f);
                Assert.AreEqual(fast, runner.Fast, "saved at double speed: " + fast);
            }
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator AWatchCardWaitsWhileTheMatchIsPaused()
        {
            yield return Match();
            var s = runner.Match.State;
            s.Buildings.First(b => b.Owner != runner.HumanPlayer && runner.Match.Defs.buildings[b.Def].laneTier == 1).Hp = 0;
            var chips = Cine.CineAlertChips.Current;
            yield return Until(() => chips.Showing > 0, 5f);
            Assert.AreEqual(1, chips.Showing, "a fallen tower brings a card");
            float life = Cine.CineData.File.settings.alertSeconds;
            Object.FindAnyObjectByType<EndScreen>().OpenMenu();
            yield return new WaitForSecondsRealtime(life + 1f);
            Assert.AreEqual(1, chips.Showing, "it is still there after a pause longer than its life");
            Object.FindAnyObjectByType<EndScreen>().Resume();
            yield return Until(() => chips.Showing == 0, life + 1f);
            Assert.AreEqual(0, chips.Showing, "and goes by itself in the running match");
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator TheSettingsFitTheScreen()
        {
            yield return Menu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowSettings();
            yield return null;
            yield return Shot(menu.GetComponent<UIDocument>(), "settings-menu");
            yield return Match();
            var end = Object.FindAnyObjectByType<EndScreen>();
            end.OpenMenu();
            end.ShowSettings();
            yield return null;
            yield return Shot(end.GetComponent<UIDocument>(), "settings-pause");
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator AMatchAloneWaitsInSilenceBehindAnotherProgramAndThePointerIsFree()
        {
            GameSettings.SetMuted(false);
            GameSettings.SetMaster(0.5f);
            GameSettings.SetSoundAway(false);
            yield return Match();
            var end = Object.FindAnyObjectByType<EndScreen>();
            Assert.IsTrue(GameWindow.HoldsPointer(true, runner), "a match played on the full screen holds the pointer");
            Assert.IsFalse(GameWindow.HoldsPointer(false, runner), "one in a window does not");

            GameWindow.SetAway(true);
            yield return null; yield return null;
            Assert.IsTrue(runner.Paused && end.MenuOpen, "the match waits with the pause menu");
            Assert.AreEqual(0f, AudioListener.volume, "in silence");
            GameWindow.SetAway(false);
            yield return null;
            Assert.AreEqual(0.5f, AudioListener.volume, 0.001f, "the sound is back with the player");
            Assert.IsTrue(end.MenuOpen, "who goes on when he likes");
            Assert.IsFalse(GameWindow.HoldsPointer(true, runner), "the pointer is free in the pause menu");
            end.Resume();
            yield return SimWait.Ticks(runner, 5);

            GameSettings.SetSoundAway(true);
            GameWindow.SetAway(true);
            Assert.AreEqual(0.5f, AudioListener.volume, 0.001f, "the settings can keep the sound on");
            Assert.IsFalse(GameWindow.HoldsPointer(true, runner), "free for the other program");
            GameWindow.SetAway(false);
            end.Resume();
            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            yield return Until(() => runner.Match.State.Winner != Winner.None, 5f);
            Assert.IsFalse(GameWindow.HoldsPointer(true, runner), "free on the end page");
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator AMatchWithFriendsGoesOnBehindAnotherProgram()
        {
            GameSettings.SetSoundAway(false);
            yield return Menu();
            LanGame.Port = 47811; // not the port of a game or another test
            Assert.IsTrue(LanGame.Host("Ann", new LanSetup { Layout = MapLayout.Badlands, Seed = 5 }), LanGame.Status);
            LanGame.StartMatch();
            yield return Started();
            Assert.IsTrue(runner.Lan);
            GameWindow.SetAway(true);
            yield return SimWait.Ticks(runner, 30);
            Assert.IsFalse(runner.Paused);
            Assert.IsFalse(Object.FindAnyObjectByType<EndScreen>().MenuOpen);
            Assert.AreEqual(0f, AudioListener.volume, "silent, as the settings say");
        }

        [Test]
        public void NoSizeIsLargerThanTheDisplayAndAWindowLeavesRoom()
        {
            var display = new Vector2Int(1920, 1080);
            Assert.AreEqual(display, GameWindow.Largest(display, true));
            var most = GameWindow.Largest(display, false);
            Assert.AreEqual(new Vector2Int(1728, 972), most, "nine tenths");
            // From a window dragged to a size of its own: up to the largest, and down to the smallest.
            var at = new Vector2Int(1500, 850);
            for (int i = 0; i < 100; i++)
            {
                var up = GameWindow.Next(at, 1, most);
                Assert.IsTrue(up.x >= at.x && up.x <= most.x && up.y <= most.y, at + " to " + up);
                at = up;
            }
            Assert.AreEqual(most, at);
            for (int i = 0; i < 100; i++)
            {
                var down = GameWindow.Next(at, -1, most);
                Assert.LessOrEqual(down.x, at.x);
                at = down;
            }
            Assert.That(at.x, Is.InRange(1024, 1366));
            var tooLarge = new Vector2Int(1920, 1017); // the system's own button made it as large as the screen
            Assert.AreEqual(tooLarge, GameWindow.Next(tooLarge, 1, most), "larger never makes it smaller");
        }

        // The UI alone on a plain ground.
        static IEnumerator Shot(UIDocument doc, string name)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/safe-window");
            Directory.CreateDirectory(folder);
            var settings = doc.panelSettings;
            var rt = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0.45f, 0.35f, 0.25f, 1f);
            yield return new WaitForSecondsRealtime(0.6f);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = was;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
            settings.targetTexture = null; settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }
    }
}
