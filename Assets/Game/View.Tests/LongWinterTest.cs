using System.Collections;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The Long Winter as a player goes through it: the door closed and open, the first battle left in the middle, gone on
    /// with and won, the letters and the ending. With AOV_TEXT_SHOTS=(folder) each page is written there at 1366x768.
    /// </summary>
    public class LongWinterTest
    {
        KeptPrefs kept;
        string prefix;
        MainMenu menu;
        VisualElement root;

        [SetUp]
        public void SetUp()
        {
            kept = new KeptPrefs(CampaignUnlocks.LongWinterKey, GameSettings.TutorialOfferedKey);
            prefix = TrainingProgress.Prefix;
            TrainingProgress.Prefix = "test.longwinter.";
            Forget();
            CampaignUnlocks.ForgetLongWinter();
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            CampaignSaveSystem.Delete();
        }

        [TearDown]
        public void TearDown()
        {
            Forget();
            TrainingProgress.Prefix = prefix;
            CampaignScreen.FightHook = null;
            CampaignBattle.Clear();
            CampaignBattle.ReturnToCampaign = false;
            LongWinterProgress.Last = null;
            kept.Dispose();
        }

        static void Forget()
        {
            for (int k = 1; k <= 5; k++) PlayerPrefs.DeleteKey(TrainingProgress.Prefix + "done.longwinter.winter" + k);
            PlayerPrefs.DeleteKey(TrainingProgress.Prefix + "longwinter.difficulty");
        }

        IEnumerator Menu()
        {
            menu = null;
            for (float end = Time.realtimeSinceStartup + 60f; Time.realtimeSinceStartup < end && (menu == null || menu.Showing == MainMenu.Screen.Leaving); menu = Object.FindAnyObjectByType<MainMenu>()) yield return null;
            Assert.IsNotNull(menu, "in the menu");
            yield return null;
            root = menu.GetComponent<UIDocument>().rootVisualElement;
        }

        CampaignScreen Page()
        {
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.ShowWinter();
            return screen;
        }

        string Words(string name)
        {
            var l = root.Q<Label>(name);
            Assert.IsNotNull(l, name);
            return l.text;
        }

        static IEnumerator Match(System.Action<MatchRunner> found)
        {
            MatchRunner runner = null;
            for (float end = Time.realtimeSinceStartup + 90f; Time.realtimeSinceStartup < end && (runner == null || runner.Match == null || CampaignBattle.Fighting == null); runner = Object.FindAnyObjectByType<MatchRunner>()) yield return null;
            Assert.IsNotNull(CampaignBattle.Fighting, "the battle runs");
            found(runner);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator FromTheClosedDoorToTheEnding()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return Menu();
            Assert.AreEqual("Build the town, back the posse", Words("menu-tagline"));
            menu.ShowCampaign();
            StringAssert.Contains("to open it", Words("campaign-long-winter"));
            Assert.IsNull(root.Q("campaign-winter-open"), "closed");
            yield return Shot("1-door-closed");
            CampaignUnlocks.UnlockLongWinter();
            menu.ShowCampaign();
            StringAssert.Contains("0 of 5 won", Words("campaign-long-winter"));
            Assert.IsNotNull(root.Q<Button>("campaign-winter-open"));
            yield return Shot("2-door-open");

            // The page before the first battle, and what its button starts.
            var screen = Page();
            Assert.AreEqual(CampaignScreen.View.Winter, screen.Showing);
            StringAssert.Contains("You have 25 minutes", Words("winter1-goal"));
            StringAssert.Contains("Closed", Words("winter2-text"));
            yield return Shot("3-page-start");
            string started = null;
            CampaignScreen.FightHook = b => started = b.TerritoryId;
            screen.FightWinter(0);
            Assert.AreEqual("winter1", started);
            CampaignScreen.FightHook = null;
            menu.Back();
            Assert.AreEqual(CampaignScreen.View.Pick, screen.Showing, "Esc goes one page back");

            // A result of the main campaign that nobody has read yet: no battle of this one may touch it.
            string unread = Path.Combine(SaveSlots.Root, "campaign-result.sav");
            File.WriteAllText(unread, "77 won");

            // Fought for a minute and left: nothing is won, and it can be ridden on.
            screen.FightWinter(0);
            MatchRunner runner = null;
            yield return Match(r => runner = r);
            Assert.AreEqual("glacian", runner.Session.Races[runner.HumanPlayer]);
            Assert.AreEqual("dominion", runner.Session.Factions[1 - runner.HumanPlayer]);
            if (Cine.CineDirector.Current != null) Cine.CineDirector.Current.Skip();
            runner.DebugFastForward(600);
            yield return Shot("4-first-minute");
            CampaignBattle.Abandon();
            yield return Menu();
            screen = (CampaignScreen)menu.Campaign;
            Assert.AreEqual(CampaignScreen.View.Winter, screen.Showing, "back on its page");
            StringAssert.Contains("Still to be won", Words("winter1-text"));
            Assert.AreEqual(0, LongWinterProgress.Won);
            Assert.IsNotNull(root.Q<Button>("winter1-ride"));
            yield return Shot("5-left");

            MatchLaunch.StartLoad(LongWinterProgress.SaveOf("winter1"));
            yield return null;
            yield return Match(r => runner = r);
            Assert.AreEqual("winter1", CampaignBattle.Fighting.TerritoryId);
            Assert.GreaterOrEqual(runner.Match.State.Tick, 600, "from where it was left");
            StringAssert.Contains("four enemy towers", CampaignGoal.Goal(CampaignBattle.Fighting));

            // Won: written the moment it ends, before any button.
            runner.Enqueue(new Resign { Player = 1 - runner.HumanPlayer });
            for (float end = Time.realtimeSinceStartup + 30f; Time.realtimeSinceStartup < end && runner.Match.State.Winner == Winner.None;) yield return null;
            yield return null;
            Assert.AreEqual(1, LongWinterProgress.Won);
            CampaignBattle.Finish(runner.Match.State.Winner, runner.HumanPlayer, runner.Session.Seed);
            yield return Menu();
            StringAssert.Contains("Won", root.Q("winter1").Q<Label>().text);
            StringAssert.Contains("200 extra gold", Words("winter2-yours"));
            yield return Shot("6-after-the-first");
            Assert.AreEqual("77 won", File.ReadAllText(unread));
            File.Delete(unread);

            LongWinterProgress.Record(LongWinterProgress.Setup(1), false);
            Assert.AreEqual(1, LongWinterProgress.Won, "a lost battle changes nothing");
            LongWinterProgress.Last = "winter2";
            Page();
            StringAssert.Contains("Still to be won", Words("winter2-text"));
            yield return Shot("6b-lost");
            LongWinterProgress.Record(LongWinterProgress.Setup(1), true);
            Page();
            StringAssert.Contains("3000 gold", Words("winter3-goal"));
            yield return Shot("6c-third");
            LongWinterProgress.Record(LongWinterProgress.Setup(2), true);
            Page();
            Assert.AreEqual("Goal: Break the enemy Town Hall.", Words("winter4-goal"));
            yield return Shot("7-in-the-middle");
            LongWinterProgress.Record(LongWinterProgress.Setup(3), true);
            LongWinterProgress.Record(LongWinterProgress.Setup(4), true);
            Page();
            Assert.IsNotNull(root.Q("winter-ending"));
            yield return Shot("8-ending");
            menu.ShowTitle();
            Assert.AreEqual("Keeper of the Long Winter", Words("menu-tagline"));
            yield return Shot("9-title");
        }

        // The screen as a player sees it: the interface over the camera's picture. Nothing without a folder.
        static IEnumerator Shot(string name)
        {
            string folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (string.IsNullOrEmpty(folder)) yield break;
            var hud = Object.FindAnyObjectByType<HudController>();
            var settings = (hud != null ? hud.GetComponent<UIDocument>() : Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>()).panelSettings;
            RenderTexture ui = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32), world = new RenderTexture(1366, 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = ui;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            float settle = Time.realtimeSinceStartup + 1f;
            for (int f = 0; f < 10 || Time.realtimeSinceStartup < settle; f++) yield return null;
            var cam = Camera.main;
            cam.targetTexture = world; cam.Render(); cam.targetTexture = null;
            Color32[] under = Read(world), over = Read(ui);
            for (int i = 0; i < under.Length; i++)
            {
                int k = 255 - over[i].a;
                under[i] = new Color32((byte)Mathf.Min(255, over[i].r + under[i].r * k / 255), (byte)Mathf.Min(255, over[i].g + under[i].g * k / 255), (byte)Mathf.Min(255, over[i].b + under[i].b * k / 255), 255);
            }
            var picture = new Texture2D(1366, 768, TextureFormat.RGBA32, false);
            picture.SetPixels32(under);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Object.Destroy(picture);
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            ui.Release(); world.Release();
            Object.Destroy(ui); Object.Destroy(world);
        }

        static Color32[] Read(RenderTexture from)
        {
            var before = RenderTexture.active;
            RenderTexture.active = from;
            var t = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
            RenderTexture.active = before;
            var px = t.GetPixels32();
            Object.Destroy(t);
            return px;
        }
    }
}
