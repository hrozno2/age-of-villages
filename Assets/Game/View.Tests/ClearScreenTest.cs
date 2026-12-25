using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// The core game's screen for somebody who sees it the first time: what every control says, that nothing moves when
    /// what it shows changes, and that nothing is cut. Pictures: clear-*, beside the other core screen pictures.
    /// </summary>
    public class ClearScreenTest
    {
        readonly CoreHudTest core = new CoreHudTest();
        KeptPrefs prefs;

        [SetUp] public void Keep() { core.ForgetSetupPicks(); prefs = new KeptPrefs(GameSettings.TextSizeKey, GameSettings.TutorialDoneKey, HeroEffects.NumbersKey); PlayerPrefs.DeleteKey(HeroEffects.NumbersKey); }
        [TearDown] public void PutBack() { MatchRunner.PauseLoaded = false; GameSettings.SetTextSize(0); prefs.Dispose(); core.PutThingsBack(); }

        MatchRunner runner; HudController hud; VisualElement root; UIDocument doc;

        IEnumerator Start(int tick)
        {
            yield return CoreHudTest.StartCoreGame();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            hud = Object.FindAnyObjectByType<HudController>();
            root = hud.Root;
            doc = hud.GetComponent<UIDocument>();
            var s = runner.Match.State;
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(Geo.TileCenter(s.Map.TownHalls[runner.HumanPlayer])), 26f);
            yield return SimWait.Ticks(runner, 5);
            if (tick == 0) yield break;
            runner.Enqueue(new PickBuild { Player = runner.HumanPlayer, Build = 0 });
            runner.DebugBotPlaysHuman = true;
            runner.DebugFastForward(tick);
            runner.DebugBotPlaysHuman = false;
            yield return SimWait.Ticks(runner, 10);
        }

        string Text(string name) { return root.Q<Label>(name).text; }
        bool Shown(string name) { var e = root.Q(name); return e != null && HudOverlapTest.Shown(e); }

        // Everything a player presses or reads all the time.
        static readonly string[] Fixed = { "score-towers", "score-centre", "score-kills", "food-value", "wood-value", "gold-value", "minimap", "build-dock",
            "roster-tile-0", "roster-tile-4", "tools-row", "tool-shop", "trail-count-0", "trail-count-1", "trail-count-2", "trail-count-3" };

        Dictionary<string, Vector2> Places()
        {
            var at = Fixed.ToDictionary(n => n, n => root.Q(n).worldBound.position);
            for (int i = 0; i < hud.BuildBar.Buttons.Count; i++) if (HudOverlapTest.Shown(hud.BuildBar.Buttons[i])) at["build " + i] = hud.BuildBar.Buttons[i].worldBound.position;
            return at;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheScreenSaysWhatThingsAreAndNothingMoves()
        {
            yield return Start(0);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer; var p = s.Players[me];

            // The top bar in words.
            Assert.AreEqual("Towers", root.Q("score-towers").Q<Label>().text);
            Assert.AreEqual("Heroes beaten", root.Q("score-kills").Q<Label>().text);
            // The shop's button waits for the shop; the other two are there from the start, each with its word.
            Assert.IsFalse(Shown("tool-shop"));
            Assert.IsNotNull(root.Q("tools-row").Query<Label>().ToList().Find(l => l.text == "Town"));
            // The wiki's round button gets its place beside the minimap: nothing else stands there.
            var free = new Rect(272, root.panel.visualTree.layout.height - 172, 44, 44);
            foreach (var n in new[] { "minimap", "build-dock", "team-column", "event-feed" }) Assert.IsFalse(root.Q(n).worldBound.Overlaps(free), n + " " + root.Q(n).worldBound);
            // No numbers over the ground unless asked for.
            Assert.IsFalse(HeroEffects.ShowNumbers);
            // What a stock gains stands under it only while it falls.
            foreach (var stock in new[] { "Food", "Wood", "Gold" })
                Assert.AreEqual(hud.Rates.Shown(stock) < 0, Shown(stock.ToLowerInvariant() + "-income"), stock);

            // Five changes: everything keeps its place.
            var before = Places();
            void Same(string when)
            {
                var now = Places();
                foreach (var a in before) if (now.TryGetValue(a.Key, out var q)) Assert.Less((q - a.Value).magnitude, 0.6f, a.Key + " moved " + when);
            }
            p.Population = d.shop.botStaffPopulation;
            yield return SimWait.Ticks(runner, 12);
            Assert.IsTrue(Shown("tool-shop"), "the shop is open");
            Same("when the shop opened");
            p.Food = 1000; p.Wood = p.Gold = 98765;
            yield return SimWait.Ticks(runner, 30);
            Same("with long numbers");
            var hero = Teams.At(s, me, 0);
            HeroSystem.HeroUnit(s, hero).Hp = 0;
            yield return SimWait.Ticks(runner, 12);
            Assert.IsTrue(root.Q("roster-tile-0").Q(className: "portrait--dead") != null, "a fallen hero's face is grey");
            Assert.IsTrue(int.TryParse(root.Q("roster-tile-0").Q<Label>(null, "portrait__respawn").text, out _), "with its timer");
            Same("when a hero fell");
            CoreHudTest.Click(root.Q<Button>("trail-all-2"));
            yield return SimWait.Ticks(runner, 4);
            TestContext.WriteLine("after a press on South: " + Text("trail-line"));
            Same("when a trail was pressed");
            int sheriff = DefIndex.Building(d, "sheriff");
            runner.Enqueue(new PlaceBuilding { Player = me, Def = sheriff, Origin = MatchSceneSmokeTest.FindValidSpot(runner.Match, me, sheriff) });
            yield return SimWait.Ticks(runner, d.buildings[sheriff].buildTicks + 60);
            CoreHudTest.Click(root.Q<Button>("trail-all-2"));
            yield return SimWait.Ticks(runner, 4);
            StringAssert.StartsWith("New soldiers go South.", Text("trail-line"));
            Same("when a soldier building stood");

            // The heroes: each name under its face; the card short until asked.
            for (int i = 0; i < s.TeamSize; i++)
            {
                var tile = root.Q("roster-tile-" + i);
                var name = tile.Q<Label>("roster-name-" + i);
                Assert.IsTrue(HudOverlapTest.Shown(name));
                Assert.AreEqual(HeroNeeds.Name(s, d, me, i), name.text);
                Assert.GreaterOrEqual(name.worldBound.yMin, tile.Q(className: "portrait").worldBound.yMax - 1f, "under the face");
                float wide = name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Assert.LessOrEqual(wide, tile.layout.width + 1f, name.text + " fits under its face");
            }
            hud.State.SetHero(true);
            for (int f = 0; f < 6; f++) yield return null;
            Assert.AreEqual("Fights on their own. Help with soldiers and gear.", Text("hero-how"));
            Assert.IsFalse(Shown("hero-statblock"));
            yield return CoreHudTest.Shot(doc, "clear-hero", 1366, 768);
            CoreHudTest.Click(root.Q<Button>("hero-more"));
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsTrue(Shown("hero-statblock"), "the numbers one press behind");
            yield return CoreHudTest.Shot(doc, "clear-hero-numbers", 1366, 768);
            hud.State.SetHero(false);

            // Speed in the pause menu, and the save's words.
            var end = Object.FindAnyObjectByType<EndScreen>();
            end.OpenMenu();
            for (int f = 0; f < 4; f++) yield return null;
            Assert.AreEqual("Save and leave", root.Q<Button>("pause-quit").text);
            Assert.AreEqual("Speed x2", root.Q<Button>("pause-speed").text);
            yield return CoreHudTest.Shot(doc, "clear-pause", 1366, 768);
            end.Resume();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheShopOpensOnTheBestItemsOfTheStyle()
        {
            yield return Start(2980);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var sp = ShopSystem.Of(s, me);
            sp.Auto = false;
            sp.Queue.Clear(); sp.QueueFor.Clear(); sp.Progress = 0;
            var prizes = s.HouseRules.Spoils[me]; prizes.Brew = -1; for (int i = 0; i < prizes.Stock.Count; i++) prizes.Stock[i] = 0; // a won prize adds a strip under the items, and the page scrolls
            s.Players[me].Gold = 900000; s.Players[me].Population = Mathf.Max(s.Players[me].Population, d.shop.botStaffPopulation);
            Object.FindAnyObjectByType<PlacementController>().Select(ShopSystem.BuildingOf(s, me).Id);
            yield return SimWait.Ticks(runner, 8);
            var best = root.Q("shop-best").Query<Button>().ToList().Where(HudOverlapTest.Shown).ToList();
            TestContext.WriteLine(best.Count + " items on the first page");
            Assert.That(best.Count, Is.InRange(9, 15));
            foreach (var b in best)
            {
                int item = ShopSystem.ItemIndex(d, b.name.Substring("shop-best-".Length));
                Assert.IsFalse(BuildBoard.OffSale(s, d, me, item), b.name);
                Assert.IsNotNull(b.Query<Label>().ToList().Find(l => l.text == HeroNeeds.WhoGets(s, d, me, item)), b.name + " names who takes it");
            }
            yield return CoreHudTest.Shot(doc, "clear-shop", 1366, 768);
            yield return ShopWordsTest.ReadsWhole(doc, "shop-panel");

            // No help bubble over the open window, and the view stays still behind it.
            Assert.IsTrue(MatchScreen.AnyOpen);
            HoverCard.Show(root.Q("resource-dock"), () => new CardInfo { Title = "Food", Hint = "Feeds people." });
            for (int f = 0; f < 5; f++) yield return null;
            Assert.AreEqual(Visibility.Hidden, root.Q("hover-card").resolvedStyle.visibility, "a bubble lies on the shop");
            HoverCard.Hide();

            // Make stays under the pointer whatever is picked, and on both pages.
            var make = root.Q<Button>("shop-make").worldBound;
            foreach (var b in best)
            {
                CoreHudTest.Click(b);
                yield return null; yield return null;
                Assert.Less((root.Q<Button>("shop-make").worldBound.position - make.position).magnitude, 0.6f, b.name + " moved Make");
            }
            CoreHudTest.Click(root.Q<Button>("shop-all-items"));
            yield return SimWait.Ticks(runner, 6);
            Assert.Less((root.Q<Button>("shop-make").worldBound.position - make.position).magnitude, 0.6f, "the page moved Make");
            foreach (var it in d.shop.items) Assert.IsTrue(Shown("shop-item-" + it.id), it.id + " is on the second page");
            yield return CoreHudTest.Shot(doc, "clear-shop-all", 1366, 768);
            yield return ShopWordsTest.ReadsWhole(doc, "shop-panel");
            CoreHudTest.Click(root.Q<Button>("shop-all-items"));

            // An order says how long it takes.
            int pick = Enumerable.Range(0, d.shop.items.Count).First(i => ShopSystem.CheckCraft(s, d, me, i) == ShopResult.Ok);
            CoreHudTest.Click(root.Q<Button>("shop-item-" + d.shop.items[pick].id));
            yield return SimWait.Ticks(runner, 6);
            CoreHudTest.Click(root.Q<Button>("shop-make"));
            yield return SimWait.Ticks(runner, 8);
            StringAssert.IsMatch("^Making it: [0-9]+ seconds$", Text("shop-page-making"));
            yield return CoreHudTest.Shot(doc, "clear-shop-making", 1366, 768);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PicturesOfOneMoment()
        {
            yield return Start(6000);
            runner.Paused = true;
            foreach (var (text, w, h) in new[] { (0, 1366, 768), (0, 1920, 1080), (2, 1366, 768), (0, 1024, 640) })
            {
                GameSettings.SetTextSize(text);
                yield return CoreHudTest.Shot(doc, "clear-main-" + text, w, h);
            }
            GameSettings.SetTextSize(0);
            // Six peoples share the two colours: ours orange, theirs blue, on the ground, on the bars and on the small map.
            Assert.AreEqual(HudArt.Ally, Palette.TeamRed); Assert.AreEqual(HudArt.Enemy, Palette.TeamBlue);
            StreamBoard.SetOpen(true);
            for (int f = 0; f < 6; f++) yield return null;
            yield return CoreHudTest.Shot(doc, "clear-board", 1366, 768);
            StreamBoard.SetOpen(false);
            hud.State.ForceScoreboard = true;
            yield return CoreHudTest.Shot(doc, "clear-score", 1366, 768);
            hud.State.ForceScoreboard = false;
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator ASaveSaysWhereItStandsAndWaitsForThePlayer()
        {
            yield return Start(300);
            MatchRunner.PauseLoaded = true;
            Assert.IsTrue(runner.Save(SaveSlots.Quick));
            int tick = runner.Match.State.Tick;
            var ev = MatchEvents.Current; int me = runner.HumanPlayer;
            string where = "Your towers " + ev.TowersStanding(me) + ", theirs " + ev.TowersStanding(Sides.Rival(runner.Match.State, me)) + ".";
            PlayerPrefs.DeleteKey(GameSettings.TutorialDoneKey);
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var menuDoc = menu.GetComponent<UIDocument>();
            var title = menuDoc.rootVisualElement;
            Assert.AreEqual("Play", title.Q<Button>("menu-new").text);
            Assert.AreEqual("Learn to play", title.Q<Button>("menu-tutorial").text);
            StringAssert.EndsWith(where, title.Q<Label>("menu-continue-reason").text);
            yield return CoreHudTest.Shot(menuDoc, "clear-title", 1366, 768);
            CoreHudTest.Click(title.Q<Button>("menu-continue"));
            runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null || runner.IsLoading)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            for (int f = 0; f < 60; f++) yield return null;
            Assert.IsTrue(runner.Paused, "a loaded match waits");
            int held = runner.Match.State.Tick;
            Assert.LessOrEqual(held, tick + 1);
            for (int f = 0; f < 60; f++) yield return null;
            Assert.AreEqual(held, runner.Match.State.Tick);
            var end = Object.FindAnyObjectByType<EndScreen>();
            Assert.IsTrue(end.MenuOpen);
            end.Resume();
            yield return SimWait.Ticks(runner, 5);
        }
    }
}
