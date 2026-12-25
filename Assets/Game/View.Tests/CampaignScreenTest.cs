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
                else if (s.CardShown == CampaignScreen.Card.Story) s.ReadStory();
                else if (s.CardShown == CampaignScreen.Card.Battle) s.SettleBattle();
                else return;
            }
            Assert.Fail("cards kept opening");
        }

        // The story wakes the Glacians: the card of the Sleepers' Vault keeps the record of it and says they can be played.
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
            StringAssert.Contains("play the Glacians", root.Q<Label>("campaign-discovery-unlock").text);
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
            foreach (var line in screen.News) StringAssert.DoesNotMatch("[a-z] The ", line, "a name inside a sentence is \"the Dune Kin\"");
            LogAssert.NoUnexpectedReceived();
            CampaignSaveSystem.Delete();
        }

        // No name on the map covers another name, the price, or anyone's flag.
        void NamesAreClear(CampaignMapView map, int regions, string when)
        {
            var seen = root.Query<Label>(className: "campaign-plate-name").Where(l => !l.ClassListContains("hidden")).ToList();
            Assert.Greater(seen.Count, 2, when + ": names are shown");
            var price = root.Q<Label>("campaign-price");
            var frame = root.Q("campaign-map-viewport").worldBound;
            for (int i = 0; i < seen.Count; i++)
            {
                var a = seen[i].worldBound;
                if (!price.ClassListContains("hidden")) Assert.IsFalse(price.worldBound.Overlaps(a), when + ": the price covers " + seen[i].text);
                for (int j = i + 1; j < seen.Count; j++) Assert.IsFalse(a.Overlaps(seen[j].worldBound), when + ": " + seen[i].text + " covers " + seen[j].text);
                for (int k = 0; k < regions; k++)
                {
                    var f = map.FlagOnMap(k);
                    if (f.width <= 0f) continue;
                    f.position += frame.position;
                    Assert.IsFalse(a.Overlaps(f), when + ": " + seen[i].text + " covers the flag of region " + k);
                }
            }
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
            Assert.Greater(map.Zoom, 1.5f, "the map opens close up, on the player's lands");
            Click(root.Q<Button>("campaign-zoom-all"));
            yield return null;
            Assert.AreEqual(1f, map.Zoom, 0.001f, "Whole map shows all of it");

            // The legend: the player first, then each rival, then the unclaimed land, each with its count.
            var legend = root.Q("campaign-legend");
            Assert.AreEqual(game.FactionCount + 2, legend.childCount, "a chip a faction, one for unclaimed land, and the line about reach");
            StringAssert.StartsWith("You: Frontier Compact", root.Q<Label>("campaign-legend-count-compact").text);
            StringAssert.EndsWith("  " + game.Held(p), root.Q<Label>("campaign-legend-count-compact").text);
            StringAssert.Contains("Rust Saints", root.Q<Label>("campaign-legend-count-saints").text);
            int unheld = 0;
            for (int i = 0; i < game.TerritoryCount; i++) if (game.Owner(i) < 0) unheld++;
            Assert.AreEqual("Unclaimed  " + unheld, root.Q<Label>("campaign-legend-count-none").text);
            StringAssert.Contains("in reach", root.Q<Label>("campaign-legend-reach").text);
            Assert.IsTrue(root.Q<Label>("campaign-price").ClassListContains("hidden"), "the price waits until a region is picked");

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

            // Picking a region in reach: its name shows, the price stays on the card and in the panel.
            screen.SelectRegion(target);
            yield return null;
            Assert.IsTrue(root.Q<Button>("campaign-marker-" + game.Defs.Territories[target].Id).ClassListContains("campaign-plate--selected"));
            Assert.IsTrue(root.Q<Label>("campaign-price").ClassListContains("hidden"), "no price tag on the map");
            Assert.IsFalse(root.Q<Label>("campaign-name-" + game.Defs.Territories[target].Id).ClassListContains("hidden"), "the picked region shows its name");

            yield return null; // the map's size follows its frame by one layout
            NamesAreClear(map, game.TerritoryCount, "the whole map");
            map.ZoomBy(2.4f); map.Table.LookAt(capital);
            yield return null; yield return null;
            NamesAreClear(map, game.TerritoryCount, "zoomed in");
            map.ZoomBy(0.01f);
            yield return null;

            // Zoom: in, and back out to the whole table; its picture fills the frame all the while.
            Assert.Greater(root.Q("campaign-map-content").resolvedStyle.width, 300f);
            Assert.IsTrue(map.Table.Ready, "the land is there");
            float apart = Apart(map, capital, far);
            map.ZoomBy(2f);
            yield return null;
            Assert.AreEqual(2f, map.Zoom, 0.001f);
            Assert.Greater(Apart(map, capital, far), apart * 1.5f, "the towns move apart");
            for (int k = 0; k < 3; k++) Click(root.Q<Button>("campaign-zoom-out"));
            yield return null;
            Assert.AreEqual(1f, map.Zoom, 0.001f);
            Assert.AreEqual(apart, Apart(map, capital, far), 0.01f);
            for (int i = 0; i < game.TerritoryCount; i++)
            {
                var at = map.Table.Project(map.Table.Site(i));
                Assert.IsTrue(at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f, "region " + i + " is in view at zoom 1");
                if (map.Table.Hover < 0) Assert.AreEqual(i, map.Table.Pick(new Vector2(at.x, at.y)), "a click on a town picks its region");
            }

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

        static float Apart(CampaignMapView map, int a, int b) { return Vector2.Distance(map.Table.Project(map.Table.Site(a)), map.Table.Project(map.Table.Site(b))); }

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

        // "The Race for Kade" on the screen: relics, the Banner card and the oath, the Dread meter, the Elder Pact on the
        // legend, a story popup with its unlock, the gate on the Spire, the final battle and an ending with its unlock.
        [UnityTest, Timeout(240000)]
        public IEnumerator TheStoryShowsOnTheScreen()
        {
            bool hadElves = RaceUnlocks.Unlocked(CampaignUnlocks.AncientElfRace), hadWinter = CampaignUnlocks.LongWinter;
            RaceUnlocks.Forget(CampaignUnlocks.AncientElfRace);
            CampaignUnlocks.ForgetLongWinter();
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            yield return null;
            StringAssert.Contains("to open it", root.Q<Label>("campaign-long-winter").text, "the bonus campaign is listed, and says what opens it");
            StringAssert.Contains("how the story ends", root.Q<Label>("campaign-pick-endings").text, "what there is to win, and nothing that does not exist");
            screen.StartNew("compact", 5);
            yield return null;
            var game = screen.Game;
            var d = game.Defs;
            int p = game.Player, elder = game.Elder;
            int Ter(string id) { return d.Territory(id); }
            int F(string id) { return d.Faction(id); }

            // Act I: the relic count, no Dread, no Elder Pact on the legend.
            Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown, "the opening is in the journal, not in the way");
            StringAssert.Contains("Act I", root.Q<Label>("campaign-map-sub").text);
            Assert.AreEqual("0 of 13", root.Q<Label>("campaign-relics-count").text);
            Assert.AreEqual("not yet called", root.Q<Label>("campaign-banner-state").text);
            Assert.IsNull(root.Q("campaign-dread-row"));
            Assert.AreEqual(DisplayStyle.None, root.Q("campaign-legend-elder").style.display.value, "the Pact is not on the legend yet");
            Click(root.Q<Button>("campaign-journal"));
            Assert.IsNotNull(root.Q("campaign-beat-race"), "the journal opens with the first act");
            screen.CloseCard();

            // A relic carried shows in Supplies and on its region.
            game.State.Treasure[Ter("t20")] = p; game.State.DiscoveredBy[Ter("t20")] = p; game.State.DiscoveredOrder.Add(Ter("t20"));
            screen.Refresh();
            if (screen.CardShown == CampaignScreen.Card.Discovery) screen.ReadDiscovery();
            Assert.AreEqual("1 of 13", root.Q<Label>("campaign-relics-count").text);
            Click(root.Q<Button>("campaign-supplies"));
            Assert.IsNotNull(root.Q("campaign-relic-cairn_compass"));
            StringAssert.Contains("Compass", root.Q("campaign-relic-cairn_compass").Q<Label>(className: "campaign-leader__name").text);
            screen.CloseCard();
            screen.SelectRegion(Ter("t20"));
            StringAssert.Contains("carried by you", root.Q<Label>("campaign-region-relic").text);

            // A story popup: the thawing of the ancient elves unlocks them (a flag for the skirmish menu, still to come).
            screen.ShowStory(StoryBeat.Elves);
            yield return null;
            Assert.AreEqual(CampaignScreen.Card.Story, screen.CardShown);
            StringAssert.Contains("play the Ancient Elves", root.Q<Label>("campaign-story-unlock").text);
            Assert.IsTrue(RaceUnlocks.Unlocked(CampaignUnlocks.AncientElfRace));
            Click(root.Q<Button>("campaign-story-ok"));
            Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown);

            // Act III, set down by hand: the Elder Pact on its four regions, some Dread.
            for (int s = 1; s < game.MaxSpine; s++) if (game.State.DiscoveredBy[game.SpineTerritory(s)] < 0) game.State.DiscoveredBy[game.SpineTerritory(s)] = F("saints");
            game.State.ElderEntered = true;
            game.State.Factions[elder].Alive = true;
            foreach (int h in game.Homes(elder)) game.State.Owner[h] = elder;
            game.State.Owner[Ter("t31")] = p;
            game.State.Dread = 40;
            game.State.Factions[p].Food = 5000; game.State.Factions[p].Gold = 5000;
            int kin = F("kin");
            game.State.Stances[game.State.Pair(p, kin)] = game.State.Stances[game.State.Pair(kin, p)] = Stance.Pact;
            game.State.Relation[game.State.Pair(p, kin)] = game.State.Relation[game.State.Pair(kin, p)] = 60;
            screen.Refresh();
            yield return null;
            Clear(screen);
            StringAssert.Contains("Act III", root.Q<Label>("campaign-map-sub").text);
            Assert.AreEqual("40 of 100", root.Q<Label>("campaign-dread").text);
            Assert.AreEqual(0.4f, root.Q<CampaignMeter>("campaign-dread-meter").Value, 0.001f);
            Assert.AreEqual("0 of 3 nations", root.Q<Label>("campaign-banner-state").text);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("campaign-legend-elder").style.display.value, "the Pact is on the legend now");
            StringAssert.Contains("Elder Pact", root.Q<Label>("campaign-legend-count-elder").text);

            // The Spire is barred, and says why.
            screen.SelectRegion(game.Spire);
            Assert.IsFalse(root.Q<Button>("campaign-attack").enabledSelf);
            StringAssert.Contains("Banner", root.Q<Label>("campaign-region-reason").text);

            // The Banner card: each rival's standing and demand; the oath when it can be sworn.
            Click(root.Q<Button>("campaign-banner"));
            Assert.AreEqual(CampaignScreen.Card.Banner, screen.CardShown);
            foreach (var id in new[] { "dominion", "saints", "kin" }) Assert.AreEqual("Apart", root.Q<Label>("campaign-unity-state-" + id).text, id);
            Assert.IsNull(root.Q("campaign-unity-elder"), "the Pact is no nation");
            StringAssert.Contains("food", root.Q<Label>("campaign-unity-asks-kin").text);
            Assert.IsFalse(root.Q<Button>("campaign-swear-" + F("dominion")).enabledSelf);
            StringAssert.Contains("no pact", root.Q<Label>("campaign-unity-reason-dominion").text);
            Assert.IsTrue(root.Q<Button>("campaign-swear-" + kin).enabledSelf);
            Click(root.Q<Button>("campaign-swear-" + kin));
            Assert.AreEqual(UnityState.Sworn, game.UnityOf(kin));
            Assert.AreEqual(CampaignScreen.Card.Banner, screen.CardShown, "the card stays open and shows the oath");
            Assert.AreEqual("Sworn", root.Q<Label>("campaign-unity-state-kin").text);
            Assert.IsNull(root.Q<Button>("campaign-swear-" + kin));

            // The other two by force: the Banner flies, the story says so, and the Spire opens as the final battle.
            game.State.Owner[game.Capital(F("dominion"))] = p;
            game.State.Owner[game.Capital(F("saints"))] = p;
            screen.CloseCard();
            screen.Refresh();
            Clear(screen);
            Assert.IsTrue(game.BannerFlying);
            Assert.AreEqual("flying", root.Q<Label>("campaign-banner-state").text);
            screen.SelectRegion(game.Spire);
            StringAssert.Contains("final battle", root.Q<Button>("campaign-attack").text);
            Assert.IsTrue(root.Q<Button>("campaign-attack").enabledSelf);
            Assert.AreEqual(ActionResult.Ok, screen.Attack(game.Spire));
            Assert.AreEqual(CampaignScreen.Card.Battle, screen.CardShown);
            Assert.AreEqual("The final battle", root.Q<Label>("campaign-card-title").text);
            StringAssert.Contains("(sworn)", root.Q<Label>("campaign-battle-joined").text);
            StringAssert.Contains("(taken)", root.Q<Label>("campaign-battle-joined").text);

            // Won: the last find, then the ending by how the nations were united, and the bonus campaign's flag.
            game.Resolve(new BattleResult { PlayerWon = true });
            screen.Refresh();
            yield return null;
            Assert.AreEqual(CampaignScreen.Card.Discovery, screen.CardShown);
            screen.ReadDiscovery();
            Assert.AreEqual(CampaignScreen.Card.End, screen.CardShown);
            Assert.AreEqual(CampaignScreen.View.Victory, screen.Showing);
            Assert.AreEqual("The long table", root.Q<Label>("campaign-card-title").text);
            StringAssert.Contains("another way", root.Q<Label>("campaign-end-again").text);
            StringAssert.Contains("The Long Winter is open", root.Q<Label>("campaign-end-unlock").text);
            Assert.IsTrue(CampaignUnlocks.LongWinter);
            Assert.IsFalse(CampaignSaveSystem.HasSave);

            LogAssert.NoUnexpectedReceived();
            if (!hadElves) RaceUnlocks.Forget(CampaignUnlocks.AncientElfRace);
            if (!hadWinter) CampaignUnlocks.ForgetLongWinter();
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        // Esc on the story card, or closing the game behind it, must not cost the player the people they woke.
        [UnityTest, Timeout(120000)]
        public IEnumerator AnUnlockIsGivenBeforeItsCardIsRead()
        {
            bool had = RaceUnlocks.Unlocked(CampaignUnlocks.AncientElfRace);
            RaceUnlocks.Forget(CampaignUnlocks.AncientElfRace);
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            screen.StartNew("compact", 5);
            yield return null;
            Clear(screen);
            int glade = screen.Game.Defs.Territory("t29"), p = screen.Game.Player;
            screen.Game.State.DiscoveredBy[glade] = p;
            screen.Game.State.DiscoveredOrder.Add(glade);
            screen.Game.State.Beats.Add((int)StoryBeat.Elves);
            CampaignSaveSystem.Save(screen.Game);
            menu.ShowTitle();
            screen = Open();
            screen.ContinueGame();
            screen.Refresh();
            Assert.IsTrue(RaceUnlocks.Unlocked(CampaignUnlocks.AncientElfRace), "unlocked though no card was read");
            if (!had) RaceUnlocks.Forget(CampaignUnlocks.AncientElfRace);
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        // The whole way round that used to lose a battle: saved, loaded again, finished, and the game closed on the end
        // screen without pressing anything.
        [UnityTest, Timeout(240000)]
        public IEnumerator AResumedBattleCountsEvenWhenTheGameIsClosedOnItsEndScreen()
        {
            CampaignSaveSystem.Delete();
            yield return OpenMenu();
            var screen = Open();
            screen.PickDifficulty("easy");
            screen.StartNew("compact", 9);
            yield return null;
            var game = screen.Game;
            Assert.AreEqual("easy", game.Difficulty.Id);
            int target = game.Targets(game.Player)[0];
            Assert.AreEqual(ActionResult.Ok, screen.Attack(target));
            Assert.IsNotNull(root.Q<Label>("campaign-battle-goal"), "the card names the goal");
            Assert.IsNotNull(root.Q<Label>("campaign-battle-reason"));
            int seed = game.State.Pending.Seed;
            screen.FightBattle();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            Assert.IsNotNull(runner);
            Assert.IsNotNull(runner.Match.State.Mission.Spec, "the match has the battle's goal");
            runner.DebugFastForward(20);
            Assert.IsTrue(runner.Save(SaveSlots.Auto, false));

            MatchLaunch.StartLoad(SaveSlots.Auto);
            Assert.IsNull(CampaignBattle.Fighting);
            yield return null;
            yield return null;
            runner = null;
            giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && CampaignBattle.Fighting == null) yield return null;
            Assert.IsNotNull(CampaignBattle.Fighting, "the loaded match is the campaign's battle again");
            runner = Object.FindAnyObjectByType<MatchRunner>();
            Assert.AreEqual(seed, runner.Session.Seed);
            Assert.IsNotNull(runner.Match.State.Mission.Spec);

            runner.Enqueue(new Resign { Player = 1 - runner.HumanPlayer });
            giveUp = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < giveUp && runner.Match.State.Winner == Winner.None) { runner.DebugFastForward(2); yield return null; }
            Assert.IsTrue(Sides.Won(runner.Match.State, runner.HumanPlayer));

            // The game is closed here: what was only in memory is gone.
            typeof(CampaignBattle).GetMethod("ResetStatics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
            yield return OpenMenu();
            screen = Open();
            screen.ContinueGame();
            yield return null;
            Assert.AreEqual(screen.Game.Player, screen.Game.Owner(target), "the win took the region");
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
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
            if (weather != null && weather != "clear") // "clear" is no weather: nothing is coming, so the line stays hidden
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
