using System;
using System.Collections;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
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
        int size;

        [SetUp]
        public void Keep()
        {
            kept = new KeptPrefs(GameSettings.TutorialOfferedKey, "audiolog.found", "audiolog.heard", "audiolog.on", CampaignUnlocks.LongWinterKey,
                RaceUnlocks.Key("glacian"), RaceUnlocks.Key(CampaignUnlocks.AncientElfRace)); // what a campaign writes for good
            size = NewPlayerSeat.SetScreenSize();
        }

        [TearDown]
        public void PutBack()
        {
            CampaignSaveSystem.Delete();
            CampaignBattle.Clear();
            NewPlayerSeat.SetScreenSize(size);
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
            yield return CoreHudTest.Shot(doc, "campaign-1-nations", 1366, 768);
            var screen = (CampaignScreen)menu.Campaign;
            screen.StartNew("compact", 9); // as a press on the nation, but not with a seed drawn from the clock
            yield return null;
            CampaignScreenTest.Clear(screen);
            int target = screen.Game.Targets(screen.Game.Player)[0];
            screen.SelectRegion(target);
            yield return null;
            Press(doc, "campaign-attack");
            yield return null;
            Assert.AreEqual(CampaignScreen.Card.Battle, screen.CardShown);
            yield return CoreHudTest.Shot(doc, "campaign-2-battle-card", 1366, 768);
            Press(doc, "campaign-fight");

            MatchRunner runner = null;
            yield return Until(() => { runner = UnityEngine.Object.FindAnyObjectByType<MatchRunner>(); return runner != null && runner.Match != null; }, "the battle started");
            yield return SimWait.Ticks(runner, 30);
            doc = UnityEngine.Object.FindAnyObjectByType<HudController>().GetComponent<UIDocument>();
            var root = doc.rootVisualElement;
            Assert.IsTrue(AgeOfVillages.Sim.Stream.On(runner.Match.State), "a battle is a match of the core game");
            Assert.IsTrue(HudOverlapTest.Shown(root.Q("build-board-button")), "on the core screen, with its Play Style button");
            Assert.IsNotNull(runner.Match.State.Mission.Spec, "with the goal the card named");
            yield return CoreHudTest.Shot(doc, "campaign-3-battle-begins", 1366, 768);
            runner.DebugBotPlaysHuman = true;
            for (bool seen = false; runner.Match.State.Winner == Winner.None && runner.Match.State.Tick < 25000;)
            {
                runner.DebugFastForward(100);
                yield return null;
                if (seen || runner.Match.State.Tick < 3000) continue;
                seen = true;
                yield return CoreHudTest.Shot(doc, "campaign-4-battle", 1366, 768);
            }
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner, "the battle ends");
            bool won = Sides.Won(runner.Match.State, runner.HumanPlayer);
            yield return Until(() => HudOverlapTest.Shown(root.Q("end-campaign")), "the end screen leads back to the campaign");
            yield return new WaitForSecondsRealtime(1.5f); // it fades in
            yield return CoreHudTest.Shot(doc, "campaign-5-battle-ends", 1366, 768);
            Press(doc, "end-campaign");

            menu = null;
            yield return Until(() => { menu = UnityEngine.Object.FindAnyObjectByType<MainMenu>(); return menu != null && menu.Campaign != null; }, "the campaign opens by itself");
            yield return null;
            doc = menu.GetComponent<UIDocument>();
            screen = (CampaignScreen)menu.Campaign;
            CollectionAssert.Contains(screen.News, won ? "You won the fight." : "You lost the fight.");
            Assert.AreEqual(won, screen.Game.Owner(target) == screen.Game.Player, "the region goes to the winner");
            CampaignScreenTest.Clear(screen);
            yield return CoreHudTest.Shot(doc, "campaign-6-back-on-the-map", 1366, 768);

            for (int turn = 0; turn < 300 && !screen.Game.Over; turn++)
            {
                CampaignAutoPlayer.PlayTurn(screen.Game);
                screen.Refresh();
                CampaignScreenTest.Clear(screen);
                yield return null;
            }
            Assert.IsTrue(screen.Game.Over, "the campaign ends");
            Assert.AreEqual(CampaignScreen.Card.End, screen.CardShown);
            yield return CoreHudTest.Shot(doc, "campaign-7-ending", 1366, 768);
            Debug.Log("campaign start to end: the battle " + (won ? "won" : "lost") + ", the campaign " + screen.Game.Ending + " on turn " + screen.Game.State.Turn);
            Press(doc, "campaign-end-ok");
            yield return null;
            Assert.IsNull(doc.rootVisualElement.Q("campaign-end-ok"), "back in the menu");
            Assert.IsFalse(CampaignSaveSystem.HasSave, "a finished campaign leaves no save");
            LogAssert.NoUnexpectedReceived();
        }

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
