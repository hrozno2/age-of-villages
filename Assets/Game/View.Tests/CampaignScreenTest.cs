using System.Collections;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The campaign screen: pick a faction, the map, attack and settle, end turns, save and continue, and a battle fought as a match.</summary>
    public class CampaignScreenTest
    {
        MainMenu menu;
        VisualElement root;

        IEnumerator OpenMenu()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
        }

        CampaignScreen Open()
        {
            menu.ShowCampaign();
            var screen = menu.Campaign as CampaignScreen;
            Assert.IsNotNull(screen, "the real campaign screen is plugged in");
            return screen;
        }

        static void Click(Button b)
        {
            Assert.IsNotNull(b, "the button is there");
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        // Answers whatever card is up until the map is free again.
        static void Clear(CampaignScreen s)
        {
            for (int guard = 0; guard < 40; guard++)
            {
                if (s.CardShown == CampaignScreen.Card.Discovery) s.ReadDiscovery();
                else if (s.CardShown == CampaignScreen.Card.Battle) s.SettleBattle();
                else return;
            }
            Assert.Fail("cards kept opening");
        }

        // The story wakes the Glacians: reading the Sleepers' Vault unlocks them for skirmishes, once.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheSleepersVaultUnlocksTheGlacians()
        {
            bool had = RaceUnlocks.Unlocked("glacian");
            RaceUnlocks.Forget("glacian");
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            screen.StartNew("compact", 5);
            yield return null;
            Clear(screen);
            int vault = -1;
            for (int i = 0; i < screen.Game.Defs.Territories.Count; i++) if (screen.Game.Defs.Territories[i].Id == "t31") vault = i;
            Assert.GreaterOrEqual(vault, 0);
            Assert.IsFalse(RaceUnlocks.Unlocked("glacian"), "asleep until found");
            screen.ShowDiscovery(vault);
            yield return null;
            Assert.IsTrue(RaceUnlocks.Unlocked("glacian"), "the discovery wakes them");
            StringAssert.Contains("Glacians unlocked", root.Q<Label>("campaign-discovery-unlock").text);
            screen.ReadDiscovery();
            screen.ShowDiscovery(vault);
            yield return null;
            StringAssert.Contains("already yours", root.Q<Label>("campaign-discovery-unlock").text);
            screen.ReadDiscovery();
            if (!had) RaceUnlocks.Forget("glacian");
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PickAttackSettleEndTurnSaveAndContinue()
        {
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            yield return null;
            Assert.AreEqual(CampaignScreen.View.Pick, screen.Showing);
            Assert.AreEqual(4, root.Q("campaign-faction-grid").childCount, "four factions to pick");
            Assert.IsNull(root.Q("campaign-continue"), "no save, no Continue");
            StringAssert.Contains("Compact", root.Q("campaign-faction-compact").Q<Label>(className: "fe-faction__name").text, "names come from the text file");

            screen.StartNew("compact", 5);
            yield return null;
            Assert.AreEqual(CampaignScreen.View.Map, screen.Showing);
            var game = screen.Game;
            int p = game.Player;
            Assert.AreEqual(game.TerritoryCount, root.Q("campaign-markers").childCount, "one marker a region");
            Assert.IsTrue(screen.News.Count > 0, "the leaders' greetings are in the news");
            Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown);
            Assert.IsTrue(CampaignSaveSystem.HasSave, "saved as soon as it starts");

            // A sealed region of the trail cannot be attacked, and says why.
            int locked = -1;
            for (int i = 0; i < game.TerritoryCount; i++) if (game.SpineLocked(i, out _)) { locked = i; break; }
            Assert.IsTrue(locked >= 0, "the trail has sealed regions at the start");
            Assert.IsNotNull(screen.AttackBlock(locked));
            Assert.AreNotEqual(ActionResult.Ok, game.Attack(locked));

            int target = game.Targets(p)[0];
            screen.SelectRegion(target);
            yield return null;
            Assert.IsFalse(string.IsNullOrEmpty(root.Q<Label>("campaign-region-name").text));
            Assert.IsTrue(root.Q<Button>("campaign-attack").enabledSelf, "a neighbour can be attacked");
            int foodBefore = game.Food(p);
            int foodPrice = game.AttackFoodCost(p);
            Assert.AreEqual(ActionResult.Ok, screen.Attack(target));
            Assert.AreEqual(CampaignScreen.Card.Battle, screen.CardShown);
            Assert.IsNotNull(root.Q<Button>("campaign-fight"));
            Assert.IsFalse(root.Q<Button>("campaign-end-turn").enabledSelf, "no ending the turn with a battle waiting");
            screen.SettleBattle();
            Clear(screen);
            Assert.AreEqual(CampaignPhase.PlayerTurn, game.State.Phase, "the battle is settled");
            Assert.AreEqual(foodBefore - foodPrice, game.Food(p), "the attack cost its food once");
            screen.SelectRegion(game.Owner(target) == p ? game.Targets(p)[0] : target);
            yield return null;
            Assert.IsFalse(root.Q<Button>("campaign-attack").enabledSelf, "one attack a turn");
            StringAssert.Contains("attacked", root.Q<Label>("campaign-region-reason").text);

            // The cards open and close.
            Click(root.Q<Button>("campaign-leaders"));
            Assert.AreEqual(CampaignScreen.Card.Leaders, screen.CardShown);
            Assert.IsNotNull(root.Q("campaign-leader-saints"), "each rival has a row");
            screen.CloseCard();
            Click(root.Q<Button>("campaign-supplies"));
            Assert.AreEqual(CampaignScreen.Card.Supplies, screen.CardShown);
            int gold = game.Gold(p);
            Assert.AreEqual(ActionResult.Ok, screen.Buy(BuyKind.StartGold));
            Assert.AreEqual(gold - game.Price(BuyKind.StartGold), game.Gold(p));
            Assert.AreEqual(CampaignScreen.Card.Supplies, screen.CardShown, "the card stays open and shows the new count");
            screen.CloseCard();
            Click(root.Q<Button>("campaign-journal"));
            Assert.AreEqual(CampaignScreen.Card.Journal, screen.CardShown);
            screen.CloseCard();

            int turn = game.State.Turn;
            screen.EndTurn();
            Clear(screen);
            Assert.AreEqual(turn + 1, game.State.Turn, "ending the turn starts the next");

            // Leave and come back: Continue restores the same turn and owners.
            var owners = (int[])game.State.Owner.Clone();
            int savedTurn = game.State.Turn;
            menu.ShowTitle();
            yield return null;
            screen = Open();
            yield return null;
            Assert.AreEqual(CampaignScreen.View.Pick, screen.Showing);
            Assert.IsNotNull(root.Q("campaign-continue"), "Continue is offered");
            screen.PickFaction("kin");
            Assert.AreEqual(CampaignScreen.View.Confirm, screen.Showing, "a new campaign asks before replacing the save");
            menu.ShowTitle();
            screen = Open();
            screen.ContinueGame();
            yield return null;
            Assert.AreEqual(CampaignScreen.View.Map, screen.Showing);
            Assert.AreEqual(savedTurn, screen.Game.State.Turn);
            CollectionAssert.AreEqual(owners, screen.Game.State.Owner);

            // Play on: every turn attack if allowed, settle by the book, until it ends or 60 turns pass.
            game = screen.Game;
            for (int n = 0; n < 60 && !game.Over; n++)
            {
                var targets = game.Targets(game.Player);
                if (targets.Count > 0 && screen.AttackBlock(targets[n % targets.Count]) == null) screen.Attack(targets[n % targets.Count]);
                Clear(screen);
                if (game.Over) break;
                screen.EndTurn();
                Clear(screen);
            }
            yield return null;
            if (game.Over)
            {
                Assert.AreEqual(CampaignScreen.Card.End, screen.CardShown);
                Assert.IsFalse(CampaignSaveSystem.HasSave, "a finished campaign leaves no save");
            }
            else Assert.IsTrue(game.State.Turn > savedTurn + 20);
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ABattleFoughtAsAMatchComesBackToTheMap()
        {
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            screen.StartNew("saints", 9);
            yield return null;
            var game = screen.Game;
            int target = game.Targets(game.Player)[0];
            Assert.AreEqual(ActionResult.Ok, screen.Attack(target));
            var battle = game.State.Pending;
            Assert.IsNotNull(battle);
            int seed = battle.Seed;
            string weather = battle.Weather;
            screen.FightBattle();

            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner, "the match scene loaded");
            Assert.AreEqual(seed, runner.Session.Seed, "the battle's own seed");
            Assert.AreEqual(weather, runner.Session.Weather, "the land's weather");
            Assert.AreEqual("saints", runner.Session.Factions[runner.HumanPlayer], "the player's faction");
            Assert.IsNotNull(CampaignBattle.Fighting);
            if (weather != null)
            {
                yield return null;
                yield return null;
                StringAssert.Contains(" in ", WeatherHud.LastLine, "the weather to come is on the HUD");
            }

            runner.Enqueue(new Resign { Player = runner.HumanPlayer });
            giveUp = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < giveUp && runner.Match.State.Winner == Winner.None) yield return null;
            Assert.AreNotEqual(Winner.None, runner.Match.State.Winner);
            CampaignBattle.Finish(runner.Match.State.Winner, runner.HumanPlayer, runner.Session.Seed);

            menu = null;
            giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (menu == null || menu.Campaign == null)) { yield return null; menu = Object.FindAnyObjectByType<MainMenu>(); }
            Assert.IsNotNull(menu, "back in the menu");
            screen = menu.Campaign as CampaignScreen;
            Assert.IsNotNull(screen, "the campaign opened by itself");
            Assert.AreEqual(CampaignScreen.View.Map, screen.Showing);
            Assert.IsNull(CampaignBattle.Fighting);
            CollectionAssert.Contains(screen.News, "You lost the fight.");
            Assert.AreNotEqual(screen.Game.Player, screen.Game.Owner(target), "a lost attack takes nothing");
            Assert.IsTrue(screen.Game.State.Pending == null || screen.Game.State.Pending.Seed != seed, "that battle is settled");
            CampaignSaveSystem.Delete();
        }
    }
}
