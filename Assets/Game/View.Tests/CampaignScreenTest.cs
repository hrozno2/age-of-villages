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

        // The war table: who holds what is on the plates, the legend and the tooltip; what can be attacked is marked;
        // the map zooms; a rival's march is drawn. With AOV_TEXT_SHOTS=<folder> the map is written there at three sizes.
        [UnityTest, Timeout(240000)]
        public IEnumerator TheMapShowsWhoHoldsWhat()
        {
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            screen.StartNew("compact", 5);
            yield return null;
            yield return null;
            Clear(screen);
            var game = screen.Game;
            var map = screen.Map;
            int p = game.Player;
            Assert.IsNotNull(map, "the map is there");

            // The legend: the player first, then each rival, then the unclaimed land, each with its count.
            var legend = root.Q("campaign-legend");
            Assert.AreEqual(game.FactionCount + 2, legend.childCount, "a chip a faction, one for unclaimed land, and the line about reach");
            StringAssert.StartsWith("You: Frontier Compact", root.Q<Label>("campaign-legend-count-compact").text);
            StringAssert.EndsWith("  " + game.Held(p), root.Q<Label>("campaign-legend-count-compact").text);
            StringAssert.Contains("Rust Saints", root.Q<Label>("campaign-legend-count-saints").text);
            int unheld = 0;
            for (int i = 0; i < game.TerritoryCount; i++) if (game.Owner(i) < 0) unheld++;
            Assert.AreEqual("Unclaimed  " + unheld, root.Q<Label>("campaign-legend-count-none").text);
            StringAssert.Contains(game.AttackFoodCost(p) + " food", root.Q<Label>("campaign-legend-reach").text, "the attack's price is on the map");

            // Plates carry names, not numbers; the player's own are marked, far land is dimmed, land in reach is not.
            int capital = game.Capital(p);
            var mine = root.Q<Button>("campaign-marker-" + game.Defs.Territories[capital].Id);
            Assert.IsTrue(mine.ClassListContains("campaign-plate--mine"));
            Assert.AreEqual("North Bomyardia", root.Q<Label>("campaign-name-" + game.Defs.Territories[capital].Id).text);
            Assert.IsFalse(root.Q<Label>("campaign-name-" + game.Defs.Territories[capital].Id).ClassListContains("hidden"), "the player's capital shows its name");
            int target = game.Targets(p)[0], far = -1;
            for (int i = 0; i < game.TerritoryCount; i++) if (game.Owner(i) != p && !game.Borders(p, i)) { far = i; break; }
            Assert.IsTrue(map.CanAttack(target), "a neighbour is in reach");
            Assert.IsFalse(map.CanAttack(far));
            Assert.IsFalse(root.Q<Button>("campaign-marker-" + game.Defs.Territories[target].Id).ClassListContains("campaign-plate--dim"));
            Assert.IsTrue(root.Q<Button>("campaign-marker-" + game.Defs.Territories[far].Id).ClassListContains("campaign-plate--dim"));
            foreach (var l in root.Query<Label>(className: "campaign-plate-name").ToList())
                Assert.IsFalse(int.TryParse(l.text, out _), "a name, not a number: " + l.text);

            // The tooltip says who holds a region and why it can or cannot be attacked.
            map.ShowTip(far);
            Assert.AreEqual(far, map.TipFor);
            Assert.IsFalse(root.Q("campaign-map-tip").ClassListContains("hidden"));
            StringAssert.Contains("Cannot attack: Not next to your land.", root.Q<Label>("campaign-map-tip-body").text);
            StringAssert.Contains("Defence: ", root.Q<Label>("campaign-map-tip-body").text);
            map.ShowTip(target);
            StringAssert.Contains("Attack: " + game.AttackFoodCost(p) + " food", root.Q<Label>("campaign-map-tip-body").text);
            map.ShowTip(capital);
            StringAssert.StartsWith("Yours", root.Q<Label>("campaign-map-tip-body").text);
            map.HideTip();
            Assert.IsTrue(root.Q("campaign-map-tip").ClassListContains("hidden"));

            // Picking a region in reach shows the price on the trail into it.
            screen.SelectRegion(target);
            yield return null;
            Assert.IsTrue(root.Q<Button>("campaign-marker-" + game.Defs.Territories[target].Id).ClassListContains("campaign-plate--selected"));
            Assert.AreEqual(game.AttackFoodCost(p) + " food", root.Q<Label>("campaign-price").text);
            Assert.IsFalse(root.Q<Label>("campaign-price").ClassListContains("hidden"));

            // Zoom: in, and back out to the whole map; the map never shrinks below its frame.
            float wide = root.Q("campaign-map-content").resolvedStyle.width;
            Assert.Greater(wide, 300f);
            map.ZoomBy(2f);
            yield return null;
            Assert.AreEqual(2f, map.Zoom, 0.001f);
            Assert.AreEqual(wide * 2f, root.Q("campaign-map-content").resolvedStyle.width, 1f);
            Click(root.Q<Button>("campaign-zoom-out"));
            Click(root.Q<Button>("campaign-zoom-out"));
            Click(root.Q<Button>("campaign-zoom-out"));
            yield return null;
            Assert.AreEqual(1f, map.Zoom, 0.001f);
            Assert.AreEqual(wide, root.Q("campaign-map-content").resolvedStyle.width, 1f);
            var frame = root.Q("campaign-map-viewport").worldBound;
            var land = root.Q("campaign-map-content").worldBound;
            Assert.IsTrue(land.xMin <= frame.xMin + 1f && land.xMax >= frame.xMax - 1f && land.yMin <= frame.yMin + 1f && land.yMax >= frame.yMax - 1f, "the map fills its frame: " + land + " in " + frame);

            // Taking a region moves it to the player's count; after a turn the rivals' marches are drawn.
            int marches = 0, turnsPlayed = 0;
            for (int n = 0; n < 12 && !game.Over; n++)
            {
                var targets = game.Targets(p);
                if (targets.Count > 0 && screen.AttackBlock(targets[n % targets.Count]) == null) screen.Attack(targets[n % targets.Count]);
                Clear(screen);
                if (game.Over) break;
                int before = game.Events.Count;
                screen.EndTurn();
                int rivals = 0;
                for (int k = 0; k < game.Events.Count; k++) if (game.Events[k].Kind == EventKind.Attack && game.Events[k].Faction != p) rivals++;
                if (game.State.Phase == CampaignPhase.PlayerTurn) Assert.AreEqual(rivals, map.MovesShownCount, "every rival march of the turn is on the map");
                marches += rivals;
                Clear(screen);
                turnsPlayed++;
                StringAssert.EndsWith("  " + game.Held(p), root.Q<Label>("campaign-legend-count-compact").text, "the legend follows the map");
                for (int i = 0; i < game.TerritoryCount; i++)
                    Assert.AreEqual(game.Owner(i) == p, root.Q<Button>("campaign-marker-" + game.Defs.Territories[i].Id).ClassListContains("campaign-plate--mine"));
            }
            Assert.Greater(turnsPlayed, 3);
            Assert.Greater(marches, 0, "the rivals marched at least once in twelve turns");

            string folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            if (!string.IsNullOrEmpty(folder) && !game.Over)
            {
                var settings = menu.GetComponent<UIDocument>().panelSettings;
                var sizes = new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(3440, 1440) };
                int pick = game.Targets(p).Count > 0 ? game.Targets(p)[0] : game.Capital(p);
                int rival = -1;
                for (int i = 0; i < game.TerritoryCount; i++) if (game.Owner(i) >= 0 && game.Owner(i) != p && game.Defs.Territories[i].Capital) { rival = i; break; }
                foreach (var size in sizes)
                {
                    var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                    settings.targetTexture = rt;
                    settings.clearColor = true;
                    settings.colorClearValue = new Color(0.1f, 0.07f, 0.05f, 1f);
                    string tag = size.x + "x" + size.y;
                    map.HideTip();
                    screen.SelectRegion(pick);
                    yield return Settle();
                    Shot(rt, folder, "map-selected-" + tag);
                    map.ShowTip(rival >= 0 ? rival : pick);
                    yield return Settle();
                    Shot(rt, folder, "map-tooltip-" + tag);
                    map.ShowTip(pick);
                    map.ZoomBy(2f);
                    yield return Settle();
                    Shot(rt, folder, "map-zoomed-" + tag);
                    map.ZoomBy(0.1f);
                    map.HideTip();
                    settings.targetTexture = null;
                    yield return null;
                    rt.Release(); Object.Destroy(rt);
                }
                settings.clearColor = false;
            }
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        static IEnumerator Settle()
        {
            float until = Time.realtimeSinceStartup + 0.9f;
            for (int f = 0; f < 10 || Time.realtimeSinceStartup < until; f++) yield return null;
        }

        static void Shot(RenderTexture rt, string folder, string name)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            t.SetPixels32(px);
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, name + ".png"), t.EncodeToPNG());
            Object.Destroy(t);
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
