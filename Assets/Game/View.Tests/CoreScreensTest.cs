using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // The core game's stats, mana, shop and people on screen (docs/superpowers/specs/2026-12-24-moba-stats-design.md and
    // 2026-12-24-races-design.md). Pictures at 1366x768 and 1920x1080 in ~/.cache/age-of-villages/screens-shots.
    public class CoreScreensTest
    {
        static readonly string[] Keys = { SkirmishSetup.RaceKey, SkirmishSetup.RivalRaceKey };
        readonly Dictionary<string, string> kept = new Dictionary<string, string>();

        [SetUp]
        public void OpenAsTheCoreBuild()
        {
            kept.Clear();
            foreach (var k in Keys) { if (PlayerPrefs.HasKey(k)) kept[k] = PlayerPrefs.GetString(k); PlayerPrefs.DeleteKey(k); }
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
        }

        [TearDown]
        public void PutBack()
        {
            foreach (var k in Keys) if (kept.TryGetValue(k, out var was)) PlayerPrefs.SetString(k, was); else PlayerPrefs.DeleteKey(k);
            typeof(SkirmishSetup).GetProperty("Last").SetValue(null, null);
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator StatsManaAndTheShopReadAtAGlance()
        {
            yield return Menu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.PickMap(MapLayout.Badlands);
            menu.PickRace("human"); menu.PickRivalRace("human");
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            yield return SimWait.Ticks(runner, 20);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            var hud = Object.FindAnyObjectByType<HudController>();
            var root = hud.Root;
            var doc = hud.GetComponent<UIDocument>();

            // The hero's card: the rules' own numbers, and mana as a number under the health.
            var h = Teams.At(s, me, 0);
            hud.State.SetHero(true);
            Submit(root.Q<Button>("hero-more"));
            yield return SimWait.Ticks(runner, 5);
            var unit = HeroSystem.HeroUnit(s, h);
            Assert.AreEqual(StreamStats.Of(s, d, unit).AttackDamage.ToString(), root.Q<Label>("stat-value-ad").text);
            Assert.IsTrue(CoreStats.Mana(s, d, h, out int mana, out int most));
            Assert.AreEqual(mana + " / " + most, root.Q<Label>("hero-mana").text);
            for (int i = 0; i < CoreStats.Shown; i++) Assert.IsTrue(HudOverlapTest.Shown(root.Q("stat-" + CoreStats.All[i].Id)), CoreStats.All[i].Name);
            yield return Shot(doc, "hero");
            hud.State.SetHero(false);

            // The shop, open: every item is there once, inside the panel; what the build does not sell says so and why.
            s.Players[me].Population = d.shop.botStaffPopulation;
            Object.FindAnyObjectByType<PlacementController>().Select(ShopSystem.BuildingOf(s, me).Id);
            for (int f = 0; f < 10; f++) yield return null;
            foreach (var it in d.shop.items)
            {
                Assert.IsNotNull(root.Q("shop-item-" + it.id), it.id);
                Assert.IsTrue(DrawnIcon.Known(it.id), it.id + " has a picture of its own");
            }
            yield return Shot(doc, "shop-before-a-build");
            Submit(root.Q<Button>("shop-all-items"));
            runner.Enqueue(new PickBuild { Player = me, Build = 0 });
            yield return SimWait.Ticks(runner, 10);
            int off = d.shop.items.FindIndex(x => BuildBoard.OffSale(s, d, me, d.shop.items.IndexOf(x)));
            Assert.GreaterOrEqual(off, 0, "a build keeps something off sale");
            Submit(root.Q<Button>("shop-item-" + d.shop.items[off].id));
            yield return null;
            Assert.IsTrue(root.Q("shop-item-" + d.shop.items[off].id).ClassListContains("core-item--off"));
            StringAssert.Contains("does not sell this", root.Q<Label>("shop-page-why").text);
            Assert.IsFalse(root.Q<Button>("shop-make").enabledSelf);
            // The deepest item it sells: its parts are on its page, and a click on a part opens the part's.
            var big = d.shop.items.Where(x => !BuildBoard.OffSale(s, d, me, d.shop.items.IndexOf(x))).OrderByDescending(x => x.tier).First();
            Submit(root.Q<Button>("shop-item-" + big.id));
            yield return null;
            Assert.AreEqual(big.name, root.Q<Label>("shop-page-name").text);
            foreach (var part in big.parts) Assert.IsNotNull(root.Q("shop-page-parts").Q("shop-step-" + part), part);
            yield return Shot(doc, "shop");
            var panel = root.Q("shop-panel").worldBound;
            Assert.LessOrEqual(d.shop.items.Max(x => root.Q("shop-item-" + x.id).worldBound.yMax), root.Q("shop-panel").Q<ScrollView>().contentViewport.worldBound.yMax, "all of them without scrolling");
            foreach (var it in d.shop.items) Assert.LessOrEqual(root.Q("shop-item-" + it.id).worldBound.xMax, panel.xMax, it.id + " inside the panel");
            // An item the shop can make now is ordered by the page's button.
            s.Players[me].Wood = s.Players[me].Gold = 900000;
            var basic = d.shop.items.First(x => ShopSystem.CheckCraft(s, d, me, d.shop.items.IndexOf(x)) == ShopResult.Ok);
            Submit(root.Q<Button>("shop-item-" + basic.id));
            yield return SimWait.Ticks(runner, 6);
            int at = d.shop.items.IndexOf(basic), had = ShopSystem.Of(s, me).Queue.Count(x => x == at);
            Submit(root.Q<Button>("shop-make"));
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(had + 1, ShopSystem.Of(s, me).Queue.Count(x => x == at));

            // Nobody carries gold, so no card names it; one big panel at a time; the chosen trail is marked.
            foreach (var line in GameCards.ForItem(s, d, me, at).Effects) StringAssert.DoesNotContain("hero pays", line);
            Assert.IsTrue(hud.State.ShopOpen);
            BuildBoardHud.SetOpen(true);
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsTrue(BuildBoardHud.Open && !hud.State.ShopOpen, "the build board closes the shop");
            Object.FindAnyObjectByType<PlacementController>().Select(ShopSystem.BuildingOf(s, me).Id);
            for (int f = 0; f < 4; f++) yield return null;
            Assert.IsTrue(!BuildBoardHud.Open && hud.State.ShopOpen, "and the shop closes the board");

            // A tower's card.
            var tower = s.Buildings.First(b => b.Owner == me && d.buildings[b.Def].towerDamage > 0);
            Object.FindAnyObjectByType<PlacementController>().Select(tower.Id);
            yield return SimWait.Ticks(runner, 6);
            var stats = CoreStats.Building(d, d.buildings[tower.Def].id);
            if (stats != null) StringAssert.Contains(CoreStats.Resists(stats), root.Q<Label>("info-status").text);
            yield return Shot(doc, "tower");
            Object.FindAnyObjectByType<PlacementController>().Select(0);
            yield return null;
        }

        // Another people's board: only its own builds, all of it on the screen over the bottom bar.
        [UnityTest, Timeout(300000)]
        public IEnumerator TheBoardShowsOnlyThePlayersPeoplesBuilds()
        {
            yield return Menu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.PickMap(MapLayout.Badlands);
            menu.PickRace("orc"); menu.PickRivalRace("human");
            menu.StartMatch();
            MatchRunner runner = null;
            float giveUp = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < giveUp && (runner == null || runner.Match == null)) { yield return null; runner = Object.FindAnyObjectByType<MatchRunner>(); }
            yield return SimWait.Ticks(runner, 20);
            var s = runner.Match.State; var d = runner.Match.Defs;
            var hud = Object.FindAnyObjectByType<HudController>();
            BuildBoardHud.SetOpen(true);
            yield return null; yield return null;
            for (int i = 0; i < BuildBoard.Rules(d).builds.Count; i++)
                Assert.AreEqual(BuildBoard.Offers(s, d, runner.HumanPlayer, i), hud.Root.Q("build-board-build-" + i) != null, BuildBoard.Rules(d).builds[i].name);
            yield return Shot(hud.GetComponent<UIDocument>(), "board-orc");
            Assert.LessOrEqual(hud.Root.Q(BuildBoardHud.WindowName).worldBound.yMax, hud.Root.Q("build-dock").worldBound.yMin + 1f, "over the bottom bar");
            BuildBoardHud.SetOpen(false);
        }

        [UnityTest, Timeout(200000)]
        public IEnumerator EveryPeopleCanBePickedAndSaysItsMechanicAndBuilds()
        {
            yield return Menu();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var doc = menu.GetComponent<UIDocument>();
            menu.PickMap(MapLayout.Badlands);
            menu.NextStep();
            yield return null;
            var defs = DefsLoader.Load();
            foreach (var race in defs.races.races)
            {
                menu.PickRace(race.id);
                Assert.AreEqual(race.id, menu.PlayerRace, race.name + " can be picked");
                Assert.IsNotEmpty(doc.rootVisualElement.Q<Label>("race-rule").text);
                foreach (var b in BuildBoard.Rules(defs).builds)
                    Assert.AreEqual((string.IsNullOrEmpty(b.race) ? "human" : b.race) == race.id, doc.rootVisualElement.Q("race-build-" + b.id) != null, b.name + " under " + race.name);
            }
            yield return Shot(doc, "people");
        }

        static IEnumerator Menu()
        {
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null; yield return null;
            Object.FindAnyObjectByType<MainMenu>().NewGame();
            yield return null;
        }

        static void Submit(Button b) { using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); } }

        // The UI alone on a plain ground, at both sizes.
        static IEnumerator Shot(UIDocument doc, string name)
        {
            string folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/screens-shots");
            Directory.CreateDirectory(folder);
            var settings = doc.panelSettings;
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt; settings.clearColor = true; settings.colorClearValue = new Color(0.45f, 0.35f, 0.25f, 1f);
                float settle = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < settle) yield return null;
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                RenderTexture.active = was;
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + "x" + size.y + ".png"), t.EncodeToPNG());
                Object.Destroy(t);
                settings.targetTexture = null; settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
        }
    }
}
