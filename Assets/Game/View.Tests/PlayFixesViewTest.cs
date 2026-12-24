using System.Collections;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>What the play audit of 24 December found broken on the core game's screen, each checked once in one match.</summary>
    public class PlayFixesViewTest
    {
        KeptPrefs kept;
        string rootBefore, saves;

        [SetUp]
        public void Ready()
        {
            kept = new KeptPrefs(GameSettings.TutorialOfferedKey, SkirmishSetup.HouseRulesKey, SkirmishSetup.FogOfWarKey, SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey);
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            rootBefore = SaveSlots.RootOverride;
            saves = Path.Combine(Application.temporaryCachePath, "play-fixes");
            SaveSlots.RootOverride = saves;
            SkirmishSetup.CoreInEditor = true;
        }

        [TearDown]
        public void PutBack()
        {
            kept.Dispose();
            SaveSlots.RootOverride = rootBefore;
            if (Directory.Exists(saves)) Directory.Delete(saves, true);
            SkirmishSetup.CoreInEditor = false;
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
            StreamBoard.SetOpen(false);
        }

        static void Click(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        [UnityTest, Timeout(400000)]
        public IEnumerator EscResignTipsAndSavesDoWhatTheySay()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.NewGame();
            yield return null;
            menu.PickMap(MapLayout.Badlands);
            menu.PickBannerName("Test Riders");
            menu.PickFogOfWar(false);
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            yield return SimWait.Ticks(runner, 5);
            var hud = Object.FindAnyObjectByType<HudController>();
            var end = Object.FindAnyObjectByType<EndScreen>();
            int me = runner.HumanPlayer;

            // Esc closes the town board and does not pause.
            StreamBoard.SetOpen(true);
            yield return null;
            end.Escape(Time.frameCount);
            Assert.IsFalse(StreamBoard.Open, "Esc closes the town board");
            Assert.IsFalse(end.MenuOpen, "and leaves the match running");

            // Every button of the bottom bar's right end and of the town board says what it does, a greyed one why not.
            StreamBoard.SetOpen(true);
            yield return SimWait.Ticks(runner, 6);
            foreach (var box in new[] { StreamControls.StripName, StreamBoard.WindowName, BuildBoardHud.BlockName })
                foreach (var b in hud.Root.Q(box).Query<Button>().ToList().Where(b => !string.IsNullOrEmpty(b.tooltip)))
                    StringAssert.Contains(b.tooltip, HoverCard.TipCard(b).AllText());
            StringAssert.Contains("soldier building first", hud.Root.Q<Button>("trail-all-0").tooltip);
            StreamBoard.SetOpen(false);

            // The number keys follow what shows: 1, 2, 3 without a gap.
            for (int t = 0; t < 5; t++)
            {
                hud.BuildBar.SelectTab(t);
                yield return null;
                var keys = hud.BuildBar.Buttons.Where(b => !b.ClassListContains("hidden")).Select(b => b.Q<Label>(className: "build-button__key").text).ToList();
                CollectionAssert.AreEqual(Enumerable.Range(1, keys.Count).Select(i => i <= 9 ? i.ToString() : ""), keys, "tab " + t);
            }

            // The save keeps the fog and the flag, and what Play again starts.
            Assert.AreEqual("Test Riders", Banners.NameOf(me));
            Assert.IsTrue(runner.Save(SaveSlots.Quick, false));
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null); // as after Continue from the title
            Banners.Clear();
            runner.Load(SaveSlots.Quick);
            while (runner.IsLoading) yield return null;
            yield return SimWait.Ticks(runner, 2);
            Assert.AreEqual("Test Riders", Banners.NameOf(me), "the flag came back");
            Assert.IsFalse(SkirmishSetup.Last.FogOfWar, "the fog stays off");
            runner.Restart();
            yield return SimWait.Ticks(runner, 2);
            Assert.IsTrue(AgeOfVillages.Sim.Stream.On(runner.Match.State), "Play again after a load is the core game again");

            // Resign asks once.
            end.OpenMenu();
            var resign = hud.Root.Q<Button>("pause-resign");
            Click(resign);
            Assert.IsTrue(end.MenuOpen, "the first click only asks");
            StringAssert.StartsWith("Sure?", resign.text);
            Click(resign);
            yield return SimWait.Ticks(runner, 1);
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner, "the second gives up");
        }
    }
}
