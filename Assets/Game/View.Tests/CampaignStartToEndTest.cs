#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace AgeOfVillages.View.Tests
{
    // A short campaign the whole way, by the buttons a player presses: the first card, an attack, the battle fought on the
    // core screen to its end screen, back on the map with what the battle decided, and on to the last card and the menu. Two
    // bots fight and the computer plays the later turns, so it is fast. Pictures: campaign-<n>-<what>-1366x768.png, where
    // CoreHudTest.Shot puts them.
    public class CampaignStartToEndTest
    {
        KeptPrefs kept;
        int size, pictures;

        // The size the editor's game view has chosen, put back afterwards for the tests that come next.
        static EditorWindow GameView { get { return EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")); } }

        [SetUp]
        public void Keep()
        {
            var keys = new List<string>(KeptPrefs.Campaign) { GameSettings.TutorialOfferedKey, RaceUnlocks.Key("glacian"), RaceUnlocks.Key(CampaignUnlocks.AncientElfRace) };
            kept = new KeptPrefs(keys.ToArray());
            size = (int)GameView.GetType().GetProperty("selectedSizeIndex", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).GetValue(GameView);
            NewPlayerSeat.SetScreenSize();
            pictures = 0;
        }

        [TearDown]
        public void PutBack()
        {
            CampaignSaveSystem.Delete();
            CampaignBattle.Clear();
            GameView.GetType().GetMethod("SizeSelectionCallback").Invoke(GameView, new object[] { size, null });
            kept.Dispose();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ACampaignGoesFromItsFirstCardThroughABattleToItsEnding()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            CampaignSaveSystem.Delete();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>();
            menu.ShowCampaign();
            yield return null;
            var doc = menu.GetComponent<UIDocument>();
            Press(doc, "campaign-difficulty-easy");
            yield return null;
            Assert.IsNotNull(doc.rootVisualElement.Q<Button>("campaign-faction-compact"), "the nations to choose from");
            yield return Picture(doc, "nations");
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 1); // as a press on the nation, but not with a seed drawn from the clock
            yield return null;
            yield return Picture(doc, "first-turn");
            CampaignScreenTest.Clear(screen);
            int target = screen.Game.Targets(screen.Game.Player)[0];
            screen.SelectRegion(target);
            yield return Picture(doc, "map");
            Press(doc, "campaign-attack");
            yield return null;
            Assert.AreEqual(CampaignScreen.Card.Battle, screen.CardShown);
            yield return Picture(doc, "battle-card");
            Press(doc, "campaign-fight");

            MatchRunner runner = null;
            yield return Until(() => { runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null && runner.Match.State.Tick > 30; }, "the battle started");
            doc = UnityEngine.Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            Assert.IsTrue(AgeOfVillages.Sim.Stream.On(runner.Match.State), "a battle is a match of the core game");
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("build-board-button")), "on the core screen, with its Play Style button");
            Assert.IsNotNull(runner.Match.State.Mission.Spec, "with the goal the card named");
            yield return Picture(doc, "battle-begins");
            runner.DebugBotPlaysHuman = true;
            for (bool seen = false; runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < 25000;)
            {
                runner.DebugFastForward(100);
                yield return null;
                if (seen || runner.Match.State.Tick < 3000) continue;
                seen = true;
                yield return Picture(doc, "battle");
            }
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner, "the battle ends");
            bool won = Sides.Won(runner.Match.State, runner.HumanPlayer);
            yield return Until(() => HudOverlapTest.Shown(root.Q("end-campaign")), "the end screen leads back to the campaign");
            yield return new WaitForSecondsRealtime(1.5f); // it fades in
            yield return Picture(doc, "battle-ends");
            Press(doc, "end-campaign");

            menu = null;
            yield return Until(() => { menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>(); return menu != null && menu.Campaign != null; }, "the campaign opens by itself");
            yield return null;
            doc = menu.GetComponent<UIDocument>();
            screen = (CampaignScreen)menu.Campaign;
            CollectionAssert.Contains(screen.News, won ? "You won the fight." : "You lost the fight.");
            Assert.AreEqual(won, screen.Game.Owner(target) == screen.Game.Player, "the region goes to the winner");
            CampaignScreenTest.Clear(screen);
            yield return Picture(doc, "back-on-the-map");

            for (int turn = 0; turn < 300 && !screen.Game.Over; turn++)
            {
                CampaignAutoPlayer.PlayTurn(screen.Game);
                screen.Refresh();
                CampaignScreenTest.Clear(screen);
                yield return null;
            }
            Assert.IsTrue(screen.Game.Over, "the campaign ends");
            Assert.AreEqual(CampaignScreen.Card.End, screen.CardShown);
            yield return Picture(doc, "ending");
            TestContext.WriteLine("the battle " + (won ? "won" : "lost") + ", the campaign " + screen.Game.Ending + " on turn " + screen.Game.State.Turn);
            Press(doc, "campaign-end-ok");
            yield return null;
            Assert.IsNull(doc.rootVisualElement.Q("campaign-end-ok"), "back in the menu");
            Assert.IsFalse(CampaignSaveSystem.HasSave, "a finished campaign leaves no save");
            LogAssert.NoUnexpectedReceived();
        }

        IEnumerator Picture(UIDocument doc, string what) { return CoreHudTest.Shot(doc, "campaign-" + ++pictures + "-" + what, 1366, 768); }

        static void Press(UIDocument doc, string name)
        {
            var b = doc.rootVisualElement.Q<Button>(name);
            Assert.IsTrue(b != null && b.enabledInHierarchy && HudOverlapTest.Shown(b), name + " can be pressed");
            CoreHudTest.Click(b);
        }

        static IEnumerator Until(Func<bool> done, string what)
        {
            float giveUp = Time.realtimeSinceStartup + 90f;
            while (!done() && Time.realtimeSinceStartup < giveUp) yield return null;
            Assert.IsTrue(done(), what);
        }
    }
}
#endif
