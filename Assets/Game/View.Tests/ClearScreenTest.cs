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
            p.Food = 1000; p.Wood = p.Gold = 9876000;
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
            for (int built = 0; built < d.buildings[sheriff].buildTicks + 60; built += 50) yield return SimWait.Ticks(runner, 50);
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
                Assert.Less(wide, tile.layout.width + 3f, name.text + " ends before the next face");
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
            Assert.AreEqual("Speed 2x", root.Q<Button>("pause-speed").text);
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

        static IEnumerator Frames(int n) { for (int f = 0; f < n; f++) yield return null; }

        // What the card says once the pointer has rested on this stock.
        IEnumerator Rest(string value)
        {
            HoverCard.Hide();
            VisualElement stat = root.Q(value);
            while (!stat.ClassListContains("stat")) stat = stat.parent;
            CoreHudTest.PointAt(root, stat.worldBound.center);
            yield return new WaitForSecondsRealtime(HoverCard.WaitSeconds + 0.3f);
            Assert.IsTrue(HoverCard.Open, value);
        }

        // Three new players: "who took 75 gold?", "53/53 full in red", "the box covers the small map", "73 over the ground".
        [UnityTest, Timeout(600000)]
        public IEnumerator TheStocksSayWhoTakesAndCardsLeaveTheMapFree()
        {
            yield return Start(0);
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer; var p = s.Players[me];

            // Every one that takes gold by itself is named with its sum: all plays that pay for riders, all bargains, the hall in line.
            var rules = s.HouseRules;
            int paying = 0;
            var builds = d.houseRules.stream.board.builds;
            for (int b = 0; b < builds.Count; b++)
                for (int step = 0; step < 2; step++)
                {
                    var pair = step == 0 ? builds[b].town : builds[b].boomtown;
                    for (int o = 0; pair != null && o < pair.Count; o++)
                    {
                        if (pair[o].stampedeGold <= 0) continue;
                        paying++;
                        rules.BoardPick[me] = b; rules.BoardTown[me] = step == 0 ? o : -1; rules.BoardBoom[me] = step == 1 ? o : -1;
                        Assert.IsTrue(GoldTakers.Now(s, d, me).Exists(l => l.StartsWith(pair[o].name + ": " + pair[o].stampedeGold + " every ")), pair[o].name);
                    }
                }
            Assert.Greater(paying, 0);
            rules.BoardPick[me] = rules.BoardTown[me] = rules.BoardBoom[me] = -1;
            var races = s.Races;
            s.Races = new int[s.Players.Length];
            var sides = rules.Deep.Sides;
            var side = new DeepSide();
            rules.Deep.Sides = s.Players.Select(_ => side).ToArray();
            s.Races[me] = d.races.races.FindIndex(x => x.id == StreamRaces.Hag);
            for (int b = 0; b < d.houseRules.stream.deep.covens.bargains.Count; b++)
            {
                var deal = d.houseRules.stream.deep.covens.bargains[b];
                side.Deal = b; side.DealTick = s.Tick;
                Assert.AreEqual(deal.goldBack > 0, GoldTakers.Now(s, d, me).Exists(l => l.StartsWith(deal.name + ": " + deal.goldBack)), deal.name);
            }
            rules.Deep.Sides = sides; s.Races = races;
            s.Tech.Players[me].HallWaits = true;
            StringAssert.StartsWith("Town Hall level 2: ", GoldTakers.Now(s, d, me)[0]);
            s.Tech.Players[me].HallWaits = false;

            // A single payment is no rate; the shop's buy is named within a second.
            int rate = hud.Rates.Shown("Gold");
            p.Gold = 100000;
            yield return SimWait.Ticks(runner, 3);
            p.Gold -= 90000;
            yield return SimWait.Ticks(runner, 1);
            Assert.AreEqual(rate, hud.Rates.Shown("Gold"));
            Assert.IsFalse(Shown("gold-income"));
            p.Population = d.shop.botStaffPopulation; p.Gold = 900000;
            int seen = s.Shop.Total, item = -1;
            for (int i = 0; i < 30 && item < 0; i++)
            {
                yield return SimWait.Ticks(runner, 5);
                for (int n = Mathf.Max(seen, s.Shop.Dropped); n < s.Shop.Total; n++)
                    if (s.Shop.Events[n - s.Shop.Dropped] is var e && e.Player == me && e.Auto && e.Kind == ShopEventKind.Queued) item = e.Item;
            }
            Assert.GreaterOrEqual(item, 0, "the shop bought by itself");
            yield return Rest("gold-value");
            StringAssert.Contains("Paid last: " + d.shop.items[item].Label + " for your ", HoverCard.Shown.AllText());
            StringAssert.Contains("Hero Shop: ", HoverCard.Shown.AllText());
            TestContext.WriteLine(HoverCard.Shown.AllText());
            yield return CoreHudTest.Shot(doc, "clear-gold-hover", 1366, 768);

            // A full town: the same colour, the word, and what people are for.
            var people = root.Q<Label>("population-value");
            var plain = people.resolvedStyle.color;
            p.Population = p.PopulationCap;
            yield return SimWait.Ticks(runner, 2);
            StringAssert.EndsWith(" full", people.text);
            Assert.AreEqual(plain, people.resolvedStyle.color);
            yield return Rest("population-value");
            StringAssert.Contains("People work in your camps. Soldiers come from soldier buildings.", HoverCard.Shown.AllText());
            StringAssert.Contains("A House makes room for more.", HoverCard.Shown.AllText());
            Assert.AreEqual("House", d.buildings[DefIndex.Building(d, "house")].name, "one house for all six peoples");

            // A healed hero shows no number either.
            var unit = HeroSystem.HeroUnit(s, Teams.At(s, me, 0));
            var numbers = Object.FindAnyObjectByType<HeroEffects>();
            unit.Hp = unit.MaxHp / 2;
            yield return SimWait.Ticks(runner, 3);
            unit.Hp = unit.MaxHp;
            yield return SimWait.Ticks(runner, 3);
            Assert.AreEqual(0, numbers.NumberPoolSize);

            // The cards of the small map, from its four corners, at both sizes.
            var map = hud.Minimap.Map;
            foreach (var (w, h) in new[] { (1366, 768), (1920, 1080) })
            {
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                doc.panelSettings.targetTexture = rt;
                yield return Frames(6);
                foreach (var corner in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
                {
                    var sign = new VisualElement { style = { position = Position.Absolute, width = 8, height = 8, left = corner.x * (map.layout.width - 8f), top = corner.y * (map.layout.height - 8f) } };
                    map.Add(sign);
                    yield return null;
                    HoverCard.Show(sign, () => PanelKit.Words("Enemy hero: The Prospector", "board"));
                    yield return Frames(4);
                    var card = HoverCard.Card.worldBound;
                    Assert.AreEqual(Visibility.Visible, HoverCard.Card.resolvedStyle.visibility);
                    foreach (var n in new[] { "minimap", "build-dock", "roster-tile-0", "roster-tile-1", "roster-tile-2", "roster-tile-3", "roster-tile-4" })
                        Assert.IsFalse(card.Overlaps(root.Q(n).worldBound), "the card lies on " + n + " at " + w + ", corner " + corner);
                    Assert.IsTrue(root.panel.visualTree.worldBound.Contains(card.min) && root.panel.visualTree.worldBound.Contains(card.max), "inside the screen");
                    HoverCard.Hide();
                    sign.RemoveFromHierarchy();
                }
                doc.panelSettings.targetTexture = null;
                rt.Release();
            }
        }

        // "moons, dots, squares": every sign the small map draws has its name at the pointer; and in a crowd nobody could tell whose bar is whose.
        [UnityTest, Timeout(600000)]
        public IEnumerator EverySignOfTheSmallMapHasAName()
        {
            yield return Start(6000);
            var s = runner.Match.State; int me = runner.HumanPlayer;

            var men = s.Units.FindAll(u => !u.IsHero && u.Owner == me && u.Hp > 0);
            Assert.Greater(men.Count, UnitViews.Crowd);
            var hall = s.Map.TownHalls[me];
            var ground = Geo.TileCenter(new TilePos((hall.X + s.Map.Width / 2) / 2, (hall.Y + s.Map.Height / 2) / 2));
            for (int i = 0; i <= UnitViews.Crowd; i++)
            {
                men[i].Pos = new Vec2i(ground.X + (i % 4 - 2) * 1100, ground.Y + (i / 4 - 2) * 1100);
                men[i].Hp = men[i].MaxHp * 2 / 3;
            }
            yield return SimWait.Ticks(runner, 4);
            var units = Object.FindAnyObjectByType<UnitViews>();
            for (int i = 0; i <= UnitViews.Crowd; i++) if (men[i].Hp > 0) Assert.IsTrue(units.Crowded(s, men[i].Pos), "also at the edge of the crowd");
            runner.Paused = true;
            Object.FindAnyObjectByType<RtsCamera>().LookAt(WorldSpace.FromMilli(ground), 18f);
            yield return Frames(5);
            yield return CoreHudTest.Shot(doc, "clear-crowd", 1366, 768);

            var train = s.Lane.Train;
            train.Phase = TrainPhase.Running; train.Dir = 1; train.Front = (int)TrainSystem.Length(s) / 2;
            s.Shop.Players[me].Wagon.Cart = new Wagon { Id = s.NextEntityId++, Pos = ground, Hp = 10, MaxHp = 10 };
            s.HouseRules.Sacks.Add(new GoldSack { Pos = Geo.TileCenter(hall), Ticks = 100, Gold = 5000 });
            var middle = WorldSpace.FromMilli(ground);
            hud.Minimap.Ping(middle);
            hud.Minimap.PingCall(middle, "icon-i-tower");
            hud.Minimap.Alert(middle, true, false);
            yield return new WaitForSecondsRealtime(0.6f);
            var said = hud.Minimap.PaintedWords.Distinct().ToList();
            TestContext.WriteLine(string.Join(" | ", said));
            foreach (var word in new[] { "Your building", "Your soldiers", "Your carrier, with gear for your heroes", "A sack of gold on the ground", "The train: stay off its track", "Something happens here", "Your call to the team" })
                CollectionAssert.Contains(said, word);
            // The signs that are elements: each that shows takes the pointer, which is how its card opens.
            var signs = root.Query(className: "minimap__head").ToList();
            foreach (var c in new[] { "minimap__hall", "minimap__tower", "minimap__camp", "minimap__alert" }) signs.AddRange(root.Query(className: c).ToList());
            foreach (var e in signs.Where(HudOverlapTest.Shown)) Assert.AreEqual(PickingMode.Position, e.pickingMode, e.name + " " + string.Join(" ", e.GetClasses()));
            for (int i = 0; i < s.Map.ResourcePoints.Length; i++) Assert.IsNotNull(hud.Minimap.NameAt(hud.Minimap.ToMinimap(WorldSpace.TileCenter(s.Map.ResourcePoints[i].Pos))), "spot " + i);
            // The pointer on the train.
            var at = hud.Minimap.ToMinimap(WorldSpace.FromMilli(TrainSystem.PointAt(s, train.Front - runner.Match.Defs.train.length / 2, 0)));
            Assert.AreEqual("The train: stay off its track", hud.Minimap.NameAt(at));
            yield return CoreHudTest.Shot(doc, "clear-map", 1366, 768);
            hud.State.ForceScoreboard = true;
            yield return Frames(4);
            Assert.AreEqual(1, root.Q("scoreboard").Query<Label>().ToList().Count(l => l.text.StartsWith("Heroes grow where enemies fall near them")));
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
